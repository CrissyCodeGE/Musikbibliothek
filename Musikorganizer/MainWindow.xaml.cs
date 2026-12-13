using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Musikorganizer.Models;
using Musikorganizer.Services;
using Musikorganizer.Views;
using Microsoft.Win32;
using Track = Musikorganizer.Models.Track;

namespace Musikorganizer;

public partial class MainWindow : Window
{
    private readonly UserDataStore _store = new();
    private UserData _data = new();
    private ITunesLibrary? _library;
    private readonly Dictionary<string, Track> _placeholders = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<Track> _placeholderTracks = new();

    // Musikdateien ohne iTunes (Ordner auf PC, USB, NAS)
    private readonly FileTagCache _tagCache;
    private readonly Dictionary<string, (FileTrackInfo Info, Track Track)> _fileTracks = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _tagReadTried = new(StringComparer.OrdinalIgnoreCase);
    private readonly ObservableCollection<object> _sources = new();
    private readonly FolderNode _pcNode = new() { Kind = FolderKind.Computer, Name = "Dieser PC", IsExpanded = true };
    private readonly FolderNode _favNode = new() { Kind = FolderKind.Favorites, Name = "Netzwerk & Favoriten", ChildrenLoaded = true };
    private ITunesPlaylist? _itunesRoot;
    private CancellationTokenSource _folderCts = new();
    private string? _loadingText;

    private readonly AudioPlayer _player = new();
    private readonly PlaybackQueue _queue = new();
    private readonly DispatcherTimer _timer;
    private Track? _playingTrack;

    private ObservableCollection<TrackRow> _rows = new();
    private ICollectionView? _view;
    private object? _currentSource; // ITunesPlaylist, FolderNode oder OwnItem

    private bool _initializing = true;
    private bool _updatingSeek;
    private bool _seekDragging;
    private string[] _searchTerms = Array.Empty<string>();
    private readonly string? _startupWarning;

    public MainWindow()
    {
        InitializeComponent();
        DarkTitleBar.Apply(this);

        _data = _store.Load(out _startupWarning);
        if (_data.LightTheme) App.SetTheme(true);
        _tagCache = new FileTagCache(_store.Folder, App.Log);
        ApplyWindowPlacement();
        ApplyZoom(_data.Zoom, announce: false);

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _timer.Tick += (_, _) => UpdatePlayerProgress();

        _player.Ended += () => PlayNext(auto: true);
        _player.Failed += msg =>
        {
            ShowMessage(msg);
            PlayNext(auto: true);
        };

        PreviewKeyDown += Window_PreviewKeyDown;
        PreviewMouseWheel += Window_PreviewMouseWheel;
    }

    // =====================================================================
    // Start / Ende
    // =====================================================================

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        if (_startupWarning != null)
            MessageBox.Show(this, _startupWarning, "Hinweis", MessageBoxButton.OK, MessageBoxImage.Information);

        OwnTree.ItemsSource = _data.Items;
        BuildSourceTree();
        UpdateOwnEmptyHint();

        BpmRangeCheck.IsChecked = _data.BpmRangeEnabled;
        BpmMinBox.Text = _data.BpmMin.ToString();
        BpmMaxBox.Text = _data.BpmMax.ToString();
        EnergyRangeCheck.IsChecked = _data.EnergyRangeEnabled;
        EnergyMinBox.Text = _data.EnergyMin.ToString();
        EnergyMaxBox.Text = _data.EnergyMax.ToString();
        VolumeSlider.Value = _data.Volume;
        _player.Volume = (float)_data.Volume;
        ShuffleToggle.IsChecked = _data.Shuffle;
        CommentColumn.IsReadOnly = !_data.AllowCommentEdit;
        ApplyColumnVisibility();
        UpdateThemeButton();
        SelectDevice(_data.OutputDevice, restart: false);
        _queue.SetShuffle(_data.Shuffle);

        _initializing = false;
        ShowView(null);

        if (!string.IsNullOrEmpty(_data.LastXmlPath) && File.Exists(_data.LastXmlPath))
        {
            // Wer iTunes nutzt, braucht den Ordner-Browser selten: "Dieser PC" startet zugeklappt.
            _pcNode.IsExpanded = false;
            await LoadLibraryAsync(_data.LastXmlPath);
        }
        else
            ShowMessage("Links unter „Dieser PC“ einen Ordner mit deiner Musik öffnen – oder oben die iTunes-XML laden, falls du iTunes nutzt.");
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        _data.Volume = VolumeSlider.Value;
        RememberWindowPlacement();
        Save();
        _timer.Stop();
        _player.Dispose();
    }

    private void Save()
    {
        try
        {
            _store.Save(_data);
        }
        catch (Exception ex)
        {
            App.Log(ex);
            MessageBox.Show(this, "Speichern hat nicht geklappt:\n" + ex.Message, "Fehler beim Speichern",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    // =====================================================================
    // iTunes-XML laden (nur lesen)
    // =====================================================================

    private async void OpenXml_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "iTunes-Bibliothek (XML) auswählen",
            Filter = "iTunes-Bibliothek (*.xml)|*.xml|Alle Dateien (*.*)|*.*",
            CheckFileExists = true,
        };
        var musicFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic), "iTunes");
        if (Directory.Exists(musicFolder)) dlg.InitialDirectory = musicFolder;

        if (dlg.ShowDialog(this) == true)
            await LoadLibraryAsync(dlg.FileName);
    }

    private async void Reload_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(_data.LastXmlPath) || !File.Exists(_data.LastXmlPath))
        {
            OpenXml_Click(sender, e);
            return;
        }
        await LoadLibraryAsync(_data.LastXmlPath);
    }

    private async Task LoadLibraryAsync(string path)
    {
        Cursor = Cursors.Wait;
        ReloadButton.IsEnabled = false;
        ShowMessage("Lese iTunes-Bibliothek …");
        try
        {
            var lib = await Task.Run(() => ITunesLibraryReader.Load(path));
            _library = lib;
            _placeholders.Clear();
            _placeholderTracks.Clear();

            foreach (var t in lib.AllTracks) ApplyOverride(t);
            UpdateRangeFlags();

            _data.LastXmlPath = path;
            Save();

            var previous = _currentSource;
            SetITunesRoot(lib);

            if (previous is OwnItem own && ContainsItem(_data.Items, own))
                ShowView(own);
            else if (previous is FolderNode dir)
                ShowView(dir); // im Ordner-Browser bleiben
            else
                lib.LibraryNode.IsSelected = true; // zeigt die ganze Bibliothek

            ShowMessage($"{lib.AllTracks.Count:N0} Titel und {lib.PlaylistCount:N0} Playlists eingelesen – {Path.GetFileName(path)}");
        }
        catch (Exception ex)
        {
            App.Log(ex);
            MessageBox.Show(this,
                "Die iTunes-XML konnte nicht gelesen werden.\n\n" + ex.Message +
                "\n\nTipp: In iTunes unter Datei › Mediathek › Mediathek exportieren … eine neue XML erstellen.",
                "iTunes-XML", MessageBoxButton.OK, MessageBoxImage.Warning);
            ShowMessage("Einlesen fehlgeschlagen.");
        }
        finally
        {
            Cursor = null;
            ReloadButton.IsEnabled = true;
        }
    }

    // =====================================================================
    // Geänderte Werte (BPM, Key, Energy, Kommentar) – nur im Programm gespeichert
    // =====================================================================

    private void ApplyOverride(Track t)
    {
        if (t.PersistentId.Length == 0) return;
        if (!_data.Overrides.TryGetValue(t.PersistentId, out var o)) return;
        // BPM, Key und Energy sind schreibgeschützt: immer die Werte aus Datei bzw. iTunes (Mixed In Key).
        // Früher im Programm geänderte Werte werden nicht mehr verwendet – nur die eigene Notiz.
        // Eigene Notizen nur, wenn das Bearbeiten erlaubt ist – sonst bleibt der Kommentar wie von Mixed In Key.
        if (_data.AllowCommentEdit && o.Comment != null) t.Comment = o.Comment;
    }

    private void StoreOverride(Track t)
    {
        if (t.PersistentId.Length == 0) return;
        if (t.MatchesXml)
            _data.Overrides.Remove(t.PersistentId);
        else
            _data.Overrides[t.PersistentId] = new TrackOverride { Comment = t.Comment }; // nur die eigene Notiz
        Save();
    }

    private void TrackGrid_CellEditEnding(object? sender, DataGridCellEditEndingEventArgs e)
    {
        if (e.EditAction != DataGridEditAction.Commit) return;
        if (e.Row.Item is not TrackRow row) return;
        // erst nach dem Übernehmen des Wertes speichern
        Dispatcher.BeginInvoke(() =>
        {
            StoreOverride(row.Track);
            UpdateRangeFlags(row.Track);
            RecomputeJumps();
            UpdateStatus();
        }, DispatcherPriority.Background);
    }

    // =====================================================================
    // Richtwerte (BPM-Range und Energy-Bereich) – Lernhilfe
    // =====================================================================

    private void Range_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        _data.BpmRangeEnabled = BpmRangeCheck.IsChecked == true;
        _data.EnergyRangeEnabled = EnergyRangeCheck.IsChecked == true;
        Save();
        UpdateRangeFlags();
        RefreshFilter();
    }

    private void RangeBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) CommitRangeBoxes();
    }

    private void RangeBox_LostFocus(object sender, RoutedEventArgs e) => CommitRangeBoxes();

    private void CommitRangeBoxes()
    {
        if (_initializing) return;

        static int Read(TextBox box, int fallback, int min, int max)
            => int.TryParse(box.Text.Trim(), out var v) ? Math.Clamp(v, min, max) : fallback;

        int bMin = Read(BpmMinBox, _data.BpmMin, 1, 400), bMax = Read(BpmMaxBox, _data.BpmMax, 1, 400);
        int eMin = Read(EnergyMinBox, _data.EnergyMin, 1, 10), eMax = Read(EnergyMaxBox, _data.EnergyMax, 1, 10);
        if (bMin > bMax) (bMin, bMax) = (bMax, bMin);
        if (eMin > eMax) (eMin, eMax) = (eMax, eMin);

        BpmMinBox.Text = bMin.ToString(); BpmMaxBox.Text = bMax.ToString();
        EnergyMinBox.Text = eMin.ToString(); EnergyMaxBox.Text = eMax.ToString();

        if (bMin == _data.BpmMin && bMax == _data.BpmMax && eMin == _data.EnergyMin && eMax == _data.EnergyMax) return;
        _data.BpmMin = bMin; _data.BpmMax = bMax; _data.EnergyMin = eMin; _data.EnergyMax = eMax;
        Save();
        UpdateRangeFlags();
        RefreshFilter();
    }

    private void UpdateRangeFlags()
    {
        if (_library != null)
            foreach (var t in _library.AllTracks) UpdateRangeFlags(t);
        foreach (var t in _placeholders.Values) UpdateRangeFlags(t);
        foreach (var (_, t) in _fileTracks.Values) UpdateRangeFlags(t);
    }

    private void UpdateRangeFlags(Track t)
    {
        t.BpmOutOfRange = _data.BpmRangeEnabled && t.Bpm is int b && (b < _data.BpmMin || b > _data.BpmMax);
        t.EnergyOutOfRange = _data.EnergyRangeEnabled && t.Energy is int en && (en < _data.EnergyMin || en > _data.EnergyMax);
    }

    private void HideGreyed_Changed(object sender, RoutedEventArgs e) => RefreshFilter();

    // =====================================================================
    // Suche / Filter
    // =====================================================================

    private void Search_TextChanged(object sender, TextChangedEventArgs e)
    {
        SearchPlaceholder.Visibility = SearchBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        _searchTerms = SearchBox.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        RefreshFilter();
    }

    private bool FilterRow(object o)
    {
        if (o is not TrackRow r) return false;
        if (HideGreyedCheck.IsChecked == true && r.Track.IsGreyedOut) return false;
        // Jedes Suchwort muss irgendwo vorkommen: Interpret, Titel, Album, Genre oder Jahr
        foreach (var term in _searchTerms)
            if (!r.Track.MatchesSearch(term)) return false;
        return true;
    }

    private void RefreshFilter()
    {
        try { _view?.Refresh(); }
        catch (InvalidOperationException) { /* während einer Bearbeitung – später erneut */ }
        UpdateStatus();
    }

    // =====================================================================
    // Anzeige einer Liste
    // =====================================================================

    private void LibraryTree_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (e.NewValue is not (ITunesPlaylist or FolderNode { Kind: not FolderKind.Loading })) return;
        if (OwnTree.SelectedItem is OwnItem own) own.IsSelected = false;
        ShowView(e.NewValue);
    }

    private void OwnTree_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (e.NewValue is not OwnItem item) return;
        if (LibraryTree.SelectedItem is ITreeNode n) n.IsSelected = false;
        ShowView(item);
    }

    private void ShowView(object? source)
    {
        try { TrackGrid.CommitEdit(DataGridEditingUnit.Row, true); } catch { /* ignorieren */ }

        _folderCts.Cancel();
        _folderCts = new CancellationTokenSource();
        _loadingText = null;

        _currentSource = source;
        var rows = new ObservableCollection<TrackRow>();

        switch (source)
        {
            case ITunesPlaylist p when _library != null:
                int i = 1;
                foreach (var t in _library.GetTracks(p)) rows.Add(new TrackRow(i++, t));
                break;

            case OwnItem { IsFolder: false } pl:
                int n = 1;
                foreach (var entry in pl.Entries) rows.Add(new TrackRow(n++, ResolveEntry(entry), entry));
                ReadMissingTagsLater(pl, rows);
                break;

            case OwnItem { IsFolder: true } folder:
                // Ordner zeigt alle Titel seiner Playlists (nur ansehen)
                int k = 1;
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var entry in AllPlaylists(folder.Children).SelectMany(x => x.Entries))
                    if (seen.Add(Identity(entry.PersistentId, entry.FilePath))) rows.Add(new TrackRow(k++, ResolveEntry(entry)));
                ReadMissingTagsLater(folder, rows);
                break;

            case FolderNode { IsBrowsable: true } dir:
                // Ordner auf PC / USB / NAS: Dateien werden im Hintergrund gelesen
                _loadingText = "Lese Ordner …";
                _ = LoadFolderAsync(dir, _folderCts.Token);
                break;
        }

        BindRows(rows);
    }

    private void BindRows(ObservableCollection<TrackRow> rows)
    {
        _rows = rows;
        TrackGrid.ItemsSource = _rows;
        _view = CollectionViewSourceFor(_rows);
        RestoreSortForCurrentView();
        UpdateHeader();
        UpdateExportButton();
        UpdateSetPlan();
        UpdateStatus();
    }

    private ICollectionView CollectionViewSourceFor(ObservableCollection<TrackRow> rows)
    {
        var view = System.Windows.Data.CollectionViewSource.GetDefaultView(rows);
        view.Filter = FilterRow;
        return view;
    }

    private Track ResolveEntry(PlaylistEntry e)
    {
        if (_library != null)
        {
            if (e.PersistentId.Length > 0 && _library.TracksByPersistentId.TryGetValue(e.PersistentId, out var t)) return t;
            if (e.FilePath.Length > 0 && _library.TracksByPath.TryGetValue(e.FilePath, out t)) return t;
        }
        // Musikdatei ohne iTunes: schon gelesene Tags verwenden
        if (e.FilePath.Length > 0 && TryGetFileTrack(e.FilePath) is { } ft) return ft;

        var key = e.PersistentId.Length > 0 ? e.PersistentId : e.FilePath;
        if (!_placeholders.TryGetValue(key, out var p))
        {
            p = new Track
            {
                PersistentId = e.PersistentId,
                Artist = e.Artist,
                Title = e.Title,
                FilePath = e.FilePath,
                TotalTimeMs = e.TotalTimeMs,
                IsMissing = e.FilePath.Length == 0 || !SafeFileExists(e.FilePath),
            };
            ApplyOverride(p);
            UpdateRangeFlags(p);
            _placeholders[key] = p;
            _placeholderTracks.Add(p);
        }
        return p;
    }

    private void UpdateHeader()
    {
        TrackGrid.Visibility = Visibility.Visible;
        switch (_currentSource)
        {
            case ITunesPlaylist p:
                ViewTitle.Text = p.Name;
                ViewTitle.ToolTip = null;
                SetBadge("\uE72E", "iTunes · nur lesen", "BadgeNeutralBg", "BadgeNeutralText");
                break;
            case FolderNode f:
                ViewTitle.Text = f.Name;
                ViewTitle.ToolTip = f.Path.Length > 0 ? f.Path : null;
                if (f.IsBrowsable)
                    SetBadge(f.Path.StartsWith(@"\\") || f.Kind == FolderKind.Network ? "\uE8CE" : "\uE8B7",
                        (f.IncludeSubfolders ? "Ordner mit Unterordnern" : "Ordner") + " · nur lesen", "BadgeNeutralBg", "BadgeNeutralText");
                else
                    ViewBadge.Visibility = Visibility.Collapsed;
                break;
            case OwnItem item:
                ViewTitle.Text = item.Name;
                ViewTitle.ToolTip = null;
                var reason = LockReason(item);
                if (item.IsFolder)
                    SetBadge("\uE8B7", reason == null ? "Ordner · alle Titel darin" : "Ordner · " + reason, "BadgeNeutralBg", "BadgeNeutralText");
                else if (reason != null)
                    SetBadge("\uE72E", reason, "BadgeWarnBg", "BadgeWarnText");
                else
                    SetBadge("\uE70F", "Set-Playlist · bearbeitbar", "BadgeOkBg", "BadgeOkText");
                break;
            default:
                ViewTitle.Text = _library == null ? "Willkommen" : "";
                ViewTitle.ToolTip = null;
                ViewBadge.Visibility = Visibility.Collapsed;
                break;
        }
    }

    private void UpdateExportButton()
    {
        switch (_currentSource)
        {
            case OwnItem { IsFolder: false } pl:
                ExportButton.Visibility = Visibility.Visible;
                ExportButton.IsEnabled = pl.Entries.Count > 0;
                break;
            case OwnItem { IsFolder: true } folder:
                ExportButton.Visibility = Visibility.Visible;
                ExportButton.IsEnabled = AllPlaylists(folder.Children).Any();
                break;
            case ITunesPlaylist or FolderNode { IsBrowsable: true }:
                // auch iTunes-Playlists und Ordner auf dem PC lassen sich exportieren (es wird nur gelesen)
                ExportButton.Visibility = Visibility.Visible;
                ExportButton.IsEnabled = _rows.Count > 0;
                break;
            default:
                ExportButton.Visibility = Visibility.Collapsed;
                break;
        }

        // Abschließen / Freigeben und Löschen – nur für eigene Ordner und Playlists (nie für iTunes)
        if (_currentSource is OwnItem item)
        {
            LockButton.Visibility = Visibility.Visible;
            DeleteButton.Visibility = Visibility.Visible;
            bool parentsFree = AncestorsUnlocked(item);
            LockButton.IsEnabled = parentsFree;
            LockButtonIcon.Text = item.Locked ? "\uE785" : "\uE72E";
            LockButtonText.Text = item.Locked ? "Freigeben" : "Abschließen";
            LockButton.ToolTip = !parentsFree
                ? "Ein übergeordneter Ordner ist abgeschlossen – gib zuerst den Ordner frei."
                : item.Locked
                    ? "Wieder freigeben, damit du Änderungen machen kannst."
                    : "Abschließen: Titel, Reihenfolge, Name usw. sind dann vor Änderungen geschützt.";
            ToolTipService.SetShowOnDisabled(LockButton, true);
            DeleteButton.IsEnabled = IsEditable(item);
            DeleteButton.ToolTip = IsEditable(item)
                ? "Löschen (mit Rückfrage). Musikdateien und iTunes bleiben unberührt."
                : "Abgeschlossen – zum Löschen zuerst freigeben.";
            ToolTipService.SetShowOnDisabled(DeleteButton, true);
        }
        else
        {
            LockButton.Visibility = Visibility.Collapsed;
            DeleteButton.Visibility = Visibility.Collapsed;
        }

        // Musikdateien holen (nur in eigener, freier Playlist) und Unterordner-Schalter (nur im Ordner-Browser)
        AddFilesButton.Visibility = CurrentEditablePlaylist != null ? Visibility.Visible : Visibility.Collapsed;
        if (_currentSource is FolderNode { IsBrowsable: true } dir)
        {
            SubfoldersCheck.Visibility = Visibility.Visible;
            SubfoldersCheck.IsChecked = dir.IncludeSubfolders;
        }
        else
            SubfoldersCheck.Visibility = Visibility.Collapsed;
    }

    private void LockCurrent_Click(object sender, RoutedEventArgs e)
    {
        if (_currentSource is OwnItem item) ToggleLock(item);
    }

    private void DeleteCurrent_Click(object sender, RoutedEventArgs e)
    {
        if (_currentSource is OwnItem item) Delete(item);
    }

    private void OwnTree_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Delete && OwnTree.SelectedItem is OwnItem item)
        {
            Delete(item);
            e.Handled = true;
        }
        else if (e.Key == Key.F2 && OwnTree.SelectedItem is OwnItem toRename)
        {
            Rename(toRename);
            e.Handled = true;
        }
    }

    private void SetBadge(string glyph, string text, string bg, string fg)
    {
        ViewBadge.Visibility = Visibility.Visible;
        // Farben als Verweis: wechseln beim Umschalten zwischen hell und dunkel automatisch mit
        ViewBadge.SetResourceReference(Border.BackgroundProperty, bg);
        ViewBadgeIcon.Text = glyph;
        ViewBadgeIcon.SetResourceReference(TextBlock.ForegroundProperty, fg);
        ViewBadgeText.Text = text;
        ViewBadgeText.SetResourceReference(TextBlock.ForegroundProperty, fg);
    }

    private void UpdateStatus()
    {
        int count = 0;
        long ms = 0;
        if (_view != null)
            foreach (TrackRow r in _view) { count++; ms += r.Track.TotalTimeMs; }

        var text = $"{count:N0} Titel · Gesamtdauer {Track.FormatDuration(ms)}";
        if (_rows.Count != count) text += $"   (von {_rows.Count:N0}, Rest durch Suche/Filter ausgeblendet)";

        var selected = TrackGrid.SelectedItems.OfType<TrackRow>().ToList();
        if (selected.Count > 1)
            text += $"   ·   Auswahl: {selected.Count} Titel, {Track.FormatDuration(selected.Sum(r => r.Track.TotalTimeMs))}";
        StatusText.Text = text;

        if (_loadingText != null && _rows.Count == 0)
            EmptyHint.Text = _loadingText;
        else if (_currentSource == null)
            EmptyHint.Text = ""; // stattdessen der Willkommens-Bildschirm
        else if (_currentSource is FolderNode { Kind: FolderKind.Favorites })
            EmptyHint.Text = "Hier merkst du dir Ordner, die du oft brauchst – z. B. dein NAS.\n\n" +
                             "Rechtsklick auf „Netzwerk & Favoriten“ › „Netzwerkpfad eingeben …“\n" +
                             "(z. B. \\\\NAS\\Musik) oder „Ordner hinzufügen …“.";
        else if (_currentSource is FolderNode { IsBrowsable: false })
            EmptyHint.Text = "Klapp links ein Laufwerk auf und wähle einen Ordner mit Musik.";
        else if (_currentSource is FolderNode dir && _rows.Count == 0)
            EmptyHint.Text = "In diesem Ordner liegen keine Musikdateien (MP3, FLAC, WAV …)." +
                             (dir.IncludeSubfolders ? "" : "\n\nTipp: Oben rechts „Mit Unterordnern“ anhaken\noder links einen Unterordner aufklappen.");
        else if (_currentSource is OwnItem { IsFolder: false } && _rows.Count == 0)
            EmptyHint.Text = "Diese Set-Playlist ist noch leer.\n\nWähle links einen Ordner oder eine iTunes-Playlist, markiere Titel\n" +
                             "und klicke mit der rechten Maustaste › „Zu Playlist hinzufügen“.\n\n" +
                             "Oder zieh MP3s, FLACs oder ganze Ordner einfach aus dem Windows-Explorer hierher.";
        else if (_rows.Count > 0 && count == 0)
            EmptyHint.Text = "Keine Titel passen zur Suche bzw. zu den Richtwerten.";
        else
            EmptyHint.Text = "";
        EmptyHint.Visibility = EmptyHint.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        WelcomePanel.Visibility = _currentSource == null ? Visibility.Visible : Visibility.Collapsed;
    }

    private void TrackGrid_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateStatus();

    private void ShowMessage(string text) => MessageText.Text = text;

    private void UpdateOwnEmptyHint()
        => OwnEmptyHint.Visibility = _data.Items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

    // =====================================================================
    // Eigene Ordner & Playlists: Hilfsfunktionen
    // =====================================================================

    private static IEnumerable<OwnItem> AllPlaylists(IEnumerable<OwnItem> items)
    {
        foreach (var it in items)
        {
            if (!it.IsFolder) yield return it;
            foreach (var c in AllPlaylists(it.Children)) yield return c;
        }
    }

    private static IEnumerable<OwnItem> AllItems(IEnumerable<OwnItem> items)
    {
        foreach (var it in items)
        {
            yield return it;
            foreach (var c in AllItems(it.Children)) yield return c;
        }
    }

    private static bool ContainsItem(IEnumerable<OwnItem> items, OwnItem target)
        => AllItems(items).Any(i => ReferenceEquals(i, target));

    /// <summary>Liste, in der das Element steht (oberste Ebene oder Children eines Ordners).</summary>
    private ObservableCollection<OwnItem>? ParentCollection(OwnItem item)
    {
        if (_data.Items.Contains(item)) return _data.Items;
        return AllItems(_data.Items).FirstOrDefault(f => f.Children.Contains(item))?.Children;
    }

    private OwnItem? ParentFolder(OwnItem item)
        => AllItems(_data.Items).FirstOrDefault(f => f.Children.Contains(item));

    private IEnumerable<OwnItem> Ancestors(OwnItem item)
    {
        var p = ParentFolder(item);
        while (p != null)
        {
            yield return p;
            p = ParentFolder(p);
        }
    }

    /// <summary>null = bearbeitbar; sonst der Grund, warum nicht.</summary>
    private string? LockReason(OwnItem item)
    {
        if (item.Locked) return "abgeschlossen";
        var locked = Ancestors(item).FirstOrDefault(a => a.Locked);
        return locked == null ? null : $"abgeschlossen über Ordner „{locked.Name}“";
    }

    private bool IsEditable(OwnItem item) => LockReason(item) == null;

    private bool AncestorsUnlocked(OwnItem item) => Ancestors(item).All(a => !a.Locked);

    /// <summary>Wohin ein neues Element kommt: in den gewählten Ordner, neben die gewählte Playlist oder nach oben.</summary>
    private (ObservableCollection<OwnItem> target, OwnItem? folder) NewItemTarget()
    {
        if (OwnTree.SelectedItem is OwnItem sel)
        {
            if (sel.IsFolder) return (sel.Children, sel);
            var parent = ParentFolder(sel);
            return (parent?.Children ?? _data.Items, parent);
        }
        return (_data.Items, null);
    }

    // =====================================================================
    // Eigene Ordner & Playlists: Aktionen
    // =====================================================================

    private void NewFolder_Click(object sender, RoutedEventArgs e) => CreateItem(isFolder: true);
    private void NewPlaylist_Click(object sender, RoutedEventArgs e) => CreateItem(isFolder: false);

    private OwnItem? CreateItem(bool isFolder, ObservableCollection<OwnItem>? target = null, OwnItem? folder = null, bool select = true,
        string? suggestedName = null)
    {
        if (target == null) (target, folder) = NewItemTarget();
        if (folder != null && !IsEditable(folder))
        {
            MessageBox.Show(this, $"Der Ordner „{folder.Name}“ ist abgeschlossen. Gib ihn zuerst frei (Rechtsklick › Freigeben).",
                "Abgeschlossen", MessageBoxButton.OK, MessageBoxImage.Information);
            return null;
        }

        var name = Prompt.Ask(this, isFolder ? "Neuer Ordner" : "Neue Set-Playlist",
            isFolder ? "Name des Ordners (z. B. DJ Club 1):" : "Name der Playlist (z. B. Warm-up 22 Uhr):",
            suggestedName ?? (isFolder ? "Neuer Ordner" : "Neue Playlist"));
        if (name == null) return null;

        var item = new OwnItem { Name = name, IsFolder = isFolder };
        target.Add(item);
        if (folder != null) folder.IsExpanded = true;
        Save();
        UpdateOwnEmptyHint();
        if (select) item.IsSelected = true;
        return item;
    }

    private void Rename(OwnItem item)
    {
        if (!IsEditable(item)) return;
        var name = Prompt.Ask(this, "Umbenennen", "Neuer Name:", item.Name);
        if (name == null || name == item.Name) return;
        item.Name = name;
        Save();
        UpdateHeader();
    }

    private void ToggleLock(OwnItem item)
    {
        if (!AncestorsUnlocked(item)) return;
        item.Locked = !item.Locked;
        Save();
        UpdateHeader();
        UpdateExportButton();
        UpdateSetPlan();
        ShowMessage(item.Locked ? $"„{item.Name}“ ist abgeschlossen." : $"„{item.Name}“ ist wieder freigegeben.");
    }

    private void Delete(OwnItem item)
    {
        if (!IsEditable(item)) return;
        if (AllItems(item.Children).Any(c => c.Locked))
        {
            MessageBox.Show(this, $"„{item.Name}“ enthält abgeschlossene Playlists oder Ordner und kann deshalb nicht gelöscht werden.",
                "Löschen nicht möglich", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var what = item.IsFolder
            ? $"den Ordner „{item.Name}“ mit allem, was darin ist"
            : $"die Playlist „{item.Name}“ ({item.Entries.Count} Titel)";
        if (MessageBox.Show(this, $"Möchtest du {what} wirklich löschen?\n\nDeine Musikdateien und iTunes bleiben unberührt.",
                "Löschen", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
            return;

        ParentCollection(item)?.Remove(item);
        Save();
        UpdateOwnEmptyHint();
        if (ReferenceEquals(_currentSource, item) || (_currentSource is OwnItem cur && !ContainsItem(_data.Items, cur)))
            ShowView(null);
    }

    private void Duplicate(OwnItem pl)
    {
        var copy = new OwnItem
        {
            Name = pl.Name + " (Kopie)",
            IsFolder = false,
            Entries = pl.Entries.Select(e => new PlaylistEntry
            {
                PersistentId = e.PersistentId, Artist = e.Artist, Title = e.Title, FilePath = e.FilePath, TotalTimeMs = e.TotalTimeMs,
            }).ToList(),
        };
        var parent = ParentFolder(pl);
        var target = parent != null && IsEditable(parent) ? parent.Children : _data.Items;
        int idx = target.IndexOf(pl);
        if (idx >= 0) target.Insert(idx + 1, copy);
        else target.Add(copy);
        Save();
        copy.IsSelected = true;
    }

    private void MoveTo(OwnItem item, OwnItem? folder)
    {
        if (!IsEditable(item)) return;
        if (folder != null && (!IsEditable(folder) || ReferenceEquals(folder, item) || ContainsItem(item.Children, folder))) return;
        var from = ParentCollection(item);
        var to = folder?.Children ?? _data.Items;
        if (from == null || ReferenceEquals(from, to)) return;
        from.Remove(item);
        to.Add(item);
        if (folder != null) folder.IsExpanded = true;
        Save();
        item.IsSelected = true;
    }

    // ---------- Rechtsklick auf die eigene Seitenleiste ----------

    private void OwnTree_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        var tvi = FindParent<TreeViewItem>(e.OriginalSource as DependencyObject);
        if (tvi?.DataContext is OwnItem item)
        {
            item.IsSelected = true;
            tvi.Focus();
        }
        else if (OwnTree.SelectedItem is OwnItem sel)
        {
            sel.IsSelected = false; // Klick ins Leere → Menü bezieht sich auf die oberste Ebene
        }
    }

    private void OwnTree_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        var menu = OwnTree.ContextMenu!;
        menu.Items.Clear();
        var item = OwnTree.SelectedItem as OwnItem;

        var (_, targetFolder) = NewItemTarget();
        bool canCreate = targetFolder == null || IsEditable(targetFolder);
        var where = targetFolder == null ? "" : $" in „{targetFolder.Name}“";
        menu.Items.Add(MakeItem($"Neuer Ordner{where} …", () => CreateItem(true), canCreate, FolderGlyph));
        menu.Items.Add(MakeItem($"Neue Playlist{where} …", () => CreateItem(false), canCreate, NoteGlyph));
        menu.Items.Add(MakeItem($"Playlists einladen (.m3u8/.m3u){where} …", ImportPlaylists, canCreate, "\uE896"));

        if (item != null)
        {
            bool editable = IsEditable(item);
            menu.Items.Add(new Separator());

            if (!item.IsFolder)
            {
                menu.Items.Add(MakeItem("Abspielen", () => PlayList(item, shuffle: false), item.Entries.Count > 0, "\uE768"));
                menu.Items.Add(MakeItem("Zufällig abspielen (Shuffle)", () => PlayList(item, shuffle: true), item.Entries.Count > 0, "\uE8B1"));
                menu.Items.Add(new Separator());
                menu.Items.Add(MakeItem("Musikdateien hinzufügen …", () => PickFilesFor(item), editable, "\uE8E5"));
                menu.Items.Add(MakeItem("Musikordner hinzufügen …", () => PickFoldersFor(item), editable, FolderGlyph));
                menu.Items.Add(new Separator());
            }

            menu.Items.Add(MakeItem("Umbenennen …", () => Rename(item), editable, "\uE8AC"));

            var lockItem = item.Locked
                ? MakeItem("Freigeben (wieder bearbeitbar)", () => ToggleLock(item), AncestorsUnlocked(item), "\uE785")
                : MakeItem("Abschließen (vor Änderungen schützen)", () => ToggleLock(item), AncestorsUnlocked(item), "\uE72E");
            if (!AncestorsUnlocked(item)) lockItem.ToolTip = "Ein übergeordneter Ordner ist abgeschlossen.";
            ToolTipService.SetShowOnDisabled(lockItem, true);
            menu.Items.Add(lockItem);

            var move = MakeItem("Verschieben nach", null, editable, "\uE8DE");
            move.Items.Add(MakeItem("(oberste Ebene)", () => MoveTo(item, null), ParentFolder(item) != null));
            AddFolderTargets(move.Items, _data.Items, item);
            menu.Items.Add(move);

            if (!item.IsFolder)
                menu.Items.Add(MakeItem("Duplizieren", () => Duplicate(item), true, "\uE8C8"));

            menu.Items.Add(new Separator());
            menu.Items.Add(item.IsFolder
                ? MakeItem("Ordner als M3U8 exportieren …", () => ExportFolder(item), AllPlaylists(item.Children).Any(), "\uEDE1")
                : MakeItem("Als M3U8 exportieren …", () => ExportPlaylist(item), item.Entries.Count > 0, "\uEDE1"));
            menu.Items.Add(MakeItem("Als CSV-Tabelle exportieren …", () =>
            {
                if (!ReferenceEquals(_currentSource, item)) item.IsSelected = true; // zeigt die Liste mit allen Übergängen
                ExportCurrentCsv();
            }, item.IsFolder ? AllPlaylists(item.Children).Any() : item.Entries.Count > 0, "\uE9F9"));

            menu.Items.Add(new Separator());
            menu.Items.Add(MakeItem("Löschen …", () => Delete(item), editable, "\uE74D"));
        }
    }

    private void AddFolderTargets(ItemCollection target, IEnumerable<OwnItem> items, OwnItem moving)
    {
        foreach (var f in items.Where(i => i.IsFolder && !ReferenceEquals(i, moving)))
            AddFolderTargetsIndented(target, f, moving, 0);
    }

    private void AddFolderTargetsIndented(ItemCollection target, OwnItem folder, OwnItem moving, int depth)
    {
        target.Add(MakeItem(new string(' ', depth * 4) + folder.Name, () => MoveTo(moving, folder),
            IsEditable(folder) && !folder.Children.Contains(moving), FolderGlyph));
        foreach (var sub in folder.Children.Where(c => c.IsFolder && !ReferenceEquals(c, moving)))
            AddFolderTargetsIndented(target, sub, moving, depth + 1);
    }

    // =====================================================================
    // Titelliste: Rechtsklick, Hinzufügen, Entfernen, Reihenfolge
    // =====================================================================

    private List<TrackRow> SelectedRows()
    {
        // in der angezeigten Reihenfolge
        var selected = new HashSet<TrackRow>(TrackGrid.SelectedItems.OfType<TrackRow>());
        return _view == null ? selected.ToList() : _view.Cast<TrackRow>().Where(selected.Contains).ToList();
    }

    private OwnItem? CurrentEditablePlaylist
        => _currentSource is OwnItem { IsFolder: false } pl && IsEditable(pl) ? pl : null;

    private void TrackGrid_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        var row = FindParent<DataGridRow>(e.OriginalSource as DependencyObject);
        if (row == null) return;
        if (!row.IsSelected)
        {
            TrackGrid.SelectedItems.Clear();
            row.IsSelected = true;
        }
        row.Focus();
    }

    private void TrackGrid_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        var rows = SelectedRows();
        var menu = TrackGrid.ContextMenu!;
        menu.Items.Clear();
        if (FindParent<DataGridColumnHeader>(e.OriginalSource as DependencyObject) != null)
        {
            // Rechtsklick auf die Überschriften: Spalten ein- und ausblenden
            BuildColumnMenu(menu);
            return;
        }
        if (rows.Count == 0)
        {
            e.Handled = true;
            return;
        }

        menu.Items.Add(MakeItem("Abspielen", () => PlayFromRow(rows[0]), true, "\uE768"));
        menu.Items.Add(new Separator());

        // ---- Zu Playlist hinzufügen ----
        var tracks = rows.Select(r => r.Track).ToList();
        var header = rows.Count == 1 ? "Zu Playlist hinzufügen" : $"{rows.Count} Titel zu Playlist hinzufügen";
        var add = MakeItem(header, null, true, "\uE710");
        int playlistCount = AddPlaylistTargets(add.Items, _data.Items, pl => AddToPlaylist(pl, tracks), parentLocked: false);
        if (playlistCount == 0)
            add.Items.Add(MakeItem("(noch keine eigene Playlist)", null, false));
        add.Items.Add(new Separator());
        add.Items.Add(MakeItem("Neue Playlist mit diesen Titeln …", () =>
        {
            var pl = CreateItem(false, _data.Items, null, select: false);
            if (pl != null) AddToPlaylist(pl, tracks);
        }, true, NoteGlyph));
        menu.Items.Add(add);

        // ---- nur in eigener, bearbeitbarer Playlist ----
        var current = CurrentEditablePlaylist;
        if (current != null)
        {
            menu.Items.Add(new Separator());
            menu.Items.Add(MakeItem("Nach oben   (Alt + ↑)", () => MoveSelected(-1), true, "\uE74A"));
            menu.Items.Add(MakeItem("Nach unten   (Alt + ↓)", () => MoveSelected(+1), true, "\uE74B"));
            menu.Items.Add(MakeItem(rows.Count == 1 ? "Aus dieser Playlist entfernen   (Entf)" : $"{rows.Count} Titel aus dieser Playlist entfernen   (Entf)",
                RemoveSelectedFromPlaylist, true, "\uE738"));
        }
        else if (_currentSource is OwnItem { IsFolder: false } lockedPl)
        {
            menu.Items.Add(new Separator());
            menu.Items.Add(MakeItem($"Playlist ist {LockReason(lockedPl)}", null, false, "\uE72E"));
        }

        menu.Items.Add(new Separator());
        menu.Items.Add(MakeItem("Im Explorer anzeigen", () => ShowInExplorer(rows[0].Track), rows[0].Track.FilePath.Length > 0, "\uE838"));
        menu.Items.Add(MakeItem("Liste als CSV-Tabelle speichern …", ExportCurrentCsv, true, "\uE9F9"));

        // Kommentar-Bearbeitung: ab Werk aus (BPM, Key und Energy sind immer schreibgeschützt)
        menu.Items.Add(new Separator());
        var allow = MakeItem("Kommentar bearbeiten erlauben", () =>
        {
            _data.AllowCommentEdit = !_data.AllowCommentEdit;
            CommentColumn.IsReadOnly = !_data.AllowCommentEdit;
            Save();
            ShowMessage(_data.AllowCommentEdit
                ? "Kommentar ist jetzt bearbeitbar (Zelle anklicken, F2). Gespeichert wird nur im Programm, nie in der Datei."
                : "Kommentar ist jetzt schreibgeschützt.");
        }, true);
        allow.IsCheckable = true;
        allow.IsChecked = _data.AllowCommentEdit;
        allow.ToolTip = "BPM, Key und Energy bleiben immer so, wie Mixed In Key sie liefert.";
        menu.Items.Add(allow);
    }

    /// <summary>Baut das Untermenü mit Ordnern/Playlists. Gibt die Anzahl der Playlists zurück.</summary>
    private int AddPlaylistTargets(ItemCollection target, IEnumerable<OwnItem> items, Action<OwnItem> onPick, bool parentLocked)
    {
        int count = 0;
        foreach (var it in items)
        {
            bool locked = parentLocked || it.Locked;
            if (it.IsFolder)
            {
                var sub = MakeItem(it.Name + (it.Locked ? "  (abgeschlossen)" : ""), null, true, FolderGlyph);
                int n = AddPlaylistTargets(sub.Items, it.Children, onPick, locked);
                if (n == 0) sub.Items.Add(MakeItem("(leer)", null, false));
                count += n;
                target.Add(sub);
            }
            else
            {
                count++;
                bool isCurrent = ReferenceEquals(it, _currentSource);
                var label = $"{it.Name}  ({it.Entries.Count})" + (locked ? "  – abgeschlossen" : isCurrent ? "  – aktuell geöffnet" : "");
                var pl = it;
                target.Add(MakeItem(label, () => onPick(pl), !locked && !isCurrent, locked ? "\uE72E" : NoteGlyph));
            }
        }
        return count;
    }

    private void AddToPlaylist(OwnItem pl, List<Track> tracks)
    {
        if (pl.IsFolder || !IsEditable(pl)) return;

        var existing = new HashSet<string>(pl.Entries.Select(e => Identity(e.PersistentId, e.FilePath)), StringComparer.OrdinalIgnoreCase);
        int added = 0, duplicates = 0;
        foreach (var t in tracks)
        {
            if ((t.PersistentId.Length == 0 && t.FilePath.Length == 0) || !existing.Add(Identity(t.PersistentId, t.FilePath)))
            {
                duplicates++;
                continue;
            }
            var entry = new PlaylistEntry
            {
                // Musikdateien ohne iTunes werden über den Pfad gefunden
                PersistentId = IsFileTrack(t) ? "" : t.PersistentId,
                Artist = t.Artist, Title = t.Title, FilePath = t.FilePath, TotalTimeMs = t.TotalTimeMs,
            };
            pl.Entries.Add(entry);
            if (ReferenceEquals(_currentSource, pl)) _rows.Add(new TrackRow(_rows.Count + 1, t, entry));
            added++;
        }
        pl.NotifyEntriesChanged();
        Save();
        UpdateStatus();

        UpdateExportButton();
        if (ReferenceEquals(_currentSource, pl)) UpdateSetPlan();
        var msg = $"{added} Titel zu „{pl.Name}“ hinzugefügt";
        if (duplicates > 0) msg += $" · {duplicates} war{(duplicates == 1 ? "" : "en")} schon drin";
        ShowMessage(msg);
    }

    private void RemoveSelectedFromPlaylist()
    {
        var pl = CurrentEditablePlaylist;
        if (pl == null) return;
        var rows = SelectedRows().Where(r => r.Entry != null).ToList();
        if (rows.Count == 0) return;

        if (rows.Count > 1 && MessageBox.Show(this,
                $"{rows.Count} Titel aus „{pl.Name}“ entfernen?\n\nDie Musikdateien bleiben unberührt.",
                "Entfernen", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        foreach (var r in rows)
        {
            pl.Entries.Remove(r.Entry!);
            _rows.Remove(r);
        }
        Renumber();
        pl.NotifyEntriesChanged();
        Save();
        UpdateStatus();
        UpdateExportButton();
        UpdateSetPlan();
        ShowMessage($"{rows.Count} Titel aus „{pl.Name}“ entfernt (Musikdateien unberührt).");
    }

    private void MoveSelected(int direction)
    {
        var pl = CurrentEditablePlaylist;
        if (pl == null) return;
        var selectedEntries = new HashSet<PlaylistEntry>(SelectedRows().Where(r => r.Entry != null).Select(r => r.Entry!));
        if (selectedEntries.Count == 0) return;

        // Reihenfolge ist nur ohne Spalten-Sortierung sichtbar → Sortierung aufheben
        ClearSorting();

        var list = pl.Entries;
        if (direction < 0)
        {
            for (int i = 1; i < list.Count; i++)
                if (selectedEntries.Contains(list[i]) && !selectedEntries.Contains(list[i - 1]))
                    (list[i], list[i - 1]) = (list[i - 1], list[i]);
        }
        else
        {
            for (int i = list.Count - 2; i >= 0; i--)
                if (selectedEntries.Contains(list[i]) && !selectedEntries.Contains(list[i + 1]))
                    (list[i], list[i + 1]) = (list[i + 1], list[i]);
        }

        // Zeilen in neuer Reihenfolge anordnen, ohne die Liste neu aufzubauen
        for (int target = 0; target < list.Count; target++)
        {
            int current = -1;
            for (int j = target; j < _rows.Count; j++)
                if (ReferenceEquals(_rows[j].Entry, list[target])) { current = j; break; }
            if (current > target) _rows.Move(current, target);
        }
        Renumber();
        RecomputeJumps();
        Save();

        var first = _rows.FirstOrDefault(r => r.Entry != null && selectedEntries.Contains(r.Entry));
        if (first != null) TrackGrid.ScrollIntoView(first);
    }

    private void Renumber()
    {
        for (int i = 0; i < _rows.Count; i++) _rows[i].Nr = i + 1;
    }

    // Sortierung je Liste merken (jede Playlist behält ihre eigene)
    private readonly Dictionary<object, (string Path, ListSortDirection Direction)> _sortByView = new();

    private void ClearSorting()
    {
        if (_view is ListCollectionView lcv) lcv.CustomSort = null;
        _view?.SortDescriptions.Clear();
        foreach (var c in TrackGrid.Columns) c.SortDirection = null;
        if (_currentSource != null) _sortByView.Remove(_currentSource);
        RecomputeJumps();
    }

    /// <summary>
    /// Klick auf eine Spaltenüberschrift: 1. Klick aufsteigend, 2. Klick absteigend, dann immer im Wechsel.
    /// Klick auf "#" zeigt wieder die Original- bzw. Set-Reihenfolge.
    /// </summary>
    private void TrackGrid_Sorting(object sender, DataGridSortingEventArgs e)
    {
        e.Handled = true;
        var path = e.Column.SortMemberPath;
        if (string.IsNullOrEmpty(path)) return;

        try { TrackGrid.CommitEdit(DataGridEditingUnit.Row, true); } catch { /* ignorieren */ }

        if (path == "Nr" && e.Column.SortDirection == null)
        {
            ClearSorting();
            ShowMessage(_currentSource is OwnItem { IsFolder: false }
                ? "Wieder in deiner Set-Reihenfolge."
                : "Wieder in der Original-Reihenfolge.");
            return;
        }

        var direction = e.Column.SortDirection == ListSortDirection.Ascending
            ? ListSortDirection.Descending
            : ListSortDirection.Ascending;
        ApplySort(path, direction);

        var name = e.Column.Header?.ToString() ?? "";
        var arrow = direction == ListSortDirection.Ascending ? "aufsteigend ▲" : "absteigend ▼";
        var hint = _currentSource is OwnItem { IsFolder: false }
            ? "  ·  Klick auf # zeigt wieder deine Set-Reihenfolge"
            : "  ·  Klick auf # zeigt wieder die Original-Reihenfolge";
        ShowMessage($"Sortiert nach {name} {arrow}{(path == "Nr" ? "" : hint)}");
    }

    private void ApplySort(string path, ListSortDirection direction)
    {
        if (_view is not ListCollectionView lcv) return;
        foreach (var c in TrackGrid.Columns)
            c.SortDirection = c.SortMemberPath == path ? direction : null;
        lcv.CustomSort = new RowComparer(path, direction);
        if (_currentSource != null) _sortByView[_currentSource] = (path, direction);
        RecomputeJumps();
        UpdateStatus();
    }

    /// <summary>Beim Wechsel der Liste: deren gemerkte Sortierung wiederherstellen.</summary>
    private void RestoreSortForCurrentView()
    {
        foreach (var c in TrackGrid.Columns) c.SortDirection = null;
        if (_currentSource != null && _sortByView.TryGetValue(_currentSource, out var s))
            ApplySort(s.Path, s.Direction);
    }

    private void TrackGrid_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.OriginalSource is TextBox) return; // gerade in einer Zelle am Schreiben

        if (e.Key == Key.Delete && CurrentEditablePlaylist != null)
        {
            RemoveSelectedFromPlaylist();
            e.Handled = true;
        }
        else if (Keyboard.Modifiers == ModifierKeys.Alt && (e.SystemKey == Key.Up || e.SystemKey == Key.Down) && CurrentEditablePlaylist != null)
        {
            MoveSelected(e.SystemKey == Key.Up ? -1 : +1);
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Control && TrackGrid.SelectedItem is TrackRow r)
        {
            PlayFromRow(r);
            e.Handled = true;
        }
    }

    private static void ShowInExplorer(Track t)
    {
        try
        {
            if (File.Exists(t.FilePath))
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{t.FilePath}\"") { UseShellExecute = true });
        }
        catch (Exception ex) { App.Log(ex); }
    }

    // =====================================================================
    // BPM-Sprünge: zu große Tempowechsel von Titel zu Titel markieren
    // =====================================================================

    /// <summary>
    /// Rechnet in der eigenen Playlist für jeden Titel den BPM-Sprung zum vorherigen Titel aus
    /// (in deiner Set-Reihenfolge). Sprünge über dem Grenzwert (Standard 5) werden rot markiert.
    /// </summary>
    private int RecomputeJumps()
    {
        bool isPlaylist = _currentSource is OwnItem { IsFolder: false };
        JumpColumn.Visibility = isPlaylist ? Visibility.Visible : Visibility.Collapsed;
        KeyStepColumn.Visibility = JumpColumn.Visibility;
        EnergyJumpColumn.Visibility = JumpColumn.Visibility;
        if (!isPlaylist) return 0;

        // Bei Spalten-Sortierung stehen die Titel nicht in Set-Reihenfolge → keine Übergänge anzeigen
        bool sorted = TrackGrid.Columns.Any(c => c.SortDirection != null);
        JumpColumn.Header = sorted ? "Δ BPM (–)" : "Δ BPM";
        KeyStepColumn.Header = sorted ? "Key-Übergang (–)" : "Key-Übergang";
        EnergyJumpColumn.Header = sorted ? "Δ Energy (–)" : "Δ Energy";
        int keyMismatches = 0;
        int bigEnergy = 0;
        int maxEnergy = Math.Max(1, _data.MaxEnergyJump);

        int max = Math.Max(1, _data.MaxBpmJump);
        int big = 0;
        Track? previous = null;
        for (int i = 0; i < _rows.Count; i++)
        {
            var row = _rows[i];
            var t = row.Track;
            // ---- Key-Übergang (Camelot) ----
            if (sorted)
                row.SetKeyStep("", false, false, "Übergänge werden nur in deiner Set-Reihenfolge angezeigt (Klick auf #).");
            else if (i == 0)
                row.SetKeyStep("Start", false, false, t.Key.Length > 0 ? $"Erster Titel im Set ({t.Key})" : "Erster Titel im Set");
            else
            {
                var prevKey = previous?.Key ?? "";
                var check = CamelotRules.Check(prevKey, t.Key);
                if (check is { } c)
                {
                    var step = $"{prevKey.ToUpperInvariant()}→{t.Key.ToUpperInvariant()}";
                    if (!c.Fits) keyMismatches++;
                    row.SetKeyStep((c.Fits ? "✓ " : "✗ ") + step, c.Fits, !c.Fits, $"{prevKey} → {t.Key}: {c.Why}");
                }
                else
                {
                    row.SetKeyStep("?", false, false, "Key fehlt bei diesem oder dem vorherigen Titel (oder ist kein Camelot-Key).");
                }
            }

            // ---- Energy-Sprung ----
            if (sorted)
                row.SetEnergyJump("", false, "Sprünge werden nur in deiner Set-Reihenfolge angezeigt (Klick auf #).");
            else if (i == 0)
                row.SetEnergyJump("Start", false, "Erster Titel im Set");
            else if (previous?.Energy is int ea && t.Energy is int eb)
            {
                int d = eb - ea;
                bool isBig = Math.Abs(d) > maxEnergy;
                if (isBig) bigEnergy++;
                var text = d == 0 ? "±0" : d > 0 ? $"+{d}" : $"−{-d}";
                var direction = d > 0 ? "steigt" : d < 0 ? "fällt" : "bleibt gleich";
                row.SetEnergyJump(text, isBig,
                    isBig ? $"Energy {direction} von {ea} auf {eb} ({text}) – mehr als {maxEnergy} Stufen, der Übergang kann holprig wirken."
                          : $"Energy {direction} von {ea} auf {eb} ({text}) – passt.");
            }
            else
                row.SetEnergyJump("?", false, "Energy fehlt bei diesem oder dem vorherigen Titel.");

            // ---- BPM-Sprung ----
            if (sorted)
                row.SetJump("", false, "Sprünge werden nur in deiner Set-Reihenfolge angezeigt (Klick auf #).");
            else if (i == 0)
                row.SetJump("Start", false, "Erster Titel im Set");
            else if (previous?.Bpm is int a && t.Bpm is int b)
            {
                int d = b - a;
                bool isBig = Math.Abs(d) > max;
                if (isBig) big++;
                var text = d == 0 ? "±0" : d > 0 ? $"+{d}" : $"−{-d}";
                row.SetJump(text, isBig,
                    isBig ? $"BPM-Sprung von {a} auf {b} ({text}) – mehr als {max} BPM, der Übergang kann holprig werden."
                          : $"BPM-Sprung von {a} auf {b} ({text}) – passt.");
            }
            else
                row.SetJump("?", false, "BPM fehlt bei diesem oder dem vorherigen Titel.");
            previous = t;
        }

        if (sorted || _rows.Count < 2)
        {
            SetEnergyJumpText.Text = "";
        }
        else if (bigEnergy > 0)
        {
            SetEnergyJumpText.Text = bigEnergy == 1 ? $"⚠ 1 Energy-Sprung über {maxEnergy}" : $"⚠ {bigEnergy} Energy-Sprünge über {maxEnergy}";
            SetEnergyJumpText.SetResourceReference(TextBlock.ForegroundProperty, "JumpText");
        }
        else
        {
            SetEnergyJumpText.Text = $"✓ keine Energy-Sprünge über {maxEnergy}";
            SetEnergyJumpText.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
        }

        if (sorted || _rows.Count < 2)
        {
            SetKeyText.Text = "";
        }
        else if (keyMismatches > 0)
        {
            SetKeyText.Text = keyMismatches == 1 ? "⚠ 1 Key passt nicht" : $"⚠ {keyMismatches} Keys passen nicht";
            SetKeyText.SetResourceReference(TextBlock.ForegroundProperty, "JumpText");
        }
        else
        {
            SetKeyText.Text = "✓ alle Keys passen";
            SetKeyText.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
        }

        if (sorted)
        {
            SetJumpText.Text = "";
        }
        else if (big > 0)
        {
            SetJumpText.Text = big == 1 ? $"⚠ 1 BPM-Sprung über {max}" : $"⚠ {big} BPM-Sprünge über {max}";
            SetJumpText.SetResourceReference(TextBlock.ForegroundProperty, "JumpText");
        }
        else
        {
            SetJumpText.Text = _rows.Count > 1 ? $"✓ keine BPM-Sprünge über {max}" : "";
            SetJumpText.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
        }
        return big;
    }

    // =====================================================================
    // Set-Planung: Wie viel ist drin, wie viel fehlt noch? (z. B. 2 Std + 1 Std Puffer)
    // =====================================================================

    // Die Playlist, zu der die Eingabefelder "Set" und "Puffer" gerade gehören
    private OwnItem? _setPlanFor;

    private void UpdateSetPlan()
    {
        var pl = _currentSource is OwnItem { IsFolder: false } p ? p : null;

        if (!ReferenceEquals(_setPlanFor, pl))
        {
            CommitSetPlan();          // noch nicht übernommene Eingabe gehört zur vorigen Playlist
            _setPlanFor = pl;
            if (pl != null)
            {
                SetTargetBox.Text = FormatHours(pl.SetMinutes);
                SetBufferBox.Text = FormatHours(pl.BufferMinutes);
            }
        }

        if (pl == null)
        {
            SetPlanPanel.Visibility = Visibility.Collapsed;
            RecomputeJumps();
            return;
        }
        SetPlanPanel.Visibility = Visibility.Visible;
        RecomputeJumps();

        var tracks = pl.Entries.Select(ResolveEntry).ToList();
        long played = 0;
        for (int i = 0; i < tracks.Count; i++)
            played += tracks[i].TotalTimeMs > 0 ? tracks[i].TotalTimeMs : pl.Entries[i].TotalTimeMs;

        long setMs = pl.SetMinutes * 60_000L;
        long bufferMs = pl.BufferMinutes * 60_000L;
        long totalMs = setMs + bufferMs;
        double avg = AverageTrackMs(tracks);

        bool editable = IsEditable(pl);
        SetTargetBox.IsEnabled = editable;
        SetBufferBox.IsEnabled = editable;

        SetCountText.Text = tracks.Count == 1 ? "1 Titel" : $"{tracks.Count} Titel";
        SetPlayedText.Text = FormatHm(played);
        SetOfText.Text = pl.BufferMinutes > 0
            ? $"von {FormatHm(setMs)} Set  + {FormatHm(bufferMs)} Puffer  =  {FormatHm(totalMs)}"
            : $"von {FormatHm(setMs)} Set";

        // Balken: Set | Mindest-Puffer | restlicher Puffer
        long minBufMs = Math.Min(MinBufferMinutes * 60_000L, bufferMs);
        long restBufMs = bufferMs - minBufMs;
        long minTotalMs = setMs + minBufMs;
        SetColumns(setMs, minBufMs, restBufMs);
        MinBufferMarker.Visibility = restBufMs > 0 ? Visibility.Visible : Visibility.Collapsed;
        SetEndLabel.Text = $"Set-Ende {FormatHm(setMs)}";
        MinBufferLabel.Text = restBufMs > 0 ? $"mind. {FormatHm(minTotalMs)}" : "";
        FullBufferLabel.Text = FormatHm(totalMs);

        long cap = Math.Max(totalMs, 1);
        FillCol.Width = new GridLength(Math.Min(played, cap), GridUnitType.Star);
        EmptyCol.Width = new GridLength(Math.Max(cap - played, 0), GridUnitType.Star);

        string Songs(long ms) => avg > 0 ? $"≈ {Math.Max(1, (int)Math.Ceiling(ms / avg))} Titel" : "";
        string Rest(long target) => $"{FormatHm(target - played)} {Songs(target - played)}";

        string key;
        if (played < setMs)
        {
            // Stufe 1: Set noch nicht voll
            key = "AccentBrush";
            SetRemainingText.Text = $"Bis zum Set-Ende noch {Rest(setMs)}" +
                                    (restBufMs > 0 ? $"   ·   bis Mindest-Puffer {Rest(minTotalMs)}" : "") +
                                    $"   ·   bis voller Puffer {Rest(totalMs)}";
            SetRemainingText.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
        }
        else if (played < minTotalMs)
        {
            // Stufe 2: Set voll, aber Mindest-Puffer (30 Min) fehlt noch
            key = "OrangeBrush";
            SetRemainingText.Text = $"Set erreicht – Mindest-Puffer fehlt noch {Rest(minTotalMs)}" +
                                    (restBufMs > 0 ? $"   ·   bis voller Puffer {Rest(totalMs)}" : "");
            SetRemainingText.SetResourceReference(TextBlock.ForegroundProperty, "OrangeBrush");
        }
        else if (played < totalMs)
        {
            // Stufe 3: Mindest-Puffer da, voller Puffer noch nicht
            key = "FolderBrush";
            SetRemainingText.Text = $"✓ Mindest-Puffer erreicht.   Bis zum vollen Puffer noch {Rest(totalMs)}";
            SetRemainingText.SetResourceReference(TextBlock.ForegroundProperty, "FolderBrush");
        }
        else
        {
            // Fertig
            key = "AccentBrush";
            SetRemainingText.Text = played == totalMs
                ? "✓ Set und Puffer sind voll."
                : $"✓ Set und Puffer sind voll  (+{FormatHm(played - totalMs)} darüber).";
            SetRemainingText.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
        }
        SetFill.SetResourceReference(Border.BackgroundProperty, key);
        SetAverageText.Text = avg > 0 ? $"Ø Titellänge {Track.FormatDuration((long)avg)}" : "";
    }

    /// <summary>Mindest-Puffer: mindestens 30 Minuten (z. B. falls du früher anfängst).</summary>
    private const int MinBufferMinutes = 30;

    private void SetColumns(long setMs, long minBufMs, long restBufMs)
    {
        GridLength Star(long v) => new(Math.Max(v, 0), GridUnitType.Star);
        SetZoneCol.Width = MarkerSetCol.Width = LabelSetCol.Width = Star(Math.Max(setMs, 1));
        MinBufferZoneCol.Width = MarkerMinCol.Width = LabelMinCol.Width = Star(minBufMs);
        RestBufferZoneCol.Width = MarkerRestCol.Width = LabelRestCol.Width = Star(restBufMs);
    }

    /// <summary>Durchschnittliche Titellänge: aus der Playlist, sonst aus der ganzen Bibliothek.</summary>
    private double AverageTrackMs(List<Track> tracks)
    {
        var own = tracks.Where(t => t.TotalTimeMs > 0).ToList();
        if (own.Count >= 3) return own.Average(t => (double)t.TotalTimeMs);
        var all = _library?.AllTracks.Where(t => t.TotalTimeMs > 0).ToList();
        if (all is { Count: > 0 }) return all.Average(t => (double)t.TotalTimeMs);
        return own.Count > 0 ? own.Average(t => (double)t.TotalTimeMs) : 4.5 * 60_000;
    }

    private void SetPlanBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) CommitSetPlan();
    }

    private void SetPlanBox_LostFocus(object sender, RoutedEventArgs e) => CommitSetPlan();

    private void CommitSetPlan()
    {
        var pl = _setPlanFor;
        if (pl == null || !IsEditable(pl) || !ContainsItem(_data.Items, pl)) return;
        int set = ParseHours(SetTargetBox.Text) is int a ? Math.Clamp(a, 5, 24 * 60) : pl.SetMinutes;
        int buffer = ParseHours(SetBufferBox.Text) is int b ? Math.Clamp(b, MinBufferMinutes, 12 * 60) : pl.BufferMinutes;
        SetTargetBox.Text = FormatHours(set);
        SetBufferBox.Text = FormatHours(buffer);
        if (set == pl.SetMinutes && buffer == pl.BufferMinutes) return;
        pl.SetMinutes = set;
        pl.BufferMinutes = buffer;
        Save();
        if (ReferenceEquals(_currentSource, pl)) UpdateSetPlan();
    }

    /// <summary>"2" → 120, "2,5" → 150, "2:30" → 150, "0:45" → 45 (Minuten)</summary>
    private static int? ParseHours(string text)
    {
        var t = text.Trim().Replace(" ", "").Replace("h", "", StringComparison.OrdinalIgnoreCase);
        if (t.Length == 0) return null;
        if (t.Contains(':'))
        {
            var parts = t.Split(':');
            if (parts.Length == 2 && int.TryParse(parts[0], out var h) && int.TryParse(parts[1], out var m) && h >= 0 && m is >= 0 and < 60)
                return h * 60 + m;
            return null;
        }
        if (double.TryParse(t.Replace(',', '.'), System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var hours) && hours >= 0)
            return (int)Math.Round(hours * 60);
        return null;
    }

    private static string FormatHours(int minutes) => minutes % 60 == 0 ? (minutes / 60).ToString() : $"{minutes / 60}:{minutes % 60:00}";

    private static string FormatHm(long ms)
    {
        var minutes = (long)Math.Round(ms / 60_000.0);
        return $"{minutes / 60}:{minutes % 60:00} h";
    }

    // =====================================================================
    // Playlists einladen (.m3u8 / .m3u)
    // =====================================================================

    private void ImportPlaylists_Click(object sender, RoutedEventArgs e) => ImportPlaylists();

    private void ImportPlaylists()
    {
        var (target, folder) = NewItemTarget();
        if (folder != null && !IsEditable(folder))
        {
            MessageBox.Show(this, $"Der Ordner „{folder.Name}“ ist abgeschlossen. Gib ihn zuerst frei oder wähle einen anderen Ort.",
                "Abgeschlossen", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var dlg = new OpenFileDialog
        {
            Title = folder == null ? "Playlists einladen" : $"Playlists in „{folder.Name}“ einladen",
            Filter = "Playlists (*.m3u8;*.m3u)|*.m3u8;*.m3u|Alle Dateien (*.*)|*.*",
            Multiselect = true,
            CheckFileExists = true,
            InitialDirectory = DefaultExportFolder(),
        };
        if (dlg.ShowDialog(this) != true) return;

        OwnItem? last = null;
        var report = new List<string>();
        foreach (var file in dlg.FileNames)
        {
            try
            {
                var items = M3uImporter.Read(file);
                var name = UniqueName(target, Path.GetFileNameWithoutExtension(file));
                var pl = new OwnItem { Name = name, IsFolder = false };
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                int fromITunes = 0, notInITunes = 0, missingFiles = 0, duplicates = 0;

                foreach (var it in items)
                {
                    Track? t = null;
                    if (_library != null && it.FilePath.Length > 0) _library.TracksByPath.TryGetValue(it.FilePath, out t);

                    var identity = t?.PersistentId is { Length: > 0 } pid ? pid : it.FilePath;
                    if (!seen.Add(identity)) { duplicates++; continue; }

                    if (t != null)
                    {
                        fromITunes++;
                        pl.Entries.Add(new PlaylistEntry
                        {
                            PersistentId = t.PersistentId, Artist = t.Artist, Title = t.Title, FilePath = t.FilePath, TotalTimeMs = t.TotalTimeMs,
                        });
                    }
                    else
                    {
                        notInITunes++;
                        pl.Entries.Add(new PlaylistEntry
                        {
                            PersistentId = "", Artist = it.Artist, Title = it.Title, FilePath = it.FilePath, TotalTimeMs = it.DurationMs,
                        });
                    }
                    if (!File.Exists(it.FilePath)) missingFiles++;
                }

                target.Add(pl);
                last = pl;
                var line = $"„{name}“: {pl.Entries.Count} Titel";
                var details = new List<string>();
                if (_library != null) details.Add($"{fromITunes} in iTunes erkannt");
                if (_library != null && notInITunes > 0) details.Add($"{notInITunes} nicht in iTunes (Tags aus der Datei)");
                if (missingFiles > 0) details.Add($"{missingFiles} Datei(en) nicht gefunden");
                if (duplicates > 0) details.Add($"{duplicates} doppelte übersprungen");
                if (details.Count > 0) line += " – " + string.Join(", ", details);
                report.Add(line);
            }
            catch (Exception ex)
            {
                App.Log(ex);
                report.Add($"„{Path.GetFileName(file)}“: konnte nicht gelesen werden ({ex.Message})");
            }
        }

        if (folder != null) folder.IsExpanded = true;
        Save();
        UpdateOwnEmptyHint();
        _data.LastExportFolder = Path.GetDirectoryName(dlg.FileNames[0]);
        if (last != null) last.IsSelected = true;

        ShowMessage(report.Count == 1 ? report[0] : $"{report.Count} Playlists eingeladen.");
        MessageBox.Show(this, "Eingeladen:\n\n" + string.Join("\n", report) +
                              "\n\nDie Original-Dateien und deine Musik bleiben unverändert.",
            "Playlists einladen", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private static string UniqueName(IEnumerable<OwnItem> siblings, string name)
    {
        var names = new HashSet<string>(siblings.Select(s => s.Name), StringComparer.CurrentCultureIgnoreCase);
        if (!names.Contains(name)) return name;
        for (int i = 2; ; i++)
            if (!names.Contains($"{name} ({i})")) return $"{name} ({i})";
    }

    // =====================================================================
    // Export als .m3u8 (für den eigenen DJ-Player oder Rekordbox)
    // =====================================================================

    /// <summary>Knopf „Exportieren …“: M3U8 (für DJ-Player/Rekordbox) oder CSV-Tabelle (zum Auswerten).</summary>
    private void Export_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu { PlacementTarget = ExportButton, Placement = PlacementMode.Bottom };
        switch (_currentSource)
        {
            case OwnItem { IsFolder: false } pl:
                menu.Items.Add(MakeItem("Als M3U8-Playlist (DJ-Player, Rekordbox) …", () => ExportPlaylist(pl), pl.Entries.Count > 0, "\uEDE1"));
                break;
            case OwnItem { IsFolder: true } folder:
                menu.Items.Add(MakeItem("Ordner als M3U8-Playlists (DJ-Player, Rekordbox) …", () => ExportFolder(folder), AllPlaylists(folder.Children).Any(), "\uEDE1"));
                break;
            default:
                menu.Items.Add(MakeItem("Als M3U8-Playlist (DJ-Player, Rekordbox) …", ExportCurrentM3u8, _rows.Count > 0, "\uEDE1"));
                break;
        }
        menu.Items.Add(MakeItem("Als CSV-Tabelle (Excel & Co.) …", ExportCurrentCsv, _rows.Count > 0, "\uE9F9"));
        menu.IsOpen = true;
    }

    /// <summary>Angezeigte Liste (iTunes-Playlist, Ordner auf dem PC …) als M3U8 – in der ursprünglichen Reihenfolge.</summary>
    private void ExportCurrentM3u8()
    {
        var tracks = _rows.OrderBy(r => r.Nr).Select(r => r.Track).ToList();
        if (tracks.Count == 0) return;
        var name = string.IsNullOrWhiteSpace(ViewTitle.Text) ? "Playlist" : ViewTitle.Text;
        var dlg = new SaveFileDialog
        {
            Title = $"„{name}“ als M3U8 speichern",
            Filter = "M3U8-Playlist (*.m3u8)|*.m3u8",
            DefaultExt = ".m3u8",
            AddExtension = true,
            OverwritePrompt = true,
            FileName = M3uExporter.SafeFileName(name) + ".m3u8",
            InitialDirectory = DefaultExportFolder(),
        };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            var result = M3uExporter.Write(dlg.FileName, name, tracks);
            _data.LastExportFolder = Path.GetDirectoryName(dlg.FileName);
            Save();
            ReportExport($"„{name}“ exportiert: {result.Written} Titel", result.Missing, dlg.FileName);
        }
        catch (Exception ex)
        {
            App.Log(ex);
            MessageBox.Show(this, "Export hat nicht geklappt:\n" + ex.Message, "Export", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private string DefaultExportFolder()
        => !string.IsNullOrEmpty(_data.LastExportFolder) && Directory.Exists(_data.LastExportFolder)
            ? _data.LastExportFolder
            : Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);

    private void ExportPlaylist(OwnItem pl)
    {
        if (pl.Entries.Count == 0) return;
        var dlg = new SaveFileDialog
        {
            Title = $"„{pl.Name}“ als M3U8 speichern",
            Filter = "M3U8-Playlist (*.m3u8)|*.m3u8",
            DefaultExt = ".m3u8",
            AddExtension = true,
            OverwritePrompt = true,
            FileName = M3uExporter.SafeFileName(pl.Name) + ".m3u8",
            InitialDirectory = DefaultExportFolder(),
        };
        if (dlg.ShowDialog(this) != true) return;

        try
        {
            // Reihenfolge = deine Set-Reihenfolge (nicht die Spalten-Sortierung)
            var result = M3uExporter.Write(dlg.FileName, pl.Name, pl.Entries.Select(ResolveEntry));
            _data.LastExportFolder = Path.GetDirectoryName(dlg.FileName);
            Save();
            ReportExport($"„{pl.Name}“ exportiert: {result.Written} Titel", result.Missing, dlg.FileName);
        }
        catch (Exception ex)
        {
            App.Log(ex);
            MessageBox.Show(this, "Export hat nicht geklappt:\n" + ex.Message, "Export", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    /// <summary>Exportiert alle Playlists eines Ordners; Unterordner werden als Unterordner angelegt.</summary>
    private void ExportFolder(OwnItem folder)
    {
        var dlg = new OpenFolderDialog
        {
            Title = $"Zielordner für „{folder.Name}“ wählen (darin wird ein Ordner „{folder.Name}“ angelegt)",
            InitialDirectory = DefaultExportFolder(),
        };
        if (dlg.ShowDialog(this) != true) return;

        try
        {
            var root = Path.Combine(dlg.FolderName, M3uExporter.SafeFileName(folder.Name));
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int files = 0, tracks = 0, missing = 0;

            void ExportLevel(OwnItem f, string dir)
            {
                foreach (var child in f.Children)
                {
                    if (child.IsFolder)
                    {
                        ExportLevel(child, Path.Combine(dir, M3uExporter.SafeFileName(child.Name)));
                    }
                    else if (child.Entries.Count > 0)
                    {
                        var path = M3uExporter.UniquePath(dir, M3uExporter.SafeFileName(child.Name), ".m3u8", used);
                        var r = M3uExporter.Write(path, child.Name, child.Entries.Select(ResolveEntry));
                        files++; tracks += r.Written; missing += r.Missing;
                    }
                }
            }

            ExportLevel(folder, root);
            _data.LastExportFolder = dlg.FolderName;
            Save();
            ReportExport($"„{folder.Name}“ exportiert: {files} Playlists mit {tracks} Titeln", missing, root);
        }
        catch (Exception ex)
        {
            App.Log(ex);
            MessageBox.Show(this, "Export hat nicht geklappt:\n" + ex.Message, "Export", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void ReportExport(string summary, int missing, string location)
    {
        ShowMessage(summary + (missing > 0 ? $" · {missing} Datei(en) nicht gefunden" : ""));
        var text = summary + ".\n\nGespeichert unter:\n" + location;
        if (missing > 0)
            text += $"\n\nAchtung: {missing} Musikdatei(en) wurden auf diesem PC nicht gefunden. " +
                    "Sie stehen trotzdem in der Playlist, der DJ-Player findet sie aber evtl. nicht.";
        MessageBox.Show(this, text, "Export als M3U8", MessageBoxButton.OK,
            missing > 0 ? MessageBoxImage.Warning : MessageBoxImage.Information);
    }

    // =====================================================================
    // Player
    // =====================================================================

    private void TrackGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        var row = FindParent<DataGridRow>(e.OriginalSource as DependencyObject);
        if (row?.Item is not TrackRow r) return;
        TrackGrid.CancelEdit();
        PlayFromRow(r);
        e.Handled = true;
    }

    /// <summary>Spielt ab dem Titel; die Warteschlange ist die aktuell angezeigte Liste (mit Sortierung/Filter).</summary>
    private void PlayFromRow(TrackRow row)
    {
        var visible = _view?.Cast<TrackRow>().ToList() ?? _rows.ToList();
        int index = visible.IndexOf(row);
        if (index < 0) { visible = new List<TrackRow> { row }; index = 0; }
        _queue.Start(visible.Select(r => r.Track).ToList(), index);
        PlayCurrent();
    }

    private void PlayList(OwnItem pl, bool shuffle)
    {
        var tracks = pl.Entries.Select(ResolveEntry).ToList();
        if (tracks.Count == 0) return;
        ShuffleToggle.IsChecked = shuffle;
        _queue.Start(tracks, shuffle ? Random.Shared.Next(tracks.Count) : 0);
        PlayCurrent();
    }

    /// <summary>Spielt den aktuellen Titel der Warteschlange. Fehlende/defekte Dateien werden übersprungen.</summary>
    private void PlayCurrent()
    {
        int skipped = 0;
        while (true)
        {
            var t = _queue.Current;
            if (t == null)
            {
                StopPlayback(skipped > 0 ? $"{skipped} Titel konnten nicht abgespielt werden (Datei fehlt oder ist defekt)." : "Ende der Liste.");
                return;
            }

            try
            {
                _player.Play(t.FilePath);
                SetPlaying(t);
                if (skipped > 0) ShowMessage($"{skipped} Titel übersprungen (Datei fehlt oder ist defekt).");
                if (_player.Notice != null) ShowMessage(_player.Notice);
                return;
            }
            catch (Exception ex)
            {
                App.Log(ex);
                skipped++;
                ShowMessage($"„{t.Title}“ kann nicht abgespielt werden: " +
                            (ex is FileNotFoundException ? "Datei nicht gefunden." : ex.Message));
                if (_queue.MoveNext() == null)
                {
                    StopPlayback(null);
                    return;
                }
            }
        }
    }

    private void SetPlaying(Track? t)
    {
        if (_playingTrack != null) _playingTrack.IsPlaying = false;
        _playingTrack = t;
        if (t != null)
        {
            t.IsPlaying = true;
            NowTitle.Text = string.IsNullOrEmpty(t.Artist) ? t.Title : $"{t.Title}  –  {t.Artist}";
            var meta = new List<string>();
            if (t.Bpm != null) meta.Add($"{t.Bpm} BPM");
            if (t.Key.Length > 0) meta.Add(t.Key);
            if (t.Energy != null) meta.Add($"Energy {t.Energy}");
            NowMeta.Text = string.Join("  ·  ", meta);
            _timer.Start();
        }
        else
        {
            NowTitle.Text = "Doppelklick auf einen Titel spielt ihn ab";
            NowMeta.Text = "";
            _timer.Stop();
        }
        UpdatePlayButton();
        UpdatePlayerProgress();
    }

    private void StopPlayback(string? message)
    {
        _player.Close();
        SetPlaying(null);
        if (message != null) ShowMessage(message);
    }

    private void PlayNext(bool auto)
    {
        if (_queue.MoveNext() == null)
        {
            StopPlayback(auto ? "Ende der Liste." : null);
            return;
        }
        PlayCurrent();
    }

    private void PlayPause_Click(object sender, RoutedEventArgs e) => TogglePlayPause();

    private void TogglePlayPause()
    {
        if (_player.IsPlaying) _player.Pause();
        else if (_player.IsPaused) _player.Resume();
        else if (TrackGrid.SelectedItem is TrackRow sel) PlayFromRow(sel);
        else if (_view?.Cast<TrackRow>().FirstOrDefault() is TrackRow first) PlayFromRow(first);
        UpdatePlayButton();
    }

    private void Next_Click(object sender, RoutedEventArgs e)
    {
        if (_playingTrack == null) return;
        PlayNext(auto: false);
    }

    private void Prev_Click(object sender, RoutedEventArgs e)
    {
        if (_playingTrack == null) return;
        if (_player.Position > TimeSpan.FromSeconds(3))
        {
            _player.Position = TimeSpan.Zero; // erst an den Anfang des Titels
            return;
        }
        _queue.MovePrevious();
        PlayCurrent();
    }

    private void Shuffle_Changed(object sender, RoutedEventArgs e)
    {
        bool on = ShuffleToggle.IsChecked == true;
        _queue.SetShuffle(on);
        if (_initializing) return;
        _data.Shuffle = on;
        Save();
    }

    private void UpdatePlayButton()
        => PlayButton.Content = _player.IsPlaying ? "\uE769" : "\uE768";

    private void UpdatePlayerProgress()
    {
        var pos = _player.Position;
        var dur = _player.Duration;
        ElapsedText.Text = Track.FormatDuration((long)pos.TotalMilliseconds);
        TotalText.Text = Track.FormatDuration((long)dur.TotalMilliseconds);
        if (_seekDragging) return;
        _updatingSeek = true;
        SeekSlider.Maximum = Math.Max(1, dur.TotalSeconds);
        SeekSlider.Value = Math.Min(pos.TotalSeconds, SeekSlider.Maximum);
        _updatingSeek = false;
        UpdatePlayButton();
    }

    private void Seek_DragStarted(object sender, DragStartedEventArgs e) => _seekDragging = true;

    private void Seek_DragCompleted(object sender, DragCompletedEventArgs e)
    {
        _seekDragging = false;
        _player.Position = TimeSpan.FromSeconds(SeekSlider.Value);
    }

    private void Seek_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_updatingSeek || _seekDragging || !_player.IsLoaded) return;
        _player.Position = TimeSpan.FromSeconds(e.NewValue); // Klick auf die Leiste
    }

    private void Volume_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        _player.Volume = (float)e.NewValue;
        if (!_initializing) _data.Volume = e.NewValue;
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.Control)
        {
            switch (e.Key)
            {
                case Key.OemPlus or Key.Add: ApplyZoom(_data.Zoom + 0.1); e.Handled = true; return;
                case Key.OemMinus or Key.Subtract: ApplyZoom(_data.Zoom - 0.1); e.Handled = true; return;
                case Key.D0 or Key.NumPad0: ApplyZoom(1.0); e.Handled = true; return;
                case Key.F: SearchBox.Focus(); SearchBox.SelectAll(); e.Handled = true; return;
                case Key.K: ToggleWheel(); e.Handled = true; return;
            }
        }

        if (e.Key == Key.F1)
        {
            HelpWindow.Show(this);
            e.Handled = true;
            return;
        }

        // Leertaste = Play/Pause, außer beim Schreiben in einem Textfeld
        if (e.Key == Key.Space && Keyboard.FocusedElement is not TextBox)
        {
            TogglePlayPause();
            e.Handled = true;
        }
    }

    // =====================================================================
    // Camelot-Rad (Bild): klein in der Leiste, groß im selben Fenster
    // =====================================================================

    private DateTime _wheelClosedAt;

    private void WheelButton_Click(object sender, RoutedEventArgs e) => ToggleWheel();

    private void ToggleWheel()
    {
        // Der Klick, der das Bild geschlossen hat, soll es nicht gleich wieder öffnen
        if (WheelPopup.IsOpen || (DateTime.Now - _wheelClosedAt).TotalMilliseconds < 250)
        {
            WheelPopup.IsOpen = false;
            return;
        }
        // Größe passend zum Fenster (14-Zoll-Laptop oder großer Monitor)
        var size = Math.Clamp(Math.Min(ActualHeight - 260, ActualWidth - 80), 280, 900); // Platz für den Text darunter
        WheelLarge.Width = size;
        WheelLarge.Height = size;
        WheelNotes.Width = size - 20;
        WheelBpmRange.Text = $"{_data.BpmMin} – {_data.BpmMax}"; // immer deine aktuelle Range aus der Leiste
        WheelJumpNote.Text = "BPM-Sprünge von Titel zu Titel klein halten – sonst wird der Übergang holprig. " +
                             $"Faustregel: höchstens {_data.MaxBpmJump} BPM pro Übergang, größere Tempowechsel lieber " +
                             "in kleinen Schritten über mehrere Titel. In deinen Playlists zeigt die Spalte „Δ BPM“ jeden Sprung, zu große in Rot.";
        WheelPopup.IsOpen = true;
    }

    private void WheelPopup_Closed(object? sender, EventArgs e) => _wheelClosedAt = DateTime.Now;

    private void WheelLarge_MouseLeftButtonUp(object sender, MouseButtonEventArgs e) => WheelPopup.IsOpen = false;

    // =====================================================================
    // Fenstergröße und Zoom (14-Zoll-Laptop / 32-Zoll-Monitor)
    // =====================================================================

    private void ApplyWindowPlacement()
    {
        var work = SystemParameters.WorkArea;
        MinWidth = Math.Min(900, work.Width * 0.9);
        MinHeight = Math.Min(500, work.Height * 0.8);

        if (_data.WindowLeft is double l && _data.WindowTop is double t &&
            _data.WindowWidth is double w && _data.WindowHeight is double h &&
            IsVisibleOnAnyScreen(new Rect(l, t, w, h)))
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = l; Top = t; Width = w; Height = h;
        }
        else
        {
            // Erster Start: so groß wie sinnvoll, aber nie größer als der Bildschirm
            Width = Math.Min(1500, work.Width * 0.94);
            Height = Math.Min(900, work.Height * 0.92);
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }
        if (_data.WindowMaximized) WindowState = WindowState.Maximized;
    }

    private static bool IsVisibleOnAnyScreen(Rect r)
    {
        var screen = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
                              SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
        var visible = Rect.Intersect(screen, r);
        return !visible.IsEmpty && visible.Width > 200 && visible.Height > 150;
    }

    private void RememberWindowPlacement()
    {
        var bounds = WindowState == WindowState.Normal ? new Rect(Left, Top, Width, Height) : RestoreBounds;
        if (bounds.IsEmpty) return;
        _data.WindowLeft = bounds.Left;
        _data.WindowTop = bounds.Top;
        _data.WindowWidth = bounds.Width;
        _data.WindowHeight = bounds.Height;
        _data.WindowMaximized = WindowState == WindowState.Maximized;
    }

    private void ApplyZoom(double zoom, bool announce = true)
    {
        zoom = Math.Round(Math.Clamp(zoom, 0.8, 1.8), 2);
        _data.Zoom = zoom;
        ZoomTransform.ScaleX = zoom;
        ZoomTransform.ScaleY = zoom;
        if (announce)
        {
            ShowMessage($"Zoom {zoom * 100:0} %   (Strg + Plus / Strg + Minus / Strg + 0)");
            Save();
        }
    }

    private void Window_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (Keyboard.Modifiers != ModifierKeys.Control) return;
        ApplyZoom(_data.Zoom + (e.Delta > 0 ? 0.1 : -0.1));
        e.Handled = true;
    }

    // =====================================================================
    // Kleine Helfer
    // =====================================================================

    private const string NoteGlyph = "\u266B";   // ♫ Musiknote = Playlist
    private const string FolderGlyph = "\uE8B7"; // Ordner

    private static MenuItem MakeItem(string header, Action? action, bool enabled = true, string? glyph = null)
    {
        var mi = new MenuItem { Header = header, IsEnabled = enabled };
        if (glyph != null)
        {
            var icon = new TextBlock
            {
                Text = glyph,
                FontFamily = (FontFamily)Application.Current.FindResource(glyph == NoteGlyph ? "NoteFont" : "IconFont"),
                FontSize = 13,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
            if (glyph == NoteGlyph) icon.Foreground = (Brush)Application.Current.FindResource("NoteBrush");
            if (glyph == FolderGlyph) icon.Foreground = (Brush)Application.Current.FindResource("FolderBrush");
            mi.Icon = icon;
        }
        if (action != null) mi.Click += (_, _) => action();
        return mi;
    }

    private static T? FindParent<T>(DependencyObject? d) where T : DependencyObject
    {
        while (d != null)
        {
            if (d is T t) return t;
            d = d is Visual or System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(d)
                : LogicalTreeHelper.GetParent(d);
        }
        return null;
    }
}
