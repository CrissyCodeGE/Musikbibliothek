using System.Windows;
using System.Windows.Threading;

namespace Musikorganizer;

public partial class App : Application
{
    public static string LogFile { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "Musikorganizer", "fehlerprotokoll.txt");

    protected override void OnStartup(StartupEventArgs e)
    {
        // Sicherheitsnetz: Unerwartete Fehler werden protokolliert und gemeldet,
        // das Programm läuft aber weiter, statt sich einfach zu schließen.
        DispatcherUnhandledException += OnUiException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) => Log(args.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, args) => { Log(args.Exception); args.SetObserved(); };
        base.OnStartup(e);
    }

    private void OnUiException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log(e.Exception);
        e.Handled = true;
        MessageBox.Show(
            "Es ist ein unerwarteter Fehler aufgetreten. Das Programm läuft weiter, deine Playlists sind gespeichert.\n\n" +
            e.Exception.Message + "\n\nDetails stehen im Fehlerprotokoll:\n" + LogFile,
            "Musikorganizer", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    public static void Log(Exception? ex)
    {
        if (ex == null) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LogFile)!);
            File.AppendAllText(LogFile, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex}\n\n");
        }
        catch { /* Protokoll darf selbst nie einen Fehler auslösen */ }
    }
}
