using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using Proptastic.Running;
using Proptastic.Specs;
using Xunit;

namespace Proptastic.Tests.Specs;

/// <summary>Building the models before the tests: each spec's graph dumped by TLC beside it, and the Lean models built.</summary>
public class ModelsBuildTests
{
    private const string Skipped = "PROPTASTIC_TEST_TLC names no TLC: sh scripts/tlc.sh <folder>";

    private static readonly string Project = Path.GetFullPath(Path.Combine(Here(), "..", ".."));

    private static string? Jar => Environment.GetEnvironmentVariable("PROPTASTIC_TEST_TLC") is { Length: > 0 } jar ? jar : null;

    private static string Here([CallerFilePath] string file = "") => file;

    /// <summary>A project folder of its own, <paramref name="files"/> written into its <c>models/tla</c>, each by its name.</summary>
    private static string Folder(Dictionary<string, string> files)
    {
        var root = Directory.CreateTempSubdirectory("proptastic-models-test-").FullName;
        var tla = Path.Combine(root, "models", "tla");
        Directory.CreateDirectory(tla);
        foreach (var (name, text) in files)
        {
            File.WriteAllText(Path.Combine(tla, name), text);
        }
        return root;
    }

    private static ModelsPlace Place(string root, Tlc? tlc = null) => new(Path.Combine(root, "models"), tlc, root);

    private static Lake NoLake => new(["/nowhere"]);

    [Fact]
    public void The_specs_are_those_with_a_config_of_their_own_name()
    {
        var root = Folder(new() { ["B.tla"] = "", ["B.cfg"] = "", ["A.tla"] = "", ["A.cfg"] = "", ["C.cfg"] = "", ["D.tla"] = "" });
        Assert.Equal(["A", "B"], Place(root).Followed);
        Assert.Empty(Place(Path.Combine(root, "nowhere")).Followed);
    }

    [Fact]
    public void Without_TLC_a_spec_cant_be_checked_once_the_lean_models_are_built()
    {
        var root = Folder(new() { ["A.tla"] = "", ["A.cfg"] = "", ["B.tla"] = "", ["B.cfg"] = "" });
        Directory.CreateDirectory(Path.Combine(root, "models", "lean"));
        File.WriteAllText(Path.Combine(root, "models", "lean", "lakefile.toml"), "");
        var place = Place(root);
        var failure = Assert.Throws<ModelsFailure>(() => place.Built(NoLake));
        Assert.Equal("proptastic: set PROPTASTIC_TLC to TLC's tla2tools.jar, to check models/tla/A.tla", failure.Message);
        Assert.StartsWith("proptastic: Lean's lake isn't installed, so the Lean models in models/lean weren't built: install elan", Assert.Single(failure.Said), StringComparison.Ordinal);
        Assert.Equal(failure.Message, Assert.Throws<ModelsFailure>(place.Checked).Message);
    }

    [Fact]
    public void A_spec_that_cant_be_read_or_followed_is_said()
    {
        var tlc = Tlc.At("/tla2tools.jar");
        var work = Directory.CreateTempSubdirectory("proptastic-models-work-").FullName;
        Assert.StartsWith("proptastic: couldn't read models/tla/A.tla: ", Assert.Throws<ModelsFailure>(() => Place(Folder(new() { ["A.cfg"] = "" }), tlc).Dumped("A", work)).Message, StringComparison.Ordinal);
        Assert.StartsWith("proptastic: couldn't read models/tla/A.cfg: ", Assert.Throws<ModelsFailure>(() => Place(Folder(new() { ["A.tla"] = "" }), tlc).Dumped("A", work)).Message, StringComparison.Ordinal);
        Assert.Equal(
            "proptastic: models/tla/A.tla can't be followed: the spec has no MODULE line",
            Assert.Throws<ModelsFailure>(() => Place(Folder(new() { ["A.tla"] = "VARIABLE x", ["A.cfg"] = "" }), tlc).Dumped("A", work)).Message);
    }

    [Fact]
    public void A_graph_is_the_same_whatever_its_lines_order()
    {
        var root = Folder(new() { ["one.dot"] = "a\nb\n", ["two.dot"] = "b\r\na", ["three.dot"] = "a\nc\n" });
        string File(string name) => Path.Combine(root, "models", "tla", name);
        Assert.True(ModelsPlace.Same(File("one.dot"), File("two.dot")));
        Assert.False(ModelsPlace.Same(File("one.dot"), File("three.dot")));
        Assert.False(ModelsPlace.Same(File("one.dot"), File("none.dot")));
        Assert.False(ModelsPlace.Same(File("none.dot"), File("one.dot")));
    }

    [Fact]
    public void The_models_are_where_the_settings_say()
    {
        using (Settings.Within(new Dictionary<string, string> { ["PROPTASTIC_MODELS"] = " Fixtures/models ", ["PROPTASTIC_TLC"] = "tlc.jar" }))
        {
            var place = ModelsPlace.Of(Here(), typeof(ModelsBuildTests).Assembly);
            Assert.Equal(Path.Combine(Project, "Fixtures", "models"), place.Folder);
            Assert.Contains("Counter", place.Followed);
            Assert.Equal(Path.Combine(Project, "tlc.jar"), place.Tlc?.Jar);
            Assert.Equal("Fixtures/models/tla/Counter.tla", place.Named(place.File("Counter.tla")));
        }
        using (Settings.Within(new Dictionary<string, string>()))
        {
            var unset = ModelsPlace.Of(Here(), typeof(ModelsBuildTests).Assembly);
            Assert.Equal(Path.Combine(Project, "models"), unset.Folder);
            Assert.Null(unset.Tlc);
        }
        Assert.Equal(Path.GetFullPath("/elsewhere/A.tla"), Place(Project).Named("/elsewhere/A.tla"));
    }

    [Fact]
    public void A_project_with_no_models_builds_and_checks_nothing()
    {
        var root = Folder([]);
        Assert.Empty(Place(root).Built(NoLake));
        Place(root).Checked();
        Assert.Empty(new Lake(["/nowhere"]).Built(root, "models/lean"));
    }

    [Fact]
    public void The_public_ways_are_the_test_projects_own()
    {
        using var @out = new StringWriter();
        using (Printed.To(@out, TextWriter.Null))
        using (Settings.Within(new Dictionary<string, string> { ["PROPTASTIC_MODELS"] = "Fixtures/models" }))
        {
            var failure = Assert.Throws<InvalidOperationException>(() => Models.Build());
            Assert.Equal("proptastic: set PROPTASTIC_TLC to TLC's tla2tools.jar, to check Fixtures/models/tla/BigCounter.tla", failure.Message);
            Assert.Equal(failure.Message, Assert.Throws<InvalidOperationException>(() => Models.Check()).Message);
        }
    }

    [Fact]
    public void TLC_dumps_the_graphs_the_tests_follow()
    {
        Assert.SkipUnless(Jar is not null || Environment.GetEnvironmentVariable("CI") is not null, Skipped);
        using (Settings.Within(new Dictionary<string, string> { ["PROPTASTIC_MODELS"] = "Fixtures/models", ["PROPTASTIC_TLC"] = Jar! }))
        {
            Models.Check();
        }
    }

    [Fact]
    public void A_graph_that_isnt_TLCs_is_named_and_a_build_writes_it_again()
    {
        Assert.SkipUnless(Jar is not null || Environment.GetEnvironmentVariable("CI") is not null, Skipped);
        var fixtures = Path.Combine(Project, "Fixtures", "models", "tla");
        var root = Folder(new()
        {
            ["Counter.tla"] = File.ReadAllText(Path.Combine(fixtures, "Counter.tla")),
            ["Counter.cfg"] = File.ReadAllText(Path.Combine(fixtures, "Counter.cfg")),
            ["Counter.dot"] = "stale\n",
        });
        var place = Place(root, Tlc.At(Jar!));
        Assert.Equal(
            "proptastic: models/tla/Counter.dot isn't the graph TLC dumps from the spec: Models.Build() writes it again, to commit",
            Assert.Throws<ModelsFailure>(place.Checked).Message);
        Assert.Equal(["proptastic: wrote models/tla/Counter.dot"], place.Built(NoLake));
        place.Checked();
        Assert.True(ModelsPlace.Same(Path.Combine(root, "models", "tla", "Counter.dot"), Path.Combine(fixtures, "Counter.dot")));
    }
}
