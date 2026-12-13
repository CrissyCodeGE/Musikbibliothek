using System.Text.RegularExpressions;
using Musikorganizer.Models;

namespace Musikorganizer.Services;

/// <summary>
/// Findet Audiodateien in Ordnern (PC, USB, NAS) und liest ihre Tags.
/// Alles nur lesend: Dateien werden ausschließlich zum Lesen geöffnet, nie geschrieben.
/// </summary>
public static partial class AudioFiles
{
    public static readonly HashSet<string> Extensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp3", ".flac", ".m4a", ".aac", ".mp4", ".wav", ".aif", ".aiff", ".ogg", ".opus", ".wma", ".alac",
    };

    /// <summary>Was NAudio abspielen kann (andere Formate werden angezeigt, aber evtl. nicht abgespielt).</summary>
    public static bool IsAudioFile(string path) => Extensions.Contains(System.IO.Path.GetExtension(path));

    private static EnumerationOptions Options(bool recursive) => new()
    {
        IgnoreInaccessible = true,
        RecurseSubdirectories = recursive,
        AttributesToSkip = FileAttributes.Hidden | FileAttributes.System,
        ReturnSpecialDirectories = false,
    };

    /// <summary>Unterordner (ohne versteckte / System-Ordner), alphabetisch.</summary>
    public static List<(string Name, string Path)> SubFolders(string folder)
    {
        var list = new List<(string, string)>();
        try
        {
            foreach (var d in new DirectoryInfo(folder).EnumerateDirectories("*", Options(false)))
            {
                if (d.Name.StartsWith('$') || d.Name.StartsWith('.')) continue;
                list.Add((d.Name, d.FullName));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            // nicht lesbar (z. B. NAS offline) – einfach leer
        }
        list.Sort((a, b) => NaturalCompare(a.Item1, b.Item1));
        return list;
    }

    /// <summary>Alle Audiodateien eines Ordners (optional mit Unterordnern), sortiert nach Pfad.</summary>
    public static List<FileInfo> FindAudio(string folder, bool recursive, CancellationToken ct = default)
    {
        var list = new List<FileInfo>();
        try
        {
            foreach (var f in new DirectoryInfo(folder).EnumerateFiles("*", Options(recursive)))
            {
                ct.ThrowIfCancellationRequested();
                if (IsAudioFile(f.Name) && !f.Name.StartsWith("._")) list.Add(f); // "._" = Mac-Hilfsdateien
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            // nicht lesbar – was bis dahin gefunden wurde, bleibt
        }
        list.Sort((a, b) => NaturalCompare(a.FullName, b.FullName));
        return list;
    }

    /// <summary>Dateien und Ordner (z. B. aus dem Explorer gezogen) zu einer Liste von Audiodateien.</summary>
    public static List<FileInfo> Expand(IEnumerable<string> paths, CancellationToken ct = default)
    {
        var result = new List<FileInfo>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in paths)
        {
            ct.ThrowIfCancellationRequested();
            if (Directory.Exists(p))
            {
                foreach (var f in FindAudio(p, recursive: true, ct))
                    if (seen.Add(f.FullName)) result.Add(f);
            }
            else if (IsAudioFile(p) && File.Exists(p) && seen.Add(Path.GetFullPath(p)))
                result.Add(new FileInfo(p));
        }
        return result;
    }

    /// <summary>Liest die Tags einer Datei. Fehler führen nie zum Absturz: dann nur Dateiname.</summary>
    public static FileTrackInfo ReadTags(FileInfo file)
    {
        var info = new FileTrackInfo
        {
            Path = file.FullName,
            Version = FileTrackInfo.CurrentVersion,
            WriteTicks = SafeTicks(file),
            Size = SafeLength(file),
        };

        string grouping = "", initialKey = "", energyField = "", albumArtist = "";
        var comments = new List<string>();
        int? tagBpm = null;
        try
        {
            using var tf = TagLib.File.Create(new ReadOnlyFile(file.FullName));
            var tag = tf.Tag;
            info.Artist = Clean(tag.FirstPerformer ?? tag.FirstAlbumArtist);
            albumArtist = Clean(tag.FirstAlbumArtist);
            info.Title = Clean(tag.Title);
            info.Album = Clean(tag.Album);
            info.Genre = Clean(tag.FirstGenre);
            info.Year = tag.Year is > 0 and < 3000 ? (int)tag.Year : null;
            if (tf.Properties != null) info.DurationMs = (long)tf.Properties.Duration.TotalMilliseconds;
            tagBpm = tag.BeatsPerMinute is > 0 and < 1000 ? (int)tag.BeatsPerMinute : null;
            initialKey = Clean(tag.InitialKey);
            comments.Add(Clean(tag.Comment));
            grouping = Clean(tag.Grouping);

            // Je nach Programm stehen die Angaben an anderen Stellen – alle üblichen durchsehen
            if (tf.GetTag(TagLib.TagTypes.Id3v2) is TagLib.Id3v2.Tag id3)
            {
                foreach (var cf in id3.GetFrames<TagLib.Id3v2.CommentsFrame>())
                    if (!(cf.Description ?? "").StartsWith("iTun", StringComparison.OrdinalIgnoreCase)) comments.Add(Clean(cf.Text));
                foreach (var ux in id3.GetFrames<TagLib.Id3v2.UserTextInformationFrame>())
                {
                    var desc = ux.Description ?? "";
                    var text = Clean(string.Join(" ", ux.Text ?? Array.Empty<string>()));
                    if (desc.Equals("comment", StringComparison.OrdinalIgnoreCase)) comments.Add(text);
                    else if (desc.Equals("EnergyLevel", StringComparison.OrdinalIgnoreCase) || desc.Equals("Energy", StringComparison.OrdinalIgnoreCase)) energyField = text;
                    else if ((desc.Equals("INITIALKEY", StringComparison.OrdinalIgnoreCase) || desc.Equals("KEY", StringComparison.OrdinalIgnoreCase)) && initialKey.Length == 0) initialKey = text;
                }
            }
            if (tf.GetTag(TagLib.TagTypes.Xiph) is TagLib.Ogg.XiphComment x)
            {
                foreach (var field in new[] { "COMMENT", "DESCRIPTION" })
                    foreach (var v in x.GetField(field) ?? Array.Empty<string>()) comments.Add(Clean(v));
                if (tagBpm == null && ParseBpm(x.GetFirstField("BPM") ?? x.GetFirstField("TEMPO")) is int xb) tagBpm = xb;
                if (initialKey.Length == 0) initialKey = Clean(x.GetFirstField("INITIALKEY") ?? x.GetFirstField("KEY"));
                if (energyField.Length == 0) energyField = Clean(x.GetFirstField("ENERGYLEVEL") ?? x.GetFirstField("ENERGY"));
            }
        }
        catch (Exception)
        {
            // unbekanntes Format / beschädigt / gesperrt: Angaben aus dem Dateinamen
        }

        // Kommentar: bevorzugt der mit Mixed-In-Key-Angaben ("124 - 8A - 6"), sonst der erste
        comments.RemoveAll(c => c.Length == 0);
        var comment = comments.FirstOrDefault(c => MetadataParser.ParseMixedInKey(c).Found) ?? comments.FirstOrDefault() ?? "";

        // Mixed In Key: "124 - 8A - 6" bzw. "8A - Energy 6" in Kommentar oder Gruppierung
        var mikComment = MetadataParser.ParseMixedInKey(comment);
        var mikGrouping = MetadataParser.ParseMixedInKey(grouping);

        // Mixed In Key im Kommentar hat Vorrang vor dem BPM-Feld (das kann von einer älteren Analyse stammen)
        info.Bpm = mikComment.Bpm ?? mikGrouping.Bpm ?? tagBpm;

        var tagKey = MetadataParser.NormalizeKey(initialKey);
        info.Key = mikComment.Key.Length > 0 ? mikComment.Key
                 : mikGrouping.Key.Length > 0 ? mikGrouping.Key
                 : MetadataParser.KeySortValue(tagKey) < 5_000 ? tagKey
                 : MetadataParser.ExtractCamelot(comment, grouping);

        int? fieldEnergy = int.TryParse(energyField, out var fe) && fe is >= 1 and <= 10 ? fe : null;
        info.Energy = mikComment.Energy ?? mikGrouping.Energy ?? fieldEnergy ?? MetadataParser.ExtractEnergy(comment, grouping);
        info.Comment = MetadataParser.OneLine(comment); // vollständiger Text, z. B. "124 - 8A - 6"

        // Mixed In Key im Künstlerfeld ("111 - 2B - 7 - Saint Motel"): nur den Namen anzeigen,
        // die Werte dienen als Ersatz, falls sie sonst nirgends in der Datei stehen.
        var mikArtist = MetadataParser.SplitArtist(info.Artist);
        if (mikArtist.Found)
        {
            info.Artist = mikArtist.Artist.Length > 0 ? mikArtist.Artist : albumArtist;
            info.Bpm ??= mikArtist.Bpm;
            if (info.Key.Length == 0) info.Key = mikArtist.Key;
            info.Energy ??= mikArtist.Energy;
        }
        // dasselbe vor dem Titel ("111 - 2B - 7 - Cold Cold Man")
        var mikTitle = MetadataParser.SplitArtist(info.Title);
        if (mikTitle.Found)
        {
            info.Title = mikTitle.Artist;
            info.Bpm ??= mikTitle.Bpm;
            if (info.Key.Length == 0) info.Key = mikTitle.Key;
            info.Energy ??= mikTitle.Energy;
        }

        if (info.Title.Length == 0 || info.Artist.Length == 0)
        {
            var (artist, title) = FromFileName(file.Name);
            if (info.Artist.Length == 0) info.Artist = artist;
            if (info.Title.Length == 0) info.Title = title;
        }
        return info;
    }

    /// <summary>"01 - Interpret - Titel.mp3" → ("Interpret", "Titel").</summary>
    public static (string Artist, string Title) FromFileName(string fileName)
    {
        var name = System.IO.Path.GetFileNameWithoutExtension(fileName).Replace('_', ' ').Trim();
        name = LeadingNumberRegex().Replace(name, "");
        var parts = name.Split(" - ", 2, StringSplitOptions.TrimEntries);
        return parts.Length == 2 && parts[0].Length > 0 && parts[1].Length > 0 ? (parts[0], parts[1]) : ("", name);
    }

    [GeneratedRegex(@"^\d{1,3}\s*[-.)_]\s*(?=\S)")]
    private static partial Regex LeadingNumberRegex();

    private static int? ParseBpm(string? s)
        => double.TryParse((s ?? "").Trim().Replace(',', '.'), System.Globalization.NumberStyles.Float,
               System.Globalization.CultureInfo.InvariantCulture, out var d) && d > 0 && d < 1000
            ? (int)Math.Round(d, MidpointRounding.AwayFromZero) : null;

    private static string Clean(string? s) => (s ?? "").Replace('\0', ' ').Trim();

    public static long SafeTicks(FileInfo f) { try { return f.LastWriteTimeUtc.Ticks; } catch { return 0; } }
    public static long SafeLength(FileInfo f) { try { return f.Length; } catch { return 0; } }

    /// <summary>Sortiert "Track 2" vor "Track 10".</summary>
    public static int NaturalCompare(string a, string b)
    {
        int i = 0, j = 0;
        while (i < a.Length && j < b.Length)
        {
            if (char.IsDigit(a[i]) && char.IsDigit(b[j]))
            {
                int si = i, sj = j;
                while (i < a.Length && char.IsDigit(a[i])) i++;
                while (j < b.Length && char.IsDigit(b[j])) j++;
                var na = a[si..i].TrimStart('0'); var nb = b[sj..j].TrimStart('0');
                int c = na.Length != nb.Length ? na.Length.CompareTo(nb.Length) : string.CompareOrdinal(na, nb);
                if (c != 0) return c;
            }
            else
            {
                int c = string.Compare(a[i].ToString(), b[j].ToString(), StringComparison.CurrentCultureIgnoreCase);
                if (c != 0) return c;
                i++; j++;
            }
        }
        return (a.Length - i).CompareTo(b.Length - j);
    }

    /// <summary>Öffnet die Datei garantiert nur zum Lesen (Schreiben ist unmöglich).</summary>
    private sealed class ReadOnlyFile : TagLib.File.IFileAbstraction
    {
        public ReadOnlyFile(string path) => Name = path;
        public string Name { get; }
        public Stream ReadStream => new FileStream(Name, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        public Stream WriteStream => throw new NotSupportedException("Musikdateien werden nie verändert.");
        public void CloseStream(Stream stream) => stream?.Dispose();
    }
}
