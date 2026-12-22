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

    private static void RequireAdmin(CinemaDb db, int userId)
    {
        if (RoleOf(db, userId) != "Администратор")
            throw new InvalidOperationException("Изменить афишу может только администратор.");
    }

    public int AddMovie(int userId, string title, string genre, int duration)
    {
        using var db = new CinemaDb(path);
        using var transaction = db.Database.BeginTransaction();
        RequireAdmin(db, userId);

        title = title.Trim();
        genre = genre.Trim();
        if (title.Length is < 1 or > 100)
            throw new InvalidOperationException("Введите название фильма длиной до 100 символов.");
        if (genre.Length is < 1 or > 40)
            throw new InvalidOperationException("Введите жанр длиной до 40 символов.");
        if (duration is < 1 or > 600)
            throw new InvalidOperationException("Укажите длительность от 1 до 600 минут.");

        if (db.Movies.Select(m => m.Title).AsEnumerable().Contains(title, StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException("Фильм с таким названием уже есть.");
        var existing = db.Genres.AsEnumerable()
            .FirstOrDefault(g => g.Name.Equals(genre, StringComparison.OrdinalIgnoreCase));
        var movie = new Movie { Title = title, Duration = duration, Genre = existing ?? new Genre { Name = genre } };
        db.Movies.Add(movie);
        db.SaveChanges();
        transaction.Commit();
        return movie.Id;
    }

    public int SaveSession(int userId, int? id, int movieId, int hallId, DateTime startsAt, int price)
    {
        using var db = new CinemaDb(path);
        using var transaction = db.Database.BeginTransaction();
        RequireAdmin(db, userId);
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
