using System;
using System.Collections.Generic;
using System.IO;
using Proptastic.Files;
using Proptastic.Running;
using Xunit;

namespace Proptastic.Tests.Files;

/// <summary>Where proptastic's folder is: PROPTASTIC_DIR, else one folder in the test project's bin.</summary>
public class FoldersTests
{
    private static readonly string Root = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "repo"));

    private static string At(params string[] parts) => Path.Combine([Root, .. parts]);

    [Theory]
    [InlineData("Tests/bin/Debug/net10.0", "Tests/bin")]
    [InlineData("Tests/bin/Release/net10.0", "Tests/bin")]
    [InlineData("Tests/bin/Debug/net10.0/linux-x64", "Tests/bin")]
    [InlineData("Tests/bin", "Tests/bin")]
    [InlineData("artifacts/bin/Tests/debug", "artifacts/bin/Tests")]
    [InlineData("artifacts/bin/Tests/release_net10.0_linux-x64", "artifacts/bin/Tests")]
    [InlineData("Tests/out/Debug", "Tests/out/Debug")]
    [InlineData("bin/Tests/a/b/c/d", "bin/Tests/a/b/c/d")]
    [InlineData("Game/.godot/mono/temp/bin/Debug", "Game/bin")]
    [InlineData("Game/.godot/mono/temp/bin/ExportRelease", "Game/bin")]
    [InlineData("Game/mono/temp/bin/Debug", "Game/mono/temp/bin")]
    public void The_projects_bin_is_found_from_the_assemblys_folder(string assembly, string bin)
    {
        Assert.Equal(At(bin.Split('/')), Folders.Bin(At(assembly.Split('/'))));
    }

    [Fact]
    public void Every_configuration_and_target_framework_shares_one_folder()
    {
        Assert.Equal(
            Path.Combine(At("Tests", "bin"), "proptastic"),
            Path.Combine(Folders.Bin(At("Tests", "bin", "Release", "net9.0")), Folders.Folder));
    }

    [Fact]
    public void A_godot_games_folder_is_hidden_from_the_editor_and_another_isnt()
    {
        var game = Path.Combine(Path.GetTempPath(), "proptastic-godot-" + Guid.NewGuid().ToString("N"));
        var kept = Path.Combine(game, "bin", "proptastic");
        Directory.CreateDirectory(game);
        Folders.HiddenFromGodot(kept);
        Assert.False(Directory.Exists(kept));
        File.WriteAllText(Path.Combine(game, "project.godot"), "");
        Folders.HiddenFromGodot(kept);
        Assert.Equal("", File.ReadAllText(Path.Combine(kept, ".gdignore")));
        Directory.Delete(game, recursive: true);
    }

    private static IDisposable Said(string variable, string value) =>
        Settings.Within(new Dictionary<string, string> { [variable] = value });

    [Fact]
    public void PROPTASTIC_DIR_wins_and_a_relative_one_is_from_the_projects_folder()
    {
        using (Said("PROPTASTIC_DIR", At("kept")))
        {
            Assert.Equal(At("kept"), Folders.Kept(At("Tests", "bin", "Debug", "net10.0"), At("Tests")));
        }
        using (Said("PROPTASTIC_DIR", "out"))
        {
            Assert.Equal(At("Tests", "out"), Folders.Kept(At("Tests", "bin", "Debug", "net10.0"), At("Tests")));
        }
    }

    [Fact]
    public void Without_PROPTASTIC_DIR_these_tests_keep_theirs_in_their_projects_bin()
    {
        using var said = Said("PROPTASTIC_DIR", "");
        var kept = new DirectoryInfo(Folders.Kept(Folders.AssemblyFolder(typeof(FoldersTests).Assembly), null));
        Assert.Equal(("proptastic", "bin", "Proptastic.Tests"), (kept.Name, kept.Parent!.Name, kept.Parent.Parent!.Name));
    }

    [Fact]
    public void The_corpus_is_beside_the_csproj_unless_PROPTASTIC_CORPUS_says()
    {
        using (Said("PROPTASTIC_CORPUS", ""))
        {
            Assert.Equal(At("Tests", ".proptastic", "corpus"), Folders.Corpus(At("Tests"), At("Tests", "bin", "proptastic")));
            Assert.Equal(At("Tests", "bin", "proptastic", "corpus"), Folders.Corpus(null, At("Tests", "bin", "proptastic")));
        }
        using (Said("PROPTASTIC_CORPUS", "shared/corpus"))
        {
            Assert.Equal(At("Tests", "shared", "corpus"), Folders.Corpus(At("Tests"), At("kept")));
        }
        foreach (var off in new[] { "off", "OFF", "false", "none" })
        {
            using (Said("PROPTASTIC_CORPUS", off))
            {
                Assert.Null(Folders.Corpus(At("Tests"), At("kept")));
            }
        }
    }

    [Fact]
    public void A_searchs_inputs_are_kept_beside_the_corpus()
    {
        using (Said("PROPTASTIC_CORPUS", ""))
        {
            Assert.Equal(At("Tests", ".proptastic", "fuzz"), Folders.Fuzz(At("Tests"), At("Tests", "bin", "proptastic")));
            Assert.Equal(At("Tests", "bin", "proptastic", "fuzz"), Folders.Fuzz(null, At("Tests", "bin", "proptastic")));
        }
        using (Said("PROPTASTIC_CORPUS", "shared/corpus/"))
        {
            Assert.Equal(At("Tests", "shared", "fuzz"), Folders.Fuzz(At("Tests"), At("kept")));
        }
        using (Said("PROPTASTIC_CORPUS", "off"))
        {
            Assert.Equal(At("Tests", ".proptastic", "fuzz"), Folders.Fuzz(At("Tests"), At("kept")));
            Assert.Equal(At("kept", "fuzz"), Folders.Fuzz(null, At("kept")));
        }
    }
}
