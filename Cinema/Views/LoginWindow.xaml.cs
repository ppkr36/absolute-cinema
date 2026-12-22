using Cinema.Data;
using System.Windows;

namespace Cinema.Views;

public partial class LoginWindow : Window
{
    private readonly CinemaService service;
    private bool registering;
    public User? Account { get; private set; }

    public LoginWindow(CinemaService service)
    {
        InitializeComponent();
        this.service = service;
    }

    private void Switch_Click(object sender, RoutedEventArgs e)
    {
        registering = !registering;
        Title = registering ? "Регистрация" : "Вход";
        NamePanel.Visibility = Hint.Visibility = registering ? Visibility.Visible : Visibility.Collapsed;
        Submit.Content = registering ? "Зарегистрироваться" : "Войти";
        SwitchMode.Content = registering ? "Уже есть аккаунт" : "Создать аккаунт";
        ErrorText.Text = "";
        Password.Clear();
        if (registering) FullName.Focus();
        else Login.Focus();
    }

    private void Submit_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Account = registering
                ? service.Register(FullName.Text, Login.Text, Password.Password)
                : service.Login(Login.Text, Password.Password);
            DialogResult = true;
        }
        catch (InvalidOperationException error)
        {
            ErrorText.Text = error.Message;
        }
        catch (System.Data.Common.DbException)
        {
            ErrorText.Text = "Не удалось открыть базу. Повторите попытку.";
        }
    }
}
