using Musikorganizer.Models;

namespace Musikorganizer.Services;

/// <summary>Reihenfolge der Wiedergabe: der Reihe nach oder gemischt (Shuffle).</summary>
public sealed class PlaybackQueue
{
    private readonly Random _random = new();
    private List<Track> _tracks = new();
    private List<int> _order = new();
    private int _pos = -1;

    public bool Shuffle { get; private set; }

    public Track? Current => _pos >= 0 && _pos < _order.Count ? _tracks[_order[_pos]] : null;

    public void Start(IReadOnlyList<Track> tracks, int startIndex)
    {
        _tracks = tracks.ToList();
        if (_tracks.Count == 0) { Clear(); return; }
        BuildOrder(Math.Clamp(startIndex, 0, _tracks.Count - 1));
    }

    public void SetShuffle(bool on)
    {
        if (Shuffle == on) return;
        Shuffle = on;
        if (Current != null) BuildOrder(_order[_pos]); // aktueller Titel läuft weiter
    }

    public Track? MoveNext()
    {
        if (_order.Count == 0) return null;
        _pos = Math.Min(_pos + 1, _order.Count);
        return Current;
    }

    public Track? MovePrevious()
    {
        if (_order.Count == 0) return null;
        _pos = Math.Max(_pos - 1, 0);
        return Current;
    }

    public void Clear()
    {
        _tracks = new();
        _order = new();
        _pos = -1;
    }

    private void BuildOrder(int first)
    {
        _order = Enumerable.Range(0, _tracks.Count).ToList();
        if (Shuffle)
        {
            _order.Remove(first);
            for (int i = _order.Count - 1; i > 0; i--)
            {
                int j = _random.Next(i + 1);
                (_order[i], _order[j]) = (_order[j], _order[i]);
            }
            _order.Insert(0, first);
            _pos = 0;
        }
        else
        {
            _pos = first;
        }
    }
}
