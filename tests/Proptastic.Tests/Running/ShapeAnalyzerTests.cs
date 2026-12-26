using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Proptastic.Shape;
using Xunit;

namespace Proptastic.Tests.Running;

/// <summary>The code's shape, AGENTS.md's rule 16: PTS001 holds a method to 25 lines, PTS002 to 4 parameters.</summary>
public class ShapeAnalyzerTests
{
    private static readonly List<MetadataReference> References =
    [
        .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path)),
    ];

    /// <summary>What the analyzers say of <paramref name="code"/>, a whole file, each as its line and message, under <paramref name="settings"/>.</summary>
    private static async Task<List<string>> Said(string code, params (string Key, string Value)[] settings)
    {
        var compilation = CSharpCompilation.Create(
            "Shaped",
            [CSharpSyntaxTree.ParseText(code)],
            References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        Assert.Empty(compilation.GetDiagnostics().Where(said => said.Severity == DiagnosticSeverity.Error));
        var options = new AnalyzerOptions([], new Settings(settings.ToImmutableDictionary(setting => setting.Key, setting => setting.Value)));
        var said = await compilation
            .WithAnalyzers([new MethodLengthAnalyzer(), new ParameterCountAnalyzer()], options)
            .GetAnalyzerDiagnosticsAsync();
        return [.. said.OrderBy(each => each.Location.SourceSpan.Start).Select(each => $"{each.Location.GetLineSpan().StartLinePosition.Line + 1}: {each.Id} {each.GetMessage(CultureInfo.InvariantCulture)}")];
    }

    /// <summary>A class holding a method <c>Long</c>, its body's braces on lines of their own and <paramref name="statements"/> lines between, each after <paramref name="before"/>.</summary>
    private static string Method(int statements, string before = "") =>
        "class Shaped\n{\n    int Long()\n    {\n        var total = 0;\n"
        + string.Concat(Enumerable.Repeat(before + "        total++;\n", statements - 2))
        + "        return total;\n    }\n}\n";

    [Fact]
    public async Task A_body_of_25_lines_braces_included_fits()
    {
        Assert.Empty(await Said(Method(23)));
    }

    [Fact]
    public async Task A_body_of_26_lines_is_warned_of_at_its_name()
    {
        Assert.Equal(
            ["3: PTS001 Shaped.Long() is 26 lines long, past 25: split it and name the pieces (AGENTS.md, rule 16)"],
            await Said(Method(24)));
    }

    [Fact]
    public async Task Blank_lines_and_comments_are_not_counted()
    {
        Assert.Empty(await Said(Method(23, "\n        // a comment\n        /* and another */\n")));
    }

    [Fact]
    public async Task A_string_over_several_lines_counts_each()
    {
        var code = "class Shaped\n{\n    string Long()\n    {\n        return \"\"\"\n"
            + string.Concat(Enumerable.Repeat("            a line\n", 22)) + "            \"\"\";\n    }\n}\n";
        Assert.Equal(
            ["3: PTS001 Shaped.Long() is 26 lines long, past 25: split it and name the pieces (AGENTS.md, rule 16)"],
            await Said(code));
    }

    [Fact]
    public async Task A_string_over_several_lines_counts_once_where_the_settings_say()
    {
        var code = "class Shaped\n{\n    string Long()\n    {\n        return \"\"\"\n"
            + string.Concat(Enumerable.Repeat("            a line\n", 22)) + "            \"\"\";\n    }\n}\n";
        Assert.Empty(await Said(code, ("proptastic_shape.count_string_lines", "false")));
    }

    [Fact]
    public async Task An_expression_body_and_an_accessor_are_measured()
    {
        var code = "class Shaped\n{\n    int Long() =>\n"
            + string.Concat(Enumerable.Repeat("        1 +\n", 25)) + "        1;\n"
            + "    int Got\n    {\n        get\n        {\n"
            + string.Concat(Enumerable.Repeat("            _ = 1;\n", 24)) + "            return 1;\n        }\n    }\n}\n";
        Assert.Equal(
            [
                "3: PTS001 Shaped.Long() is 27 lines long, past 25: split it and name the pieces (AGENTS.md, rule 16)",
                "32: PTS001 Shaped.Got.get is 27 lines long, past 25: split it and name the pieces (AGENTS.md, rule 16)",
            ],
            await Said(code));
    }

    [Fact]
    public async Task The_limit_is_the_settings()
    {
        Assert.Empty(await Said(Method(24), ("proptastic_shape.max_method_lines", "26")));
    }

    [Fact]
    public async Task Four_parameters_fit_and_five_are_warned_of()
    {
        Assert.Equal(
            ["4: PTS002 Shaped.Five(int, int, int, int, int) takes 5 parameters, past 4: they're a type waiting to be named (AGENTS.md, rule 16)"],
            await Said("""
                class Shaped
                {
                    void Four(int a, int b, int c, int d) { }
                    void Five(int a, int b, int c, int d, int e) { }
                }
                """));
    }

    [Fact]
    public async Task A_local_function_is_held_too()
    {
        Assert.Equal(
            ["6: PTS002 Five(int, int, int, int, int) takes 5 parameters, past 4: they're a type waiting to be named (AGENTS.md, rule 16)"],
            await Said("""
                class Shaped
                {
                    void Outer()
                    {
                        Five(1, 2, 3, 4, 5);
                        static void Five(int a, int b, int c, int d, int e) { }
                    }
                }
                """));
    }

    [Fact]
    public async Task Only_the_declaration_is_counted_never_its_override_implementation_constructor_or_callers_information()
    {
        Assert.Equal(
            [
                "2: PTS002 IFive.Five(int, int, int, int, int) takes 5 parameters, past 4: they're a type waiting to be named (AGENTS.md, rule 16)",
                "3: PTS002 Base.Five(int, int, int, int, int) takes 5 parameters, past 4: they're a type waiting to be named (AGENTS.md, rule 16)",
            ],
            await Said("""
            using System.Runtime.CompilerServices;
            interface IFive { void Five(int a, int b, int c, int d, int e); }
            abstract class Base { public abstract void Five(int a, int b, int c, int d, int e); }
            class Shaped : Base, IFive
            {
                Shaped(int a, int b, int c, int d, int e) { }
                public override void Five(int a, int b, int c, int d, int e) { }
                void IFive.Five(int a, int b, int c, int d, int e) { }
                void Told(int a, int b, int c, int d, [CallerMemberName] string test = "", [CallerLineNumber] int line = 0) { }
            }
            """));
    }

    [Fact]
    public async Task A_type_the_settings_name_is_left_out_with_those_inside_it()
    {
        Assert.Empty(await Said(
            """
            namespace Fluent;
            class Property<T> { void Example(T a, T b, T c, T d, T e) { } class Inner { void Five(int a, int b, int c, int d, int e) { } } }
            """,
            ("proptastic_shape.parameters_exempt_types", "Other, Fluent.Property")));
    }

    /// <summary>Settings an <c>.editorconfig</c> would give every file.</summary>
    private sealed class Settings(ImmutableDictionary<string, string> values) : AnalyzerConfigOptionsProvider
    {
        public override AnalyzerConfigOptions GlobalOptions => new Values(values);

        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => new Values(values);

        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => new Values(values);
    }

    /// <summary>The settings of one file.</summary>
    private sealed class Values(ImmutableDictionary<string, string> values) : AnalyzerConfigOptions
    {
        public override bool TryGetValue(string key, [NotNullWhen(true)] out string? value) => values.TryGetValue(key, out value);
    }
}
