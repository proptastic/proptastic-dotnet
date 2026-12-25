using System.IO;
using Proptastic.Modelling;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Modelling;

/// <summary>A model's program, by its name, and a Lean model's version (decision 37).</summary>
public class ModelTests
{
    [Theory]
    [InlineData("Trading", "trading")]
    [InlineData("TradingDesk", "trading-desk")]
    [InlineData("Desk2Go", "desk2-go")]
    [InlineData("HTTPServer", "httpserver")]
    [InlineData("leap", "leap")]
    public void A_lean_models_program_is_its_name_as_lake_new_names_it(string name, string program) =>
        Assert.Equal(program, Model.Executable(name));

    [Fact]
    public void A_model_says_what_it_runs()
    {
        Assert.Equal("python3 models/desk.py", Command("python3", "models/desk.py").ToString());
        Assert.Equal("Lean(Counter)", Lean("Counter").ToString());
    }

    [Fact]
    public void A_lake_packages_version_is_its_own_in_either_lakefile()
    {
        Assert.Equal("0.1.0", LakeVersion.FromToml("name = \"trading\"\nversion = \"0.1.0\"\n[[lean_lib]]\nversion = \"9\""));
        Assert.Null(LakeVersion.FromToml("name = \"trading\"\n[[lean_lib]]\nversion = \"9\""));
        Assert.Equal("1.2.3", LakeVersion.FromLean("package trading where\n  version := v!\"1.2.3\""));
        Assert.Null(LakeVersion.FromLean("package trading where\n  myversion := v!\"1.2.3\""));
    }

    [Fact]
    public void A_lake_package_without_a_version_is_hashed_over_its_sources_in_path_order()
    {
        var project = Directory.CreateTempSubdirectory().FullName;
        try
        {
            File.WriteAllText(Path.Combine(project, "lakefile.toml"), "name = \"leap\"\n");
            Directory.CreateDirectory(Path.Combine(project, "Leap"));
            File.WriteAllText(Path.Combine(project, "Leap", "Basic.lean"), "def x := 1\n");
            Directory.CreateDirectory(Path.Combine(project, ".lake"));
            File.WriteAllText(Path.Combine(project, ".lake", "Skipped.lean"), "ignored\n");
            File.WriteAllText(Path.Combine(project, "README.md"), "ignored\n");
            // SHA-256 of "Leap/Basic.leandef x := 1\nlakefile.tomlname = \"leap\"\n", its first 4 bytes
            Assert.Equal(Expected("Leap/Basic.leandef x := 1\nlakefile.tomlname = \"leap\"\n"), LakeVersion.Of(project));
            Assert.Null(LakeVersion.Of(Path.Combine(project, "Leap")));
        }
        finally
        {
            Directory.Delete(project, recursive: true);
        }
    }

    private static string Expected(string bytes) =>
        "sha256:" + System.Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(bytes))[..4]);
}
