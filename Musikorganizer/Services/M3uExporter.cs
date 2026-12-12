using System.Text;
using Musikorganizer.Models;

namespace Musikorganizer.Services;

/// <summary>
/// Schreibt Playlists als .m3u8 (UTF-8, ohne BOM) mit vollständigen Dateipfaden.
/// Das Format lesen Rekordbox, Serato, Traktor, VirtualDJ, Mixxx, VLC und die meisten DJ-Player.
/// Es werden nur Playlist-Dateien geschrieben – Musikdateien werden nicht angefasst.
/// </summary>
public static class M3uExporter
{
    public readonly record struct Result(int Written, int Missing);

    public static Result Write(string filePath, string playlistName, IEnumerable<Track> tracks)
    {
        var sb = new StringBuilder();
        sb.Append("#EXTM3U\r\n");
        sb.Append("#PLAYLIST:").Append(OneLine(playlistName)).Append("\r\n");

        int written = 0, missing = 0;
        foreach (var t in tracks)
        {
            if (string.IsNullOrWhiteSpace(t.FilePath)) { missing++; continue; }
            if (!File.Exists(t.FilePath)) missing++;

            var seconds = (long)Math.Round(t.TotalTimeMs / 1000.0);
            var display = string.IsNullOrWhiteSpace(t.Artist) ? t.Title : $"{t.Artist} - {t.Title}";
            sb.Append("#EXTINF:").Append(seconds).Append(',').Append(OneLine(display)).Append("\r\n");
            sb.Append(t.FilePath).Append("\r\n");
            written++;
        }

        // erst in Zwischendatei, dann austauschen – nie eine halbe Datei
        var dir = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var tmp = filePath + ".tmp";
        File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        File.Move(tmp, filePath, overwrite: true);

        return new Result(written, missing);
    }

    /// <summary>Macht aus einem Playlist-Namen einen gültigen Dateinamen.</summary>
    public static string SafeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars().Concat(new[] { '<', '>', ':', '"', '/', '\\', '|', '?', '*' }).ToHashSet();
        var cleaned = new string(name.Select(c => invalid.Contains(c) || char.IsControl(c) ? '_' : c).ToArray()).Trim().TrimEnd('.');
        return cleaned.Length == 0 ? "Playlist" : cleaned;
    }

    /// <summary>Freier Dateiname im Ordner: "Name.m3u8", sonst "Name (2).m3u8" …</summary>
    public static string UniquePath(string folder, string baseName, string extension, ISet<string> used)
    {
        var path = Path.Combine(folder, baseName + extension);
        for (int i = 2; used.Contains(path); i++)
            path = Path.Combine(folder, $"{baseName} ({i}){extension}");
        used.Add(path);
        return path;
    }

    private static string OneLine(string s) => s.Replace("\r", " ").Replace("\n", " ").Trim();
}
