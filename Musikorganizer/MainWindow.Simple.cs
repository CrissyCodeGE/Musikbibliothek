using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Musikorganizer.Models;
using Microsoft.Win32;
using Musikorganizer.Views;

namespace Musikorganizer;

/// <summary>
/// Einfache Bedienung: Spalten ein-/ausblenden, Willkommens-Bildschirm, Erklärung der Richtwerte.
/// </summary>
public partial class MainWindow
{
    // ---------- Spalten ein- und ausblenden (Rechtsklick auf die Überschriften) ----------

    private IEnumerable<(string Name, DataGridColumn Column)> OptionalColumns()
    {
        yield return ("Jahr", YearColumn);
        yield return ("Kommentar", CommentColumn);
        yield return ("Genre", GenreColumn);
        yield return ("Album", AlbumColumn);
        yield return ("Pfad", PathColumn);
    }

    private void ApplyColumnVisibility()
    {
        foreach (var (name, col) in OptionalColumns())
            col.Visibility = _data.HiddenColumns.Contains(name) ? Visibility.Collapsed : Visibility.Visible;
    }

    private void BuildColumnMenu(ContextMenu menu)
    {
        menu.Items.Add(MakeItem("Spalten anzeigen", null, false));
        foreach (var (name, _) in OptionalColumns())
        {
            var n = name;
            var item = MakeItem(n, () =>
            {
                if (!_data.HiddenColumns.Remove(n)) _data.HiddenColumns.Add(n);
                ApplyColumnVisibility();
                Save();
            }, true);
            item.IsCheckable = true;
            item.IsChecked = !_data.HiddenColumns.Contains(n);
            menu.Items.Add(item);
        }
        menu.Items.Add(new Separator());
        menu.Items.Add(MakeItem("Standard wiederherstellen", () =>
        {
            _data.HiddenColumns = new List<string> { "Album", "Pfad" };
            ApplyColumnVisibility();
            Save();
        }, true));
    }

    // ---------- Willkommen ----------

    private void WelcomePickFolder_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog { Title = "Ordner mit deiner Musik wählen" };
        if (dlg.ShowDialog(this) != true) return;
        var path = dlg.FolderName;
        if (!IsFavoritePath(path)) AddFavorite(path);

        // den gemerkten Ordner unter „Netzwerk & Favoriten“ auswählen → zeigt seine Musik
        var node = _favNode.Children.FirstOrDefault(c => string.Equals(c.Path.TrimEnd('\\'), path.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase));
        if (node == null) return;
        _favNode.IsExpanded = true;
        Dispatcher.BeginInvoke(() => node.IsSelected = true, DispatcherPriority.Background);
    }

    // ---------- Erklärung der Richtwerte ----------

    private DateTime _rangeHelpClosedAt;

    private void RangeHelp_Click(object sender, RoutedEventArgs e)
    {
        // Der Klick, der die Erklärung geschlossen hat, soll sie nicht gleich wieder öffnen
        if (RangeHelpPopup.IsOpen || (DateTime.Now - _rangeHelpClosedAt).TotalMilliseconds < 250)
        {
            RangeHelpPopup.IsOpen = false;
            return;
        }
        RangeHelpPopup.IsOpen = true;
    }

    private void RangeHelpPopup_Closed(object? sender, EventArgs e) => _rangeHelpClosedAt = DateTime.Now;

    // ---------- Hell / dunkel ----------

    private void ThemeButton_Click(object sender, RoutedEventArgs e)
    {
        _data.LightTheme = !_data.LightTheme;
        App.SetTheme(_data.LightTheme);
        UpdateThemeButton();
        Save();
        // Anzeigen, deren Farbe im Code gesetzt wird, neu zeichnen
        RecomputeJumps();
        UpdateSetPlan();
    }

    private void UpdateThemeButton()
    {
        // im dunklen Design zeigt der Knopf die Sonne (→ hell), im hellen den Mond (→ dunkel)
        ThemeButtonIcon.Text = _data.LightTheme ? "\uE708" : "\uE706";
        ThemeButton.ToolTip = _data.LightTheme ? "Zum dunklen Design wechseln" : "Zum hellen Design wechseln";
    }

    // ---------- Soundkarte ----------

    private void DeviceButton_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu { PlacementTarget = DeviceButton, Placement = System.Windows.Controls.Primitives.PlacementMode.Top };
        menu.Items.Add(MakeItem("Soundkarte für die Wiedergabe", null, false));

        var std = MakeItem("Windows-Standard", () => SelectDevice(null, restart: true), true);
        std.IsCheckable = true;
        std.IsChecked = string.IsNullOrEmpty(_data.OutputDevice);
        menu.Items.Add(std);

        var devices = Services.AudioPlayer.Devices();
        foreach (var (_, name) in devices)
        {
            var n = name;
            var item = MakeItem(n, () => SelectDevice(n, restart: true), true);
            item.IsCheckable = true;
            item.IsChecked = string.Equals(_data.OutputDevice, n, StringComparison.Ordinal);
            menu.Items.Add(item);
        }
        if (devices.Count == 0) menu.Items.Add(MakeItem("(keine Soundkarte gefunden)", null, false));
        menu.IsOpen = true;
    }

    /// <summary>Soundkarte nach Namen wählen (null = Windows-Standard). Läuft gerade ein Titel, spielt er dort weiter.</summary>
    private void SelectDevice(string? name, bool restart)
    {
        int number = -1;
        if (!string.IsNullOrEmpty(name))
        {
            var match = Services.AudioPlayer.Devices().FirstOrDefault(d => d.Name == name);
            number = match.Name == name ? match.Number : -1;
            if (number < 0 && restart) ShowMessage($"„{name}“ ist gerade nicht angeschlossen – es wird die Windows-Standard-Soundkarte benutzt.");
        }
        _player.DeviceNumber = number;
        DeviceButton.ToolTip = "Soundkarte wählen (" + (string.IsNullOrEmpty(name) ? "Windows-Standard" : name) + ")";
        if (!restart) return;

        _data.OutputDevice = name;
        Save();
        if (number >= 0 || string.IsNullOrEmpty(name)) ShowMessage("Wiedergabe über: " + (string.IsNullOrEmpty(name) ? "Windows-Standard" : name));

        // laufenden Titel an derselben Stelle auf der neuen Soundkarte fortsetzen
        if (_playingTrack == null || !_player.IsLoaded) return;
        bool wasPaused = _player.IsPaused;
        var pos = _player.Position;
        try
        {
            _player.Play(_playingTrack.FilePath);
            _player.Position = pos;
            if (wasPaused) _player.Pause();
            if (_player.Notice != null) ShowMessage(_player.Notice);
        }
        catch (Exception ex)
        {
            App.Log(ex);
            ShowMessage("Umschalten der Soundkarte hat nicht geklappt: " + ex.Message);
        }
        UpdatePlayButton();
    }

    // ---------- Hilfe ----------

    private void HelpButton_Click(object sender, RoutedEventArgs e) => HelpWindow.Show(this);

    // ---------- CSV-Tabelle (zum Auswerten in Excel & Co.) ----------

    /// <summary>Speichert die angezeigte Liste (mit Sortierung und Filter) als CSV.</summary>
    private void ExportCurrentCsv()
    {
        var rows = _view?.Cast<TrackRow>().ToList() ?? _rows.ToList();
        if (rows.Count == 0)
        {
            ShowMessage("Die Liste ist leer – nichts zu speichern.");
            return;
        }
        var name = string.IsNullOrWhiteSpace(ViewTitle.Text) ? "Titelliste" : ViewTitle.Text;
        var dlg = new SaveFileDialog
        {
            Title = "Als CSV-Tabelle speichern",
            Filter = "CSV-Tabelle (*.csv)|*.csv",
            FileName = Services.M3uExporter.SafeFileName(name) + ".csv",
            InitialDirectory = DefaultExportFolder(),
            AddExtension = true,
            OverwritePrompt = true,
        };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            int n = Services.CsvExporter.Write(dlg.FileName, rows);
            _data.LastExportFolder = Path.GetDirectoryName(dlg.FileName);
            Save();
            ShowMessage($"{n} Titel als CSV gespeichert: {dlg.FileName}");
        }
        catch (Exception ex)
        {
            App.Log(ex);
            MessageBox.Show(this, "Die CSV-Datei konnte nicht gespeichert werden:\n" + ex.Message, "CSV",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
