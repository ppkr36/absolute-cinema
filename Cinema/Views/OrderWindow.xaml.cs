using Cinema.Data;
using System.Windows;
using System.Windows.Controls;

namespace Cinema.Views;

public partial class OrderWindow : Window
{
    private readonly CinemaService service;
    private readonly int userId;
    private readonly Order order;
    private readonly bool isAdmin;
    private readonly List<TicketEdit> tickets = [];

    public OrderWindow(CinemaService service, User user, Order order, string note)
    {
        InitializeComponent();
        this.service = service;
        userId = user.Id;
        this.order = order;
        isAdmin = user.Role.Name == "Администратор";
        if (isAdmin)
        {
            OrderInfo.Text = $"Заказ № {order.Id}";
            OrderFields.Visibility = TicketsPanel.Visibility = Visibility.Visible;
            CustomerBox.ItemsSource = service.OrderCustomers(userId);
            CustomerBox.SelectedValue = order.UserId;
            OrderDay.SelectedDate = order.CreatedAt.Date;
            OrderTime.Text = order.CreatedAt.ToString("HH:mm");
            tickets = order.Tickets.OrderBy(t => t.Id)
                .Select(t => new TicketEdit(t.Id, t.Session, t.Seat, t.Price)).ToList();
            ShowTickets(0);
        }
        else
        {
            OrderInfo.Text = $"Заказ № {order.Id} от {order.CreatedAt:dd.MM.yyyy HH:mm}\n{order.User.Name}";
        }

        if (isAdmin || order.Status == "Новый") StatusBox.Items.Add("Новый");
        StatusBox.Items.Add("Подтверждён");
        if (isAdmin) StatusBox.Items.Add("Отменён");
        StatusBox.SelectedItem = order.Status;
        StatusBox.IsEnabled = StatusBox.Items.Count > 1;
        NoteBox.Text = note;
    }

    private void ShowTickets(int index)
    {
        TicketInfo.Text = $"Билеты ({tickets.Sum(t => (long)t.Price)} руб.)";
        TicketList.ItemsSource = tickets.Select(t =>
            $"{t.Session.Movie.Title}, {t.Session.StartsAt:dd.MM.yyyy HH:mm}\n" +
            $"{t.Session.Hall.Name} зал, {t.Seat.Place}, {t.Price} руб.").ToList();
        TicketList.SelectedIndex = Math.Min(index, tickets.Count - 1);
        EditTicket.IsEnabled = RemoveTicket.IsEnabled = tickets.Count > 0;
        if (TicketList.SelectedItem != null) TicketList.ScrollIntoView(TicketList.SelectedItem);
    }

    private void Ticket_Click(object sender, RoutedEventArgs e)
    {
        int index = sender == EditTicket ? TicketList.SelectedIndex : -1;
        if (sender == EditTicket && index < 0) return;
        var window = new TicketWindow(service, order, tickets, index < 0 ? null : tickets[index]) { Owner = this };
        if (window.ShowDialog() != true || window.Result == null) return;
        if (index < 0) tickets.Add(window.Result);
        else tickets[index] = window.Result;
        ShowTickets(index < 0 ? tickets.Count - 1 : index);
        ErrorText.Text = "";
    }

    private void RemoveTicket_Click(object sender, RoutedEventArgs e)
    {
        int index = TicketList.SelectedIndex;
        if (index < 0) return;
        tickets.RemoveAt(index);
        ShowTickets(index);
    }

    private void DateError(object sender, DatePickerDateValidationErrorEventArgs e)
    {
        OrderDay.SelectedDate = null;
        ErrorText.Text = "Неверная дата заказа.";
    }

    private DateTime ReadDate()
    {
        if (OrderDay.SelectedDate == null || !TimeOnly.TryParseExact(OrderTime.Text, "HH:mm", out var time))
            throw new InvalidOperationException("Проверьте дату и время заказа. Формат времени — ЧЧ:ММ.");
        var date = OrderDay.SelectedDate.Value.Date + time.ToTimeSpan();
        if (date.Date == order.CreatedAt.Date && date.Hour == order.CreatedAt.Hour && date.Minute == order.CreatedAt.Minute)
            return order.CreatedAt;
        return date;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (StatusBox.SelectedItem is not string status) return;
        ErrorText.Text = "";
        try
        {
            var createdAt = isAdmin ? ReadDate() : order.CreatedAt;
            if (isAdmin && CustomerBox.SelectedValue == null)
                throw new InvalidOperationException("Выберите покупателя.");
            if (isAdmin && tickets.Count == 0)
                throw new InvalidOperationException("Добавьте хотя бы один билет.");
            bool cancel = status == "Отменён";
            string question = cancel
                ? $"Отменить заказ № {order.Id}? Места освободятся."
                : $"Сохранить изменения заказа № {order.Id}?";
            if (MessageBox.Show(this, question, "Подтверждение", MessageBoxButton.YesNo,
                    cancel ? MessageBoxImage.Warning : MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
                return;

            if (isAdmin)
                service.EditOrder(userId, order, (int)CustomerBox.SelectedValue, createdAt, status, NoteBox.Text, tickets);
            else
                service.UpdateOrder(userId, order.Id, status, NoteBox.Text);
            DialogResult = true;
        }
        catch (InvalidOperationException error)
        {
            ErrorText.Text = error.Message;
        }
    }
}
