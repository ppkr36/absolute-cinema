using Microsoft.EntityFrameworkCore;

namespace Cinema.Data;

public static class DatabaseSetup
{
    public static void Initialize(string path)
    {
        using var db = new CinemaDb(path);
        db.Database.Migrate();
        AddSchedule(db);
    }

    static void AddSchedule(CinemaDb db)
    {
        TimeOnly[] times = { new(10, 0), new(12, 45), new(15, 10), new(17, 45), new(20, 0), new(22, 30) };
        int[] prices = { 250, 300, 350, 400, 450, 500 };
        int[] movies = db.Movies.OrderBy(m => m.Id).Select(m => m.Id).Take(6).ToArray();
        var halls = db.Halls.OrderBy(h => h.Id).ToList();

        using var transaction = db.Database.BeginTransaction();
        var today = DateTime.Today;
        for (int day = 0; day < 3; day++)
        {
            var date = today.AddDays(day);
            var tomorrow = date.AddDays(1);
            if (db.Sessions.Any(s => s.StartsAt >= date && s.StartsAt < tomorrow))
                continue;

            foreach (var hall in halls)
            {
                int shift = hall.Name == "Большой" ? 0 : 3;
                for (int i = 0; i < times.Length; i++)
                {
                    db.Sessions.Add(new Session
                    {
                        MovieId = movies[(i + shift + day) % movies.Length],
                        HallId = hall.Id,
                        StartsAt = date.Add(times[i].ToTimeSpan()),
                        Price = prices[i]
                    });
                }
            }
        }
        db.SaveChanges();
        transaction.Commit();
    }
}
