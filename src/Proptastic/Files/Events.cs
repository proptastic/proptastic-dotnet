using System.IO;
using Proptastic.Json;

namespace Proptastic.Files;

/// <summary>
/// Each property's last event, <c>events/&lt;name&gt;.json</c> in proptastic's folder, one JSON line,
/// <c>proptastic.events/v1</c>: <c>property-passed</c>, <c>property-failed</c> or
/// <c>property-inconclusive</c>, replacing the one before, for the CLI and mutastic to read.
/// </summary>
internal static class Events
{
    /// <summary>The events' folder, in proptastic's folder.</summary>
    internal const string Folder = "events";

    /// <summary>The format and its major version.</summary>
    internal const string Schema = "proptastic.events/v1";

    /// <summary>The event file of the property whose exact id is <paramref name="property"/>.</summary>
    internal static string File(string folder, string property) => Path.Combine(folder, Folder, FileNames.Of(property) + ".json");

    /// <summary>Writes <paramref name="event"/> as the property's last event.</summary>
    internal static void Write(string folder, string property, JsonObject @event) =>
        Writing.Replace(File(folder, property), Json.Line(@event) + "\n");
}
