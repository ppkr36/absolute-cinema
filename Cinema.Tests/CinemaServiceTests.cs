using Cinema.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Cinema.Tests;

public class CinemaServiceTests : IDisposable
{
    private readonly string path = Path.Combine(Path.GetTempPath(), $"cinema-{Guid.NewGuid()}.db");
    private readonly CinemaService service;

    public CinemaServiceTests()
    {
        DatabaseSetup.Initialize(path);
        service = new CinemaService(path);
    }

    [Fact]
    public void ReopeningDoesNotDuplicateImportedOrders()
    {
        DatabaseSetup.Initialize(path);
        using var db = new CinemaDb(path);
        Assert.Equal(8, db.Orders.Count());
        Assert.Equal(14, db.Tickets.Count());
        Assert.Equal(5100, db.Tickets.Sum(t => t.Price));
        Assert.Equal(4, db.Orders.Select(o => o.UserId).Distinct().Count());
    }

    [Fact]
    public void LoginChecksCredentialsAndReturnsRole()
    {
        var user = service.Login("anna", "cinema123");
        Assert.Equal("Зритель", user.Role.Name);
        Assert.Throws<InvalidOperationException>(() => service.Login("anna", "wrong"));
        Assert.Throws<InvalidOperationException>(() => service.Login("unknown", "cinema123"));
    }

    [Fact]
    public void OccupiedSeatRejectsTheWholeOrder()
    {
        var first = service.Login("anna", "cinema123");
        var second = service.Login("mark", "cinema123");
        var session = service.Schedule().Last();
        var seats = service.Seats(session.HallId);
        var taken = new CartItem(session, seats[0]);
        var free = new CartItem(session, seats[1]);

        int number = service.Checkout(first.Id, [taken]);
        Assert.Throws<InvalidOperationException>(() => service.Checkout(second.Id, [free, taken]));
        Assert.Throws<InvalidOperationException>(() => service.Checkout(second.Id, [free, free]));
        Assert.DoesNotContain(seats[1].Id, service.Taken(session.Id));
        Assert.DoesNotContain(service.Orders(second.Id), o => o.Id == number);
        using var db = new CinemaDb(path);
        Assert.Equal(9, db.Orders.Count());
        Assert.Equal(15, db.Tickets.Count());
    }

    [Fact]
    public void ManagerConfirmsAndOnlyAdminCanCancel()
    {
        var viewer = service.Login("anna", "cinema123");
        var manager = service.Login("manager", "cinema123");
        var admin = service.Login("admin", "cinema123");
        var session = service.Schedule().Last();
        var seat = service.Seats(session.HallId).First();
        var item = new CartItem(session, seat);
        int orderId = service.Checkout(viewer.Id, [item]);

        Assert.Throws<InvalidOperationException>(() => service.UpdateOrder(viewer.Id, orderId, "Подтверждён", ""));
        service.UpdateOrder(manager.Id, orderId, "Подтверждён", "Оплачено в кассе");
        var order = service.Orders(admin.Id).Single(o => o.Id == orderId);
        Assert.Equal("Подтверждён", order.Status);
        Assert.Equal("Оплачено в кассе", order.Note);
        Assert.Throws<InvalidOperationException>(() => service.UpdateOrder(manager.Id, orderId, "Новый", ""));
        Assert.Throws<InvalidOperationException>(() => service.UpdateOrder(manager.Id, orderId, "Отменён", ""));
        Assert.Contains(seat.Id, service.Taken(session.Id));

        service.UpdateOrder(admin.Id, orderId, "Отменён", "Возврат");
        Assert.DoesNotContain(seat.Id, service.Taken(session.Id));
        Assert.Throws<InvalidOperationException>(() => service.UpdateOrder(admin.Id, orderId, "Подтверждён", ""));
        int newOrderId = service.Checkout(viewer.Id, [item]);
        Assert.NotEqual(orderId, newOrderId);
    }

    [Fact]
    public void SessionsInTheSameHallCannotOverlapButCanTouch()
    {
        var admin = service.Login("admin", "cinema123");
        var manager = service.Login("manager", "cinema123");
        var hall = service.Halls().First();
        var start = DateTime.Today.AddDays(10).AddHours(12);

        var film = service.Movies().First();
        var end = start.AddMinutes(film.Duration);
        Assert.Throws<InvalidOperationException>(() => service.SaveSession(manager.Id, null, film.Id, hall.Id, start, 350));
        service.SaveSession(admin.Id, null, film.Id, hall.Id, start, 350);
        Assert.Throws<InvalidOperationException>(() => service.SaveSession(admin.Id, null, film.Id, hall.Id, start.AddMinutes(-1), 350));
        Assert.Throws<InvalidOperationException>(() => service.SaveSession(admin.Id, null, film.Id, hall.Id, end.AddMinutes(-1), 350));
        service.SaveSession(admin.Id, null, film.Id, hall.Id, end, 350);
        Assert.Equal(2, service.Schedule().Count(s => s.HallId == hall.Id && s.StartsAt.Date == start.Date));
    }

    [Fact]
    public void PriceChangeKeepsSoldTicketsAndRejectsAnOutdatedCart()
    {
        var viewer = service.Login("anna", "cinema123");
        var admin = service.Login("admin", "cinema123");
        var show = service.Schedule().Last();
        var seats = service.Seats(show.HallId);
        int orderId = service.Checkout(viewer.Id, [new CartItem(show, seats[0])]);

        service.SaveSession(admin.Id, show.Id, show.MovieId, show.HallId, show.StartsAt, show.Price + 50);
        Assert.Throws<InvalidOperationException>(() => service.Checkout(viewer.Id, [new CartItem(show, seats[1])]));
        var order = service.Orders(viewer.Id).Single(o => o.Id == orderId);
        Assert.Equal(show.Price, Assert.Single(order.Tickets).Price);
        Assert.Throws<InvalidOperationException>(() =>
            service.SaveSession(admin.Id, show.Id, show.MovieId, show.HallId, show.StartsAt.AddDays(7), show.Price));
    }

    [Fact]
    public void EditingOrderTransfersHistoryAndReplacesTickets()
    {
        var viewer = service.Login("anna", "cinema123");
        var customer = service.Login("mark", "cinema123");
        var admin = service.Login("admin", "cinema123");
        var sessions = service.Schedule();
        var show = sessions.Last();
        var other = sessions.Last(s => s.HallId != show.HallId);
        var seats = service.Seats(show.HallId);
        var otherSeats = service.Seats(other.HallId);
        int id = service.Checkout(viewer.Id, [new CartItem(show, seats[0]), new CartItem(show, seats[1])]);
        var order = service.Orders(admin.Id).Single(o => o.Id == id);
        var kept = order.Tickets.Single(t => t.SeatId == seats[0].Id);
        var removed = order.Tickets.Single(t => t.SeatId == seats[1].Id);
        var date = DateTime.Today.AddDays(-1).AddHours(12).AddMinutes(35);

        service.EditOrder(admin.Id, order, customer.Id, date, "Подтверждён", "Оплачено",
            [new TicketEdit(kept.Id, other, otherSeats[0], 270), new TicketEdit(0, other, otherSeats[1], 320)]);

        Assert.DoesNotContain(service.Orders(viewer.Id), o => o.Id == id);
        var saved = service.Orders(customer.Id).Single(o => o.Id == id);
        Assert.Equal(customer.Id, saved.UserId);
        Assert.Equal(date, saved.CreatedAt);
        Assert.Equal("Подтверждён", saved.Status);
        Assert.Equal("Оплачено", saved.Note);
        Assert.Equal(2, saved.Tickets.Count);
        Assert.DoesNotContain(saved.Tickets, t => t.Id == removed.Id);
        var moved = saved.Tickets.Single(t => t.Id == kept.Id);
        Assert.Equal(other.Id, moved.SessionId);
        Assert.Equal(otherSeats[0].Id, moved.SeatId);
        Assert.Equal(270, moved.Price);
        Assert.Equal(320, saved.Tickets.Single(t => t.SeatId == otherSeats[1].Id).Price);
        Assert.DoesNotContain(seats[0].Id, service.Taken(show.Id));
        Assert.DoesNotContain(seats[1].Id, service.Taken(show.Id));
        Assert.Contains(otherSeats[0].Id, service.Taken(other.Id));
        Assert.Contains(otherSeats[1].Id, service.Taken(other.Id));
    }

    [Fact]
    public void InvalidOrderEditsLeaveOrderAndReservationsUnchanged()
    {
        var viewer = service.Login("anna", "cinema123");
        var admin = service.Login("admin", "cinema123");
        var show = service.Schedule().Last();
        var seats = service.Seats(show.HallId);
        var wrongSeat = service.Seats(service.Halls().First(h => h.Id != show.HallId).Id).First();
        int id = service.Checkout(viewer.Id, [new CartItem(show, seats[0])]);
        service.Checkout(viewer.Id, [new CartItem(show, seats[1])]);
        var order = service.Orders(admin.Id).Single(o => o.Id == id);
        var ticket = Assert.Single(order.Tickets);
        var moved = new TicketEdit(ticket.Id, show, seats[2], 300);

        void Reject(int customerId, List<TicketEdit> tickets) =>
            Assert.Throws<InvalidOperationException>(() => service.EditOrder(admin.Id, order, customerId,
                order.CreatedAt.AddDays(-1), "Подтверждён", "Оплачено", tickets));

        Reject(viewer.Id, [moved, new TicketEdit(0, show, seats[1], 300)]);
        Reject(viewer.Id, [moved, new TicketEdit(0, show, seats[2], 300)]);
        Reject(viewer.Id, [moved with { Seat = wrongSeat }]);
        Reject(viewer.Id, [moved with { Price = 0 }]);
        Reject(viewer.Id, [moved with { Price = 100001 }]);
        Reject(viewer.Id, [moved, moved with { Seat = seats[3] }]);
        Reject(viewer.Id, [moved with { Id = -1 }]);
        Reject(viewer.Id, []);
        Reject(-1, [moved]);
        Assert.Throws<InvalidOperationException>(() => service.EditOrder(admin.Id, order, viewer.Id,
            show.StartsAt.AddMinutes(1), "Подтверждён", "", [moved]));
        Assert.Throws<InvalidOperationException>(() => service.EditOrder(admin.Id, order, viewer.Id,
            order.CreatedAt, "Подтверждён", new string('я', 501), [moved]));

        var saved = service.Orders(viewer.Id).Single(o => o.Id == id);
        Assert.Equal(order.CreatedAt, saved.CreatedAt);
        Assert.Equal("Новый", saved.Status);
        Assert.Empty(saved.Note);
        var savedTicket = Assert.Single(saved.Tickets);
        Assert.Equal(ticket.Id, savedTicket.Id);
        Assert.Equal(seats[0].Id, savedTicket.SeatId);
        Assert.Equal(show.Price, savedTicket.Price);
        var taken = service.Taken(show.Id);
        Assert.Contains(seats[0].Id, taken);
        Assert.Contains(seats[1].Id, taken);
        Assert.DoesNotContain(seats[2].Id, taken);
    }

    [Fact]
    public void OnlyAdminWithCurrentOrderCanUseFullEditor()
    {
        var viewer = service.Login("anna", "cinema123");
        var manager = service.Login("manager", "cinema123");
        var admin = service.Login("admin", "cinema123");
        var show = service.Schedule().Last();
        var seat = service.Seats(show.HallId).First();
        int id = service.Checkout(viewer.Id, [new CartItem(show, seat)]);
        var order = service.Orders(admin.Id).Single(o => o.Id == id);
        var edit = new TicketEdit(Assert.Single(order.Tickets).Id, show, seat, 150);

        Assert.NotEmpty(service.OrderCustomers(admin.Id));
        foreach (var user in new[] { viewer, manager })
        {
            Assert.Throws<InvalidOperationException>(() => service.OrderCustomers(user.Id));
            Assert.Throws<InvalidOperationException>(() =>
                service.EditOrder(user.Id, order, viewer.Id, order.CreatedAt, "Новый", "", [edit]));
        }

        service.UpdateOrder(manager.Id, id, "Новый", "Бронь");
        Assert.Throws<InvalidOperationException>(() =>
            service.EditOrder(admin.Id, order, viewer.Id, order.CreatedAt, "Подтверждён", "", [edit]));

        var saved = service.Orders(admin.Id).Single(o => o.Id == id);
        Assert.Equal("Бронь", saved.Note);
        Assert.Equal("Новый", saved.Status);
        Assert.Equal(show.Price, Assert.Single(saved.Tickets).Price);
    }

    [Fact]
    public void AdminCanCorrectImportedOrderAndKeepOriginalSession()
    {
        var admin = service.Login("admin", "cinema123");
        var order = service.Orders(admin.Id).First(o => o.Status == "Подтверждён" && o.Tickets.Count == 1);
        var ticket = Assert.Single(order.Tickets);
        var date = order.CreatedAt.AddDays(-1);
        var edit = new TicketEdit(ticket.Id, ticket.Session, ticket.Seat, ticket.Price + 50);

        service.EditOrder(admin.Id, order, order.UserId, date, "Новый", "Исправлена цена", [edit]);

        var saved = service.Orders(admin.Id).Single(o => o.Id == order.Id);
        Assert.Equal(date, saved.CreatedAt);
        Assert.Equal("Новый", saved.Status);
        Assert.Equal("Исправлена цена", saved.Note);
        var savedTicket = Assert.Single(saved.Tickets);
        Assert.Equal(ticket.SessionId, savedTicket.SessionId);
        Assert.Equal(edit.Price, savedTicket.Price);
    }

    [Fact]
    public void CancellingEditedOrderFreesSeatsAndPreventsFurtherEdits()
    {
        var viewer = service.Login("anna", "cinema123");
        var admin = service.Login("admin", "cinema123");
        var show = service.Schedule().Last();
        var seat = service.Seats(show.HallId).First();
        int id = service.Checkout(viewer.Id, [new CartItem(show, seat)]);
        var order = service.Orders(admin.Id).Single(o => o.Id == id);
        var edit = new TicketEdit(Assert.Single(order.Tickets).Id, show, seat, show.Price);

        service.EditOrder(admin.Id, order, viewer.Id, order.CreatedAt, "Отменён", "Возврат", [edit]);
        var cancelled = service.Orders(admin.Id).Single(o => o.Id == id);
        Assert.Equal("Отменён", cancelled.Status);
        Assert.False(Assert.Single(cancelled.Tickets).IsActive);
        Assert.DoesNotContain(seat.Id, service.Taken(show.Id));
        Assert.Throws<InvalidOperationException>(() =>
            service.EditOrder(admin.Id, cancelled, viewer.Id, order.CreatedAt, "Новый", "", [edit]));
    }

    [Fact]
    public void TicketsInOneOrderCanSwapSeats()
    {
        var viewer = service.Login("anna", "cinema123");
        var admin = service.Login("admin", "cinema123");
        var show = service.Schedule().Last();
        var seats = service.Seats(show.HallId);
        int id = service.Checkout(viewer.Id, [new CartItem(show, seats[0]), new CartItem(show, seats[1])]);
        var order = service.Orders(admin.Id).Single(o => o.Id == id);
        var first = order.Tickets[0];
        var second = order.Tickets[1];

        service.EditOrder(admin.Id, order, viewer.Id, order.CreatedAt, order.Status, order.Note,
            [new TicketEdit(first.Id, show, second.Seat, first.Price),
             new TicketEdit(second.Id, show, first.Seat, second.Price)]);

        var saved = service.Orders(viewer.Id).Single(o => o.Id == id);
        Assert.Equal(second.SeatId, saved.Tickets.Single(t => t.Id == first.Id).SeatId);
        Assert.Equal(first.SeatId, saved.Tickets.Single(t => t.Id == second.Id).SeatId);
    }

    public void Dispose()
    {
        using (var db = new CinemaDb(path))
            SqliteConnection.ClearPool((SqliteConnection)db.Database.GetDbConnection());
        File.Delete(path);
    }
}
