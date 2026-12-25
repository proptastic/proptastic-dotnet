namespace Proptastic.Files;

/// <summary>How the library writes JSON: compact, on one line, escaping only what JSON needs escaped.</summary>
internal static class Json
{
    /// <summary><paramref name="node"/> as one line of JSON.</summary>
    internal static string Line(Proptastic.Json.JsonNode? node) => node?.ToJsonString() ?? "null";
}
