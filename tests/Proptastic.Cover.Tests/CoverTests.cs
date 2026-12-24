using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Threading.Tasks;
using Mono.Cecil;
using Proptastic.Search;
using Xunit;

namespace Proptastic.Cover.Tests;

/// <summary>
/// <c>proptastic-cover</c>: the code under test rewritten for coverage, each shape the compiler
/// writes, its probes counted when it runs, and every method still compiling.
/// </summary>
public class CoverTests
{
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
    private static (int Code, string Said, string Refused) Run(string[] args)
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
