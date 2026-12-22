using Microsoft.EntityFrameworkCore;

namespace Cinema.Data;

public static class Catalog
{
    public static List<Session> Filter(IEnumerable<Session> sessions, string search,
        string? genre, DateTime? day, string sort)
    {
        search = search.Trim();
        if (search.Length > 0)
            sessions = sessions.Where(s => s.Movie.Title.Contains(search, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(genre) && genre != "Все жанры")
            sessions = sessions.Where(s => s.Movie.Genre.Name == genre);
        if (day.HasValue)
            sessions = sessions.Where(s => s.StartsAt.Date == day.Value.Date);

        var sorted = sort switch
        {
            "Сначала дешевле" => sessions.OrderBy(s => s.Price),
            "Сначала дороже" => sessions.OrderByDescending(s => s.Price),
            "По названию" => sessions.OrderBy(s => s.Movie.Title),
            _ => sessions.OrderBy(s => s.StartsAt)
        };
        return sorted.ThenBy(s => s.StartsAt).ThenBy(s => s.Movie.Title).ToList();
    }
}

public partial class CinemaService
{
    public List<Session> Schedule()
    {
        using var db = new CinemaDb(path);
        var now = DateTime.Now;
        return db.Sessions.AsNoTracking()
            .Include(s => s.Movie).ThenInclude(m => m.Genre)
            .Include(s => s.Hall)
            .Where(s => s.StartsAt > now)
            .OrderBy(s => s.StartsAt).ToList();
    }

    public List<Movie> Movies()
    {
        using var db = new CinemaDb(path);
        return db.Movies.Include(m => m.Genre).OrderBy(m => m.Title).ToList();
    }

    public List<Hall> Halls()
    {
        using var db = new CinemaDb(path);
        return db.Halls.OrderBy(h => h.Name).ToList();
    }

    public List<Seat> Seats(int hallId)
    {
        using var db = new CinemaDb(path);
        return db.Seats.Where(s => s.HallId == hallId).OrderBy(s => s.Row).ThenBy(s => s.Number).ToList();
    }

    public HashSet<int> Taken(int sessionId)
    {
        using var db = new CinemaDb(path);
        return db.Tickets.Where(t => t.SessionId == sessionId && t.IsActive).Select(t => t.SeatId).ToHashSet();
    }
}
