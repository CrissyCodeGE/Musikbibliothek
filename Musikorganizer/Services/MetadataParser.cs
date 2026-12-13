using System.Text.RegularExpressions;

namespace Musikorganizer.Services;

/// <summary>
/// Liest Tonart (Camelot) und Energy aus Kommentar/Gruppierung.
/// Mixed In Key schreibt standardmäßig z. B. "8A - Energy 6" (oder "Am - Energy 6")
/// in den Kommentar. Musikalische Tonarten werden in Camelot umgerechnet.
/// </summary>
public static partial class MetadataParser
{
    [GeneratedRegex(@"(?<![\w#])(1[0-2]|0?[1-9])\s?([ABab])(?![\w#])")]
    private static partial Regex CamelotRegex();

    [GeneratedRegex(@"energy\s*[-:=]?\s*(10|[1-9])(?!\d)", RegexOptions.IgnoreCase)]
    private static partial Regex EnergyRegex();

    // Musikalische Tonart am Anfang, wie Mixed In Key sie schreibt: "Am - Energy 6", "F#m", "Bb"
    [GeneratedRegex(@"^\s*([A-Ga-g])([#b♯♭]?)\s?(m|min|minor|maj|major|dur|moll)?(?=\s*($|[-/|,;]))", RegexOptions.IgnoreCase)]
    private static partial Regex MusicalKeyAtStartRegex();

    private static readonly Dictionary<string, string> MusicalToCamelot = new(StringComparer.Ordinal)
    {
        // Moll (A)
        ["G#m"] = "1A", ["Abm"] = "1A", ["D#m"] = "2A", ["Ebm"] = "2A", ["A#m"] = "3A", ["Bbm"] = "3A",
        ["Fm"] = "4A", ["Cm"] = "5A", ["Gm"] = "6A", ["Dm"] = "7A", ["Am"] = "8A", ["Em"] = "9A",
        ["Bm"] = "10A", ["F#m"] = "11A", ["Gbm"] = "11A", ["C#m"] = "12A", ["Dbm"] = "12A",
        // Dur (B)
        ["B"] = "1B", ["Cb"] = "1B", ["F#"] = "2B", ["Gb"] = "2B", ["C#"] = "3B", ["Db"] = "3B",
        ["G#"] = "4B", ["Ab"] = "4B", ["D#"] = "5B", ["Eb"] = "5B", ["A#"] = "6B", ["Bb"] = "6B",
        ["F"] = "7B", ["C"] = "8B", ["G"] = "9B", ["D"] = "10B", ["A"] = "11B", ["E"] = "12B",
    };

    /// <summary>Sucht die Tonart in den Quellen (Kommentar, Gruppierung) und gibt sie als Camelot zurück.</summary>
    public static string ExtractCamelot(params string?[] sources)
    {
        foreach (var s in sources)
        {
            if (string.IsNullOrWhiteSpace(s)) continue;
            // Nur eindeutige Camelot-Keys (z. B. "8A"); "A - Notiz" soll nicht als Tonart gelten.
            var m = CamelotRegex().Match(s);
            if (m.Success) return FormatCamelot(m);
        }
        return "";
    }

    public static int? ExtractEnergy(params string?[] sources)
    {
        foreach (var s in sources)
        {
            if (string.IsNullOrWhiteSpace(s)) continue;
            var m = EnergyRegex().Match(s);
            if (m.Success) return int.Parse(m.Groups[1].Value);
        }
        return null;
    }

    public readonly record struct TagInfo(int? Bpm, string Key, int? Energy, string Rest, bool Found);

    // Ein Abschnitt am Anfang des Kommentars, gefolgt von "-" "/" "|" oder Ende.
    [GeneratedRegex(@"\G\s*([^-/|]+?)\s*(?:[-/|]\s*|$)")]
    private static partial Regex SegmentRegex();

    [GeneratedRegex(@"^(\d{2,3})(?:[.,]\d+)?$")]
    private static partial Regex BpmTokenRegex();

    [GeneratedRegex(@"^(?:energy\s*)?(10|[1-9])$", RegexOptions.IgnoreCase)]
    private static partial Regex EnergyTokenRegex();

    /// <summary>
    /// Liest den Mixed-In-Key-Eintrag am Anfang von Kommentar oder Gruppierung,
    /// z. B. "124 - 8A - 6", "8A - Energy 6", "Am - 6 - Notiz".
    /// Zahl ab 40 = BPM, Camelot/Tonart = Key, Zahl 1–10 = Energy.
    /// Rest = was danach noch steht (eigene Notiz).
    /// </summary>
    public static TagInfo ParseMixedInKey(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return new TagInfo(null, "", null, "", false);

        int? bpm = null, energy = null;
        string key = "";
        bool keyWasCamelot = false;
        int consumed = 0;

        foreach (Match m in SegmentRegex().Matches(text))
        {
            var token = m.Groups[1].Value.Trim();
            bool used = false;

            var b = BpmTokenRegex().Match(token);
            if (!used && bpm == null && b.Success)
            {
                var v = double.Parse(token.Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture);
                if (v >= 40 && v <= 250) { bpm = (int)Math.Round(v, MidpointRounding.AwayFromZero); used = true; }
            }
            if (!used && key.Length == 0)
            {
                var k = NormalizeKey(token);
                if (KeySortValue(k) < 5_000)
                {
                    key = k;
                    keyWasCamelot = CamelotRegex().Match(token).Length == token.Length;
                    used = true;
                }
            }
            if (!used && energy == null)
            {
                var e = EnergyTokenRegex().Match(token);
                if (e.Success) { energy = int.Parse(e.Groups[1].Value); used = true; }
            }

            if (!used) break;
            consumed = m.Index + m.Length;
        }

        int parts = (bpm != null ? 1 : 0) + (key.Length > 0 ? 1 : 0) + (energy != null ? 1 : 0);
        // Sicher erkannt: mindestens zwei Teile (z. B. "124 - 8A") oder ein eindeutiger Camelot-Key ("8A").
        // Eine einzelne Zahl oder ein einzelner Buchstabe könnte auch eine eigene Notiz sein.
        bool found = parts >= 2 || (parts == 1 && keyWasCamelot);
        if (!found) return new TagInfo(null, "", null, text.Trim(), false);

        return new TagInfo(bpm, key, energy, text[consumed..].Trim(), true);
    }

    /// <summary>Kommentar in eine Zeile bringen (Zeilenumbrüche → Leerzeichen).</summary>
    public static string OneLine(string? text)
        => string.Join(' ', (text ?? "").Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    // Mixed In Key kann die Werte vor den Künstlernamen schreiben: "111 - 2B - 7 - Saint Motel"
    [GeneratedRegex(@"^\s*(\d{2,3})(?:[.,]\d+)?\s*-\s*(1[0-2]|0?[1-9])\s?([ABab])\s*-\s*(10|[1-9])\s*(?:-\s*(.*?))?\s*$")]
    private static partial Regex ArtistPrefixRegex();

    public readonly record struct ArtistInfo(string Artist, int? Bpm, string Key, int? Energy, bool Found);

    /// <summary>
    /// "111 - 2B - 7 - Saint Motel" → Künstler "Saint Motel", BPM 111, Key 2B, Energy 7.
    /// Wird genauso für den Titel benutzt ("111 - 2B - 7 - Cold Cold Man").
    /// Nur für die Anzeige: Die Datei selbst wird nicht verändert.
    /// Steht kein Name dahinter ("119 - 5A - 6"), ist Artist leer.
    /// </summary>
    public static ArtistInfo SplitArtist(string? artist)
    {
        var a = artist ?? "";
        var m = ArtistPrefixRegex().Match(a);
        if (!m.Success) return new ArtistInfo(a, null, "", null, false);
        int bpm = int.Parse(m.Groups[1].Value);
        if (bpm < 40) return new ArtistInfo(a, null, "", null, false);
        var key = int.Parse(m.Groups[2].Value) + m.Groups[3].Value.ToUpperInvariant();
        return new ArtistInfo(m.Groups[5].Success ? m.Groups[5].Value.Trim() : "", bpm, key, int.Parse(m.Groups[4].Value), true);
    }

    /// <summary>
    /// Entfernt den Mixed-In-Key-Teil ("8A - Energy 6 - ") aus dem Kommentar,
    /// damit die Kommentar-Spalte nur echte Notizen zeigt.
    /// </summary>
    public static string CleanComment(string? comment)
    {
        if (string.IsNullOrWhiteSpace(comment)) return "";
        var s = comment;
        s = EnergyRegex().Replace(s, "", 1);
        var cam = CamelotRegex().Match(s);
        if (cam.Success) s = s.Remove(cam.Index, cam.Length);
        if (s == comment) return comment.Trim(); // nichts erkannt → Kommentar unverändert
        // übrig gebliebene Trennzeichen am Anfang/Ende entfernen
        return s.Trim().Trim('-', '/', '|', ',', ';', ' ').Trim();
    }

    /// <summary>"8a" → "8A", "Am" → "8A", "F#m" → "11A"; anderes bleibt wie eingegeben.</summary>
    public static string NormalizeKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key)) return "";
        var k = key.Trim();
        var m = CamelotRegex().Match(k);
        if (m.Success && m.Length == k.Length) return FormatCamelot(m);
        var mk = MusicalKeyAtStartRegex().Match(k);
        if (mk.Success && mk.Length == k.Length && TryMusicalToCamelot(mk, out var camelot)) return camelot;
        return k;
    }

    public static int KeySortValue(string key)
    {
        if (string.IsNullOrEmpty(key)) return 10_000;
        var m = CamelotRegex().Match(key);
        if (m.Success && m.Length == key.Length)
            return int.Parse(m.Groups[1].Value) * 2 + (char.ToUpperInvariant(m.Groups[2].Value[0]) == 'B' ? 1 : 0);
        return 5_000;
    }

    private static string FormatCamelot(Match m)
        => $"{int.Parse(m.Groups[1].Value)}{m.Groups[2].Value.ToUpperInvariant()}";

    private static bool TryMusicalToCamelot(Match m, out string camelot)
    {
        var note = m.Groups[1].Value.ToUpperInvariant();
        var acc = m.Groups[2].Value switch { "♯" => "#", "♭" => "b", var a => a.ToLowerInvariant() == "b" ? "b" : a };
        var mode = m.Groups[3].Value.ToLowerInvariant();
        bool minor = mode is "m" or "min" or "minor" or "moll";
        var keyName = note + acc + (minor ? "m" : "");
        return MusicalToCamelot.TryGetValue(keyName, out camelot!);
    }
}
