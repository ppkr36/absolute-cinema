using Microsoft.EntityFrameworkCore;

namespace Cinema.Data;

public record CartItem(Session Session, Seat Seat);

public partial class CinemaService
{
    public int Checkout(int userId, IReadOnlyList<CartItem> cart)
    {
        if (cart.Count == 0)
            throw new InvalidOperationException("Корзина пуста.");

        using var db = new CinemaDb(path);
        using var transaction = db.Database.BeginTransaction();
        RoleOf(db, userId);
        var order = new Order { UserId = userId, CreatedAt = DateTime.Now };

        foreach (var item in cart)
        {
            var session = db.Sessions.Find(item.Session.Id);
            var seat = db.Seats.Find(item.Seat.Id);
            if (session == null || session.StartsAt <= DateTime.Now)
                throw new InvalidOperationException("Сеанс уже начался или недоступен.");
            if (session.Price != item.Session.Price || session.StartsAt != item.Session.StartsAt ||
                session.MovieId != item.Session.MovieId || session.HallId != item.Session.HallId)
                throw new InvalidOperationException("Сеанс изменился. Удалите билет из корзины и выберите место заново.");
            if (seat == null || seat.HallId != session.HallId)
                throw new InvalidOperationException("Место не относится к залу этого сеанса.");
            if (order.Tickets.Any(t => t.SessionId == session.Id && t.SeatId == seat.Id))
                throw new InvalidOperationException("Одно место на сеанс добавлено дважды.");
            if (db.Tickets.Any(t => t.SessionId == session.Id && t.SeatId == seat.Id && t.IsActive))
                throw new InvalidOperationException($"Ряд {seat.Row}, место {seat.Number} уже занято. Выберите другое место.");

            order.Tickets.Add(new Ticket { SessionId = session.Id, SeatId = seat.Id, Price = session.Price });
        }

        db.Orders.Add(order);
        db.SaveChanges();
        transaction.Commit();
        return order.Id;
    }

    public List<Order> Orders(int userId)
    {
        using var db = new CinemaDb(path);
        var role = RoleOf(db, userId);
        var query = db.Orders.AsNoTracking();
        if (role != "Менеджер" && role != "Администратор")
            query = query.Where(o => o.UserId == userId);

        return query.Include(o => o.User)
            .Include(o => o.Tickets).ThenInclude(t => t.Seat)
            .Include(o => o.Tickets).ThenInclude(t => t.Session).ThenInclude(s => s.Movie)
            .Include(o => o.Tickets).ThenInclude(t => t.Session).ThenInclude(s => s.Hall)
            .OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id).ToList();
    }
}
