using System.Globalization;
using System.Text;
using Musikorganizer.Models;

namespace Musikorganizer.Services;

/// <summary>
/// Schreibt eine Titelliste als CSV-Tabelle, z. B. zum Auswerten in Excel, LibreOffice oder Google Tabellen.
/// Semikolon als Trennzeichen und UTF-8 mit Kennung, damit Excel (deutsch) Spalten und Umlaute richtig erkennt.
/// Es wird nur die CSV-Datei geschrieben – Musikdateien werden nicht angefasst.
/// </summary>
public static class CsvExporter
{
    public static readonly string[] Header =
    {
        "Nr", "Interpret", "Titel", "Jahr", "Genre", "Dauer", "Dauer (Sekunden)", "BPM", "Key", "Energy",
        "Δ BPM", "Key-Übergang", "Δ Energy", "Kommentar", "Album", "Pfad",
    };

    public static int Write(string filePath, IEnumerable<TrackRow> rows)
    {
        var sb = new StringBuilder();
        sb.Append(string.Join(";", Header.Select(Field))).Append("\r\n");
        int count = 0;
        foreach (var r in rows)
        {
            var t = r.Track;
            var values = new[]
            {
                r.Nr.ToString(CultureInfo.InvariantCulture),
                t.Artist, t.Title, t.YearText, t.Genre,
                t.DurationText,
                t.TotalTimeMs > 0 ? Math.Round(t.TotalTimeMs / 1000.0).ToString(CultureInfo.InvariantCulture) : "",
                t.BpmText, t.Key, t.EnergyText,
                r.JumpText, r.KeyStepText, r.EnergyJumpText,
                t.Comment, t.Album, t.FilePath,
            };
            sb.Append(string.Join(";", values.Select(Field))).Append("\r\n");
            count++;
        }

        // sicher schreiben: erst Zwischendatei, dann austauschen
        var tmp = filePath + ".tmp";
        File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        File.Move(tmp, filePath, overwrite: true);
        return count;
    }

    /// <summary>Ein Feld: in Anführungszeichen, wenn nötig. Text, der wie eine Formel aussieht, wird entschärft.</summary>
    public static string Field(string? value)
    {
        var v = (value ?? "").Replace("\r", " ").Replace("\n", " ");
        // "=", "+", "@" am Anfang würde Excel als Formel ausführen
        if (v.Length > 0 && (v[0] == '=' || v[0] == '+' || v[0] == '@')) v = "'" + v;
        bool quote = v.Contains(';') || v.Contains('"') || v.StartsWith(' ') || v.EndsWith(' ');
        return quote ? "\"" + v.Replace("\"", "\"\"") + "\"" : v;
    }
}
