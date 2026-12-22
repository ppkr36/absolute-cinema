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

    private static string RoleOf(CinemaDb db, int userId)
    {
        var role = db.Users.Where(u => u.Id == userId).Select(u => u.Role.Name).SingleOrDefault();
        return role ?? throw new InvalidOperationException("Войдите в учётную запись.");
    }
}
