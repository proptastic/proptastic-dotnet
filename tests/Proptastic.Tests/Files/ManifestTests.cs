using System;
using System.Collections.Generic;
using System.IO;
using Proptastic.Files;
using Proptastic.Json;
using Xunit;

namespace Proptastic.Tests.Files;

/// <summary>The manifest is read as JSON again only where the file no longer says what this process wrote last (decision 29).</summary>
public class ManifestTests
{
    private static readonly string Found = Manifest.Text(["{\"id\":\"found\",\"tries\":1}", "{\"id\":\"other\",\"tries\":2}"]);

    private static Manifest.Last Last(string text) =>
        new(text, new SortedDictionary<string, string>(StringComparer.Ordinal) { ["kept"] = "a line" });

    [Fact]
    public void What_was_written_last_is_known_while_the_file_says_it() =>
        Assert.Equal(["kept"], Manifest.Known(Last(Found), Found).Keys);

    [Fact]
    public void A_file_that_says_otherwise_is_read()
    {
        Assert.Equal(["found", "other"], Manifest.Known(Last("as it was"), Found).Keys);
        Assert.Equal(["found", "other"], Manifest.Known(null, Found).Keys);
        Assert.Equal("{\"id\":\"other\",\"tries\":2}", Manifest.Known(null, Found)["other"]);
    }

    [Fact]
    public void A_property_another_process_records_between_two_is_kept()
    {
        var folder = Directory.CreateTempSubdirectory("proptastic-manifest").FullName;
        try
        {
            Manifest.Record(folder, new JsonObject { ["id"] = "b" });
            var file = Path.Combine(folder, Manifest.File);
            File.WriteAllText(file, File.ReadAllText(file).Replace("\"b\"", "\"c\"", StringComparison.Ordinal));
            Manifest.Record(folder, new JsonObject { ["id"] = "a" });
            Assert.Equal(Manifest.Text(["{\"id\":\"a\"}", "{\"id\":\"c\"}"]), File.ReadAllText(file));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
