namespace Musikorganizer.Models;

/// <summary>Eine Zeile in der Titelliste: Position + Titel (+ Eintrag, falls eigene Playlist).</summary>
public sealed class TrackRow : Observable
{
    public TrackRow(int nr, Track track, PlaylistEntry? entry = null)
    {
        _nr = nr;
        Track = track;
        Entry = entry;
    }

    private int _nr;
    public int Nr
    {
        get => _nr;
        set => Set(ref _nr, value);
    }

    public Track Track { get; }

    /// <summary>Nur gesetzt, wenn die Zeile zu einer eigenen Playlist gehört.</summary>
    public PlaylistEntry? Entry { get; }

    // ---------- BPM-Sprung zum vorherigen Titel (nur in eigenen Playlists) ----------
    private string _jumpText = "";
    /// <summary>z. B. "+3", "−7", "Start" oder leer.</summary>
    public string JumpText { get => _jumpText; private set => Set(ref _jumpText, value); }

    private bool _isBigJump;
    /// <summary>Sprung größer als erlaubt (Standard 5 BPM) → wird rot markiert.</summary>
    public bool IsBigJump { get => _isBigJump; private set => Set(ref _isBigJump, value); }

    private string? _jumpHint;
    public string? JumpHint { get => _jumpHint; private set => Set(ref _jumpHint, value); }

    // ---------- Key-Übergang zum vorherigen Titel (Camelot) ----------
    private string _keyStepText = "";
    /// <summary>z. B. "✓ 8A→9A", "✗ 8A→3B", "Start", "?" oder leer.</summary>
    public string KeyStepText { get => _keyStepText; private set => Set(ref _keyStepText, value); }

    private bool _keyMismatch;
    /// <summary>Key passt nicht zum vorherigen Titel → wird rot markiert.</summary>
    public bool KeyMismatch { get => _keyMismatch; private set => Set(ref _keyMismatch, value); }

    private bool _keyFits;
    public bool KeyFits { get => _keyFits; private set => Set(ref _keyFits, value); }

    private string? _keyHint;
    public string? KeyHint { get => _keyHint; private set => Set(ref _keyHint, value); }

    public void SetKeyStep(string text, bool fits, bool mismatch, string? hint)
    {
        KeyStepText = text;
        KeyFits = fits;
        KeyMismatch = mismatch;
        KeyHint = hint;
    }

    // ---------- Energy-Sprung zum vorherigen Titel ----------
    private string _energyJumpText = "";
    public string EnergyJumpText { get => _energyJumpText; private set => Set(ref _energyJumpText, value); }

    private bool _isBigEnergyJump;
    /// <summary>Energy-Sprung größer als erlaubt (Standard 2) → wird rot markiert.</summary>
    public bool IsBigEnergyJump { get => _isBigEnergyJump; private set => Set(ref _isBigEnergyJump, value); }

    private string? _energyJumpHint;
    public string? EnergyJumpHint { get => _energyJumpHint; private set => Set(ref _energyJumpHint, value); }

    public void SetEnergyJump(string text, bool big, string? hint)
    {
        EnergyJumpText = text;
        IsBigEnergyJump = big;
        EnergyJumpHint = hint;
    }

    public void SetJump(string text, bool big, string? hint)
    {
        JumpText = text;
        IsBigJump = big;
        JumpHint = hint;
    }
}
