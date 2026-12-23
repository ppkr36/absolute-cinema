using Cinema.Data;
using System.Windows;

namespace Cinema.Views;

public partial class TicketWindow : Window
{
    private readonly CinemaService service;
    private readonly int orderId;
    private readonly List<TicketEdit> tickets;
    private readonly TicketEdit? ticket;

    public TicketEdit? Result { get; private set; }

    public TicketWindow(CinemaService service, Order order, List<TicketEdit> tickets, TicketEdit? ticket)
    {
        InitializeComponent();
        this.service = service;
        orderId = order.Id;
        this.tickets = tickets;
        this.ticket = ticket;
        if (ticket != null) Title = "Изменить билет";

        var sessions = service.Schedule();
        var original = order.Tickets.FirstOrDefault(t => t.Id == ticket?.Id);
        if (original != null && !sessions.Any(s => s.Id == original.SessionId))
            sessions.Insert(0, original.Session);
        SessionBox.ItemsSource = sessions;
        SessionBox.SelectedValue = ticket?.Session.Id ?? tickets.LastOrDefault()?.Session.Id;
        if (SessionBox.SelectedIndex < 0 && ticket == null) SessionBox.SelectedIndex = 0;
        if (SessionBox.SelectedIndex < 0) ErrorText.Text = "Выберите доступный сеанс.";
    }

    private void SessionChanged(object sender, RoutedEventArgs e)
    {
        if (SessionBox.SelectedItem is not Session session) return;
        var taken = service.Taken(session.Id, orderId);
        foreach (var other in tickets)
            if (other != ticket && other.Session.Id == session.Id) taken.Add(other.Seat.Id);

        SeatBox.ItemsSource = service.Seats(session.HallId).Where(s => !taken.Contains(s.Id)).ToList();
        if (ticket?.Session.Id == session.Id)
        {
            SeatBox.SelectedValue = ticket.Seat.Id;
            PriceBox.Text = ticket.Price.ToString();
        }
        else
        {
            SeatBox.SelectedIndex = 0;
            PriceBox.Text = session.Price.ToString();
        }
        ErrorText.Text = SeatBox.HasItems ? "" : "На этот сеанс нет свободных мест.";
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (SessionBox.SelectedItem is not Session session || SeatBox.SelectedItem is not Seat seat)
        {
            ErrorText.Text = "Выберите сеанс и свободное место.";
            return;
        }
        if (!int.TryParse(PriceBox.Text, out int price) || price is < 1 or > 100000)
        {
            ErrorText.Text = "Введите целую цену от 1 до 100 000 рублей.";
            return;
        }

        Result = new TicketEdit(ticket?.Id ?? 0, session, seat, price);
        DialogResult = true;
    }
}
