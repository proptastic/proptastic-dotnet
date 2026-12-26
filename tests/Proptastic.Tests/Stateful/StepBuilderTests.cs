using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Proptastic.Generators;
using Xunit;

namespace Proptastic.Tests.Stateful;

/// <summary>The step builder run as the compiler runs it: what it writes, and the interfaces it refuses (decision 38).</summary>
public class StepBuilderTests
{
    /// <summary>The assemblies a compilation of a test's own code references: the runtime's and proptastic's.</summary>
    private static readonly List<MetadataReference> References =
    [
        .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path)),
        MetadataReference.CreateFromFile(typeof(StepBuilderAttribute).Assembly.Location),
    ];

    /// <summary>The step builder's errors for <paramref name="code"/>, and what the compiled whole said wrong, each as its id and message.</summary>
    private static (List<string> Refused, List<string> Compiled) Built(string code, LanguageVersion version = LanguageVersion.Latest)
    {
        var compilation = CSharpCompilation.Create(
            "Built",
            [CSharpSyntaxTree.ParseText("using Proptastic;\nnamespace Bank {\n" + code + "\n}", new CSharpParseOptions(version))],
            References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        CSharpGeneratorDriver.Create([new StepBuilderGenerator().AsSourceGenerator()], parseOptions: new CSharpParseOptions(version))
            .RunGeneratorsAndUpdateCompilation(compilation, out var output, out var refused);
        var compiled = output.GetDiagnostics().Where(said => said.Severity == DiagnosticSeverity.Error);
        return ([.. refused.Select(Said)], [.. compiled.Select(Said)]);
    }

    private static string Said(Diagnostic said) => said.Id + ": " + said.GetMessage(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>The one error the step builder gives <paramref name="code"/>.</summary>
    private static string Refusal(string code) => Assert.Single(Built(code).Refused);

    [Fact]
    public void An_interface_of_steps_compiles_with_its_steps_and_pins()
    {
        var (refused, compiled) = Built(
            """
            [StepBuilder]
            public interface IBanking
            {
                [Handle("account")] int Open();
                void Deposit([Handle("account")] int @event, long amount);
                int Count();
                static int Opened() => 0;
            }
            """);
        Assert.Empty(refused);
        Assert.Empty(compiled);
    }

    [Fact]
    public void What_it_writes_compiles_as_the_csharp_9_unity_compiles()
    {
        var (refused, compiled) = Built(
            """
            [StepBuilder]
            public interface IBanking
            {
                [Handle("account")] int Open();
                void Deposit([Handle("account")] int account, long amount);
                System.Threading.Tasks.Task Audit(string by);
            }
            """,
            LanguageVersion.CSharp9);
        Assert.Empty(refused);
        Assert.Empty(compiled);
    }

    [Fact]
    public void A_step_named_as_another_or_as_the_builders_own_is_a_compile_error_saying_why()
    {
        Assert.Equal(
            "PT0003: two steps called Pay: a pin names a step by its name",
            Refusal("[StepBuilder] public interface IPay { void Pay(); void Pay(long cents); }"));
        Assert.Equal(
            "PT0004: a step can't be called When: PaySteps has a method of that name already",
            Refusal("[StepBuilder] public interface IPay { void When(); }"));
        Assert.Equal(
            "PT0004: a step can't be called StepAsync: PaySteps has a method of that name already",
            Refusal("[StepBuilder] public interface IPay { void StepAsync(); }"));
    }

    [Fact]
    public void A_handle_on_a_step_that_returns_nothing_is_a_compile_error_saying_why()
    {
        Assert.Equal(
            "PT0009: [Handle(\"account\")] keeps what a step returns, and Open returns nothing",
            Refusal("[StepBuilder] public interface IPay { [Handle(\"account\")] System.Threading.Tasks.Task Open(); }"));
    }

    [Fact]
    public void A_step_whose_arguments_can_t_be_drawn_is_a_compile_error_saying_why()
    {
        Assert.Equal(
            "PT0005: a step can't be generic: each argument is drawn from a typed domain",
            Refusal("[StepBuilder] public interface IPay { void Pay<T>(T cents); }"));
        Assert.Equal(
            "PT0006: a step takes at most 6 arguments, as .Step(…) does: Pay takes 7",
            Refusal("[StepBuilder] public interface IPay { void Pay(int a, int b, int c, int d, int e, int f, int g); }"));
        Assert.Equal(
            "PT0007: a step's argument can't be ref: each is drawn, and given as a value",
            Refusal("[StepBuilder] public interface IPay { void Pay(ref int cents); }"));
        Assert.Equal(
            "PT0007: a step's argument can't be params: each is drawn, and given as a value",
            Refusal("[StepBuilder] public interface IPay { void Pay(params int[] cents); }"));
    }

    [Fact]
    public void An_interface_that_can_t_be_a_step_builder_s_is_refused()
    {
        Assert.Equal(
            "PT0001: [StepBuilder]'s interface can't be generic: IPay's steps' arguments are typed",
            Refusal("[StepBuilder] public interface IPay<T> { void Pay(T cents); }"));
        Assert.Equal(
            "PT0002: IPay has no method without a body, so no step to take",
            Refusal("[StepBuilder] public interface IPay { void Pay() { } }"));
        Assert.Equal(
            "PT0008: [StepBuilder]'s interface goes in a namespace, not inside a type, so its steps' types can go beside it: IPay",
            Refusal("public class Outer { [StepBuilder] public interface IPay { void Pay(); } }"));
    }

    [Fact]
    public void Handles_are_refused_where_they_can_t_be_kept_or_named()
    {
        Assert.Equal(
            "PT0009: [Handle(\"account\")] keeps what a step returns, and Open returns nothing",
            Refusal("[StepBuilder] public interface IBank { [Handle(\"account\")] void Open(); }"));
        Assert.Equal(
            "PT0010: handles are named as a word a number can follow, such as \"account\": \"account1\"",
            Refusal("[StepBuilder] public interface IBank { [Handle(\"account1\")] int Open(); }"));
        Assert.Equal(
            "PT0011: a step is called Account too: the handles' reference, Account(1), takes the step's name",
            Refusal("[StepBuilder] public interface IBank { [Handle(\"account\")] int Open(); void Account(); }"));
        Assert.Equal(
            "PT0012: the handles \"account\" hold int and string: give each name one type",
            Refusal("[StepBuilder] public interface IBank { [Handle(\"account\")] int Open(); void Close([Handle(\"account\")] string account); }"));
    }
}
