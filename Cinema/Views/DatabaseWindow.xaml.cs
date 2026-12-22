using Cinema.Data;
using System.Windows;
using System.Windows.Controls;

namespace Cinema.Views;

public partial class DatabaseWindow : Window
{
    public DatabaseWindow(string path)
    {
        InitializeComponent();
        MaxWidth = SystemParameters.WorkArea.Width;
        var info = new DatabaseInfo(path);
        DataContext = info;
        Connection.Text = $"Подключено к SQLite {info.Version}, файл {info.FileName}";
        Connection.ToolTip = info.FilePath;
        Totals.Text = $"В журнале заказов {info.Journal.Count}, билетов {info.Journal.Sum(o => o.SeatCount)}, сумма {info.Journal.Sum(o => o.SeatCount * o.Price)} руб.\n" +
            $"В базе заказов {info.Tickets.Select(t => t.OrderId).Distinct().Count()}, билетов {info.Tickets.Count}, сумма {info.Tickets.Sum(t => t.Price)} руб.";
    }

    private void ColumnCreated(object sender, DataGridAutoGeneratingColumnEventArgs e)
    {
        if (e.PropertyName == "SeatCount") e.Cancel = true;
        if (e.PropertyName is "Film" or "Name" or "Start" or "StartsAt" or "CreatedAt" or "Status" or "Genre")
            e.Column.Width = DataGridLength.Auto;
    }
}
