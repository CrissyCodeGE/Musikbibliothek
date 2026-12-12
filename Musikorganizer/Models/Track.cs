using System.Globalization;
using Musikorganizer.Services;

namespace Musikorganizer.Models;

/// <summary>
/// Ein Musiktitel aus der iTunes-XML oder einer Musikdatei.
/// Interpret, Titel, Dauer, Pfad sowie BPM, Tonart und Energy sind fest (schreibgeschützt).
/// Nur der Kommentar (eigene Notiz) kann im Programm geändert werden – gespeichert wird das
/// nur in den eigenen Programmdaten, nie in der iTunes-XML und nie in der Musikdatei.
/// </summary>
public sealed class Track : Observable
{
    public int TrackId { get; init; }
    public string PersistentId { get; init; } = "";
    public string Artist { get; init; } = "";
    public string Title { get; init; } = "";
    public string Album { get; init; } = "";
    public string Genre { get; init; } = "";
    public int? Year { get; init; }
    public string YearText => Year?.ToString() ?? "";
    public long TotalTimeMs { get; init; }
    public string FilePath { get; init; } = "";

    /// <summary>Titel steht in einer eigenen Playlist, ist aber in der geladenen iTunes-XML nicht (mehr) vorhanden.</summary>
    public bool IsMissing { get; init; }

    // Ursprungswerte aus der iTunes-XML
    public int? XmlBpm { get; init; }
    public string XmlKey { get; init; } = "";
    public int? XmlEnergy { get; init; }
    public string XmlComment { get; init; } = "";

    public string DurationText => FormatDuration(TotalTimeMs);

    /// <summary>Suche: kommt das Wort in Interpret, Titel, Album oder Genre vor – oder ist es das Jahr?</summary>
    public bool MatchesSearch(string term)
    {
        const StringComparison ic = StringComparison.CurrentCultureIgnoreCase;
        return Artist.Contains(term, ic) || Title.Contains(term, ic) || Album.Contains(term, ic) ||
               Genre.Contains(term, ic) || YearText == term;
    }

    // ---------- BPM ----------
    private int? _bpm;
    public int? Bpm
    {
        get => _bpm;
        set { if (Set(ref _bpm, value)) OnPropertyChanged(nameof(BpmText)); }
    }

    public string BpmText
    {
        get => _bpm?.ToString(CultureInfo.InvariantCulture) ?? "";
        set
        {
            if (string.IsNullOrWhiteSpace(value)) { Bpm = null; return; }
            var s = value.Trim().Replace(',', '.');
            if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) && d > 0 && d < 1000)
                Bpm = (int)Math.Round(d, MidpointRounding.AwayFromZero);
            else
                OnPropertyChanged(nameof(BpmText)); // ungültige Eingabe verwerfen
        }
    }

    // ---------- Tonart / Key ----------
    private string _key = "";
    public string Key
    {
        get => _key;
        set { if (Set(ref _key, MetadataParser.NormalizeKey(value))) OnPropertyChanged(nameof(KeySortValue)); }
    }

    /// <summary>Sortiert Camelot-Keys musikalisch (1A, 1B, 2A … 12B) statt alphabetisch.</summary>
    public int KeySortValue => MetadataParser.KeySortValue(_key);

    // ---------- Energy ----------
    private int? _energy;
    public int? Energy
    {
        get => _energy;
        set { if (Set(ref _energy, value)) OnPropertyChanged(nameof(EnergyText)); }
    }

    public string EnergyText
    {
        get => _energy?.ToString(CultureInfo.InvariantCulture) ?? "";
        set
        {
            if (string.IsNullOrWhiteSpace(value)) { Energy = null; return; }
            if (int.TryParse(value.Trim(), out var e) && e >= 1 && e <= 10)
                Energy = e;
            else
                OnPropertyChanged(nameof(EnergyText));
        }
    }

    // ---------- Kommentar ----------
    private string _comment = "";
    public string Comment
    {
        get => _comment;
        set => Set(ref _comment, value ?? "");
    }

    public bool MatchesXml =>
        Bpm == XmlBpm && Key == MetadataParser.NormalizeKey(XmlKey) && Energy == XmlEnergy && Comment == XmlComment;

    // ---------- Richtwerte (Lernhilfe) ----------
    private bool _bpmOutOfRange;
    public bool BpmOutOfRange
    {
        get => _bpmOutOfRange;
        set { if (Set(ref _bpmOutOfRange, value)) OnPropertyChanged(nameof(IsGreyedOut)); }
    }

    private bool _energyOutOfRange;
    public bool EnergyOutOfRange
    {
        get => _energyOutOfRange;
        set { if (Set(ref _energyOutOfRange, value)) OnPropertyChanged(nameof(IsGreyedOut)); }
    }

    /// <summary>Titel liegt außerhalb eines aktiven Richtwerts und wird ausgegraut.</summary>
    public bool IsGreyedOut => _bpmOutOfRange || _energyOutOfRange;

    // ---------- Wiedergabe ----------
    private bool _isPlaying;
    public bool IsPlaying
    {
        get => _isPlaying;
        set => Set(ref _isPlaying, value);
    }

    public static string FormatDuration(long ms)
    {
        var t = TimeSpan.FromMilliseconds(Math.Max(0, ms));
        return t.TotalHours >= 1
            ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}"
            : $"{t.Minutes}:{t.Seconds:00}";
    }
}
