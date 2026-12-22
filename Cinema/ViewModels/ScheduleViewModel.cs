using Cinema.Data;
using System.ComponentModel;

namespace Cinema.ViewModels;

public record ShowDay(DateTime? Date, string Label);

public class ScheduleViewModel : INotifyPropertyChanged
{
    private readonly CinemaService service;
    private List<Session> sessions = [];
    private string search = "";
    private string genre = "Все жанры";
    private string sort = "По времени";
    private ShowDay day = new(null, "Все даты");

    public List<string> Sorts { get; } = ["По времени", "Сначала дешевле", "Сначала дороже", "По названию"];
    public List<string> Genres { get; private set; } = [];
    public List<ShowDay> Days { get; private set; } = [];
    public List<Session> Results { get; private set; } = [];
    public event PropertyChangedEventHandler? PropertyChanged;
    public bool IsAdmin { get; private set; }

    public void SetUser(User? user)
    {
        IsAdmin = user?.Role.Name == "Администратор";
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsAdmin)));
    }

    public string Search
    {
        get => search;
        set { search = value; Filter(); }
    }

    public string Genre
    {
        get => genre;
        set { if (value != null) { genre = value; Filter(); } }
    }

    public string Sort
    {
        get => sort;
        set { if (value != null) { sort = value; Filter(); } }
    }

    public ShowDay Day
    {
        get => day;
        set { if (value != null) { day = value; Filter(); } }
    }

    public ScheduleViewModel(CinemaService service)
    {
        this.service = service;
        Refresh();
    }

    public void Refresh()
    {
        sessions = service.Schedule();
        Genres = ["Все жанры", .. sessions.Select(s => s.Movie.Genre.Name).Distinct().Order()];
        Days = [new(null, "Все даты")];
        foreach (var date in sessions.Select(s => s.StartsAt.Date).Distinct())
        {
            string label = date == DateTime.Today ? "Сегодня" :
                date == DateTime.Today.AddDays(1) ? "Завтра" : date.ToString("ddd");
            Days.Add(new ShowDay(date, $"{label}, {date:d MMM}"));
        }
        if (!Genres.Contains(genre)) genre = Genres[0];
        day = Days.FirstOrDefault(d => d.Date == day.Date) ?? Days[0];
        Filter();
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
    }

    public void Reset()
    {
        search = "";
        genre = Genres[0];
        day = Days[0];
        sort = Sorts[0];
        Filter();
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
    }

    private void Filter()
    {
        Results = Catalog.Filter(sessions, search, genre, day.Date, sort);
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Results)));
    }
}
