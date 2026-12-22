using Microsoft.EntityFrameworkCore;

namespace Cinema.Data;

public partial class CinemaService(string path)
{
    public User Login(string login, string password)
    {
        login = login.Trim().ToLowerInvariant();
        using var db = new CinemaDb(path);
        var user = db.Users.Include(u => u.Role).SingleOrDefault(u => u.Login == login);
        if (user == null || !Passwords.Verify(password, user.PasswordHash))
            throw new InvalidOperationException("Неверный логин или пароль.");

        return user;
    }

    public User Register(string name, string login, string password)
    {
        name = name.Trim();
        login = login.Trim().ToLowerInvariant();
        if (name.Length is < 1 or > 60)
            throw new InvalidOperationException("Введите имя длиной до 60 символов.");
        if (login.Length is < 3 or > 30 || login.Any(c => !char.IsLetterOrDigit(c) && c != '-' && c != '_'))
            throw new InvalidOperationException("Логин должен содержать от 3 до 30 букв, цифр, дефисов или подчёркиваний.");
        if (password.Length is < 6 or > 128 || string.IsNullOrWhiteSpace(password))
            throw new InvalidOperationException("Введите пароль длиной от 6 до 128 символов.");

        using var db = new CinemaDb(path);
        using var transaction = db.Database.BeginTransaction();
        if (db.Users.Any(u => u.Login == login))
            throw new InvalidOperationException("Этот логин уже занят.");

        var user = new User
        {
            Name = name,
            Login = login,
            PasswordHash = Passwords.Hash(password),
            Role = db.Roles.Single(r => r.Name == "Зритель")
        };
        db.Users.Add(user);
        db.SaveChanges();
        transaction.Commit();
        return user;
    }

    private static string RoleOf(CinemaDb db, int userId)
    {
        var role = db.Users.Where(u => u.Id == userId).Select(u => u.Role.Name).SingleOrDefault();
        return role ?? throw new InvalidOperationException("Войдите в учётную запись.");
    }
}
