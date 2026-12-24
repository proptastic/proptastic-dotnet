using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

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
    /// Records <paramref name="property"/>, its fields in the contract's order, in the manifest in
    /// <paramref name="folder"/>: over the line its <c>id</c> had, the rest kept. A manifest that
    /// can't be read as one is written afresh.
    /// </summary>
    internal static void Record(string folder, JsonObject property)
    {
        var file = Path.Combine(folder, File);
        Turns.Taking(Path.Combine(folder, Lock), () =>
        {
            var id = (string)property["id"]!;
            var kept = Properties(Writing.ReadIfThere(file)).Where(other => (string?)other["id"] != id);
            var lines = kept.Append(property).OrderBy(line => (string?)line["id"], StringComparer.Ordinal).Select(Json.Line);
            Writing.Replace(file, Text(lines));
        });
    }

    /// <summary>The manifest's text: its schema and edition, then each property on a line of its own.</summary>
    internal static string Text(System.Collections.Generic.IEnumerable<string> lines) =>
        $"{{\"schema\":\"{Schema}\",\"edition\":\"csharp\",\"properties\":[\n{string.Join(",\n", lines)}\n]}}\n";

    private static JsonObject[] Properties(string? text)
    {
        try
        {
            var manifest = text is null ? null : JsonNode.Parse(text);
            if ((string?)manifest?["schema"] != Schema || manifest["properties"] is not JsonArray properties)
            {
                return [];
            }
            return [.. properties.OfType<JsonObject>().Select(property => (JsonObject)property.DeepClone())];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
