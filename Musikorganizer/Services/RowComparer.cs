using System.Collections;
using System.ComponentModel;
using System.Globalization;
using Musikorganizer.Models;

namespace Musikorganizer.Services;

/// <summary>
/// Sortiert die Titelliste nach einer Spalte – auf- oder absteigend.
/// Leere Werte (z. B. Titel ohne BPM) stehen immer unten.
/// Bei gleichen Werten bleibt die ursprüngliche Reihenfolge (#) erhalten.
/// </summary>
public sealed class RowComparer : IComparer
{
    private static readonly StringComparer Text = StringComparer.Create(CultureInfo.CurrentCulture, ignoreCase: true);

    private readonly string _path;
    private readonly int _sign;

    public RowComparer(string path, ListSortDirection direction)
    {
        _path = path;
        _sign = direction == ListSortDirection.Ascending ? 1 : -1;
    }

    public int Compare(object? x, object? y)
    {
        if (x is not TrackRow a || y is not TrackRow b) return 0;

        var ka = Key(a);
        var kb = Key(b);
        int result;

        if (ka == null && kb == null) result = 0;
        else if (ka == null) return 1;   // leer → immer unten
        else if (kb == null) return -1;
        else if (ka is string sa && kb is string sb) result = Text.Compare(sa, sb) * _sign;
        else result = Comparer.Default.Compare(ka, kb) * _sign;

        return result != 0 ? result : a.Nr.CompareTo(b.Nr);
    }

    private object? Key(TrackRow r)
    {
        var t = r.Track;
        return _path switch
        {
            "Nr" => r.Nr,
            "Track.Artist" => Str(t.Artist),
            "Track.Title" => Str(t.Title),
            "Track.Album" => Str(t.Album),
            "Track.Genre" => Str(t.Genre),
            "Track.Comment" => Str(t.Comment),
            "Track.FilePath" => Str(t.FilePath),
            "Track.Year" => t.Year,
            "Track.TotalTimeMs" => t.TotalTimeMs > 0 ? t.TotalTimeMs : null,
            "Track.Bpm" => t.Bpm,
            "Track.Energy" => t.Energy,
            "Track.KeySortValue" => t.Key.Length == 0 ? null : t.KeySortValue,
            _ => null,
        };
    }

    private static string? Str(string s) => string.IsNullOrWhiteSpace(s) ? null : s;
}
