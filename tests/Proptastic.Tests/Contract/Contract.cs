using System;
using System.IO;
using System.Text.Json.Nodes;

namespace Proptastic.Tests.Contract;

/// <summary>The pinned copy of proptastic's contract, <c>contract/v1.json</c>, read once.</summary>
internal static class Contract
{
    private static readonly Lazy<JsonNode> Parsed =
        new(() => JsonNode.Parse(File.ReadAllText(PathOf("contract/v1.json")))!);

    /// <summary>The contract's whole document.</summary>
    internal static JsonNode Document => Parsed.Value;

    /// <summary>The section at <paramref name="path"/>: <c>Section("shrinks", "traces")</c>.</summary>
    internal static JsonNode Section(params string[] path)
    {
        var node = Document;
        foreach (var key in path)
        {
            node = node[key] ?? throw new InvalidOperationException($"the contract has no {key}");
        }
        return node;
    }

    /// <summary>A file of this repository, found from where the tests run.</summary>
    internal static string PathOf(string relative)
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            var candidate = Path.Combine(folder.FullName, relative);
            if (File.Exists(Path.Combine(folder.FullName, "Proptastic.slnx")))
            {
                return candidate;
            }
        }
        throw new InvalidOperationException("the tests run outside the repository");
    }
}
