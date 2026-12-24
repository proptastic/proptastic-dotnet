using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Proptastic.Files;

/// <summary>How the library writes JSON: compact, on one line, escaping only what JSON needs escaped.</summary>
internal static class Json
{
    private static readonly JsonSerializerOptions Options = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        WriteIndented = false,
    };

    /// <summary><paramref name="node"/> as one line of JSON.</summary>
    internal static string Line(JsonNode? node) => node?.ToJsonString(Options) ?? "null";
}
