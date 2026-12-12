using System.Collections.ObjectModel;

namespace Musikorganizer.Models;

/// <summary>Playlist oder Ordner aus iTunes – wird nur gelesen, nie verändert.</summary>
public sealed class ITunesPlaylist : Observable, ITreeNode
{
    public string Name { get; init; } = "";
    public string PersistentId { get; init; } = "";
    public string ParentPersistentId { get; init; } = "";
    public bool IsFolder { get; init; }
    public bool IsLibrary { get; init; }
    /// <summary>Der Oberpunkt "iTunes" in der Seitenleiste (zeigt alle Titel).</summary>
    public bool IsRoot { get; init; }
    public List<int> TrackIds { get; init; } = new();
    public ObservableCollection<ITunesPlaylist> Children { get; } = new();

    public bool IsPlaylist => !IsFolder && !IsLibrary;
    public bool ShowFolderIcon => IsFolder && !IsRoot;
    /// <summary>Ordnersymbol: geschlossen bzw. geöffnet (Segoe MDL2 Assets).</summary>
    public string FolderGlyph => IsExpanded ? "\uE838" : "\uE8B7";

    private bool _isSelected;
    public bool IsSelected { get => _isSelected; set => Set(ref _isSelected, value); }

    private bool _isExpanded;
    public bool IsExpanded
    {
        get => _isExpanded;
        set { if (Set(ref _isExpanded, value)) OnPropertyChanged(nameof(FolderGlyph)); }
    }
}
