using Microsoft.EntityFrameworkCore;

namespace Cinema.Data;

public record OrderCustomer(int Id, string DisplayName);
public record TicketEdit(int Id, Session Session, Seat Seat, int Price);

public partial class CinemaService
{
    public List<OrderCustomer> OrderCustomers(int userId)
    {
        using var db = new CinemaDb(path);
        RequireOrderAdmin(db, userId);
        return db.Users.OrderBy(u => u.Name)
            .Select(u => new OrderCustomer(u.Id, u.Name + " (" + u.Login + ")")).ToList();
    }

    public void EditOrder(int userId, Order original, int customerId, DateTime createdAt,
        string status, string note, IReadOnlyList<TicketEdit> tickets)
    {
        using var db = new CinemaDb(path);
        using var transaction = db.Database.BeginTransaction();
        RequireOrderAdmin(db, userId);
        var order = LoadOrder(db, original.Id);
        if (order.UserId != original.UserId || order.CreatedAt != original.CreatedAt ||
            order.Status != original.Status || order.Note != original.Note ||
            !TicketValues(order).SequenceEqual(TicketValues(original)))
            throw new InvalidOperationException("Заказ уже изменился. Обновите список и откройте его заново.");
        if (!db.Users.Any(u => u.Id == customerId))
            throw new InvalidOperationException("Выберите покупателя.");
        if (tickets.Count == 0)
            throw new InvalidOperationException("В заказе должен остаться хотя бы один билет.");

        var existing = order.Tickets.ToDictionary(t => t.Id);
        var kept = new HashSet<int>();
        var places = new HashSet<(int, int)>();
        foreach (var item in tickets)
        {
            existing.TryGetValue(item.Id, out var ticket);
            if (item.Id != 0 && (ticket == null || !kept.Add(item.Id)))
                throw new InvalidOperationException("Проверьте состав билетов заказа.");
            if (!places.Add((item.Session.Id, item.Seat.Id)))
                throw new InvalidOperationException("Одно место на сеанс выбрано дважды.");
            CheckTicket(db, order.Id, createdAt, item, ticket);
            if (ticket != null && (ticket.SessionId != item.Session.Id || ticket.SeatId != item.Seat.Id))
                ticket.IsActive = false;
        }

        db.Tickets.RemoveRange(existing.Values.Where(t => !kept.Contains(t.Id)));
        db.SaveChanges();

        foreach (var item in tickets)
        {
            var ticket = item.Id == 0 ? new Ticket() : existing[item.Id];
            ticket.SessionId = item.Session.Id;
            ticket.SeatId = item.Seat.Id;
            ticket.Price = item.Price;
            ticket.IsActive = true;
            if (item.Id == 0) order.Tickets.Add(ticket);
        }

        order.UserId = customerId;
        order.CreatedAt = createdAt;
        SetOrderState(order, "Администратор", status, note);
        db.SaveChanges();
        transaction.Commit();
    }

    private static void RequireOrderAdmin(CinemaDb db, int userId)
    {
        if (RoleOf(db, userId) != "Администратор")
            throw new InvalidOperationException("Менять покупателя, время и билеты может только администратор.");
    }

    private static IEnumerable<(int, int, int, int, bool)> TicketValues(Order order) =>
        order.Tickets.OrderBy(t => t.Id).Select(t => (t.Id, t.SessionId, t.SeatId, t.Price, t.IsActive));

    private static void CheckTicket(CinemaDb db, int orderId, DateTime createdAt, TicketEdit item, Ticket? ticket)
    {
        if (item.Price is < 1 or > 100000)
            throw new InvalidOperationException("Укажите цену билета от 1 до 100 000 рублей.");
        var session = db.Sessions.Find(item.Session.Id);
        if (session == null || (session.Id != ticket?.SessionId && session.StartsAt <= DateTime.Now))
            throw new InvalidOperationException("Выберите предстоящий сеанс.");
        if (session.StartsAt != item.Session.StartsAt || session.HallId != item.Session.HallId ||
            session.MovieId != item.Session.MovieId || session.Price != item.Session.Price)
            throw new InvalidOperationException("Сеанс изменился. Обновите список и откройте заказ заново.");
        if (createdAt > session.StartsAt)
            throw new InvalidOperationException("Дата и время заказа не могут быть позже начала сеанса.");
        var seat = db.Seats.Find(item.Seat.Id);
        if (seat == null || seat.HallId != session.HallId)
            throw new InvalidOperationException("Место не относится к залу этого сеанса.");
        if (db.Tickets.Any(t => t.OrderId != orderId && t.SessionId == session.Id &&
            t.SeatId == seat.Id && t.IsActive))
            throw new InvalidOperationException($"{seat.Place} уже занято. Выберите другое место.");
    }
}
