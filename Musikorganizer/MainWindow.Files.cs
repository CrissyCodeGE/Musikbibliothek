using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Musikorganizer.Models;
using Musikorganizer.Services;
using Musikorganizer.Views;
using Microsoft.Win32;
using Track = Musikorganizer.Models.Track;

namespace Musikorganizer;

/// <summary>
/// Musik ohne iTunes: Ordner-Browser "Dieser PC" (Laufwerke, Ordner, Unterordner, NAS),
/// Musikdateien in Playlists holen (Knopf, Rechtsklick, Ziehen aus dem Explorer).
/// Alles nur lesend – an Ordnern und Musikdateien wird nie etwas verändert.
/// </summary>
public partial class MainWindow
{
    // =====================================================================
    // Seitenleiste: Dieser PC, Netzwerk & Favoriten, iTunes
    // =====================================================================

    private void BuildSourceTree()
    {
        _sources.Clear();
        _sources.Add(_pcNode);
        _sources.Add(_favNode);
        RebuildFavorites();
        if (_itunesRoot != null) _sources.Add(_itunesRoot);
        LibraryTree.ItemsSource = _sources;
        _ = LoadChildrenAsync(_pcNode);
    }

    private void SetITunesRoot(ITunesLibrary lib)
    {
        if (_itunesRoot != null) _sources.Remove(_itunesRoot);
        _itunesRoot = new ITunesPlaylist { Name = "iTunes", IsRoot = true, IsFolder = true, IsExpanded = true };
        foreach (var item in lib.RootItems) _itunesRoot.Children.Add(item);
        _sources.Add(_itunesRoot);
    }

    private void RebuildFavorites()
    {
        _favNode.Children.Clear();
        foreach (var path in _data.FavoriteFolders)
        {
            var kind = path.StartsWith(@"\\") ? FolderKind.Network : FolderKind.Folder;
            _favNode.Children.Add(FolderNode.Lazy(kind, FavoriteName(path), path, favorite: true));
        }
        if (_favNode.Children.Count > 0) _favNode.IsExpanded = true;
    }

    /// <summary>"\\NAS\Musik\House" → "House (NAS)", "D:\DJ\Sets" → "Sets".</summary>
    private static string FavoriteName(string path)
    {
        var trimmed = path.TrimEnd('\\', '/');
        if (trimmed.StartsWith(@"\\"))
        {
            var parts = trimmed.TrimStart('\\').Split('\\', StringSplitOptions.RemoveEmptyEntries);
            return parts.Length switch
            {
                0 => path,
                1 => parts[0],
                _ => $"{parts[^1]} ({parts[0]})",
            };
        }
        var name = Path.GetFileName(trimmed);
        return name.Length > 0 ? name : path;
    }

    private void LibraryTree_Expanded(object sender, RoutedEventArgs e)
    {
        if ((e.OriginalSource as TreeViewItem)?.DataContext is FolderNode node)
            _ = LoadChildrenAsync(node);
    }

    /// <summary>Liest die Unterordner erst beim Aufklappen (schnell, auch bei großen NAS-Freigaben).</summary>
    private async Task LoadChildrenAsync(FolderNode node, bool force = false)
    {
        if (node.Kind is FolderKind.Favorites or FolderKind.Loading) return;
        if ((node.ChildrenLoaded && !force) || node.IsLoadingChildren) return;
        node.IsLoadingChildren = true;
        try
        {
            List<FolderNode> children;
            if (node.Kind == FolderKind.Computer)
                children = await Task.Run(ReadDrives);
            else
            {
                var subs = await Task.Run(() => AudioFiles.SubFolders(node.Path));
                children = subs.Select(s => FolderNode.Lazy(FolderKind.Folder, s.Name, s.Path)).ToList();
            }
            node.Children.Clear();
            foreach (var c in children) node.Children.Add(c);
            node.ChildrenLoaded = true;
        }
        catch (Exception ex)
        {
            App.Log(ex);
            node.Children.Clear();
            ShowMessage($"„{node.Name}“ konnte nicht gelesen werden: {ex.Message}");
        }
        finally
        {
            node.IsLoadingChildren = false;
        }
    }

    /// <summary>Eigene Musik + alle Laufwerke (Festplatten, USB, verbundene Netzlaufwerke/NAS).</summary>
    private static List<FolderNode> ReadDrives()
    {
        var list = new List<FolderNode>();
        try
        {
            var music = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
            if (music.Length > 0 && Directory.Exists(music))
                list.Add(FolderNode.Lazy(FolderKind.MusicFolder, "Musik", music));
        }
        catch { /* egal */ }

        DriveInfo[] drives;
        try { drives = DriveInfo.GetDrives(); }
        catch { return list; }

        foreach (var d in drives)
        {
            try
            {
                if (d.DriveType is DriveType.CDRom or DriveType.Ram or DriveType.NoRootDirectory) continue;
                var kind = d.DriveType switch
                {
                    DriveType.Removable => FolderKind.Removable,
                    DriveType.Network => FolderKind.Network,
                    _ => FolderKind.Drive,
                };
                var letter = d.Name.TrimEnd('\\');
                string label = "";
                // Bei Netzlaufwerken nicht nachfragen – ein ausgeschaltetes NAS würde sonst lange hängen
                if (kind != FolderKind.Network)
                {
                    try { if (d.IsReady) label = d.VolumeLabel; } catch { /* egal */ }
                }
                var name = label.Length > 0
                    ? $"{label} ({letter})"
                    : kind switch
                    {
                        FolderKind.Network => $"Netzlaufwerk ({letter})",
                        FolderKind.Removable => $"USB-Laufwerk ({letter})",
                        _ => $"Lokaler Datenträger ({letter})",
                    };
                list.Add(FolderNode.Lazy(kind, name, d.RootDirectory.FullName));
            }
            catch { /* Laufwerk überspringen */ }
        }
        return list;
    }

    // =====================================================================
    // Ordner anzeigen: Audiodateien mit BPM, Key, Energy …
    // =====================================================================

    private async Task LoadFolderAsync(FolderNode dir, CancellationToken ct)
    {
        UpdateStatus();
        bool finished = false;
        var progress = new Progress<(int Done, int Total)>(p =>
        {
            if (finished || ct.IsCancellationRequested || !ReferenceEquals(_currentSource, dir)) return;
            _loadingText = $"Lese Musikdateien … {p.Done:N0} von {p.Total:N0}";
            UpdateStatus();
        });

        List<FileTrackInfo> infos;
        try
        {
            bool recursive = dir.IncludeSubfolders;
            infos = await Task.Run(() =>
            {
                var files = AudioFiles.FindAudio(dir.Path, recursive, ct);
                return ReadInfos(files, progress, ct);
            }, ct);
        }
        catch (OperationCanceledException)
        {
            return; // anderer Ordner gewählt
        }
        catch (Exception ex)
        {
            App.Log(ex);
            if (!ReferenceEquals(_currentSource, dir)) return;
            finished = true;
            _loadingText = null;
            ShowMessage($"Ordner konnte nicht gelesen werden: {ex.Message}");
            UpdateStatus();
            return;
        }

        finished = true;
        if (ct.IsCancellationRequested || !ReferenceEquals(_currentSource, dir)) return;
        _loadingText = null;

        var rows = new ObservableCollection<TrackRow>();
        int i = 1;
        foreach (var info in infos) rows.Add(new TrackRow(i++, TrackFor(info)));
        BindRows(rows);

        var bpmCount = infos.Count(x => x.Bpm != null);
        ShowMessage(infos.Count == 0
            ? $"Keine Musikdateien in {dir.Path}"
            : $"{infos.Count:N0} Musikdateien in {dir.Path}" +
              (bpmCount < infos.Count ? $" · {infos.Count - bpmCount:N0} ohne BPM (noch nicht mit Mixed In Key analysiert?)" : ""));
    }

    /// <summary>Liest die Tags (aus dem Zwischenspeicher, wenn die Datei unverändert ist). Läuft im Hintergrund.</summary>
    private List<FileTrackInfo> ReadInfos(List<FileInfo> files, IProgress<(int, int)>? progress, CancellationToken ct)
    {
        var list = new List<FileTrackInfo>(files.Count);
        var sw = Stopwatch.StartNew();
        try
        {
            for (int i = 0; i < files.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                list.Add(_tagCache.GetOrRead(files[i]));
                if (sw.ElapsedMilliseconds > 200)
                {
                    progress?.Report((i + 1, files.Count));
                    sw.Restart();
                }
            }
        }
        finally
        {
            _tagCache.SaveIfDirty();
        }
        return list;
    }

    /// <summary>Titel zu einer Datei: liegt sie auch in iTunes, wird der iTunes-Titel genommen.</summary>
    private Track TrackFor(FileTrackInfo info)
    {
        if (_library != null && _library.TracksByPath.TryGetValue(info.Path, out var it)) return it;
        if (_fileTracks.TryGetValue(info.Path, out var known) && ReferenceEquals(known.Info, info)) return known.Track;

        var t = new Track
        {
            PersistentId = "file:" + info.Path,
            Artist = info.Artist,
            Title = info.Title,
            Album = info.Album,
            Genre = info.Genre,
            Year = info.Year,
            TotalTimeMs = info.DurationMs,
            FilePath = info.Path,
            XmlBpm = info.Bpm,
            XmlKey = info.Key,
            XmlEnergy = info.Energy,
            XmlComment = info.Comment,
        };
        t.Bpm = info.Bpm;
        t.Key = info.Key;
        t.Energy = info.Energy;
        t.Comment = info.Comment;
        ApplyOverride(t);
        UpdateRangeFlags(t);
        _fileTracks[info.Path] = (info, t);
        return t;
    }

    private Track? TryGetFileTrack(string path)
    {
        if (_fileTracks.TryGetValue(path, out var known)) return known.Track;
        var info = _tagCache.TryGet(path);
        return info == null ? null : TrackFor(info);
    }

    private static bool IsFileTrack(Track t) => t.PersistentId.StartsWith("file:", StringComparison.Ordinal);

    /// <summary>Doppelte erkennen: iTunes-ID, sonst Dateipfad.</summary>
    private static string Identity(string pid, string path)
        => pid.Length > 0 && !pid.StartsWith("file:", StringComparison.Ordinal) ? pid : "pfad:" + path;

    private static bool SafeFileExists(string path)
    {
        try { return File.Exists(path); } catch { return false; }
    }

    /// <summary>
    /// Playlist enthält Musikdateien, deren Tags noch nie gelesen wurden (z. B. nach einem Import):
    /// im Hintergrund lesen und die Liste danach mit BPM, Key und Energy neu zeigen.
    /// </summary>
    private void ReadMissingTagsLater(object source, IEnumerable<TrackRow> rows)
    {
        var paths = rows
            .Where(r => _placeholderTracks.Contains(r.Track) && !r.Track.IsMissing && r.Track.FilePath.Length > 0)
            .Select(r => r.Track.FilePath)
            .Where(p => _tagReadTried.Add(p))
            .ToList();
        if (paths.Count == 0) return;
        _ = ReadMissingTagsAsync(source, paths);
    }

    private async Task ReadMissingTagsAsync(object source, List<string> paths)
    {
        try
        {
            ShowMessage($"Lese Tags von {paths.Count:N0} Musikdatei(en) …");
            await Task.Run(() => ReadInfos(paths.Select(p => new FileInfo(p)).ToList(), null, CancellationToken.None));
        }
        catch (Exception ex)
        {
            App.Log(ex);
            return;
        }

        // Platzhalter entfernen, damit die gelesenen Angaben verwendet werden
        var set = new HashSet<string>(paths, StringComparer.OrdinalIgnoreCase);
        foreach (var key in _placeholders.Where(kv => set.Contains(kv.Value.FilePath)).Select(kv => kv.Key).ToList())
        {
            _placeholderTracks.Remove(_placeholders[key]);
            _placeholders.Remove(key);
        }
        if (ReferenceEquals(_currentSource, source)) ShowView(source);
        ShowMessage($"Tags von {paths.Count:N0} Musikdatei(en) gelesen.");
    }

    private void SubfoldersCheck_Click(object sender, RoutedEventArgs e)
    {
        if (_currentSource is not FolderNode { IsBrowsable: true } dir) return;
        dir.IncludeSubfolders = SubfoldersCheck.IsChecked == true;
        ShowView(dir);
    }

    // =====================================================================
    // Rechtsklick in der Bibliothek (Ordner)
    // =====================================================================

    private void LibraryTree_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        var tvi = FindParent<TreeViewItem>(e.OriginalSource as DependencyObject);
        if (tvi?.DataContext is FolderNode { Kind: not FolderKind.Loading } or ITunesPlaylist)
        {
            ((ITreeNode)tvi.DataContext).IsSelected = true;
            tvi.Focus();
        }
    }

    private void LibraryTree_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        var menu = LibraryTree.ContextMenu!;
        menu.Items.Clear();
        var tvi = FindParent<TreeViewItem>(e.OriginalSource as DependencyObject);
        if (tvi?.DataContext is ITunesPlaylist ip)
        {
            // iTunes: nur lesen – aber exportieren geht
            void Show() { if (!ReferenceEquals(_currentSource, ip)) ip.IsSelected = true; }
            menu.Items.Add(MakeItem("Als M3U8-Playlist exportieren …", () => { Show(); ExportCurrentM3u8(); }, true, "\uEDE1"));
            menu.Items.Add(MakeItem("Als CSV-Tabelle exportieren …", () => { Show(); ExportCurrentCsv(); }, true, "\uE9F9"));
            return;
        }
        if (tvi?.DataContext is not FolderNode node || node.Kind == FolderKind.Loading)
        {
            e.Handled = true;
            return;
        }

        if (node.Kind == FolderKind.Favorites)
        {
            menu.Items.Add(MakeItem("Netzwerkpfad eingeben …  (z. B. \\\\NAS\\Musik)", AddNetworkFavorite, true, "\uE8CE"));
            menu.Items.Add(MakeItem("Ordner hinzufügen …", AddFolderFavorite, true, FolderGlyph));
            return;
        }
        if (node.Kind == FolderKind.Computer)
        {
            menu.Items.Add(MakeItem("Laufwerke aktualisieren (z. B. USB-Platte eingesteckt)", () => _ = LoadChildrenAsync(node, force: true), true, "\uE72C"));
            return;
        }

        var add = MakeItem("Musik dieses Ordners zu Playlist hinzufügen", null, true, "\uE710");
        int count = AddPlaylistTargets(add.Items, _data.Items, pl => _ = AddPathsToPlaylistAsync(pl, new[] { node.Path }), parentLocked: false);
        if (count == 0) add.Items.Add(MakeItem("(noch keine eigene Playlist)", null, false));
        add.Items.Add(new Separator());
        add.Items.Add(MakeItem("Neue Playlist mit dieser Musik …", () => NewPlaylistFromFolder(node), true, NoteGlyph));
        menu.Items.Add(add);
        menu.Items.Add(new Separator());

        var sub = MakeItem("Mit Unterordnern anzeigen", () =>
        {
            node.IncludeSubfolders = !node.IncludeSubfolders;
            if (ReferenceEquals(_currentSource, node)) ShowView(node); else node.IsSelected = true;
        }, true);
        sub.IsCheckable = true;
        sub.IsChecked = node.IncludeSubfolders;
        menu.Items.Add(sub);

        if (node.IsFavorite)
            menu.Items.Add(MakeItem("Aus Favoriten entfernen", () => RemoveFavorite(node.Path), true, "\uE738"));
        else
            menu.Items.Add(MakeItem("Zu Favoriten hinzufügen", () => AddFavorite(node.Path), !IsFavoritePath(node.Path), "\uE734"));

        menu.Items.Add(MakeItem("Im Explorer öffnen", () => OpenInExplorer(node.Path), true, "\uE838"));
        menu.Items.Add(MakeItem("Aktualisieren", () => RefreshFolder(node), true, "\uE72C"));
    }

    private void RefreshFolder(FolderNode node)
    {
        node.ChildrenLoaded = false;
        if (node.IsExpanded) _ = LoadChildrenAsync(node, force: true);
        else if (node.Children.Count == 0) node.Children.Add(FolderNode.LoadingPlaceholder());
        if (ReferenceEquals(_currentSource, node)) ShowView(node);
    }

    private static void OpenInExplorer(string folder)
    {
        try { Process.Start(new ProcessStartInfo("explorer.exe", $"\"{folder}\"") { UseShellExecute = true }); }
        catch (Exception ex) { App.Log(ex); }
    }

    private void NewPlaylistFromFolder(FolderNode node)
    {
        var pl = CreateItem(false, _data.Items, null, select: false, suggestedName: node.Name);
        if (pl != null) _ = AddPathsToPlaylistAsync(pl, new[] { node.Path });
    }

    // ---------- Favoriten (z. B. NAS ohne Laufwerksbuchstaben) ----------

    private bool IsFavoritePath(string path)
        => _data.FavoriteFolders.Any(f => string.Equals(f.TrimEnd('\\'), path.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase));

    private void AddNetworkFavorite()
    {
        var input = Prompt.Ask(this, "Netzwerkpfad", "Pfad zum Musikordner auf dem NAS, z. B. \\\\NAS\\Musik oder \\\\192.168.1.20\\Musik:", @"\\");
        if (input == null) return;
        var path = input.Trim().Trim('"');
        if (path.Length < 3) return;
        Cursor = Cursors.Wait;
        bool exists;
        try { exists = Directory.Exists(path); } catch { exists = false; }
        finally { Cursor = null; }
        if (!exists && MessageBox.Show(this,
                $"„{path}“ ist gerade nicht erreichbar (NAS aus oder Pfad falsch?).\n\nTrotzdem merken?",
                "Netzwerkpfad", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;
        AddFavorite(path);
    }

    private void AddFolderFavorite()
    {
        var dlg = new OpenFolderDialog { Title = "Musikordner merken", Multiselect = true };
        if (dlg.ShowDialog(this) != true) return;
        foreach (var f in dlg.FolderNames) AddFavorite(f);
    }

    private void AddFavorite(string path)
    {
        if (IsFavoritePath(path)) return;
        _data.FavoriteFolders.Add(path);
        Save();
        RebuildFavorites();
        ShowMessage($"„{FavoriteName(path)}“ gemerkt – zu finden unter „Netzwerk & Favoriten“.");
    }

    private void RemoveFavorite(string path)
    {
        _data.FavoriteFolders.RemoveAll(f => string.Equals(f, path, StringComparison.OrdinalIgnoreCase));
        Save();
        if (_currentSource is FolderNode { IsFavorite: true } cur && string.Equals(cur.Path, path, StringComparison.OrdinalIgnoreCase))
            ShowView(null);
        RebuildFavorites();
        ShowMessage("Favorit entfernt (der Ordner selbst bleibt natürlich unverändert).");
    }

    // =====================================================================
    // Musikdateien in eine Playlist holen
    // =====================================================================

    private void AddFilesButton_Click(object sender, RoutedEventArgs e)
    {
        var pl = CurrentEditablePlaylist;
        if (pl == null) return;
        var menu = new ContextMenu { PlacementTarget = AddFilesButton, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        menu.Items.Add(MakeItem("Musikdateien auswählen …", () => PickFilesFor(pl), true, "\uE8E5"));
        menu.Items.Add(MakeItem("Ganzen Ordner (mit Unterordnern) …", () => PickFoldersFor(pl), true, FolderGlyph));
        menu.IsOpen = true;
    }

    private void PickFilesFor(OwnItem pl)
    {
        var exts = string.Join(";", AudioFiles.Extensions.Select(x => "*" + x));
        var dlg = new OpenFileDialog
        {
            Title = $"Musikdateien zu „{pl.Name}“ hinzufügen",
            Filter = $"Musikdateien ({exts})|{exts}|Alle Dateien (*.*)|*.*",
            Multiselect = true,
            CheckFileExists = true,
        };
        if (dlg.ShowDialog(this) != true) return;
        _ = AddPathsToPlaylistAsync(pl, dlg.FileNames);
    }

    private void PickFoldersFor(OwnItem pl)
    {
        var dlg = new OpenFolderDialog { Title = $"Musikordner zu „{pl.Name}“ hinzufügen (mit Unterordnern)", Multiselect = true };
        if (dlg.ShowDialog(this) != true) return;
        _ = AddPathsToPlaylistAsync(pl, dlg.FolderNames);
    }

    private bool _adding;

    /// <summary>Dateien und Ordner (mit Unterordnern) lesen und an die Playlist anhängen.</summary>
    private async Task AddPathsToPlaylistAsync(OwnItem pl, IReadOnlyList<string> paths)
    {
        if (paths.Count == 0) return;
        if (pl.IsFolder || !IsEditable(pl))
        {
            MessageBox.Show(this, $"„{pl.Name}“ ist {LockReason(pl) ?? "nicht bearbeitbar"}. Gib die Playlist zuerst frei.",
                "Abgeschlossen", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (_adding)
        {
            ShowMessage("Bitte kurz warten – es werden noch Dateien gelesen.");
            return;
        }

        _adding = true;
        Cursor = Cursors.AppStarting;
        ShowMessage("Suche Musikdateien …");
        var progress = new Progress<(int Done, int Total)>(p => ShowMessage($"Lese Musikdateien … {p.Done:N0} von {p.Total:N0}"));
        try
        {
            var infos = await Task.Run(() =>
            {
                var files = AudioFiles.Expand(paths);
                return ReadInfos(files, progress, CancellationToken.None);
            });

            if (infos.Count == 0)
            {
                ShowMessage("Keine Musikdateien gefunden.");
                MessageBox.Show(this, "Dort wurden keine Musikdateien gefunden (MP3, FLAC, WAV, AIFF, M4A …).",
                    "Musikdateien", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            if (!IsEditable(pl)) return; // inzwischen abgeschlossen
            AddToPlaylist(pl, infos.Select(TrackFor).ToList());
        }
        catch (Exception ex)
        {
            App.Log(ex);
            MessageBox.Show(this, "Die Musikdateien konnten nicht gelesen werden:\n" + ex.Message, "Musikdateien",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            _adding = false;
            Cursor = null;
        }
    }

    // ---------- Ziehen aus dem Windows-Explorer ----------

    private static string[]? DroppedPaths(DragEventArgs e)
        => e.Data.GetDataPresent(DataFormats.FileDrop) ? e.Data.GetData(DataFormats.FileDrop) as string[] : null;

    private void TrackGrid_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = DroppedPaths(e) != null && CurrentEditablePlaylist != null ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void TrackGrid_Drop(object sender, DragEventArgs e)
    {
        var paths = DroppedPaths(e);
        var pl = CurrentEditablePlaylist;
        e.Handled = true;
        if (paths == null || pl == null) return;
        _ = AddPathsToPlaylistAsync(pl, paths);
    }

    private OwnItem? DropTargetPlaylist(DragEventArgs e)
    {
        var tvi = FindParent<TreeViewItem>(e.OriginalSource as DependencyObject);
        return tvi?.DataContext is OwnItem { IsFolder: false } pl && IsEditable(pl) ? pl : null;
    }

    private void OwnTree_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = DroppedPaths(e) != null && DropTargetPlaylist(e) != null ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void OwnTree_Drop(object sender, DragEventArgs e)
    {
        var paths = DroppedPaths(e);
        var pl = DropTargetPlaylist(e);
        e.Handled = true;
        if (paths == null || pl == null) return;
        _ = AddPathsToPlaylistAsync(pl, paths);
    }
}
