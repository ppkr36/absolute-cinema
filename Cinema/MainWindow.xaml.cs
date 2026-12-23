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
        Orders.ItemsSource = user == null ? null : service.Orders(user.Id);
        Orders.SelectedIndex = 0;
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

        Account.Text = user == null ? "Гость" : $"{user.Login} ({user.Role.Name})";
        AccountButton.Content = user == null ? "Войти" : "Выйти";
        CartTab.IsEnabled = user != null;
        OrdersTab.Visibility = user == null ? Visibility.Collapsed : Visibility.Visible;
        OrdersTab.Header = user?.Role.Name == "Зритель" ? "Мои заказы" : "Заказы";
        StaffPanel.Visibility = user?.Role.Name is "Менеджер" or "Администратор" ?
            Visibility.Visible : Visibility.Collapsed;
        DatabaseButton.Visibility = EditPanel.Visibility = CancelOrder.Visibility =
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

    private void Session_Click(object sender, RoutedEventArgs e)
    {
        if (user?.Role.Name != "Администратор") return;
        Session? session = sender == EditButton ? Shows.SelectedItem as Session : null;
        if (sender == EditButton && session == null) return;
        var window = new SessionWindow(service, user.Id, session) { Owner = this };
        if (window.ShowDialog() == true) Refresh();
    }

    private void OrderSelected(object sender, RoutedEventArgs e)
    {
        var order = Orders.SelectedItem as Order;
        Note.Text = order?.Note ?? "";
        StaffPanel.IsEnabled = order != null && order.Status != "Отменён";
        ConfirmOrder.IsEnabled = order?.Status == "Новый";
        OrderTickets.ItemsSource = order?.Tickets.Select(t =>
            $"{t.Session.Movie.Title}, {t.Session.StartsAt:dd.MM.yyyy HH:mm}, {t.Session.Hall.Name} зал, " +
            $"{t.Seat.Place}, {t.Price} руб.");
    }

    private void EditOrder_Click(object sender, RoutedEventArgs e)
    {
        if (user?.Role.Name is not ("Менеджер" or "Администратор")) return;
        if (Orders.SelectedItem is not Order order || order.Status == "Отменён") return;

        try
        {
            var window = new OrderWindow(service, user, order, Note.Text) { Owner = this };
            if (window.ShowDialog() == true) OrderSaved(order.Id);
        }
        catch (InvalidOperationException error)
        {
            StatusText.Text = error.Message;
        }
    }

    private void OrderSaved(int orderId)
    {
        Refresh();
        Orders.SelectedItem = Orders.Items.Cast<Order>().First(o => o.Id == orderId);
        Orders.ScrollIntoView(Orders.SelectedItem);
        StatusText.Text = $"Заказ № {orderId} сохранён.";
    }

    private void UpdateOrder_Click(object sender, RoutedEventArgs e)
    {
        if (user == null || Orders.SelectedItem is not Order order) return;
        string status = order.Status;
        if (sender == ConfirmOrder) status = "Подтверждён";
        if (sender == CancelOrder)
        {
            if (MessageBox.Show(this, $"Отменить заказ № {order.Id}? Места освободятся.",
                    "Отмена заказа", MessageBoxButton.YesNo, MessageBoxImage.Warning,
                    MessageBoxResult.No) != MessageBoxResult.Yes) return;
            status = "Отменён";
        }
        try
        {
            service.UpdateOrder(user.Id, order.Id, status, Note.Text);
            OrderSaved(order.Id);
        }
        catch (InvalidOperationException error)
        {
            StatusText.Text = error.Message;
        }
    }
}
