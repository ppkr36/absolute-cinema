using Microsoft.EntityFrameworkCore;

namespace Cinema.Data;

public partial class CinemaService
{
    public void UpdateOrder(int userId, int orderId, string status, string note)
    {
        using var db = new CinemaDb(path);
        using var transaction = db.Database.BeginTransaction();
        var role = RoleOf(db, userId);
        if (role != "Администратор" && role != "Менеджер")
            throw new InvalidOperationException("Изменить заказ может только сотрудник.");

        var order = db.Orders.Include(o => o.Tickets).SingleOrDefault(o => o.Id == orderId);
        if (order == null)
            throw new InvalidOperationException("Заказ не найден.");
        if (order.Status == "Отменён")
            throw new InvalidOperationException("Отменённый заказ нельзя изменить.");
        if (status != order.Status && status != "Подтверждён" && status != "Отменён")
            throw new InvalidOperationException("Недопустимый статус заказа.");
        if (note.Trim().Length > 500)
            throw new InvalidOperationException("В примечании должно быть не больше 500 символов.");

        if (status == "Отменён")
        {
            if (role != "Администратор")
                throw new InvalidOperationException("Только администратор может отменить заказ.");
            foreach (var ticket in order.Tickets)
                ticket.IsActive = false;
        }

        order.Status = status;
        order.Note = note.Trim();
        db.SaveChanges();
        transaction.Commit();
    }

    public int SaveSession(int userId, int? id, int movieId, int hallId, DateTime startsAt, int price)
    {
        using var db = new CinemaDb(path);
        using var transaction = db.Database.BeginTransaction();
        if (RoleOf(db, userId) != "Администратор")
            throw new InvalidOperationException("Изменить афишу может только администратор.");
        if (startsAt <= DateTime.Now)
            throw new InvalidOperationException("Выберите время начала в будущем.");
        if (price is < 1 or > 100000)
            throw new InvalidOperationException("Укажите цену от 1 до 100 000 рублей.");

        var movie = db.Movies.Find(movieId);
        if (movie == null || !db.Halls.Any(h => h.Id == hallId))
            throw new InvalidOperationException("Выберите фильм и зал.");

        Session session;
        if (id.HasValue)
        {
            session = db.Sessions.Find(id.Value) ?? throw new InvalidOperationException("Сеанс не найден.");
            if (session.StartsAt <= DateTime.Now)
                throw new InvalidOperationException("Нельзя менять начавшийся сеанс.");
            bool rescheduled = session.MovieId != movieId || session.HallId != hallId || session.StartsAt != startsAt;
            if (rescheduled && db.Tickets.Any(t => t.SessionId == session.Id))
                throw new InvalidOperationException("На сеанс уже оформляли билеты. Можно изменить только цену.");
        }
        else
        {
            session = new Session();
            db.Sessions.Add(session);
        }

        var end = startsAt.AddMinutes(movie.Duration);
        bool overlap = db.Sessions.Any(s => s.HallId == hallId && s.Id != session.Id &&
            s.StartsAt < end && s.StartsAt.AddMinutes(s.Movie.Duration) > startsAt);
        if (overlap)
            throw new InvalidOperationException("В это время зал занят другим сеансом.");

        session.MovieId = movieId;
        session.HallId = hallId;
        session.StartsAt = startsAt;
        session.Price = price;
        db.SaveChanges();
        transaction.Commit();
        return session.Id;
    }
}
