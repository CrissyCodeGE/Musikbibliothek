using System.Collections.ObjectModel;

namespace Musikorganizer.Models;

/// <summary>Alles, was das Programm selbst speichert (eigene Datei, getrennt von iTunes).</summary>
public sealed class UserData
{
    public int Version { get; set; } = 1;
    public string? LastXmlPath { get; set; }

    /// <summary>Gemerkte Ordner (z. B. NAS-Freigaben wie \\NAS\Musik) im Ordner-Browser.</summary>
    public List<string> FavoriteFolders { get; set; } = new();

    public ObservableCollection<OwnItem> Items { get; set; } = new();

    /// <summary>Im Programm geänderte Kommentare (eigene Notizen), nach Titel-ID.
    /// BPM/Tonart/Energy aus älteren Versionen werden nicht mehr verwendet.</summary>
    public Dictionary<string, TrackOverride> Overrides { get; set; } = new();

    // Richtwerte zum Lernen
    public bool BpmRangeEnabled { get; set; } = true;
    public int BpmMin { get; set; } = 110;
    public int BpmMax { get; set; } = 130;

    /// <summary>Größter BPM-Sprung von Titel zu Titel, der noch als "rund" gilt.</summary>
    public int MaxBpmJump { get; set; } = 5;

    /// <summary>Größter Energy-Sprung von Titel zu Titel, der noch als "rund" gilt.</summary>
    public int MaxEnergyJump { get; set; } = 2;

    public bool EnergyRangeEnabled { get; set; } = true;
    public int EnergyMin { get; set; } = 4;
    public int EnergyMax { get; set; } = 10;

    // Player
    public double Volume { get; set; } = 0.8;
    public bool Shuffle { get; set; }

    /// <summary>Kommentar (eigene Notiz) im Programm bearbeiten dürfen. Ab Werk aus: der Kommentar bleibt so,
    /// wie Mixed In Key ihn geschrieben hat. Wer möchte, schaltet es per Rechtsklick in der Titelliste ein.</summary>
    public bool AllowCommentEdit { get; set; }

    /// <summary>Helles Design statt dunkel (Knopf ☀/☾ oben rechts).</summary>
    public bool LightTheme { get; set; }

    /// <summary>Gewählte Soundkarte (Name); leer = Windows-Standardgerät.</summary>
    public string? OutputDevice { get; set; }

    /// <summary>Ausgeblendete Spalten (Rechtsklick auf die Spaltenüberschriften). Ab Werk: Album und Pfad.</summary>
    public List<string> HiddenColumns { get; set; } = new() { "Album", "Pfad" };

    // Fenster & Darstellung (Laptop / großer Monitor)
    public double Zoom { get; set; } = 1.0;
    public string? LastExportFolder { get; set; }
    public double? WindowLeft { get; set; }
    public double? WindowTop { get; set; }
    public double? WindowWidth { get; set; }
    public double? WindowHeight { get; set; }
    public bool WindowMaximized { get; set; }
}

public sealed class TrackOverride
{
    public int? Bpm { get; set; }
    public string? Key { get; set; }
    public int? Energy { get; set; }
    public string? Comment { get; set; }
}
