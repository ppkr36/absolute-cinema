namespace Cinema.Data;

public class Role
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}

public class User
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Login { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public int RoleId { get; set; }
    public Role Role { get; set; } = null!;
}

public class Genre
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}

public class Movie
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public int GenreId { get; set; }
    public Genre Genre { get; set; } = null!;
    public int Duration { get; set; }
}

public class Hall
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}

public class Seat
{
    public int Id { get; set; }
    public int HallId { get; set; }
    public Hall Hall { get; set; } = null!;
    public int Row { get; set; }
    public int Number { get; set; }
    public string Place => $"Ряд {Row}, место {Number}";
}

public class Session
{
    public int Id { get; set; }
    public int MovieId { get; set; }
    public Movie Movie { get; set; } = null!;
    public int HallId { get; set; }
    public Hall Hall { get; set; } = null!;
    public DateTime StartsAt { get; set; }
    public int Price { get; set; }
}

public class Order
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
    public string Status { get; set; } = "Новый";
    public string Note { get; set; } = "";
    public List<Ticket> Tickets { get; set; } = new();
}

public class Ticket
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public Order Order { get; set; } = null!;
    public int SessionId { get; set; }
    public Session Session { get; set; } = null!;
    public int SeatId { get; set; }
    public Seat Seat { get; set; } = null!;
    public int Price { get; set; }
    public bool IsActive { get; set; } = true;
}
