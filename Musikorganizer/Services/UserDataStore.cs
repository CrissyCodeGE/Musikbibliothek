using System.Text.Encodings.Web;
using System.Text.Json;
using Musikorganizer.Models;

namespace Musikorganizer.Services;

/// <summary>
/// Speichert eigene Ordner, Playlists, Richtwerte und geänderte Werte in
/// %AppData%\Musikorganizer\meine-daten.json.
/// Gespeichert wird sicher: erst in eine Zwischendatei, dann ausgetauscht; die vorige
/// Fassung bleibt als meine-daten.bak.json erhalten. So geht auch bei einem
/// Stromausfall oder Absturz nichts verloren.
/// </summary>
public sealed class UserDataStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // Umlaute lesbar speichern
    };

    public string Folder { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Musikorganizer");

    public string FilePath => Path.Combine(Folder, "meine-daten.json");
    private string BackupPath => Path.Combine(Folder, "meine-daten.bak.json");
    private string TempPath => Path.Combine(Folder, "meine-daten.tmp");

    /// <summary>
    /// Früherer Programmname "Cristinas Musikbibliothek": Daten von dort einmalig herüberkopieren.
    /// Der alte Ordner bleibt als Sicherung unverändert liegen.
    /// </summary>
    private void MigrateFromOldName()
    {
        try
        {
            var old = Path.Combine(Path.GetDirectoryName(Folder)!, "CristinasMusikbibliothek");
            if (!Directory.Exists(old) || File.Exists(FilePath)) return;
            Directory.CreateDirectory(Folder);
            foreach (var f in Directory.GetFiles(old))
            {
                var target = Path.Combine(Folder, Path.GetFileName(f));
                if (!File.Exists(target)) File.Copy(f, target);
            }
        }
        catch
        {
            // Umzug ist nur eine Bequemlichkeit – dann eben leer starten
        }
    }

    /// <summary>Lädt die Daten. warning ist gesetzt, wenn etwas wiederhergestellt werden musste.</summary>
    public UserData Load(out string? warning)
    {
        warning = null;
        MigrateFromOldName();
        Directory.CreateDirectory(Folder);

        if (!File.Exists(FilePath))
        {
            if (File.Exists(BackupPath) && TryRead(BackupPath, out var fromBackup))
            {
                warning = "Die Datendatei fehlte – die letzte Sicherung wurde geladen.";
                return fromBackup!;
            }
            return new UserData();
        }

        if (TryRead(FilePath, out var data)) return data!;

        // Datei beschädigt: NICHT überschreiben, sondern zur Seite legen.
        var broken = Path.Combine(Folder, $"meine-daten.defekt-{DateTime.Now:yyyyMMdd-HHmmss}.json");
        try { File.Copy(FilePath, broken, overwrite: false); } catch { /* egal */ }

        if (File.Exists(BackupPath) && TryRead(BackupPath, out var backup))
        {
            warning = "Die Datendatei war beschädigt. Die letzte Sicherung wurde geladen.\n" +
                      $"Die beschädigte Datei liegt hier: {broken}";
            return backup!;
        }

        warning = "Die Datendatei war beschädigt und es gab keine Sicherung. Es wird leer gestartet.\n" +
                  $"Die beschädigte Datei liegt hier: {broken}";
        return new UserData();
    }

    public void Save(UserData data)
    {
        Directory.CreateDirectory(Folder);
        var json = JsonSerializer.Serialize(data, Options);
        File.WriteAllText(TempPath, json);
        if (File.Exists(FilePath))
            File.Copy(FilePath, BackupPath, overwrite: true);
        File.Move(TempPath, FilePath, overwrite: true);
    }

    private static bool TryRead(string path, out UserData? data)
    {
        try
        {
            data = JsonSerializer.Deserialize<UserData>(File.ReadAllText(path), Options);
            if (data is null) return false;
            data.Items ??= new();
            data.Overrides ??= new();
            return true;
        }
        catch
        {
            data = null;
            return false;
        }
    }
}
