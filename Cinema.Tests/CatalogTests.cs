using Cinema.Data;
using Xunit;

namespace Cinema.Tests;

public class CatalogTests
{
    private readonly DateTime day = new(2030, 5, 1);
    private readonly List<Session> sessions;

    public CatalogTests()
    {
        var drama = new Genre { Name = "Драма" };
        var film = new Movie { Title = "Маяк на краю", Genre = drama };
        var other = new Movie { Title = "Бумажный кит", Genre = new Genre { Name = "Мультфильм" } };
        sessions =
        [
            new Session { Id = 1, Movie = film, StartsAt = day.AddHours(19), Price = 400 },
            new Session { Id = 2, Movie = other, StartsAt = day.AddHours(11), Price = 250 },
            new Session { Id = 3, Movie = film, StartsAt = day.AddDays(1).AddHours(17), Price = 300 }
        ];
    }

    [Fact]
    public void SearchIgnoresCaseAndSpaces()
    {
        var result = Catalog.Filter(sessions, "  МАЯк ", null, null, "По времени");
        Assert.Equal(new[] { 1, 3 }, result.Select(s => s.Id));
    }

    [Fact]
    public void GenreAndDateApplyTogether()
    {
        var result = Catalog.Filter(sessions, "", "Драма", day, "По времени");
        Assert.Equal(1, Assert.Single(result).Id);
        Assert.Empty(Catalog.Filter(sessions, "Маяк", "Мультфильм", null, "По времени"));
    }

    [Theory]
    [InlineData("Сначала дешевле", 2, 3, 1)]
    [InlineData("Сначала дороже", 1, 3, 2)]
    [InlineData("По времени", 2, 1, 3)]
    [InlineData("По названию", 2, 1, 3)]
    public void SortReturnsAllSessionsInRequestedOrder(string sort, int first, int second, int third)
    {
        var result = Catalog.Filter(sessions, "", "Все жанры", null, sort);
        Assert.Equal(new[] { first, second, third }, result.Select(s => s.Id));
    }
}
