using System.Collections.ObjectModel;

namespace Musikorganizer.Models;

public enum FolderKind
{
    Computer,   // "Dieser PC"
    Favorites,  // "Netzwerk & Favoriten"
    Drive,      // Festplatte
    Removable,  // USB-Stick / externe Platte
    Network,    // Netzlaufwerk / NAS
    MusicFolder,// Eigene Musik
    Folder,     // normaler Ordner
    Loading,    // Platzhalter "…" bis die Unterordner gelesen sind
}

/// <summary>
/// Ein Eintrag im Ordner-Browser ("Dieser PC" mit Laufwerken, Ordnern und Unterordnern).
/// Ordner werden nur gelesen – das Programm legt dort nie etwas an und ändert nichts.
/// </summary>
public sealed class FolderNode : Observable, ITreeNode
{
    public FolderKind Kind { get; init; }
    public string Name { get; init; } = "";
    public string Path { get; init; } = "";
    /// <summary>Vom Benutzer gespeicherter Favorit (kann wieder entfernt werden).</summary>
    public bool IsFavorite { get; init; }
    public ObservableCollection<FolderNode> Children { get; } = new();

    /// <summary>Unterordner sind gelesen (sonst steht nur der Platzhalter darin).</summary>
    public bool ChildrenLoaded { get; set; }
    public bool IsLoadingChildren { get; set; }

    /// <summary>Hat einen echten Ordner, dessen Audiodateien angezeigt werden können.</summary>
    public bool IsBrowsable => Path.Length > 0 && Kind != FolderKind.Loading;

    /// <summary>Gold wie die anderen Ordner (Laufwerke und PC in gedämpfter Farbe).</summary>
    public bool IsGold => Kind is FolderKind.Folder;

    public string Glyph => Kind switch
    {
        FolderKind.Computer => "\uE977",
        FolderKind.Favorites => "\uE734",
        FolderKind.Drive => "\uEDA2",
        FolderKind.Removable => "\uE88E",
        FolderKind.Network => "\uE8CE",
        FolderKind.MusicFolder => "\uE8D6",
        FolderKind.Loading => "",
        _ => IsExpanded ? "\uE838" : "\uE8B7",
    };

    private bool _includeSubfolders;
    /// <summary>Beim Anzeigen auch alle Unterordner durchsuchen.</summary>
    public bool IncludeSubfolders { get => _includeSubfolders; set => Set(ref _includeSubfolders, value); }

    private bool _isSelected;
    public bool IsSelected { get => _isSelected; set => Set(ref _isSelected, value); }

    private bool _isExpanded;
    public bool IsExpanded
    {
        get => _isExpanded;
        set { if (Set(ref _isExpanded, value)) OnPropertyChanged(nameof(Glyph)); }
    }

    public static FolderNode LoadingPlaceholder() => new() { Kind = FolderKind.Loading, Name = "…" };

    /// <summary>Ordner mit Platzhalter, damit der Pfeil zum Aufklappen erscheint.</summary>
    public static FolderNode Lazy(FolderKind kind, string name, string path, bool favorite = false)
    {
        var n = new FolderNode { Kind = kind, Name = name, Path = path, IsFavorite = favorite };
        n.Children.Add(LoadingPlaceholder());
        return n;
    }
}

/// <summary>Gemeinsam für alle Einträge in der Seitenleiste (Auswahl zurücksetzen).</summary>
public interface ITreeNode
{
    bool IsSelected { get; set; }
}
