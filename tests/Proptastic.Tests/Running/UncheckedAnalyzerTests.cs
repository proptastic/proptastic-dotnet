using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Proptastic.Generators;
using Xunit;

namespace Proptastic.Tests.Running;

/// <summary>A property built and dropped, never checked, which would pass whatever the code does: PT0013 warns of it.</summary>
public class UncheckedAnalyzerTests
{
    private static readonly List<MetadataReference> References =
    [
        .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path)),
        MetadataReference.CreateFromFile(typeof(Properties).Assembly.Location),
    ];

    /// <summary>What the analyzer says of <paramref name="body"/>, the body of a test method, each as its line and message.</summary>
    private static async Task<List<string>> Warned(string body)
    {
        var code = "using System.Collections.Generic;\nusing static Proptastic.Properties;\n"
            + "public class Tests\n{\n    public void Test()\n    {\n" + body + "\n    }\n"
            + "    private static Proptastic.Property<int> Made() => ForAll(Integers());\n}\n";
        var compilation = CSharpCompilation.Create(
            "Warned",
            [CSharpSyntaxTree.ParseText(code)],
            References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        Assert.Empty(compilation.GetDiagnostics().Where(said => said.Severity == DiagnosticSeverity.Error));
        var said = await compilation.WithAnalyzers([new UncheckedAnalyzer()]).GetAnalyzerDiagnosticsAsync();
        return [.. said.Select(each => $"{each.Location.GetLineSpan().StartLinePosition.Line + 1}: {each.Id} {each.GetMessage(System.Globalization.CultureInfo.InvariantCulture)}")];
    }

    [Fact]
    public async Task A_chain_with_no_check_is_warned_of()
    {
        Assert.Equal(
            ["7: PT0013 this Property is built and dropped, so it runs nothing and its test passes: end it with .Check(…)"],
            await Warned("ForAll(Lists(Integers())).Example([0, 0]);"));
    }

    [Fact]
    public async Task Steps_with_no_check_are_warned_of()
    {
        Assert.Equal(
            ["7: PT0013 this StatefulProperty is built and dropped, so it runs nothing and its test passes: end it with .Check(…)"],
            await Warned("ForAll(Steps(() => new List<int>()).Step(\"add\", Integers(), (list, item) => list.Add(item)));"));
    }

    [Fact]
    public async Task A_checked_chain_a_kept_one_and_one_returned_are_not()
    {
        Assert.Empty(await Warned("""
            ForAll(Integers()).Check(number => { });
            var kept = ForAll(Integers()).Tries(5);
            kept.Check(number => { });
            Proptastic.Property<int>? later = null;
            later ??= Made();
            later.Check(number => { });
            """));
    }
}
