using System.Collections.ObjectModel;
using Musikorganizer.Models;

namespace Musikorganizer.Services;

public sealed class ITunesLibrary
{
    public required string SourcePath { get; init; }
    public required List<Track> AllTracks { get; init; }
    public required Dictionary<int, Track> TracksById { get; init; }
    public required Dictionary<string, Track> TracksByPersistentId { get; init; }
    public required Dictionary<string, Track> TracksByPath { get; init; }
    public required ITunesPlaylist LibraryNode { get; init; }
    /// <summary>Oberste Ebene der Seitenleiste: "Bibliothek" + iTunes-Ordner/Playlists.</summary>
    public required ObservableCollection<ITunesPlaylist> RootItems { get; init; }
    public int PlaylistCount { get; init; }

    public List<Track> GetTracks(ITunesPlaylist p)
    {
        if (p.IsLibrary || p.IsRoot) return AllTracks;
        var ids = p.TrackIds.Count > 0 || !p.IsFolder ? p.TrackIds : CollectIds(p).Distinct().ToList();
        var list = new List<Track>(ids.Count);
        foreach (var id in ids)
            if (TracksById.TryGetValue(id, out var t)) list.Add(t);
        return list;
    }

    private static IEnumerable<int> CollectIds(ITunesPlaylist p)
        => p.TrackIds.Concat(p.Children.SelectMany(CollectIds));
}

/// <summary>Liest die "iTunes Library.xml" bzw. "iTunes Music Library.xml". Schreibt NIE etwas.</summary>
public static class ITunesLibraryReader
{
    public static ITunesLibrary Load(string path)
    {
        var root = PlistReader.ReadFile(path);

        if (root.GetValueOrDefault("Tracks") is not Dictionary<string, object?> tracksDict)
            throw new InvalidDataException("In der Datei wurden keine Titel gefunden. Ist es die iTunes-XML?");

        var all = new List<Track>(tracksDict.Count);
        var byId = new Dictionary<int, Track>();
        var byPid = new Dictionary<string, Track>(StringComparer.OrdinalIgnoreCase);
        var byPath = new Dictionary<string, Track>(StringComparer.OrdinalIgnoreCase);

        foreach (var value in tracksDict.Values)
        {
            if (value is not Dictionary<string, object?> d) continue;
            if (GetBool(d, "Has Video") || GetBool(d, "Movie") || GetBool(d, "TV Show") || GetBool(d, "Podcast"))
                continue;

            var comment = GetString(d, "Comments");
            var grouping = GetString(d, "Grouping");

            // Mixed In Key: "BPM - Key - Energy" im Kommentar (oder in der Gruppierung)
            var mikComment = MetadataParser.ParseMixedInKey(comment);
            var mikGrouping = MetadataParser.ParseMixedInKey(grouping);

            var bpm = GetLong(d, "BPM");
            // Mixed In Key im Kommentar hat Vorrang vor dem BPM-Feld von iTunes (das kann von einer älteren Analyse stammen)
            var xmlBpm = mikComment.Bpm ?? mikGrouping.Bpm ?? (bpm is > 0 and < 1000 ? (int?)bpm : null);

            var xmlKey = mikComment.Key.Length > 0 ? mikComment.Key
                       : mikGrouping.Key.Length > 0 ? mikGrouping.Key
                       : MetadataParser.ExtractCamelot(comment, grouping);

            var xmlEnergy = mikComment.Energy ?? mikGrouping.Energy ?? MetadataParser.ExtractEnergy(comment, grouping);

            // Mixed In Key im Künstlerfeld ("111 - 2B - 7 - Saint Motel"): nur den Namen anzeigen
            var artist = GetString(d, "Artist");
            var mikArtist = MetadataParser.SplitArtist(artist);
            if (mikArtist.Found)
            {
                artist = mikArtist.Artist.Length > 0 ? mikArtist.Artist : GetString(d, "Album Artist");
                xmlBpm ??= mikArtist.Bpm;
                if (xmlKey.Length == 0) xmlKey = mikArtist.Key;
                xmlEnergy ??= mikArtist.Energy;
            }
            // dasselbe vor dem Titel ("111 - 2B - 7 - Cold Cold Man")
            var title = GetString(d, "Name");
            var mikTitle = MetadataParser.SplitArtist(title);
            if (mikTitle.Found && mikTitle.Artist.Length > 0)
            {
                title = mikTitle.Artist;
                xmlBpm ??= mikTitle.Bpm;
                if (xmlKey.Length == 0) xmlKey = mikTitle.Key;
                xmlEnergy ??= mikTitle.Energy;
            }

            // Kommentar-Spalte: der vollständige Text, so wie Mixed In Key ihn geschrieben hat (z. B. "124 - 8A - 6")
            var cleanComment = MetadataParser.OneLine(comment);
            var year = GetLong(d, "Year");

            var t = new Track
            {
                TrackId = (int)(GetLong(d, "Track ID") ?? 0),
                PersistentId = GetString(d, "Persistent ID"),
                Artist = artist,
                Title = title,
                Album = GetString(d, "Album"),
                Genre = GetString(d, "Genre"),
                Year = year is > 0 and < 3000 ? (int?)year : null,
                TotalTimeMs = GetLong(d, "Total Time") ?? 0,
                FilePath = LocationToPath(GetString(d, "Location")),
                XmlBpm = xmlBpm,
                XmlKey = xmlKey,
                XmlEnergy = xmlEnergy,
                XmlComment = cleanComment,
            };
            t.Bpm = xmlBpm;
            t.Key = xmlKey;
            t.Energy = xmlEnergy;
            t.Comment = cleanComment;

            all.Add(t);
            byId.TryAdd(t.TrackId, t);
            if (t.PersistentId.Length > 0) byPid.TryAdd(t.PersistentId, t);
            if (t.FilePath.Length > 0) byPath.TryAdd(t.FilePath, t);
        }

        // ----- Playlists -----
        var playlists = new List<ITunesPlaylist>();
        if (root.GetValueOrDefault("Playlists") is List<object?> plArray)
        {
            foreach (var value in plArray)
            {
                if (value is not Dictionary<string, object?> d) continue;
                // Interne iTunes-Listen (Mediathek, Musik, Filme, Podcasts …) überspringen
                if (GetBool(d, "Master") || d.ContainsKey("Distinguished Kind")) continue;
                if (d.TryGetValue("Visible", out var vis) && vis is false) continue;

                var ids = new List<int>();
                if (d.GetValueOrDefault("Playlist Items") is List<object?> items)
                    foreach (var it in items)
                        if (it is Dictionary<string, object?> itd && GetLong(itd, "Track ID") is long id)
                            ids.Add((int)id);

                playlists.Add(new ITunesPlaylist
                {
                    Name = GetString(d, "Name"),
                    PersistentId = GetString(d, "Playlist Persistent ID"),
                    ParentPersistentId = GetString(d, "Parent Persistent ID"),
                    IsFolder = GetBool(d, "Folder"),
                    TrackIds = ids,
                });
            }
        }

        var byPlaylistPid = new Dictionary<string, ITunesPlaylist>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in playlists)
            if (p.PersistentId.Length > 0) byPlaylistPid.TryAdd(p.PersistentId, p);

        var libraryNode = new ITunesPlaylist { Name = "Bibliothek – alle Titel", IsLibrary = true };
        var rootItems = new ObservableCollection<ITunesPlaylist> { libraryNode };
        foreach (var p in playlists)
        {
            if (p.ParentPersistentId.Length > 0
                && byPlaylistPid.TryGetValue(p.ParentPersistentId, out var parent)
                && !ReferenceEquals(parent, p))
                parent.Children.Add(p);
            else
                rootItems.Add(p);
        }

        return new ITunesLibrary
        {
            SourcePath = path,
            AllTracks = all,
            TracksById = byId,
            TracksByPersistentId = byPid,
            TracksByPath = byPath,
            LibraryNode = libraryNode,
            RootItems = rootItems,
            PlaylistCount = playlists.Count(p => !p.IsFolder),
        };
    }

    /// <summary>"file://localhost/C:/Musik/A%20B.mp3" → "C:\Musik\A B.mp3"</summary>
    public static string LocationToPath(string location)
    {
        if (string.IsNullOrWhiteSpace(location)) return "";
        if (!location.StartsWith("file://", StringComparison.OrdinalIgnoreCase)) return location;

        var rest = location.Substring("file://".Length);
        var slash = rest.IndexOf('/');
        if (slash < 0) return Uri.UnescapeDataString(rest);

        var host = rest[..slash];
        var path = Uri.UnescapeDataString(rest[(slash + 1)..]);

        if (host.Length == 0 || host.Equals("localhost", StringComparison.OrdinalIgnoreCase))
        {
            if (path.Length >= 2 && path[1] == ':') return path.Replace('/', '\\'); // Windows-Laufwerk
            return "/" + path;                                                       // Mac-Pfad
        }
        return @"\\" + host + @"\" + path.Replace('/', '\\');                        // Netzlaufwerk
    }

    private static string GetString(Dictionary<string, object?> d, string key)
        => d.GetValueOrDefault(key) as string ?? "";

    private static long? GetLong(Dictionary<string, object?> d, string key)
        => d.GetValueOrDefault(key) switch { long l => l, double x => (long)x, _ => null };

    private static bool GetBool(Dictionary<string, object?> d, string key)
        => d.GetValueOrDefault(key) is true;
}
