namespace Musikorganizer.Models;

/// <summary>
/// Was aus einer Musikdatei (MP3, FLAC …) gelesen wurde. Wird zwischengespeichert,
/// damit große Ordner beim nächsten Mal sofort da sind. Die Datei selbst wird nie verändert.
/// </summary>
public sealed class FileTrackInfo
{
    public string Path { get; set; } = "";
    public string Artist { get; set; } = "";
    public string Title { get; set; } = "";
    public string Album { get; set; } = "";
    public string Genre { get; set; } = "";
    public int? Year { get; set; }
    public long DurationMs { get; set; }
    public int? Bpm { get; set; }
    public string Key { get; set; } = "";
    public int? Energy { get; set; }
    public string Comment { get; set; } = "";

    /// <summary>Änderungszeit und Größe der Datei beim Lesen – ändert sich eins, wird neu gelesen.</summary>
    public long WriteTicks { get; set; }

    /// <summary>Stand des Leseverfahrens. Ändert es sich, werden gemerkte Angaben neu gelesen.</summary>
    public int Version { get; set; }
    public const int CurrentVersion = 4; // 2: Kommentar vollständig; 3: Mixed-In-Key-Werte vor Künstler/Titel erkannt; 4: Kommentar-BPM vor BPM-Feld
    public long Size { get; set; }
}
