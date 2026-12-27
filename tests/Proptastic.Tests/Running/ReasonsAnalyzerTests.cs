using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Proptastic.Shape;
using Xunit;

namespace Proptastic.Tests.Running;

/// <summary>AGENTS.md's rule 7 in the library's own C#: a <c>!</c> or a <c>#pragma warning disable</c> says why, PTR001 and PTR002.</summary>
public class ReasonsAnalyzerTests
{
    private static readonly List<MetadataReference> References =
    [
        .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path)),
    ];

    /// <summary>The lines the analyzer warns of in <paramref name="body"/>, a method's body, each with its rule.</summary>
    private static async Task<List<string>> Warned(string body)
    {
        var code = "using System.Linq;\n#nullable enable\npublic class Code\n{\n    public static string? Maybe() => null;\n\n"
            + "    public static object Made()\n    {\n" + body + "\n    }\n}\n";
        var compilation = CSharpCompilation.Create(
            "Reasons",
            [CSharpSyntaxTree.ParseText(code)],
            References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        Assert.Empty(compilation.GetDiagnostics().Where(said => said.Severity == DiagnosticSeverity.Error));
        var said = await compilation.WithAnalyzers([new ReasonsAnalyzer()]).GetAnalyzerDiagnosticsAsync();
        return [.. said.OrderBy(each => each.Location.SourceSpan.Start).Select(each => $"{each.Location.GetLineSpan().StartLinePosition.Line + 1}: {each.Id}")];
    }

    [Fact]
    public async Task A_forgiving_operator_with_no_reason_is_warned_of() =>
        Assert.Equal(["9: PTR001"], await Warned("        return Maybe()!;"));

    [Fact]
    public async Task A_reason_on_the_line_above_or_at_the_end_says_why() =>
        Assert.Empty(await Warned("        // Maybe is never null here\n        var first = Maybe()!;\n        return first + Maybe()!; // nor here"));

    [Fact]
    public async Task A_reason_above_the_statement_holding_it_says_why() =>
        Assert.Empty(await Warned("        // each is never null here\n        return new[] { 1 }\n            .Select(each => Maybe()!)\n            .ToList();"));

    [Fact]
    public async Task A_doc_comment_or_a_comment_further_up_says_nothing() =>
        Assert.Equal(
            ["11: PTR001"],
            await Warned("        // a reason for the line below only\n        var first = 1;\n        return Maybe()!;"));

    [Fact]
    public async Task A_pragma_with_no_reason_is_warned_of() =>
        Assert.Equal(["9: PTR002"], await Warned("#pragma warning disable CS0168\n        int unused;\n#pragma warning restore CS0168\n        return 0;"));

    [Fact]
    public async Task A_pragma_with_its_reason_above_or_after_its_codes_says_why() =>
        Assert.Empty(await Warned(
            "        // declared to show a pragma\n#pragma warning disable CS0168\n        int unused;\n#pragma warning restore CS0168\n"
            + "#pragma warning disable CS0168 // and again\n        int other;\n#pragma warning restore CS0168\n        return 0;"));
}
