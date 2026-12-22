using System.Globalization;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Cinema.Data.Migrations;

public partial class ImportOrders : Migration
{
    protected override void Up(MigrationBuilder db)
    {
        db.InsertData("Roles", new[] { "Id", "Name" }, new object[,]
        {
            { 1, "Зритель" }, { 2, "Менеджер" }, { 3, "Администратор" }
        });
        AddUser(db, 1, "Менеджер", "manager", 2);
        AddUser(db, 2, "Администратор", "admin", 3);

        var halls = new Dictionary<string, int> { ["Большой"] = 1, ["Малый"] = 2 };
        var seats = new Dictionary<(int Hall, string Place), int>();
        foreach (var hall in halls)
        {
            db.InsertData("Halls", new[] { "Id", "Name" }, new object[] { hall.Value, hall.Key });
            int rows = hall.Key == "Большой" ? 6 : 4;
            int numbers = hall.Key == "Большой" ? 10 : 6;
            for (int row = 1; row <= rows; row++)
            {
                for (int number = 1; number <= numbers; number++)
                {
                    int seatId = seats.Count + 1;
                    seats.Add((hall.Value, $"{row}-{number}"), seatId);
                    db.InsertData("Seats", new[] { "Id", "HallId", "Row", "Number" },
                        new object[] { seatId, hall.Value, row, number });
                }
            }
        }

        var viewers = new Dictionary<string, int>();
        var genres = new Dictionary<string, int>();
        var movies = new Dictionary<string, int>();
        var sessions = new Dictionary<(int Hall, DateTime Start), int>();

        using var stream = typeof(ImportOrders).Assembly.GetManifestResourceStream("Orders.csv")
            ?? throw new FileNotFoundException("В сборке нет исходной таблицы заказов.");
        using var reader = new StreamReader(stream);
        reader.ReadLine();
        while (reader.ReadLine() is string line)
        {
            string[] cells = line.Split(';');
            int order = int.Parse(cells[0]);
            var date = DateTime.ParseExact(cells[1], "dd.MM.yyyy", CultureInfo.InvariantCulture);
            string login = cells[3], title = cells[4], genre = cells[5];
            int hall = halls[cells[7]];
            var start = DateTime.ParseExact(cells[8], "dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture);
            int price = int.Parse(cells[10]);

            if (!viewers.ContainsKey(login))
            {
                int id = viewers.Count + 3;
                viewers.Add(login, id);
                AddUser(db, id, cells[2], login, 1);
            }
            if (!genres.ContainsKey(genre))
            {
                genres.Add(genre, genres.Count + 1);
                db.InsertData("Genres", new[] { "Id", "Name" }, new object[] { genres[genre], genre });
            }
            if (!movies.ContainsKey(title))
            {
                movies.Add(title, movies.Count + 1);
                db.InsertData("Movies", new[] { "Id", "Title", "GenreId", "Duration" },
                    new object[] { movies[title], title, genres[genre], int.Parse(cells[6]) });
            }
            if (!sessions.ContainsKey((hall, start)))
            {
                int id = sessions.Count + 1;
                sessions.Add((hall, start), id);
                db.InsertData("Sessions", new[] { "Id", "MovieId", "HallId", "StartsAt", "Price" },
                    new object[] { id, movies[title], hall, start, price });
            }

            db.InsertData("Orders", new[] { "Id", "UserId", "CreatedAt", "Status", "Note" },
                new object[] { order, viewers[login], date, cells[11], "" });
            foreach (string place in cells[9].Split(','))
            {
                db.InsertData("Tickets", new[] { "OrderId", "SessionId", "SeatId", "Price", "IsActive" },
                    new object[] { order, sessions[(hall, start)], seats[(hall, place)], price, cells[11] != "Отменён" });
            }
        }
    }

    static void AddUser(MigrationBuilder db, int id, string name, string login, int role)
    {
        db.InsertData("Users", new[] { "Id", "Name", "Login", "PasswordHash", "RoleId" },
            new object[] { id, name, login, Passwords.Hash("cinema123"), role });
    }

    protected override void Down(MigrationBuilder db)
    {
        throw new NotSupportedException("Откат импорта затронет историю заказов. Восстановите резервную копию базы.");
    }
}
