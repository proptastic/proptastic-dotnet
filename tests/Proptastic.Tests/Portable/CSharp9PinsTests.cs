using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Proptastic.Report;
using Proptastic.Tests.Isolation;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Portable;

/// <summary>
/// The pins of the library's .NET Standard 2.1 build, Unity's, which Unity compiles as C# 9: a
/// collection as an array creation or a collection initializer, as C# 9 has no collection
/// expression, so a pin pasted into a Unity test compiles there.
/// </summary>
public partial class CSharp9PinsTests
{
    /// <summary>The assemblies a test's own code references: the runtime's and proptastic's .NET Standard 2.1 build.</summary>
    private static readonly List<MetadataReference> References =
    [
        .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator) // the runtime always sets it
            .Select(path => MetadataReference.CreateFromFile(path)),
        MetadataReference.CreateFromFile(typeof(Properties).Assembly.Location),
    ];

    [GeneratedRegex(@"pin it: (?<pin>\.Example\(.*\))\n?")]
    private static partial Regex PinLine();

    [Fact]
    public void A_collection_pins_as_csharp_9_makes_it()
    {
        Assert.Equal("new List<int> { 100 }", Shown.Written(new List<int> { 100 })?.Flat);
        Assert.Equal("new List<int>()", Shown.Written(new List<int>())?.Flat);
        Assert.Equal("new HashSet<string> { \"a\", \"b\" }", Shown.Written(new HashSet<string> { "b", "a" })?.Flat);
        int[] numbers = [1, 2];
        long[] none = [];
        byte[] bytes = [0xCA, 0xFE];
        Assert.Equal("new int[] { 1, 2 }", Shown.Written(numbers)?.Flat);
        Assert.Equal("new long[0]", Shown.Written(none)?.Flat);
        Assert.Equal("new byte[] { 0xCA, 0xFE }", Shown.Written(bytes)?.Flat);
        Assert.Equal("new List<int?[]> { new int?[] { 1, null } }", Shown.Written(new List<int?[]> { new int?[] { 1, null } })?.Flat);
        Assert.Equal("new() { [1] = new List<string> { \"a\" } }", Shown.Written(new Dictionary<int, List<string>> { [1] = ["a"] })?.Flat);
    }

    [Fact]
    public void A_collection_csharp_9_cant_make_has_no_pin()
    {
        Assert.Null(Shown.Written(new ReadOnlyCollection<int>([1])));
        Assert.Null(Shown.Written(new int[1, 1]));
    }

    [Fact]
    public void The_unity_guides_pin_compiles_as_csharp_9()
    {
        string failure;
        using (OwnFoldersAttribute.Fresh())
        {
            failure = Assert.Throws<PropertyFailedException>(() =>
                ForAll(Lists(Integers().AtLeast(1).AtMost(200))).Seed(0x5eed).Check(counts => Assert.True(counts.Sum() < 100))).Message;
        }
        var pin = PinLine().Match(failure).Groups["pin"].Value;
        Assert.Equal(".Example(new List<int> { 100 })", pin);
        Assert.Empty(ErrorsAsCSharp9(pin));
        Assert.NotEmpty(ErrorsAsCSharp9(".Example([100])"));
    }

    /// <summary>What C# 9 says is wrong with <paramref name="pin"/> on a property of a list of numbers, compiled as Unity compiles a test.</summary>
    private static List<string> ErrorsAsCSharp9(string pin)
    {
        var code = "using System.Collections.Generic;\nusing static Proptastic.Properties;\n"
            + $"static class Pinned {{ static void Check() => ForAll(Lists(Integers())){pin}.Check(counts => {{ }}); }}";
        var compilation = CSharpCompilation.Create(
            "Pinned",
            [CSharpSyntaxTree.ParseText(code, new CSharpParseOptions(LanguageVersion.CSharp9))],
            References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        return [.. compilation.GetDiagnostics().Where(said => said.Severity == DiagnosticSeverity.Error).Select(said => said.ToString())];
    }
}
