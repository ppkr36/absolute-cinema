using Cinema.Data;
using System.Windows;
using System.Windows.Controls;

namespace Cinema.Views;

public partial class SessionWindow : Window
{
    private readonly CinemaService service;
    private readonly int userId;
    private readonly int? sessionId;

    public SessionWindow(CinemaService service, int userId, Session? session = null)
    {
        InitializeComponent();
        this.service = service;
        this.userId = userId;
        sessionId = session?.Id;
        if (session != null) Title = "Изменить сеанс";

        MovieBox.ItemsSource = service.Movies();
        HallBox.ItemsSource = service.Halls();
        MovieBox.SelectedValue = session?.MovieId ?? 1;
        HallBox.SelectedValue = session?.HallId ?? 1;
        Day.SelectedDate = session?.StartsAt.Date ?? DateTime.Today.AddDays(3);
        StartTime.Text = session?.StartsAt.ToString("HH:mm") ?? "17:00";
        PriceBox.Text = session?.Price.ToString() ?? "350";
    }

    private void DateError(object sender, DatePickerDateValidationErrorEventArgs e)
    {
        Day.SelectedDate = null;
        ErrorText.Text = "Неверная дата.";
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (Day.SelectedDate == null || !TimeOnly.TryParseExact(StartTime.Text, "HH:mm", out var time))
        {
            ErrorText.Text = "Проверьте дату и время.";
            return;
        }
        if (!int.TryParse(PriceBox.Text, out int price) || price <= 0 || price > 100000)
        {
            ErrorText.Text = "Введите целую цену от 1 до 100 000 рублей.";
            return;
        }
        if (sessionId != null && MessageBox.Show(this, "Сохранить изменения сеанса?",
                "Подтверждение", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;

        try
        {
            var start = Day.SelectedDate.Value.Date + time.ToTimeSpan();
            service.SaveSession(userId, sessionId, (int)MovieBox.SelectedValue, (int)HallBox.SelectedValue, start, price);
            DialogResult = true;
        }
        catch (InvalidOperationException error)
        {
            ErrorText.Text = error.Message;
        }
    }
}
