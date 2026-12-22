using System.Globalization;
using System.Windows;
using Cinema.Data;

namespace Cinema.Views;

public partial class DatabaseWindow : Window
{
    public DatabaseWindow(string path)
    {
        InitializeComponent();
        MaxWidth = SystemParameters.WorkArea.Width;
        MaxHeight = SystemParameters.WorkArea.Height;

        var info = new DatabaseInfo(path);
        DataContext = info;
        var source = (info.Journal.Count, info.Journal.Sum(o => o.SeatCount),
            info.Journal.Sum(o => o.SeatCount * o.Price));
        var result = (info.Tickets.Select(t => t.OrderId).Distinct().Count(), info.Tickets.Count,
            info.Tickets.Sum(t => t.Price));
        SourceTotal.Text = Totals(source);
        ResultTotal.Text = Totals(result);
        if (source != result)
        {
            ResultTotal.Text += "   ·   Итоги не совпадают";
            ResultTotal.Style = (Style)FindResource("Error");
        }
    }

    private static string Totals((int Orders, int Tickets, int Amount) data)
    {
        var sum = data.Amount.ToString("N0", CultureInfo.GetCultureInfo("ru-RU"));
        return $"Заказов {data.Orders}     ·     Билетов {data.Tickets}     ·     Сумма {sum} ₽";
    }
}
