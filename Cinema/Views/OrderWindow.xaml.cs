using Cinema.Data;
using System.Windows;

namespace Cinema.Views;

public partial class OrderWindow : Window
{
    private readonly CinemaService service;
    private readonly int userId;
    private readonly int orderId;

    public OrderWindow(CinemaService service, User user, Order order, string note)
    {
        InitializeComponent();
        this.service = service;
        userId = user.Id;
        orderId = order.Id;

        OrderInfo.Text = $"Заказ № {order.Id} от {order.CreatedAt:dd.MM.yyyy HH:mm}\n{order.User.Name}";
        StatusBox.Items.Add(order.Status);
        if (order.Status == "Новый") StatusBox.Items.Add("Подтверждён");
        if (user.Role.Name == "Администратор") StatusBox.Items.Add("Отменён");
        StatusBox.SelectedIndex = 0;
        StatusBox.IsEnabled = StatusBox.Items.Count > 1;
        NoteBox.Text = note;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (StatusBox.SelectedItem is not string status) return;
        bool cancel = status == "Отменён";
        string question = cancel
            ? $"Отменить заказ № {orderId}? Места освободятся."
            : $"Сохранить изменения заказа № {orderId}?";
        if (MessageBox.Show(this, question, "Подтверждение", MessageBoxButton.YesNo,
                cancel ? MessageBoxImage.Warning : MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
            return;

        try
        {
            service.UpdateOrder(userId, orderId, status, NoteBox.Text);
            DialogResult = true;
        }
        catch (InvalidOperationException error)
        {
            ErrorText.Text = error.Message;
        }
    }
}
