using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Proptastic.Unity;
using Xunit;

namespace Proptastic.Cover.Tests;

/// <summary>
/// The rewrite Unity's editor gives what it compiles, through the package's post-processor: the
/// tests that use proptastic and what they reference, in the editor, and nothing else.
/// </summary>
public class UnityRewriteTests
{
    private static readonly string[] Editor = ["UNITY_EDITOR", "UNITY_EDITOR_WIN"];

    /// <summary>What tests are compiled against: proptastic and its Proptastic.Sync.</summary>
    private static readonly string[] Tests = [typeof(Properties).Assembly.Location, typeof(Proptastic.Sync.Points).Assembly.Location];

    private static readonly HashSet<string> Listed = new(StringComparer.Ordinal) { "Game" };

    private static string Sample =>
        typeof(UnityRewriteTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(said => said.Key == "SwitchedSample").Value!;

    private static Compiled Editing(string name, params string[] defines) => new(name, [.. Editor, .. defines], []);

    [Fact]
    public void The_editors_tests_and_what_they_reference_are_rewritten()
    {
        Assert.True(Rewrite.Wanted(new Compiled("Game.Tests", Editor, Tests), Listed));
        Assert.True(Rewrite.Wanted(Editing("Game"), Listed));
        Assert.False(Rewrite.Wanted(Editing("Menus"), Listed));
        Assert.False(Rewrite.Wanted(Editing("Game", Rewrite.Kept), Listed));
    }

    [Fact]
    public void Without_a_list_the_code_under_test_is_what_asks()
    {
        Assert.False(Rewrite.Wanted(Editing("Game"), null));
        Assert.True(Rewrite.Wanted(Editing("Game", Rewrite.Define), null));
        Assert.Null(Rewrite.Listed(Path.Combine(Path.GetTempPath(), "proptastic-no-project-" + Guid.NewGuid().ToString("N"))));
    }

    [Fact]
    public void The_list_is_one_name_a_line_from_the_projects_library()
    {
        var project = Directory.CreateTempSubdirectory("proptastic-unity-").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(project, "Library", "Proptastic"));
            File.WriteAllText(Path.Combine(project, Rewrite.CodeUnderTest), "Game\nGame.Rules\n");
            Assert.Equal(["Game", "Game.Rules"], Rewrite.Listed(project)!.Order(StringComparer.Ordinal));
        }
        finally
        {
            Directory.Delete(project, recursive: true);
        }
    }

    [Fact]
    public void A_players_assemblies_and_unitys_own_are_never_rewritten()
    {
        Assert.False(Rewrite.Wanted(new Compiled("Game.Tests", ["UNITY_STANDALONE_WIN"], Tests), Listed));
        Assert.False(Rewrite.Wanted(new Compiled("Game", ["UNITY_STANDALONE_WIN", Rewrite.Define], []), Listed));
        Assert.False(Rewrite.Wanted(new Compiled("Unity.Proptastic.CodeGen", Editor, Tests), Listed));
    }

    [Fact]
    public void Tests_kept_as_compiled_are_marked_so_not_rewritten()
    {
        var (image, _) = Rewrite.Rewritten(SampleFiles(), new Compiled("SwitchedSample", [.. Editor, Rewrite.Kept], Tests), Listed);
        using var module = ModuleDefinition.ReadModule(new MemoryStream(image));
        Assert.DoesNotContain(module.Assembly.CustomAttributes, attribute => attribute.AttributeType.Name == "SwitchPointsAttribute");
        var kept = Assert.Single(module.Assembly.CustomAttributes, attribute => attribute.AttributeType.Name == "AssemblyMetadataAttribute");
        Assert.Equal(["Proptastic.Rewrite", "false"], kept.ConstructorArguments.Select(argument => (string)argument.Value));
    }

    [Fact]
    public void Tests_compiled_before_the_code_under_test_was_listed_are_marked_so()
    {
        var (unlisted, _) = Rewrite.Rewritten(SampleFiles(), new Compiled("SwitchedSample", Editor, Tests), null);
        var (asked, _) = Rewrite.Rewritten(SampleFiles(), new Compiled("SwitchedSample", [.. Editor, Rewrite.Define], Tests), null);
        var (listed, _) = Rewrite.Rewritten(SampleFiles(), new Compiled("SwitchedSample", Editor, Tests), Listed);
        Assert.Equal(["Proptastic.CodeUnderTest=unlisted"], Metadata(unlisted));
        Assert.Empty(Metadata(asked));
        Assert.Empty(Metadata(listed));
    }

    private static List<string> Metadata(byte[] image)
    {
        using var module = ModuleDefinition.ReadModule(new MemoryStream(image));
        return [.. module.Assembly.CustomAttributes.Where(attribute => attribute.AttributeType.Name == "AssemblyMetadataAttribute")
            .Select(attribute => $"{attribute.ConstructorArguments[0].Value}={attribute.ConstructorArguments[1].Value}")];
    }

    private static (byte[] Image, byte[] Symbols) SampleFiles() => (File.ReadAllBytes(Sample), File.ReadAllBytes(Path.ChangeExtension(Sample, ".pdb")));

    [Fact]
    public void Code_under_test_that_references_no_proptastic_calls_the_sync_the_rewrite_holds()
    {
        var (image, _) = Rewrite.Rewritten(SampleFiles(), new Compiled("SwitchedSample", Editor, [typeof(object).Assembly.Location]), Listed);
        using var module = ModuleDefinition.ReadModule(new MemoryStream(image));
        Assert.Single(module.Assembly.CustomAttributes, attribute => attribute.AttributeType.Name == "SwitchPointsAttribute");
        Assert.Contains(module.AssemblyReferences, reference => reference.Name == "Proptastic.Sync");
        var locked = module.GetType("SwitchedSample.Ledger").Methods.Single(method => method.Name == "Locked").Body.Instructions
            .Where(instruction => instruction.OpCode.Code is Code.Call && instruction.Operand is MethodReference { DeclaringType.Name: "Points" })
            .Select(instruction => ((MethodReference)instruction.Operand).Name);
        Assert.Equal(["MonitorEnter", "MonitorExit"], locked.Where(name => name.StartsWith("Monitor", StringComparison.Ordinal)));
    }
}
