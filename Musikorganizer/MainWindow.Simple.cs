using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Musikorganizer.Models;
using Microsoft.Win32;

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
}
