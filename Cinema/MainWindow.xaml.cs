using Cinema.Data;
using Cinema.Views;
using System.Windows;

namespace Cinema;

public partial class MainWindow : Window
{
    private readonly string path;
    private readonly CinemaService service;
    private readonly List<CartItem> cart = new();
    private List<Session> sessions = new();
    private User? user;

    public MainWindow(string path)
    {
        InitializeComponent();
        this.path = path;
        service = new CinemaService(path);
        GenreBox.Items.Add("Все жанры");
        foreach (var genre in service.Movies().Select(m => m.Genre.Name).Distinct())
            GenreBox.Items.Add(genre);
        SortBox.ItemsSource = new[] { "По времени", "Сначала дешевле", "Сначала дороже", "По названию" };
        GenreBox.SelectedIndex = 0;
        SortBox.SelectedIndex = 0;
        Tickets.ItemsSource = cart;
        Refresh();
    }

    private void Refresh()
    {
        sessions = service.Schedule();
        ShowFilms();
        ShowCart();
    }

    private void ShowFilms()
    {
        var list = Catalog.Filter(sessions, SearchBox.Text, GenreBox.SelectedItem as string, (string)SortBox.SelectedItem);
        Shows.ItemsSource = list;
        Shows.SelectedIndex = 0;
        StatusText.Text = list.Count == 0 ? "Сеансы не найдены." : "";
    }

    private void Filter(object sender, RoutedEventArgs e)
    {
        if (sessions.Count > 0) ShowFilms();
    }

    private void Reset_Click(object sender, RoutedEventArgs e)
    {
        SearchBox.Clear();
        GenreBox.SelectedIndex = 0;
        SortBox.SelectedIndex = 0;
    }

    private void Refresh_Click(object sender, RoutedEventArgs e)
    {
        Refresh();
    }

    private void Account_Click(object sender, RoutedEventArgs e)
    {
        if (user == null)
        {
            var window = new LoginWindow(service) { Owner = this };
            if (window.ShowDialog() != true) return;
            user = window.Account;
        }
        else
        {
            if (!CanLeave()) return;
            user = null;
            cart.Clear();
            Tabs.SelectedIndex = 0;
        }

        Account.Text = user == null ? "Гость" : $"{user.Name} ({user.Role.Name})";
        AccountButton.Content = user == null ? "Войти" : "Выйти";
        CartTab.IsEnabled = user != null;
        DatabaseButton.Visibility = EditPanel.Visibility =
            user?.Role.Name == "Администратор" ? Visibility.Visible : Visibility.Collapsed;
        Refresh();
    }

    private bool CanLeave()
    {
        return cart.Count == 0 || MessageBox.Show(this, "Корзина будет очищена. Выйти?",
            "Выход", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        if (!CanLeave()) e.Cancel = true;
        base.OnClosing(e);
    }

    private void ShowPlaces(object sender, RoutedEventArgs e)
    {
        LoadSeats();
    }

    private void LoadSeats()
    {
        SeatBox.ItemsSource = null;
        AddButton.IsEnabled = false;
        if (Shows.SelectedItem is not Session session) return;

        var taken = service.Taken(session.Id);
        foreach (var item in cart)
            if (item.Session.Id == session.Id) taken.Add(item.Seat.Id);

        var seats = service.Seats(session.HallId).Where(s => !taken.Contains(s.Id)).ToList();
        SeatBox.ItemsSource = seats;
        SeatBox.SelectedIndex = 0;
        AddButton.IsEnabled = user != null && seats.Count > 0;
    }

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        if (user == null || Shows.SelectedItem is not Session session || SeatBox.SelectedItem is not Seat seat) return;
        var current = service.Schedule().FirstOrDefault(s => s.Id == session.Id);
        if (current == null || current.StartsAt != session.StartsAt || current.Price != session.Price ||
            current.MovieId != session.MovieId || current.HallId != session.HallId)
        {
            Refresh();
            StatusText.Text = "Сеанс изменился или уже начался. Выберите его заново.";
            return;
        }
        if (service.Taken(session.Id).Contains(seat.Id))
        {
            LoadSeats();
            StatusText.Text = "Это место уже занято. Выберите другое.";
            return;
        }
        cart.Add(new CartItem(session, seat));
        ShowCart();
        LoadSeats();
        StatusText.Text = $"Добавлено в корзину. {session.Movie.Title}, {seat.Place}.";
    }

    private void ShowCart()
    {
        Tickets.Items.Refresh();
        Total.Text = $"Итого {cart.Sum(t => (long)t.Session.Price)} руб.";
        CartTab.Header = $"Корзина ({cart.Count})";
        CheckoutButton.IsEnabled = cart.Count > 0;
    }

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        if (Tickets.SelectedItem is not CartItem item) return;
        cart.Remove(item);
        ShowCart();
        LoadSeats();
        StatusText.Text = "";
    }

    private void Checkout_Click(object sender, RoutedEventArgs e)
    {
        if (user == null || cart.Count == 0) return;
        if (MessageBox.Show(this, $"Оформить заказ? {Total.Text}", "Подтверждение",
                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
            return;
        try
        {
            int number = service.Checkout(user.Id, cart);
            cart.Clear();
            Refresh();
            StatusText.Text = $"Заказ № {number} оформлен.";
        }
        catch (InvalidOperationException error)
        {
            StatusText.Text = error.Message;
        }
    }

    private void Database_Click(object sender, RoutedEventArgs e)
    {
        if (user?.Role.Name == "Администратор")
            new DatabaseWindow(path) { Owner = this }.ShowDialog();
    }

    private void Edit_Click(object sender, RoutedEventArgs e)
    {
        if (user?.Role.Name != "Администратор" || Shows.SelectedItem is not Session session) return;
        var window = new SessionWindow(service, user.Id, session) { Owner = this };
        if (window.ShowDialog() == true) Refresh();
    }
}
