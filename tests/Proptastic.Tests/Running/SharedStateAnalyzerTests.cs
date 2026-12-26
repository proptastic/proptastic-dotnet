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

/// <summary>A step that writes a local it captures or a field of the test class, which no schedule resets: PT0014 warns of it.</summary>
public class SharedStateAnalyzerTests
{
    private static readonly List<MetadataReference> References =
    [
        .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path)),
        MetadataReference.CreateFromFile(typeof(Properties).Assembly.Location),
    ];

    /// <summary>What the analyzer says of <paramref name="body"/>, the body of a test method in a class with a field <c>count</c>, each as its line and message.</summary>
    private static async Task<List<string>> Warned(string body)
    {
        var code = "using System.Collections.Generic;\nusing System.Threading;\nusing System.Threading.Tasks;\nusing static Proptastic.Properties;\n"
            + "public class Tests\n{\n    private int count;\n    private static int total;\n    public void Test(int given)\n    {\n"
            + body + "\n    }\n}\n";
        var compilation = CSharpCompilation.Create(
            "Warned",
            [CSharpSyntaxTree.ParseText(code)],
            References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        Assert.Empty(compilation.GetDiagnostics().Where(said => said.Severity == DiagnosticSeverity.Error));
        var said = await compilation.WithAnalyzers([new SharedStateAnalyzer()]).GetAnalyzerDiagnosticsAsync();
        return [.. said.OrderBy(each => each.Location.SourceSpan.Start).Select(each => $"{each.Location.GetLineSpan().StartLinePosition.Line + 1}: {each.Id} {each.GetMessage(System.Globalization.CultureInfo.InvariantCulture)}")];
    }

    private const string Keep = "which every run shares and no schedule resets: keep it in the state Steps(() => …) makes";

    [Fact]
    public async Task A_step_that_writes_a_captured_local_is_warned_of()
    {
        Assert.Equal(
            [
                $"13: PT0014 this step writes taken, a local it captures, {Keep}",
                $"14: PT0014 this step writes taken, a local it captures, {Keep}",
                $"15: PT0014 this step writes taken, a local it captures, {Keep}",
            ],
            await Warned("""
                var taken = 0;
                ForAll(Steps(() => new List<int>())
                    .Step("add", list => list.Add(++taken))
                    .Step("set", Integers(), (list, item) => { taken = item; })
                    .Step("swap", list => Interlocked.Exchange(ref taken, 1)))
                    .Check();
                """));
    }

    [Fact]
    public async Task A_step_that_writes_a_field_of_the_test_class_or_a_parameter_is_warned_of()
    {
        Assert.Equal(
            [
                $"12: PT0014 this step writes count, a field of the test class, {Keep}",
                $"13: PT0014 this step writes total, a field of the test class, {Keep}",
                $"14: PT0014 this step writes given, a parameter it captures, {Keep}",
            ],
            await Warned("""
                ForAll(Steps(() => new List<int>())
                    .Step("count", list => count += 1)
                    .Step("total", list => total--)
                    .StepAsync("given", async list => { await Task.Yield(); given = 2; }))
                    .Check();
                """));
    }

    [Fact]
    public async Task A_step_that_writes_its_own_state_or_locals_and_code_outside_a_step_are_not()
    {
        Assert.Empty(await Warned("""
            var taken = 0;
            taken++;
            count = taken;
            ForAll(Steps(() => new int[1])
                .Step("add", cells => { var mine = 0; mine++; cells[0]++; })
                .Step("read", cells => Record(taken + count + cells[0])))
                .Check();
            var list = new List<System.Action>();
            list.Add(() => taken++);
            """));
    }
}
