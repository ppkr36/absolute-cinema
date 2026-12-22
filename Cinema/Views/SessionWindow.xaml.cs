using System.Data.Common;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Cinema.Data;
using Microsoft.EntityFrameworkCore;

namespace Cinema.Views;

public partial class SessionWindow : Window
{
    private readonly CinemaService service;
    private readonly int userId;
    private readonly int? sessionId;

    public SessionWindow(CinemaService service, int userId, Session? session = null, int? movieId = null)
    {
        InitializeComponent();
        this.service = service;
        this.userId = userId;
        sessionId = session?.Id;

        if (session != null)
        {
            Title = "Изменить сеанс";
            SaveButton.Content = "Сохранить";
        }

        var start = session?.StartsAt ?? DateTime.Today.AddDays(3).AddHours(17);
        Day.DisplayDateStart = DateTime.Today;
        if (start.Date >= DateTime.Today) Day.SelectedDate = start.Date;
        StartTime.Text = start.ToString("HH:mm");
        PriceBox.Text = (session?.Price ?? 350).ToString();

        try
        {
            MovieBox.ItemsSource = service.Movies();
            HallBox.ItemsSource = service.Halls();
            MovieBox.SelectedValue = session?.MovieId ?? movieId;
            HallBox.SelectedValue = session?.HallId;
            if (session == null)
            {
                if (movieId == null) MovieBox.SelectedIndex = 0;
                HallBox.SelectedIndex = 0;
            }
        }
        catch (Exception error) when (error is DbException or InvalidOperationException)
        {
            ErrorText.Text = "Не удалось загрузить фильмы и залы. Откройте окно ещё раз.";
            SaveButton.IsEnabled = false;
        }
    }

    private void Day_DateValidationError(object sender, DatePickerDateValidationErrorEventArgs e)
    {
        Day.SelectedDate = null;
        ErrorText.Text = "Выберите дату в календаре.";
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (MovieBox.SelectedItem is not Movie movie || HallBox.SelectedItem is not Hall hall)
        {
            ErrorText.Text = "Выберите фильм и зал.";
            return;
        }
        if (Day.SelectedDate is not DateTime day)
        {
            ErrorText.Text = "Выберите дату сеанса.";
            return;
        }
        if (!TimeOnly.TryParseExact(StartTime.Text, "HH:mm", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var time))
        {
            ErrorText.Text = "Введите время в формате чч:мм, например 17:30.";
            StartTime.Focus();
            return;
        }
        if (!int.TryParse(PriceBox.Text, out int price) || price < 1 || price > 100000)
        {
            ErrorText.Text = "Укажите цену от 1 до 100 000 рублей целым числом.";
            PriceBox.Focus();
            return;
        }

        DateTime start = day.Add(time.ToTimeSpan());
        if (start <= DateTime.Now)
        {
            ErrorText.Text = "Выберите время начала в будущем.";
            return;
        }
        if (start > DateTime.MaxValue.AddMinutes(-movie.Duration))
        {
            ErrorText.Text = "Выберите более раннюю дату, чтобы указать время окончания сеанса.";
            return;
        }
        if (sessionId.HasValue)
        {
            string question = $"Сохранить изменения для фильма «{movie.Title}»?\n" +
                $"{start:dd.MM.yyyy HH:mm}, {hall.Name} зал, {price} ₽ за билет.";
            if (MessageBox.Show(this, question, Title, MessageBoxButton.YesNo,
                    MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
                return;
        }

        try
        {
            service.SaveSession(userId, sessionId, movie.Id, hall.Id, start, price);
            DialogResult = true;
        }
        catch (InvalidOperationException error)
        {
            ErrorText.Text = error.Message;
        }
        catch (Exception error) when (error is DbException or DbUpdateException)
        {
            ErrorText.Text = "Не удалось записать сеанс в базу. Проверьте расписание и повторите попытку.";
        }
    }
}
