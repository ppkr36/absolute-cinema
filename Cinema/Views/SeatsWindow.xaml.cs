using System.Data.Common;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Cinema.Data;

namespace Cinema.Views;

public partial class SeatsWindow : Window
{
    private readonly CinemaService service;
    private readonly Session session;
    private readonly List<CartItem> cart;
    private readonly List<Seat> selected = new();

    public SeatsWindow(CinemaService service, Session session, List<CartItem> cart)
    {
        InitializeComponent();
        this.service = service;
        this.session = session;
        this.cart = cart;
        MaxHeight = SystemParameters.WorkArea.Height;
        FilmTitle.Text = session.Movie.Title;
        FilmTitle.ToolTip = session.Movie.Title;
        SessionText.Text = $"{session.StartsAt:d MMMM, HH:mm}   ·   {session.Hall.Name} зал   ·   {session.Price:N0} ₽ за место";

        try
        {
            ShowSeats();
        }
        catch (Exception error) when (error is DbException or InvalidOperationException)
        {
            ErrorText.Text = "Не удалось загрузить места. Откройте схему ещё раз.";
        }
    }

    private bool InCart(Seat seat)
    {
        return cart.Any(item => item.Session.Id == session.Id && item.Seat.Id == seat.Id);
    }

    private void ShowSeats()
    {
        selected.Clear();
        UpdateTotal();
        SeatMap.Children.Clear();
        var seats = service.Seats(session.HallId);
        var taken = service.Taken(session.Id);
        SeatMap.Columns = seats.Select(s => s.Number).Distinct().Count() + 1;
        int free = 0;
        foreach (var row in seats.GroupBy(s => s.Row))
        {
            SeatMap.Children.Add(new TextBlock
            {
                Text = $"Ряд {row.Key}",
                Style = (Style)FindResource("Muted"),
                VerticalAlignment = VerticalAlignment.Center
            });
            foreach (var seat in row)
            {
                var button = new ToggleButton { Content = seat.Number, Tag = seat };
                string label = $"Ряд {seat.Row}, место {seat.Number}";
                bool occupied = taken.Contains(seat.Id);
                if (occupied || InCart(seat))
                {
                    button.IsEnabled = false;
                    button.Background = (Brush)FindResource(occupied ? "BusySeat" : "Ink");
                    button.BorderBrush = button.Background;
                    button.Foreground = occupied ? (Brush)FindResource("Slate") : Brushes.White;
                    label += occupied ? ", занято" : ", в корзине";
                }
                else
                {
                    button.Click += Seat_Click;
                    free++;
                }
                AutomationProperties.SetName(button, label);
                button.ToolTip = label;
                SeatMap.Children.Add(button);
            }
        }
        if (free == 0) ErrorText.Text = "Для выбора не осталось свободных мест.";
    }

    private void Seat_Click(object sender, RoutedEventArgs e)
    {
        var button = (ToggleButton)sender;
        var seat = (Seat)button.Tag;
        if (button.IsChecked == true) selected.Add(seat);
        else selected.Remove(seat);
        ErrorText.Text = "";
        UpdateTotal();
    }

    private void UpdateTotal()
    {
        AddButton.IsEnabled = selected.Count > 0;
        TotalText.Text = selected.Count == 0 ? "Выберите места"
            : $"{selected.Count} × {session.Price:N0} ₽  =  {selected.Count * session.Price:N0} ₽";
    }

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        if (selected.Count == 0) return;
        try
        {
            var current = service.Schedule().FirstOrDefault(s => s.Id == session.Id);
            if (current == null || current.StartsAt != session.StartsAt || current.Price != session.Price ||
                current.MovieId != session.MovieId || current.HallId != session.HallId)
            {
                ErrorText.Text = "Сеанс уже начался или изменился. Выберите его заново на афише.";
                SeatMap.IsEnabled = false;
                AddButton.IsEnabled = false;
                return;
            }

            var taken = service.Taken(session.Id);
            if (selected.Any(s => taken.Contains(s.Id) || InCart(s)))
            {
                ErrorText.Text = "Одно из мест уже занято. Выберите свободные места заново.";
                ShowSeats();
                return;
            }
        }
        catch (Exception error) when (error is DbException or InvalidOperationException)
        {
            ErrorText.Text = "Не удалось проверить места. Попробуйте ещё раз.";
            return;
        }

        foreach (var seat in selected)
            cart.Add(new CartItem(session, seat));
        DialogResult = true;
    }
}
