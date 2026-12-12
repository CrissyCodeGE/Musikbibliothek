using System.Text.Encodings.Web;
using System.Text.Json;
using Musikorganizer.Models;

namespace Musikorganizer.Services;

/// <summary>
/// Zwischenspeicher für gelesene Tags (%AppData%\Musikorganizer\datei-cache.json).
/// Nur eine Beschleunigung: geht er verloren, werden die Dateien einfach neu gelesen.
/// Thread-sicher, weil die Tags im Hintergrund gelesen werden.
/// </summary>
public sealed class FileTagCache
{
    private readonly object _lock = new();
    private readonly Dictionary<string, FileTrackInfo> _items = new(StringComparer.OrdinalIgnoreCase);
    private bool _dirty;
    private readonly string _path;

    private readonly Action<Exception>? _log;

    public FileTagCache(string folder, Action<Exception>? log = null)
    {
        _log = log;
        _path = Path.Combine(folder, "datei-cache.json");
        try
        {
            if (File.Exists(_path))
            {
                using var s = new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.Read);
                var list = JsonSerializer.Deserialize<List<FileTrackInfo>>(s);
                if (list != null)
                    foreach (var i in list)
                        if (i.Path.Length > 0) _items[i.Path] = i;
            }
        }
        catch (Exception ex)
        {
            _log?.Invoke(ex); // defekter Cache ist egal – wird neu aufgebaut
            _items.Clear();
        }
    }

    public FileTrackInfo? TryGet(string path)
    {
        lock (_lock) return _items.GetValueOrDefault(path);
    }

    /// <summary>Gespeicherte Angaben, wenn die Datei seitdem nicht verändert wurde – sonst neu lesen.</summary>
    public FileTrackInfo GetOrRead(FileInfo file)
    {
        lock (_lock)
        {
            if (_items.TryGetValue(file.FullName, out var cached) && cached.Version == FileTrackInfo.CurrentVersion &&
                cached.WriteTicks == AudioFiles.SafeTicks(file) && cached.Size == AudioFiles.SafeLength(file))
                return cached;
        }
        var info = AudioFiles.ReadTags(file);
        lock (_lock)
        {
            _items[info.Path] = info;
            _dirty = true;
        }
        return info;
    }

    public void Forget(IEnumerable<string> paths)
    {
        lock (_lock)
            foreach (var p in paths)
                _dirty |= _items.Remove(p);
    }

    public void SaveIfDirty()
    {
        List<FileTrackInfo> snapshot;
        lock (_lock)
        {
            if (!_dirty) return;
            snapshot = _items.Values.ToList();
            _dirty = false;
        }
        try
        {
            var tmp = _path + ".tmp";
            using (var s = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                JsonSerializer.Serialize(s, snapshot, new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
            File.Move(tmp, _path, overwrite: true);
        }
        catch (Exception ex)
        {
            _log?.Invoke(ex);
            lock (_lock) _dirty = true;
        }
    }
}
