using System.Globalization;
using System.Text;

namespace Musikorganizer.Services;

/// <summary>
/// Liest .m3u8- und .m3u-Playlists (z. B. aus Rekordbox, Serato, VirtualDJ oder eigenen Exporten).
/// Die Datei wird nur gelesen – weder sie noch die Musikdateien werden verändert.
/// </summary>
public static class M3uImporter
{
    public sealed record Item(string FilePath, string Artist, string Title, long DurationMs);

    public static List<Item> Read(string playlistFile)
    {
        var bytes = File.ReadAllBytes(playlistFile);
        string text;
        try
        {
            text = new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            text = Encoding.Latin1.GetString(bytes); // ältere .m3u-Dateien ohne UTF-8
        }
        text = text.TrimStart('﻿');

        var baseDir = Path.GetDirectoryName(Path.GetFullPath(playlistFile)) ?? "";
        var items = new List<Item>();
        string? display = null;
        long duration = 0;

        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim().TrimEnd('\r');
            if (line.Length == 0) continue;

            if (line.StartsWith("#EXTINF:", StringComparison.OrdinalIgnoreCase))
            {
                // #EXTINF:245,Interpret - Titel
                var info = line.Substring(8);
                var comma = info.IndexOf(',');
                var secs = comma >= 0 ? info[..comma] : info;
                duration = double.TryParse(secs.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var s) && s > 0
                    ? (long)(s * 1000) : 0;
                display = comma >= 0 ? info[(comma + 1)..].Trim() : null;
                continue;
            }
            if (line.StartsWith('#')) continue; // andere Kommentare/Angaben

            var path = ToLocalPath(line, baseDir);
            var (artist, title) = SplitDisplay(display, path);
            items.Add(new Item(path, artist, title, duration));
            display = null;
            duration = 0;
        }
        return items;
    }

    private static string ToLocalPath(string entry, string baseDir)
    {
        if (entry.StartsWith("file://", StringComparison.OrdinalIgnoreCase))
            return ITunesLibraryReader.LocationToPath(entry);
        try
        {
            var p = entry.Replace('/', Path.DirectorySeparatorChar);
            return Path.IsPathRooted(p) ? Path.GetFullPath(p) : Path.GetFullPath(Path.Combine(baseDir, p));
        }
        catch
        {
            return entry;
        }
    }

    private static (string Artist, string Title) SplitDisplay(string? display, string path)
    {
        if (!string.IsNullOrWhiteSpace(display))
        {
            var dash = display.IndexOf(" - ", StringComparison.Ordinal);
            return dash > 0 ? (display[..dash].Trim(), display[(dash + 3)..].Trim()) : ("", display.Trim());
        }
        return ("", Path.GetFileNameWithoutExtension(path));
    }
}
