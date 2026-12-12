using NAudio.Wave;

namespace Musikorganizer.Services;

/// <summary>
/// Spielt eine Datei ab (mp3, m4a/AAC, wav, aiff …) über NAudio / Windows Media Foundation.
/// Die eigentliche Tonausgabe läuft auf einem eigenen Hintergrund-Thread, die Oberfläche
/// bleibt also bedienbar. Jeder Fehler wird abgefangen und als Meldung weitergegeben –
/// eine defekte Datei bringt das Programm nicht zum Absturz.
/// Musikdateien werden ausschließlich lesend geöffnet.
/// </summary>
public sealed class AudioPlayer : IDisposable
{
    private WaveOutEvent? _output;
    private AudioFileReader? _reader;
    private float _volume = 0.8f;

    /// <summary>Titel ist zu Ende gespielt.</summary>
    public event Action? Ended;
    /// <summary>Fehler während der Wiedergabe (Text für die Statuszeile).</summary>
    public event Action<string>? Failed;

    /// <summary>Soundkarte (Nummer aus <see cref="Devices"/>); -1 = Windows-Standardgerät.</summary>
    public int DeviceNumber { get; set; } = -1;

    /// <summary>Gesetzt, wenn die gewählte Soundkarte nicht ging und die Standard-Soundkarte genommen wurde.</summary>
    public string? Notice { get; private set; }

    /// <summary>Alle Soundkarten / Ausgänge, die Windows kennt (Nummer, Name).</summary>
    public static List<(int Number, string Name)> Devices()
    {
        var list = new List<(int, string)>();
        try
        {
            for (int i = 0; i < WaveOut.DeviceCount; i++)
            {
                try { list.Add((i, WaveOut.GetCapabilities(i).ProductName)); }
                catch { /* Gerät überspringen */ }
            }
        }
        catch { /* keine Liste – dann nur Standard */ }
        return list;
    }

    public bool IsLoaded => _output != null && _reader != null;
    public bool IsPlaying => _output?.PlaybackState == PlaybackState.Playing;
    public bool IsPaused => _output?.PlaybackState == PlaybackState.Paused;

    public float Volume
    {
        get => _volume;
        set
        {
            _volume = Math.Clamp(value, 0f, 1f);
            try { if (_reader != null) _reader.Volume = _volume; } catch { /* ignorieren */ }
        }
    }

    public TimeSpan Position
    {
        get { try { return _reader?.CurrentTime ?? TimeSpan.Zero; } catch { return TimeSpan.Zero; } }
        set
        {
            try
            {
                if (_reader == null) return;
                var max = _reader.TotalTime;
                if (value < TimeSpan.Zero) value = TimeSpan.Zero;
                if (value > max) value = max;
                _reader.CurrentTime = value;
            }
            catch (Exception ex) { Failed?.Invoke("Springen im Titel nicht möglich: " + ex.Message); }
        }
    }

    public TimeSpan Duration
    {
        get { try { return _reader?.TotalTime ?? TimeSpan.Zero; } catch { return TimeSpan.Zero; } }
    }

    /// <summary>Startet eine Datei. Wirft eine verständliche Ausnahme, wenn das nicht geht.</summary>
    public void Play(string path)
    {
        Close();
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            throw new FileNotFoundException("Datei nicht gefunden", path);

        Notice = null;
        try
        {
            _reader = new AudioFileReader(path) { Volume = _volume };
            try
            {
                Open(DeviceNumber);
            }
            catch when (DeviceNumber >= 0)
            {
                // gewählte Soundkarte fehlt (z. B. USB-Interface abgesteckt) → Windows-Standard
                CloseOutput();
                Open(-1);
                Notice = "Die gewählte Soundkarte ist nicht erreichbar – es wird die Windows-Standard-Soundkarte benutzt.";
            }
            _output!.Play();
        }
        catch
        {
            Close();
            throw;
        }
    }

    public void Pause() { try { _output?.Pause(); } catch (Exception ex) { Failed?.Invoke(ex.Message); } }
    public void Resume() { try { _output?.Play(); } catch (Exception ex) { Failed?.Invoke(ex.Message); } }

    /// <summary>Stoppt und gibt die Datei wieder frei.</summary>
    private void Open(int device)
    {
        _output = new WaveOutEvent { DesiredLatency = 200, DeviceNumber = device };
        _output.PlaybackStopped += OnPlaybackStopped;
        _output.Init(_reader!);
    }

    private void CloseOutput()
    {
        var o = _output;
        _output = null;
        if (o == null) return;
        try { o.PlaybackStopped -= OnPlaybackStopped; o.Dispose(); } catch { /* ignorieren */ }
    }

    public void Close()
    {
        var output = _output;
        var reader = _reader;
        _output = null;
        _reader = null;

        if (output != null)
        {
            output.PlaybackStopped -= OnPlaybackStopped; // kein "Ende"-Ereignis bei manuellem Stopp
            try { output.Stop(); } catch { /* ignorieren */ }
            try { output.Dispose(); } catch { /* ignorieren */ }
        }
        try { reader?.Dispose(); } catch { /* ignorieren */ }
    }

    // Wird von NAudio im UI-Thread ausgelöst (SynchronizationContext beim Erzeugen).
    private void OnPlaybackStopped(object? sender, StoppedEventArgs e)
    {
        if (!ReferenceEquals(sender, _output)) return;
        if (e.Exception != null)
        {
            Close();
            Failed?.Invoke("Wiedergabe abgebrochen: " + e.Exception.Message);
        }
        else
        {
            Ended?.Invoke();
        }
    }

    public void Dispose() => Close();
}
