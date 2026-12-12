using System.Globalization;
using System.Xml;
using System.Xml.Linq;

namespace Musikorganizer.Services;

/// <summary>Liest Apple-Plist-XML (das Format der iTunes-Bibliothek) – nur lesend.</summary>
public static class PlistReader
{
    public static Dictionary<string, object?> ReadFile(string path)
    {
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Ignore,
            XmlResolver = null,
            IgnoreWhitespace = true,
            IgnoreComments = true,
        };

        // FileShare.ReadWrite: iTunes darf die Datei gleichzeitig geöffnet haben.
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = XmlReader.Create(stream, settings);
        var doc = XDocument.Load(reader);
        var rootDict = doc.Root?.Elements().FirstOrDefault(e => e.Name.LocalName == "dict")
                       ?? throw new InvalidDataException("Die Datei ist keine iTunes-Bibliothek (kein <dict> gefunden).");
        return ParseDict(rootDict);
    }

    private static object? ParseValue(XElement e) => e.Name.LocalName switch
    {
        "dict" => ParseDict(e),
        "array" => e.Elements().Select(ParseValue).ToList(),
        "integer" => long.TryParse(e.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var l) ? l : null,
        "real" => double.TryParse(e.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : null,
        "true" => true,
        "false" => false,
        _ => e.Value, // string, date, data
    };

    private static Dictionary<string, object?> ParseDict(XElement e)
    {
        var dict = new Dictionary<string, object?>(StringComparer.Ordinal);
        string? key = null;
        foreach (var child in e.Elements())
        {
            if (child.Name.LocalName == "key") { key = child.Value; continue; }
            if (key is null) continue;
            dict[key] = ParseValue(child);
            key = null;
        }
        return dict;
    }
}
