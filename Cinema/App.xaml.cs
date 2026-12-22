using Cinema.Data;
using System.Globalization;
using System.IO;
using System.Windows;

namespace Cinema;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        CultureInfo.CurrentCulture = new CultureInfo("ru-RU");
        try
        {
            string folder = Path.Combine(Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData), "AbsoluteCinema");
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, "cinema.db");
            DatabaseSetup.Initialize(path);
            new MainWindow(path).Show();
        }
        catch (Exception error)
        {
            MessageBox.Show("Не удалось запустить кинотеатр.\n" + error.Message,
                "Запуск", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }
}
