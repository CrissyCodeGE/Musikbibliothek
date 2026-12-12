using System.Collections.ObjectModel;
using System.Text.Json.Serialization;

namespace Musikorganizer.Models;

/// <summary>Eigener Ordner oder eigene Set-Playlist (unter dem Strich).</summary>
public sealed class OwnItem : Observable, ITreeNode
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    private string _name = "";
    public string Name { get => _name; set => Set(ref _name, value); }

    private bool _isFolder;
    public bool IsFolder
    {
        get => _isFolder;
        set
        {
            if (!Set(ref _isFolder, value)) return;
            OnPropertyChanged(nameof(IsPlaylist));
            OnPropertyChanged(nameof(FolderGlyph));
            OnPropertyChanged(nameof(CountText));
        }
    }

    private bool _locked;
    /// <summary>Abgeschlossen: keine Änderungen möglich, bis wieder freigegeben wird.</summary>
    public bool Locked { get => _locked; set => Set(ref _locked, value); }

    private bool _isExpanded = true;
    public bool IsExpanded
    {
        get => _isExpanded;
        set { if (Set(ref _isExpanded, value)) OnPropertyChanged(nameof(FolderGlyph)); }
    }

    /// <summary>Unterordner und Playlists (nur bei Ordnern).</summary>
    public ObservableCollection<OwnItem> Children { get; set; } = new();

    /// <summary>Titel der Playlist in ihrer Reihenfolge (nur bei Playlists).</summary>
    public List<PlaylistEntry> Entries { get; set; } = new();

    [JsonIgnore] public bool IsPlaylist => !IsFolder;
    /// <summary>Ordnersymbol: geschlossen bzw. geöffnet (Segoe MDL2 Assets).</summary>
    [JsonIgnore] public string FolderGlyph => IsExpanded ? "\uE838" : "\uE8B7";
    /// <summary>Geplante Set-Länge in Minuten (Standard 2 Stunden).</summary>
    public int SetMinutes { get; set; } = 120;
    /// <summary>Puffer zusätzlich zum Set in Minuten (Standard 1 Stunde, mindestens 30 Minuten).</summary>
    public int BufferMinutes { get; set; } = 60;

    /// <summary>Anzeige in der Seitenleiste, z. B. "18 · 1:24".</summary>
    [JsonIgnore]
    public string CountText
    {
        get
        {
            if (IsFolder) return "";
            var t = TimeSpan.FromMilliseconds(Entries.Sum(e => e.TotalTimeMs));
            return Entries.Count == 0 ? "0" : $"{Entries.Count} · {(int)t.TotalHours}:{t.Minutes:00}";
        }
    }

    private bool _isSelected;
    [JsonIgnore] public bool IsSelected { get => _isSelected; set => Set(ref _isSelected, value); }

    public void NotifyEntriesChanged() => OnPropertyChanged(nameof(CountText));
}

/// <summary>Verweis auf einen Titel. Gespeichert wird nur der Verweis – die Musikdatei bleibt unberührt.</summary>
public sealed class PlaylistEntry
{
    public string PersistentId { get; set; } = "";
    // Kopie der wichtigsten Angaben, damit der Titel auch erkennbar bleibt,
    // falls er einmal nicht mehr in der iTunes-XML steht.
    public string Artist { get; set; } = "";
    public string Title { get; set; } = "";
    public string FilePath { get; set; } = "";
    public long TotalTimeMs { get; set; }
}
