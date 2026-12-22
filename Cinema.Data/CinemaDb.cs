using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Cinema.Data;

public class CinemaDb(string path) : DbContext
{
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Genre> Genres => Set<Genre>();
    public DbSet<Movie> Movies => Set<Movie>();
    public DbSet<Hall> Halls => Set<Hall>();
    public DbSet<Seat> Seats => Set<Seat>();
    public DbSet<Session> Sessions => Set<Session>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<Ticket> Tickets => Set<Ticket>();

    protected override void OnConfiguring(DbContextOptionsBuilder options)
    {
        var connection = new SqliteConnectionStringBuilder
        {
            DataSource = path,
            ForeignKeys = true
        };
        options.UseSqlite(connection.ConnectionString);
    }

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Role>().HasIndex(r => r.Name).IsUnique();
        model.Entity<User>().Property(u => u.Login).UseCollation("NOCASE");
        model.Entity<User>().HasIndex(u => u.Login).IsUnique();
        model.Entity<Genre>().HasIndex(g => g.Name).IsUnique();
        model.Entity<Hall>().HasIndex(h => h.Name).IsUnique();
        model.Entity<Seat>().HasIndex(s => new { s.HallId, s.Row, s.Number }).IsUnique();
        model.Entity<Session>().HasIndex(s => new { s.HallId, s.StartsAt }).IsUnique();
        model.Entity<Ticket>().HasIndex(t => new { t.SessionId, t.SeatId })
            .IsUnique().HasFilter("IsActive = 1");

        foreach (var table in model.Model.GetEntityTypes())
            foreach (var key in table.GetForeignKeys())
                key.DeleteBehavior = DeleteBehavior.Restrict;
    }
}

public class CinemaDbFactory : IDesignTimeDbContextFactory<CinemaDb>
{
    public CinemaDb CreateDbContext(string[] args)
    {
        return new CinemaDb(args.Length == 0 ? "cinema.db" : args[0]);
    }
}
