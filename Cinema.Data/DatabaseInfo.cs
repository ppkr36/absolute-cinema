using Microsoft.Data.Sqlite;

namespace Cinema.Data;

public record JournalRow(int Id, string Date, string Name, string Login, string Film,
    string Genre, string Minutes, string Hall, string Start, string Seats, int Price, string Status)
{
    public int SeatCount => Seats.Split(',').Length;
}

public record TicketRow(int OrderId, int TicketId, DateTime CreatedAt, string Name, string Film,
    string Hall, DateTime StartsAt, int Row, int Number, int Price);

public class DatabaseInfo
{
    public string FilePath { get; }
    public string FileName => Path.GetFileName(FilePath);
    public string Version { get; }
    public string Migrations { get; }
    public List<JournalRow> Journal { get; } = new();
    public List<TicketRow> Tickets { get; } = new();

    public DatabaseInfo(string path)
    {
        ReadJournal();
        FilePath = Path.GetFullPath(path);
        var settings = new SqliteConnectionStringBuilder
        {
            DataSource = FilePath,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false
        };
        using var connection = new SqliteConnection(settings.ConnectionString);
        connection.Open();
        Version = connection.ServerVersion;

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT MigrationId FROM __EFMigrationsHistory ORDER BY MigrationId";
        var migrations = new List<string>();
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
                migrations.Add(reader.GetString(0));
        }
        Migrations = string.Join("   →   ", migrations);

        command.CommandText = """
            SELECT o.Id, t.Id, o.CreatedAt, u.Name, m.Title, h.Name, s.StartsAt, p.Row, p.Number, t.Price
            FROM Tickets t
            JOIN Orders o ON o.Id = t.OrderId
            JOIN Users u ON u.Id = o.UserId
            JOIN Sessions s ON s.Id = t.SessionId
            JOIN Movies m ON m.Id = s.MovieId
            JOIN Halls h ON h.Id = s.HallId
            JOIN Seats p ON p.Id = t.SeatId
            WHERE o.Id BETWEEN 101 AND 108
            ORDER BY o.Id, p.Row, p.Number
            """;
        using var rows = command.ExecuteReader();
        while (rows.Read())
        {
            Tickets.Add(new TicketRow(rows.GetInt32(0), rows.GetInt32(1), rows.GetDateTime(2),
                rows.GetString(3), rows.GetString(4), rows.GetString(5), rows.GetDateTime(6),
                rows.GetInt32(7), rows.GetInt32(8), rows.GetInt32(9)));
        }
    }

    private void ReadJournal()
    {
        using var stream = typeof(DatabaseInfo).Assembly.GetManifestResourceStream("Orders.csv")
            ?? throw new FileNotFoundException("В сборке нет исходной таблицы заказов.");
        using var reader = new StreamReader(stream);
        reader.ReadLine();
        while (reader.ReadLine() is string line)
        {
            var c = line.Split(';');
            Journal.Add(new JournalRow(int.Parse(c[0]), c[1], c[2], c[3], c[4], c[5], c[6],
                c[7], c[8], c[9], int.Parse(c[10]), c[11]));
        }
    }
}
