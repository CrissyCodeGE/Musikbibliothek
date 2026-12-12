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

    /// <summary>Helles oder dunkles Design. Tauscht die Farbpalette aus; alles wechselt sofort mit.</summary>
    public static bool IsLight { get; private set; }

    public static void SetTheme(bool light)
    {
        IsLight = light;
        var merged = Current.Resources.MergedDictionaries;
        var uri = new Uri(light ? "Themes/Light.xaml" : "Themes/Dark.xaml", UriKind.Relative);
        var palette = new ResourceDictionary { Source = uri };
        int index = -1;
        for (int i = 0; i < merged.Count; i++)
            if (merged[i].Source?.OriginalString.StartsWith("Themes/", StringComparison.OrdinalIgnoreCase) == true) { index = i; break; }
        if (index >= 0) merged[index] = palette; else merged.Insert(0, palette);

        foreach (Window w in Current.Windows) Views.DarkTitleBar.Update(w);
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
