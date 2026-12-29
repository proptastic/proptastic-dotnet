using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Proptastic.Json;

namespace Proptastic.Files;

/// <summary>
/// The manifest, <c>properties.json</c> in proptastic's folder, <c>proptastic.manifest/v1</c>:
/// every property a run has started since the folder was made, the newest run of each, one a line
/// in order of <c>id</c> (decision 29), so a tool can tell properties from plain tests. Test
/// processes running at once take turns writing it, under a lock on <c>properties.lock</c>.
/// </summary>
internal static class Manifest
{
    /// <summary>The manifest's file, in proptastic's folder.</summary>
    internal const string File = "properties.json";

    /// <summary>The lock writers take turns under, in proptastic's folder.</summary>
    internal const string Lock = "properties.lock";

    /// <summary>The format and its major version.</summary>
    internal const string Schema = "proptastic.manifest/v1";

    /// <summary>
    /// What this process last wrote to each manifest. A suite's properties each record themselves,
    /// so reading the manifest as JSON for each one costs more with every property the suite has:
    /// while the file still says what was written last, its lines are known without reading them.
    /// </summary>
    private static readonly ConcurrentDictionary<string, Last> Written = new(StringComparer.Ordinal);

    /// <summary>A manifest's text as it was written, and its lines by their <c>id</c>.</summary>
    internal sealed record Last(string Text, SortedDictionary<string, string> Lines);

    /// <summary>
    /// Records <paramref name="property"/>, its fields in the contract's order, in the manifest in
    /// <paramref name="folder"/>: over the line its <c>id</c> had, the rest kept. A manifest that
    /// can't be read as one is written afresh.
    /// </summary>
    internal static void Record(string folder, JsonObject property)
    {
        var file = Path.Combine(folder, File);
        Turns.Taking(Path.Combine(folder, Lock), () =>
        {
            var found = Writing.ReadIfThere(file) ?? "";
            var lines = Known(Written.GetValueOrDefault(file), found);
            // forgotten until the file says them, so a write that fails leaves nothing to trust
            Written.TryRemove(file, out _);
            lines[(string?)property["id"] ?? ""] = Json.Line(property);
            var text = Text(lines.Values);
            Writing.Replace(file, text);
            Written[file] = new Last(text, lines);
        });
    }

    /// <summary>The manifest's text: its schema and edition, then each property on a line of its own.</summary>
    internal static string Text(IEnumerable<string> lines) =>
        $"{{\"schema\":\"{Schema}\",\"edition\":\"csharp\",\"properties\":[\n{string.Join(",\n", lines)}\n]}}\n";

    /// <summary>The lines of the manifest <paramref name="found"/>: those written <paramref name="last"/>, while it's what <paramref name="found"/> still says, else read from it.</summary>
    internal static SortedDictionary<string, string> Known(Last? last, string found)
    {
        if (last?.Text == found)
        {
            return last.Lines;
        }
        var lines = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var property in Properties(found))
        {
            lines[(string?)property["id"] ?? ""] = Json.Line(property);
        }
        return lines;
    }

    private static JsonObject[] Properties(string text)
    {
        try
        {
            var manifest = text.Length == 0 ? null : JsonNode.Parse(text);
            if ((string?)manifest?["schema"] != Schema || manifest["properties"] is not JsonArray properties)
            {
                return [];
            }
            return [.. properties.OfType<JsonObject>()];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
