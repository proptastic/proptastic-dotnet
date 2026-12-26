using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Xunit;

namespace Proptastic.Tests.Contract;

public class ContractPinTests
{
    [Fact]
    public void The_copy_is_the_file_the_pin_names()
    {
        var pin = JsonNode.Parse(File.ReadAllText(Contract.PathOf("contract/pin.json")))!;
        var copy = File.ReadAllBytes(Contract.PathOf("contract/v1.json"));
        var sum = Convert.ToHexStringLower(SHA256.HashData(copy));
        Assert.Equal((string?)pin["sha256"], sum);
        Assert.Equal("proptastic.contract/v1", (string?)Contract.Section("schema"));
    }

    /// <summary>
    /// Each shrink trace the tests read is the file the pin names, by its SHA-256, and the pin
    /// names no other: a stale copy fails here, not only where its trace is followed.
    /// </summary>
    [Fact]
    public void The_traces_are_the_files_the_pin_names()
    {
        var pinned = JsonNode.Parse(File.ReadAllText(Contract.PathOf("contract/pin.json")))!["traces"]!["sha256"]!.AsObject();
        var folder = Contract.PathOf("tests/Proptastic.Tests/Shrink/Traces");
        var kept = Directory.GetFiles(folder, "*.txt").Select(Path.GetFileName).Order(StringComparer.Ordinal);
        Assert.Equal(pinned.Select(trace => trace.Key).Order(StringComparer.Ordinal), kept);
        foreach (var (name, sum) in pinned)
        {
            var copy = File.ReadAllBytes(Path.Combine(folder, name));
            Assert.Equal((string?)sum, Convert.ToHexStringLower(SHA256.HashData(copy)));
        }
    }
}
