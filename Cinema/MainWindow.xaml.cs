using Cinema.Data;
using Cinema.ViewModels;
using Cinema.Views;
using System.Windows;
using System.Windows.Controls;

namespace Cinema;

public partial class MainWindow : Window
{
    private readonly CinemaService service;
    private readonly string path;
    private readonly ScheduleViewModel schedule;
    private readonly List<CartItem> cart = [];
    private User? user;

    public MainWindow(string path)
    {
        InitializeComponent();
        this.path = path;
        MaxHeight = SystemParameters.WorkArea.Height;
        MaxWidth = SystemParameters.WorkArea.Width;
        service = new CinemaService(path);
        schedule = new ScheduleViewModel(service);
        DataContext = schedule;
        schedule.PropertyChanged += (_, _) => ScheduleScroll.ScrollToTop();
    }

    private void Reset_Click(object sender, RoutedEventArgs e)
    {
        schedule.Reset();
    }

    private void Database_Click(object sender, RoutedEventArgs e)
    {
        if (user?.Role.Name == "Администратор")
            new DatabaseWindow(path) { Owner = this }.ShowDialog();
    }

    private void Refresh_Click(object sender, RoutedEventArgs e)
    {
        schedule.Refresh();
        StatusText.Text = "Расписание обновлено";
    }

    private bool Login()
    {
        if (user != null) return true;
        var dialog = new LoginWindow(service) { Owner = this };
        if (dialog.ShowDialog() != true) return false;
        user = dialog.Account;
        UpdateHeader();
        return true;
    }

    private void UpdateHeader()
    {
        schedule.SetUser(user);
        Account.Text = user == null ? "" : $"{user.Name}  ·  {user.Role.Name}";
        Account.ToolTip = Account.Text;
        AccountButton.Content = user == null ? "Войти" : "Выйти";
        CartButton.Visibility = user == null ? Visibility.Collapsed : Visibility.Visible;
        CartButton.Content = $"Корзина ({cart.Count})";
        DatabaseButton.Visibility = schedule.IsAdmin ? Visibility.Visible : Visibility.Collapsed;
        StatusText.Text = "";
    }

    private void Edit_Click(object sender, RoutedEventArgs e)
    {
        if (user == null || !schedule.IsAdmin) return;
        var session = (Session)((Button)sender).Tag;
        var window = new SessionWindow(service, user.Id, session) { Owner = this };
        if (window.ShowDialog() != true) return;
        schedule.Refresh();
        StatusText.Text = "Изменения сохранены";
    }

    private void Account_Click(object sender, RoutedEventArgs e)
    {
        if (user == null)
        {
            Login();
            return;
        }
        if (cart.Count != 0 && MessageBox.Show(this, "При выходе корзина очистится. Выйти?",
                "Выход", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
            return;
        cart.Clear();
        user = null;
        UpdateHeader();
    }

    private void Seats_Click(object sender, RoutedEventArgs e)
    {
        if (!Login()) return;
        var session = (Session)((Button)sender).Tag;
        var window = new SeatsWindow(service, session, cart) { Owner = this };
        bool added = window.ShowDialog() == true;
        UpdateHeader();
        if (added) StatusText.Text = "Билеты добавлены в корзину";
        schedule.Refresh();
    }

    private void Cart_Click(object sender, RoutedEventArgs e)
    {
        if (user == null) return;
        var window = new CartWindow(service, user.Id, cart) { Owner = this };
        window.ShowDialog();
        UpdateHeader();
        if (window.OrderId != null) StatusText.Text = $"Заказ № {window.OrderId} оформлен";
        schedule.Refresh();
    }
}
