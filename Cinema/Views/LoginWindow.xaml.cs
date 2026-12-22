using Cinema.Data;
using System.Windows;

namespace Cinema.Views;

public partial class LoginWindow : Window
{
    private readonly CinemaService service;
    public User? Account { get; private set; }

    public LoginWindow(CinemaService service)
    {
        InitializeComponent();
        this.service = service;
    }

    private void Submit_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Account = service.Login(Login.Text, Password.Password);
            DialogResult = true;
        }
        catch (InvalidOperationException error)
        {
            ErrorText.Text = error.Message;
        }
    }
}
