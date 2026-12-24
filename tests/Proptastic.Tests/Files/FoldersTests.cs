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
    public void PROPTASTIC_DIR_wins()
    {
        using var said = Settings.Within(new Dictionary<string, string> { ["PROPTASTIC_DIR"] = At("kept") });
        Assert.Equal(At("kept"), Folders.Kept(typeof(FoldersTests).Assembly));
    }

    [Fact]
    public void Without_PROPTASTIC_DIR_these_tests_keep_theirs_in_their_projects_bin()
    {
        using var said = Settings.Within(new Dictionary<string, string> { ["PROPTASTIC_DIR"] = "" });
        var kept = new DirectoryInfo(Folders.Kept(typeof(FoldersTests).Assembly));
        Assert.Equal(("proptastic", "bin", "Proptastic.Tests"), (kept.Name, kept.Parent!.Name, kept.Parent.Parent!.Name));
    }
}
