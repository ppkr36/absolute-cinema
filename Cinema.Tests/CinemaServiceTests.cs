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
    public void RegistrationCreatesViewerAndLoginChecksPassword()
    {
        var user = service.Register("Саша", " Sasha ", "abc123");
        Assert.Equal("Зритель", user.Role.Name);
        Assert.Equal(user.Id, service.Login("SASHA", "abc123").Id);
        Assert.Throws<InvalidOperationException>(() => service.Login("sasha", "xyz987"));
        Assert.Throws<InvalidOperationException>(() => service.Register("Ира", "sasha", "xyz987"));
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

        int film = service.AddMovie(admin.Id, "Западный ветер", "Драма", 90);
        Assert.Throws<InvalidOperationException>(() => service.SaveSession(manager.Id, null, film, hall.Id, start, 350));
        service.SaveSession(admin.Id, null, film, hall.Id, start, 350);
        Assert.Throws<InvalidOperationException>(() => service.SaveSession(admin.Id, null, film, hall.Id, start.AddMinutes(-89), 350));
        Assert.Throws<InvalidOperationException>(() => service.SaveSession(admin.Id, null, film, hall.Id, start.AddMinutes(89), 350));
        service.SaveSession(admin.Id, null, film, hall.Id, start.AddMinutes(90), 350);
        Assert.Equal(2, service.Schedule().Count(s => s.MovieId == film));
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

    public void Dispose()
    {
        using (var db = new CinemaDb(path))
            SqliteConnection.ClearPool((SqliteConnection)db.Database.GetDbConnection());
        File.Delete(path);
    }
}
