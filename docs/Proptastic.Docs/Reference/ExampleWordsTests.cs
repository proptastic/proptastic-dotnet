// The contract's D9: each word of the vocabulary has an example in the doc comment of a declaration
// that spells it, which the build writes as a test (Proptastic.Docs.Examples) and runs.
using System.Reflection;
using System.Text.Json;
using System.Xml.Linq;
using Proptastic.Docs.Examples;
using Proptastic.Docs.Support;
using Xunit;

namespace Proptastic.Docs.Reference;

public class ExampleWordsTests
{
    /// <summary>The library's documentation files, which the build copies beside the tests.</summary>
    private static readonly string[] DocumentationFiles = ["Proptastic.xml", "Proptastic.Zones.xml"];

    [Fact]
    public void Each_word_the_edition_has_has_an_example()
    {
        var shown = Commented().Where(each => each.Examples.Count > 0).Select(each => each.Name).ToHashSet(StringComparer.Ordinal);
        var lacking = Has().Where(word => !shown.Contains(Spelled(word))).ToList();
        Assert.True(lacking.Count == 0,
            "each word of the vocabulary has an example, an <example><code>, in the doc comment of a"
            + " declaration that spells it (the contract's D9), and these have none: "
            + string.Join(", ", lacking.Select(Spelled)));
    }

    [Fact]
    public void No_root_namespace_of_the_docs_is_a_word()
    {
        // A root namespace is in scope everywhere, and C# finds it before a static import: a
        // namespace Domains makes every example's Domains(…) the namespace, not the word.
        using var contract = JsonDocument.Parse(File.ReadAllText(Path.Combine(DocsFolder.Repository, "contract", "v1.json")));
        var words = contract.RootElement.GetProperty("words").EnumerateArray()
            .Select(word => Spelled(word.GetProperty("word").GetString()!)).ToHashSet(StringComparer.Ordinal);
        var roots = typeof(ExampleWordsTests).Assembly.GetTypes()
            .Select(type => type.Namespace?.Split('.')[0]).OfType<string>().ToHashSet(StringComparer.Ordinal);
        Assert.Empty(roots.Where(words.Contains).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void A_word_is_held_to_an_example_once_a_public_declaration_spells_it()
    {
        using var contract = JsonDocument.Parse("""
            {
              "words": [{ "word": "forAll" }, { "word": "steps" }, { "word": "ambient" }],
              "differences": [
                { "kind": "pending", "editions": ["csharp"], "items": ["word:steps"] },
                { "kind": "absent", "editions": ["csharp"], "items": ["word:ambient"] }
              ]
            }
            """);
        Assert.Equal(["forAll"], Has(contract.RootElement, new HashSet<string>(StringComparer.Ordinal)));
        Assert.Equal(["forAll", "steps"], Has(contract.RootElement, new HashSet<string>(StringComparer.Ordinal) { "Steps" }));
    }

    [Fact]
    public void A_declaration_is_named_by_the_word_it_spells()
    {
        var comment = XElement.Parse("<member><example><code>\n    ForAll(Integers())\n        .Check(n => { });\n</code></example></member>");
        var method = Documented.Of("M:Proptastic.Properties.ForAll``1(Proptastic.Domain{``0})", comment);
        Assert.Equal(("ForAll", "Proptastic.Properties"), (method.Name, method.Type));
        Assert.Equal(["ForAll(Integers())\n    .Check(n => { });"], method.Examples);
        var type = Documented.Of("T:Proptastic.Domain`1", new XElement("member"));
        Assert.Equal(("Domain", "Proptastic.Domain`1"), (type.Name, type.Type));
        Assert.Equal("Domain1Examples", ExampleClass.Name(type.Type));
    }

    [Fact]
    public void An_example_s_types_are_the_test_class_s_and_the_rest_its_body()
    {
        var (members, statements) = ExampleClass.Split("record Point(int X, int Y);\nclass Box\n{\n    int size;\n}\nvar point = new Point(1, 2);");
        Assert.Equal("record Point(int X, int Y);\nclass Box\n{\n    int size;\n}\n", members);
        Assert.Equal("var point = new Point(1, 2);\n", statements);
    }

    /// <summary>
    /// The words the C# edition has: each of the contract's but those it registers as pending or
    /// absent, and those too once a public declaration spells one.
    /// </summary>
    private static List<string> Has()
    {
        using var contract = JsonDocument.Parse(File.ReadAllText(Path.Combine(DocsFolder.Repository, "contract", "v1.json")));
        return Has(contract.RootElement, Declared());
    }

    /// <summary>The words of <paramref name="contract"/> C# has, where <paramref name="declared"/> is every public name.</summary>
    private static List<string> Has(JsonElement contract, HashSet<string> declared)
    {
        var unbuilt = Unbuilt(contract);
        return [.. contract.GetProperty("words").EnumerateArray()
            .Select(word => word.GetProperty("word").GetString()!)
            .Where(word => declared.Contains(Spelled(word)) || !unbuilt.Contains(word))];
    }

    /// <summary>The words a C# difference, not retired, registers as pending or absent.</summary>
    private static HashSet<string> Unbuilt(JsonElement contract) =>
        [.. contract.GetProperty("differences").EnumerateArray()
            .Where(difference => Said(difference, "kind") is "pending" or "absent" && !difference.TryGetProperty("retired", out _))
            .Where(difference => difference.GetProperty("editions").EnumerateArray().Any(edition => edition.GetString() == "csharp"))
            .SelectMany(difference => difference.TryGetProperty("items", out var items) ? items.EnumerateArray() : default)
            .Select(item => item.GetString()!)
            .Where(item => item.StartsWith("word:", StringComparison.Ordinal))
            .Select(item => item["word:".Length..])];

    /// <summary>The text of <paramref name="element"/>'s <paramref name="name"/>, or none where it has none.</summary>
    private static string Said(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) ? value.GetString() ?? "" : "";

    /// <summary>Every name a public type of the library declares, its own included.</summary>
    private static HashSet<string> Declared() =>
        [.. new[] { typeof(Properties).Assembly, typeof(Regions).Assembly }
            .SelectMany(assembly => assembly.GetExportedTypes())
            .SelectMany(type => type.GetMembers(BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Select(member => member.Name).Append(type.Name))
            .Select(name => name.Split('`')[0])];

    /// <summary>The declarations the library's documentation files comment on.</summary>
    private static IEnumerable<Documented> Commented() =>
        DocumentationFiles.SelectMany(file => Documented.Read(XDocument.Load(Path.Combine(AppContext.BaseDirectory, file))));

    /// <summary><c>forAll</c> → <c>ForAll</c>, as C# cases a word.</summary>
    private static string Spelled(string word) => char.ToUpperInvariant(word[0]) + word[1..];
}
