using System.IO;
using System.Runtime.CompilerServices;
using Proptastic.Files;
using Xunit;

namespace Proptastic.Tests.Files;

/// <summary>The test project's folder, found from the file a check is called in.</summary>
public class ProjectsTests
{
    private static string Here([CallerFilePath] string file = "") => file;

    private static string AssemblyFolder => Folders.AssemblyFolder(typeof(ProjectsTests).Assembly);

    private static string Project => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Here())!, ".."));

    [Fact]
    public void The_project_is_the_nearest_folder_above_the_file_with_a_csproj()
    {
        Assert.Equal(Project, Projects.Of(Here(), AssemblyFolder));
        Assert.True(File.Exists(Path.Combine(Project, "Proptastic.Tests.csproj")));
    }

    [Theory]
    [InlineData("/_/tests/Proptastic.Tests/Files/ProjectsTests.cs")]
    [InlineData("/_1/tests/Proptastic.Tests/Files/ProjectsTests.cs")]
    [InlineData("/home/someone/elsewhere/tests/Proptastic.Tests/Files/ProjectsTests.cs")]
    [InlineData("C:\\agent\\_work\\1\\s\\tests\\Proptastic.Tests\\Files\\ProjectsTests.cs")]
    public void A_path_a_deterministic_build_mapped_is_found_under_the_folders_above_the_assembly(string mapped)
    {
        Assert.Equal(Path.GetFullPath(Here()), Projects.OnDisk(mapped, AssemblyFolder));
        Assert.Equal(Project, Projects.Of(mapped, AssemblyFolder));
    }

    [Fact]
    public void A_unity_project_is_the_folder_with_its_project_settings()
    {
        var unity = Directory.CreateTempSubdirectory("proptastic-unity").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(unity, "ProjectSettings"));
            File.WriteAllText(Path.Combine(unity, "ProjectSettings", "ProjectVersion.txt"), "m_EditorVersion: 6000.7.1f1\n");
            var tests = Directory.CreateDirectory(Path.Combine(unity, "Assets", "Tests", "EditMode")).FullName;
            File.WriteAllText(Path.Combine(tests, "BankTests.cs"), "");
            Assert.Equal(unity, Projects.Holding(Path.Combine(tests, "BankTests.cs")));
        }
        finally
        {
            Directory.Delete(unity, recursive: true);
        }
    }

    [Theory]
    [InlineData("Bank.Tests.csproj")]
    [InlineData("Bank.Tests.fsproj")]
    [InlineData("Bank.Tests.vbproj")]
    public void A_project_is_the_folder_with_a_project_file_of_any_dotnet_language(string projectFile)
    {
        var project = Directory.CreateTempSubdirectory("proptastic-project").FullName;
        try
        {
            File.WriteAllText(Path.Combine(project, projectFile), "<Project />");
            var tests = Directory.CreateDirectory(Path.Combine(project, "Accounts")).FullName;
            File.WriteAllText(Path.Combine(tests, "BankTests.fs"), "");
            Assert.Equal(project, Projects.Holding(Path.Combine(tests, "BankTests.fs")));
        }
        finally
        {
            Directory.Delete(project, recursive: true);
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("/_/nowhere/Nothing.cs")]
    public void A_file_found_nowhere_has_no_project(string file)
    {
        Assert.Null(Projects.Of(file, AssemblyFolder));
    }
}
