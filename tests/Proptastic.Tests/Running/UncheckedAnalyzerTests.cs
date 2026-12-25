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
        MetadataReference.CreateFromFile(typeof(FactAttribute).Assembly.Location),
    ];

    /// <summary>What the analyzer says of <paramref name="body"/>, the body of a test method, each as its line and message.</summary>
    private static Task<List<string>> Warned(string body) =>
        Said("using System.Collections.Generic;\nusing static Proptastic.Properties;\n"
            + "public class Tests\n{\n    public void Test()\n    {\n" + body + "\n    }\n"
            + "    private static Proptastic.Property<int> Made() => ForAll(Integers());\n}\n");

    /// <summary>What the analyzer says of <paramref name="code"/>, a whole file, each as its line and message.</summary>
    private static async Task<List<string>> Said(string code)
    {
        var compilation = CSharpCompilation.Create(
            "Warned",
            [CSharpSyntaxTree.ParseText(code)],
            References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        Assert.Empty(compilation.GetDiagnostics().Where(said => said.Severity == DiagnosticSeverity.Error));
        var said = await compilation.WithAnalyzers([new UncheckedAnalyzer()]).GetAnalyzerDiagnosticsAsync();
        return [.. said.OrderBy(each => each.Location.SourceSpan.Start).Select(each => $"{each.Location.GetLineSpan().StartLinePosition.Line + 1}: {each.Id} {each.GetMessage(System.Globalization.CultureInfo.InvariantCulture)}")];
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

    /// <summary>A test class of xUnit's, with <paramref name="members"/>, and NUnit's and MSTest's attributes as stand-ins.</summary>
    private static string Tested(string members) => """
        using System.Collections.Generic;
        using System.Threading.Tasks;
        using Proptastic;
        using Xunit;
        using static Proptastic.Properties;
        namespace NUnit.Framework { public class TestAttribute : System.Attribute { } }
        namespace Microsoft.VisualStudio.TestTools.UnitTesting
        {
            public class TestMethodAttribute : System.Attribute { }
            public class DataTestMethodAttribute : TestMethodAttribute { }
        }
        public class SlowFactAttribute : FactAttribute { }
        public class Tests
        {
        """ + members + "\n}\n";

    [Fact]
    public async Task A_test_that_returns_a_property_is_warned_of_whatever_its_framework()
    {
        Assert.Equal(
            [
                "15: PT0013 this Property is returned by a test, never checked, so it runs nothing and its test passes: end it with .Check(…)",
                "17: PT0013 this Property is returned by a test, never checked, so it runs nothing and its test passes: end it with .Check(…)",
                "19: PT0013 this Property is returned by a test, never checked, so it runs nothing and its test passes: end it with .Check(…)",
                "21: PT0013 this Property is returned by a test, never checked, so it runs nothing and its test passes: end it with .Check(…)",
                "23: PT0013 this StatefulProperty is returned by a test, never checked, so it runs nothing and its test passes: end it with .Check(…)",
                "25: PT0013 this Property is returned by a test, never checked, so it runs nothing and its test passes: end it with .Check(…)",
                "27: PT0013 this Property is returned by a test, never checked, so it runs nothing and its test passes: end it with .Check(…)",
            ],
            await Said(Tested("""
                [Fact]
                public Property<int> Fact() => ForAll(Integers());
                [Theory, InlineData(1)]
                public Property<int> Theory(int least) => ForAll(Integers().AtLeast(least));
                [SlowFact]
                public Property<int> Derived() => ForAll(Integers());
                [Microsoft.VisualStudio.TestTools.UnitTesting.DataTestMethod]
                public Property<int> MSTest() => ForAll(Integers());
                [NUnit.Framework.Test]
                public StatefulProperty<List<int>> NUnit() => ForAll(Steps(() => new List<int>()).Step("add", Integers(), (list, item) => list.Add(item)));
                [Fact]
                public async Task<Property<int>> Awaited() { await Task.Yield(); return ForAll(Integers()); }
                [Fact]
                public ValueTask<Property<int>> Valued() => new(ForAll(Integers()));
                """)));
    }

    [Fact]
    public async Task Properties_kept_shared_or_checked_elsewhere_are_not_warned_of()
    {
        Assert.Empty(await Said(Tested("""
                private static readonly Property<int> Shared = ForAll(Integers());
                private static Property<int> Helper() => ForAll(Integers()).Tries(10);
                private static void CheckedIn(Property<int> property) => property.Check(number => { });
                [Fact]
                public void UsesShared() => Shared.Check(number => { });
                [Fact]
                public void UsesHelper() => Helper().Check(number => { });
                [Theory, InlineData(1), InlineData(2)]
                public void Rows(int least) => ForAll(Integers().AtLeast(least)).Check(number => { });
                [Fact]
                public void CheckedByACall() => CheckedIn(ForAll(Integers()));
                [Fact]
                public async Task Awaits() { await Task.Yield(); ForAll(Integers()).Check(number => { }); }
                [Fact]
                public void CheckedByACallLater()
                {
                    var built = ForAll(Integers());
                    CheckedIn(built);
                }
                """)));
    }
}
