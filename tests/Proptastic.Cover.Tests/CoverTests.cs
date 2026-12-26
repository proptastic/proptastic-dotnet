using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Threading.Tasks;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Proptastic.Running;
using Proptastic.Search;
using Xunit;
using static Proptastic.Properties;

// Says this assembly has a probe, as a rewritten one does, so a search armed here is guided: its
// properties hit their probes by hand.
[assembly: ProbedAttribute(1)]

namespace Proptastic.Cover.Tests;

/// <summary>
/// <c>proptastic-cover</c>: the code under test rewritten for coverage, each shape the compiler
/// writes, its probes counted when it runs, and every method still compiling.
/// </summary>
[Collection(TakesConsole)]
public class CoverTests
{
    /// <summary>The tests that run the tool's <c>Main</c>, which takes the console over: one at a time.</summary>
    internal const string TakesConsole = "the tool's console";

    /// <summary>The sample's build, as its project wrote it.</summary>
    private static string Sample =>
        typeof(CoverTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(said => said.Key == "CoveredSample").Value!;

    /// <summary>A folder of its own holding the sample, its PDB and the library: a build's output folder, as fuzz's covered build makes it.</summary>
    private static string Build()
    {
        var folder = Path.Combine(Path.GetTempPath(), "proptastic-cover-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        File.Copy(Sample, Path.Combine(folder, "CoveredSample.dll"));
        File.Copy(Path.ChangeExtension(Sample, ".pdb"), Path.Combine(folder, "CoveredSample.pdb"));
        File.Copy(typeof(Probes).Assembly.Location, Path.Combine(folder, "Proptastic.dll"));
        return folder;
    }

    [Fact]
    public void The_code_under_test_is_rewritten_and_still_compiles()
    {
        var folder = Build();
        var covered = Assert.Single(Covering.Rewrite(folder, "Sample.Tests", []));
        Assert.Equal("CoveredSample", covered.Name);
        Assert.True(covered.Probes > 50, $"{covered.Probes} probes");
        Assert.Empty(Jit.Failures(folder, ["CoveredSample"]));
        using var module = ModuleDefinition.ReadModule(Path.Combine(folder, "CoveredSample.dll"));
        var probed = Assert.Single(module.Assembly.CustomAttributes, attribute => attribute.AttributeType.Name == "ProbedAttribute");
        Assert.Equal(covered.Probes, (int)probed.ConstructorArguments[0].Value);
    }

    [Fact]
    public void Code_that_wouldnt_compile_is_found()
    {
        var folder = Build();
        var file = Path.Combine(folder, "CoveredSample.dll");
        using (var module = ModuleDefinition.ReadModule(file, new ReaderParameters { InMemory = true }))
        {
            var sign = module.GetType("CoveredSample.Shapes").Methods.Single(method => method.Name == "Sign");
            var processor = sign.Body.GetILProcessor();
            processor.InsertBefore(sign.Body.Instructions[0], processor.Create(Mono.Cecil.Cil.OpCodes.Pop));
            module.Write(file);
        }
        var failure = Assert.Single(Jit.Failures(folder, ["CoveredSample"]));
        Assert.StartsWith("CoveredSample.Shapes::Sign: ", failure, StringComparison.Ordinal);
    }

    [Fact]
    public void The_tool_says_each_assembly_it_covered_or_why_it_couldnt()
    {
        var folder = Build();
        var (code, said, refused) = Run([folder, "Sample.Tests"]);
        Assert.Equal(0, code);
        Assert.StartsWith("covered\tCoveredSample\t", said, StringComparison.Ordinal);
        Assert.Equal("", refused);
        (code, _, refused) = Run([]);
        Assert.Equal(1, code);
        Assert.StartsWith("proptastic-cover: name the build's folder", refused, StringComparison.Ordinal);
        // A folder of its own: the check loaded the first's library, which Windows keeps open.
        var without = Build();
        File.Delete(Path.Combine(without, "Proptastic.dll"));
        (code, _, refused) = Run([without, "Sample.Tests"]);
        Assert.Equal(1, code);
        Assert.Contains("has no Proptastic.dll", refused, StringComparison.Ordinal);
    }

    /// <summary>The tool run with <paramref name="args"/>: its exit code, and what it said on stdout and stderr.</summary>
    internal static (int Code, string Said, string Refused) Run(string[] args)
    {
        var (said, refused) = (new StringWriter(), new StringWriter());
        var (@out, error) = (Console.Out, Console.Error);
        Console.SetOut(said);
        Console.SetError(refused);
        try
        {
            var main = typeof(Covering).Assembly.EntryPoint!;
            return ((int)main.Invoke(null, [args])!, said.ToString(), refused.ToString());
        }
        finally
        {
            Console.SetOut(@out);
            Console.SetError(error);
        }
    }

    [Fact]
    public void A_rewritten_assembly_is_left_as_it_is()
    {
        var folder = Build();
        Covering.Rewrite(folder, "Sample.Tests", []);
        var again = Assert.Single(Covering.Rewrite(folder, "Sample.Tests", []));
        Assert.Equal(0, again.Probes);
    }

    [Fact]
    public void The_same_build_is_rewritten_the_same_way()
    {
        var first = Build();
        var second = Build();
        Covering.Rewrite(first, "Sample.Tests", []);
        Covering.Rewrite(second, "Sample.Tests", []);
        Assert.Equal(Ids(first), Ids(second));
    }

    [Fact]
    public void A_folder_without_the_library_is_refused()
    {
        var folder = Build();
        File.Delete(Path.Combine(folder, "Proptastic.dll"));
        var refused = Assert.Throws<InvalidOperationException>(() => Covering.Rewrite(folder, "Sample.Tests", []));
        Assert.Contains("has no Proptastic.dll", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Only_the_code_under_test_is_chosen_unless_names_are_given()
    {
        var folder = Build();
        foreach (var name in new[] { "Sample.Tests", "xunit.core", "Microsoft.Testing.Platform", "Packaged" })
        {
            File.WriteAllText(Path.Combine(folder, name + ".dll"), "");
            if (name != "Packaged")
            {
                File.WriteAllText(Path.Combine(folder, name + ".pdb"), "");
            }
        }
        Assert.Equal(["CoveredSample"], Covering.Chosen(folder, "Sample.Tests", []).Select(Path.GetFileNameWithoutExtension));
        Assert.Equal(["Packaged"], Covering.Chosen(folder, "Sample.Tests", ["Packaged"]).Select(Path.GetFileNameWithoutExtension));
    }

    [Fact]
    public void A_referenced_project_with_its_pdb_embedded_is_rewritten_and_keeps_it_but_a_package_isnt()
    {
        var folder = Build();
        var file = Path.Combine(folder, "CoveredSample.dll");
        using (var module = ModuleDefinition.ReadModule(file, new ReaderParameters { InMemory = true, ReadSymbols = true }))
        {
            module.Write(file, new WriterParameters { WriteSymbols = true, SymbolWriterProvider = new EmbeddedPortablePdbWriterProvider() });
        }
        File.Delete(Path.ChangeExtension(file, ".pdb"));
        File.Copy(file, Path.Combine(folder, "Packaged.dll"));
        File.WriteAllText(Path.Combine(folder, "Sample.Tests.deps.json"), """
            {
              "targets": { ".NETCoreApp,Version=v10.0": {
                "CoveredSample/1.0.0": { "runtime": { "CoveredSample.dll": {} } },
                "Packaged/2.0.0": { "runtime": { "lib/net10.0/Packaged.dll": {} } }
              } },
              "libraries": {
                "CoveredSample/1.0.0": { "type": "project" },
                "Packaged/2.0.0": { "type": "package" }
              }
            }
            """);
        var covered = Assert.Single(Covering.Rewrite(folder, "Sample.Tests", []));
        Assert.True(covered.Probes > 50, $"{covered.Probes} probes");
        Assert.False(File.Exists(Path.ChangeExtension(file, ".pdb")));
        Assert.True(Covering.HasSymbols(file));
        Assert.Empty(Jit.Failures(folder, ["CoveredSample"]));
    }

    [Fact]
    public void A_probes_id_is_its_methods_and_its_place()
    {
        Assert.Equal(Rewriter.Id("A::M()", 0), Rewriter.Id("A::M()", 0));
        Assert.NotEqual(Rewriter.Id("A::M()", 0), Rewriter.Id("A::M()", 1));
        Assert.NotEqual(Rewriter.Id("A::M()", 0), Rewriter.Id("A::N()", 0));
        Assert.True(Rewriter.Id("A::M()", 0) >= 0);
    }

    [Fact]
    public async Task Each_way_through_the_code_reaches_edges_of_its_own()
    {
        var folder = Build();
        Covering.Rewrite(folder, "Sample.Tests", []);
        var context = new Sharing(folder);
        var shapes = context.LoadFromAssemblyPath(Path.Combine(folder, "CoveredSample.dll")).GetType("CoveredSample.Shapes")!;
        Assert.True(Probes.Loaded(shapes.Assembly) > 50);
        var positive = Reached(() => shapes.GetMethod("Sign")!.Invoke(null, [5]));
        var negative = Reached(() => shapes.GetMethod("Sign")!.Invoke(null, [-5]));
        Assert.NotEmpty(positive.Except(negative));
        Assert.NotEmpty(negative.Except(positive));
        var parsed = Reached(() => shapes.GetMethod("Parsed")!.Invoke(null, ["12"]));
        var refused = Reached(() => shapes.GetMethod("Parsed")!.Invoke(null, ["twelve"]));
        Assert.NotEmpty(refused.Except(parsed));
        Assert.Equal(3, await (Task<int>)shapes.GetMethod("Later")!.Invoke(null, [345])!);
        Assert.Equal([0, 2, 4], (IEnumerable<int>)shapes.GetMethod("Evens")!.Invoke(null, [5])!);
    }

    [Fact]
    public void A_search_of_code_with_probes_keeps_what_reached_further_for_the_next_search()
    {
        var folder = Directory.CreateTempSubdirectory("proptastic-guided").FullName;
        var first = Searched(folder, "1000");
        Assert.Equal("STARTED\t" + typeof(CoverTests).FullName + "#Guided\t1", first[0]);
        var searched = first[^1].Split('\t');
        Assert.Equal("SEARCHED", searched[0]);
        Assert.Equal("300", searched[1]);
        var kept = int.Parse(searched[3], System.Globalization.CultureInfo.InvariantCulture);
        Assert.InRange(kept, 2, 300);
        // each of the four probes passed, of the one the assembly says it has: by hand, not rewritten
        Assert.Equal("4", searched[4]);
        var fuzz = Assert.Single(Directory.GetDirectories(Path.Combine(folder, "fuzz")));
        Assert.Equal(kept, Directory.GetFiles(fuzz, "*.txt").Length);
        var again = Searched(folder, "1000")[^1].Split('\t');
        Assert.Equal(("SEARCHED", "4"), (again[0], again[4]));
        Assert.Equal(kept, Directory.GetFiles(fuzz, "*.txt").Length);
        var none = Directory.CreateTempSubdirectory("proptastic-guided").FullName;
        Searched(none, "0");
        Assert.False(Directory.Exists(Path.Combine(none, "fuzz")));
    }

    /// <summary>What a guided search of 300 tries said, its files in <paramref name="folder"/>, keeping at most <paramref name="keep"/>.</summary>
    private static List<string> Searched(string folder, string keep)
    {
        var heard = new Heard();
        var settings = new Dictionary<string, string>
        {
            ["PROPTASTIC_DIR"] = Path.Combine(folder, "run"),
            ["PROPTASTIC_CORPUS"] = Path.Combine(folder, "corpus"),
            ["PROPTASTIC_TRIES"] = "300",
            ["PROPTASTIC_FUZZ_KEEP"] = keep,
            [Arming.Variable] = typeof(CoverTests).FullName + "#Guided",
            [Arming.SeedVariable] = "0x5eed",
        };
        using (Settings.Within(settings))
        using (Armed.Answering(() => heard))
        {
            ForAll(Integers()).Check(
                number =>
                {
                    Probes.Hit(number > 0 ? 1 : 2);
                    Probes.Hit(number % 3 == 0 ? 3 : 4);
                },
                "Guided");
        }
        return heard.Lines;
    }

    /// <summary>The answers a search gave, each line's fields a tab between.</summary>
    private sealed class Heard : IAnswers
    {
        internal List<string> Lines { get; } = [];

        public bool Stopping => false;

        public void Say(params string[] fields) => Lines.Add(string.Join('\t', fields));
    }

    [Fact]
    public void Each_comparison_keeps_what_it_compared_with_and_still_answers()
    {
        var folder = Build();
        Covering.Rewrite(folder, "Sample.Tests", []);
        var shapes = new Sharing(folder).LoadFromAssemblyPath(Path.Combine(folder, "CoveredSample.dll")).GetType("CoveredSample.Shapes")!;
        object Call(string name, params object[] args) => shapes.GetMethod(name)!.Invoke(null, args)!;
        Compares.Keep(true);
        try
        {
            StillAnswers(Call);
            Assert.Contains(123_456_789L, Compares.KeptNumbers.ToArray());
            Assert.Contains(5_000_000_000L, Compares.KeptNumbers.ToArray());
            Assert.Contains(3L, Compares.KeptNumbers.ToArray());
            Assert.Contains(9L, Compares.KeptNumbers.ToArray());
            Assert.Contains(0xFEL, Compares.KeptNumbers.ToArray());
            Assert.DoesNotContain(7L, Compares.KeptNumbers.ToArray());
            Assert.Equal(["proptastic", "other", "same"], Compares.KeptTexts.ToArray());
            Assert.Throws<TargetInvocationException>(() => Call("Same", [null!]));
        }
        finally
        {
            Compares.Keep(false);
        }
        Assert.Equal(true, Call("Magic", 123_456_789));
        Assert.Empty(Compares.KeptNumbers.ToArray());
    }

    /// <summary>The sample's comparisons, rewritten, answer as they did, each called through <paramref name="call"/>.</summary>
    private static void StillAnswers(Func<string, object[], object> call)
    {
        Assert.Equal(false, call("Magic", [7]));
        Assert.Equal(true, call("Magic", [123_456_789]));
        Assert.Equal(false, call("Wide", [3L]));
        Assert.Equal(true, call("Before", [3, 9]));
        Assert.Equal(false, call("Headed", [new byte[] { 0xCA, 0x00 }]));
        Assert.Equal(false, call("Word", ["prop"]));
        Assert.Equal(true, call("NotWord", ["word"]));
        Assert.Equal(false, call("Same", ["different"]));
        Assert.Equal(true, call("Same", ["same"]));
    }

    [Theory]
    [InlineData("ldc.i4", 32)]
    [InlineData("ldc.i8", 64)]
    [InlineData("conv.i8", 64)]
    [InlineData("ldelem.u1", 32)]
    [InlineData("ldind.i2", 32)]
    [InlineData("conv.i1", 32)]
    [InlineData("add", null)]
    public void A_values_width_is_what_the_il_says_where_it_says(string pushed, int? width)
    {
        var producer = pushed switch
        {
            "ldc.i4" => Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldc_I4, 1),
            "ldc.i8" => Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldc_I8, 1L),
            "conv.i8" => Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Conv_I8),
            "ldelem.u1" => Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldelem_U1),
            "ldind.i2" => Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldind_I2),
            "conv.i1" => Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Conv_I1),
            _ => Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Add),
        };
        using var module = ModuleDefinition.CreateModule("Widths", ModuleKind.Dll);
        var method = new MethodDefinition("M", Mono.Cecil.MethodAttributes.Static, module.TypeSystem.Void);
        Assert.Equal(width, Comparisons.Width(method, producer));
    }

    /// <summary>The edges <paramref name="run"/> reached.</summary>
    private static HashSet<int> Reached(Action run)
    {
        Probes.Clear();
        run();
        var live = Probes.Live.ToArray();
        return [.. Enumerable.Range(0, live.Length).Where(edge => live[edge] != 0)];
    }

    /// <summary>Every probe id of the rewritten sample in <paramref name="folder"/>, in order.</summary>
    private static List<int> Ids(string folder)
    {
        using var module = ModuleDefinition.ReadModule(Path.Combine(folder, "CoveredSample.dll"));
        return [.. module.GetTypes().SelectMany(type => type.Methods).Where(method => method.HasBody)
            .SelectMany(method => method.Body.Instructions)
            .Where(instruction => instruction.Next?.Operand is MethodReference { Name: "Hit" } && instruction.Operand is int)
            .Select(instruction => (int)instruction.Operand)];
    }

    /// <summary>Loads the rewritten code from its folder, sharing the test's own library, whose counts it reads.</summary>
    private sealed class Sharing(string folder) : AssemblyLoadContext(isCollectible: true)
    {
        protected override Assembly? Load(AssemblyName name)
        {
            var file = Path.Combine(folder, name.Name + ".dll");
            return name.Name != "Proptastic" && File.Exists(file) ? LoadFromAssemblyPath(file) : null;
        }
    }
}
