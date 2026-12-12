using System.Text.RegularExpressions;

namespace Musikorganizer.Services;

/// <summary>
/// Regeln des Camelot-Rads für Übergänge (Harmonic Mixing):
/// passend sind der gleiche Key, eine Stunde vor/zurück (12 ↔ 1 eingeschlossen)
/// und bei gleicher Zahl der Wechsel zwischen innen (A, Moll) und außen (B, Dur).
/// </summary>
public static partial class CamelotRules
{
    [GeneratedRegex(@"^(1[0-2]|[1-9])([AB])$")]
    private static partial Regex KeyRegex();

    public static bool TryParse(string? key, out int number, out char letter)
    {
        number = 0; letter = ' ';
        if (string.IsNullOrWhiteSpace(key)) return false;
        var m = KeyRegex().Match(key.Trim().ToUpperInvariant());
        if (!m.Success) return false;
        number = int.Parse(m.Groups[1].Value);
        letter = m.Groups[2].Value[0];
        return true;
    }

    /// <summary>
    /// Bewertet den Übergang von → nach.
    /// Ergebnis: null = nicht prüfbar (Key fehlt), sonst (passt?, Erklärung).
    /// </summary>
    public static (bool Fits, string Why)? Check(string? from, string? to)
    {
        if (!TryParse(from, out var n1, out var l1) || !TryParse(to, out var n2, out var l2)) return null;

        int step = ((n2 - n1) % 12 + 12) % 12; // 0..11 im Uhrzeigersinn
        if (l1 == l2)
        {
            if (step == 0) return (true, "gleicher Key – passt perfekt");
            if (step == 1) return (true, "eine Stunde weiter – passt sehr gut, hebt die Energie");
            if (step == 11) return (true, "eine Stunde zurück – passt sehr gut, etwas ruhiger");
        }
        else if (step == 0)
        {
            return (true, l1 == 'A'
                ? "gleiche Zahl, Moll → Dur (innen → außen) – passt, Stimmung wird heller"
                : "gleiche Zahl, Dur → Moll (außen → innen) – passt, Stimmung wird dunkler");
        }

        int distance = Math.Min(step, 12 - step);
        var hint = l1 == l2
            ? $"{distance} Stunden auseinander"
            : $"anderer Ring und {distance} Stunden auseinander";
        return (false, $"{hint} – passt harmonisch nicht. Passend wären: {string.Join(", ", Matches(n1, l1))}");
    }

    /// <summary>Die passenden Keys zu einem Key, z. B. 8A → 8A, 7A, 9A, 8B.</summary>
    public static IEnumerable<string> Matches(int n, char letter)
    {
        int Wrap(int x) => ((x - 1) % 12 + 12) % 12 + 1;
        yield return $"{n}{letter}";
        yield return $"{Wrap(n - 1)}{letter}";
        yield return $"{Wrap(n + 1)}{letter}";
        yield return $"{n}{(letter == 'A' ? 'B' : 'A')}";
    }
}
