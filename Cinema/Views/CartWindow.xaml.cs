using Cinema.Data;
using System.Windows;
using System.Windows.Controls;

namespace Cinema.Views;

public partial class CartWindow : Window
{
    private readonly CinemaService service;
    private readonly int userId;
    private readonly List<CartItem> cart;
    public int? OrderId { get; private set; }

    public CartWindow(CinemaService service, int userId, List<CartItem> cart)
    {
        InitializeComponent();
        this.service = service;
        this.userId = userId;
        this.cart = cart;
        Tickets.ItemsSource = cart;
        UpdateTotal();
    }

    private void UpdateTotal()
    {
        Tickets.Items.Refresh();
        Empty.Visibility = cart.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        CheckoutButton.IsEnabled = cart.Count > 0;
        Total.Text = $"Итого {cart.Sum(x => (long)x.Session.Price):N0} ₽";
        ErrorText.Text = "";
    }

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        cart.Remove((CartItem)((Button)sender).Tag);
        UpdateTotal();
    }

    private void Checkout_Click(object sender, RoutedEventArgs e)
    {
        string question = $"Оформить заказ на сумму {cart.Sum(x => (long)x.Session.Price):N0} ₽?";
        if (MessageBox.Show(this, question, "Оформление заказа", MessageBoxButton.YesNo,
            MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;

        try
        {
            OrderId = service.Checkout(userId, cart);
            cart.Clear();
            DialogResult = true;
        }
        catch (InvalidOperationException error)
        {
            ErrorText.Text = error.Message;
        }
    }
}
