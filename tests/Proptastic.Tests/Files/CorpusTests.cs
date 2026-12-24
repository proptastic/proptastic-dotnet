using System.IO;
using System.Linq;
using Proptastic.Choices;
using Proptastic.Files;
using Xunit;
using static Proptastic.Tests.Contract.Contract;

namespace Proptastic.Tests.Files;

/// <summary>The corpus's files, held to the contract: entries named by their choices, and the folder's .gitignore.</summary>
public class CorpusTests
{
    [Fact]
    public void Each_golden_entry_has_the_contracts_name()
    {
        var golden = Section("counterexamples", "corpusNames", "golden").AsArray()
            .Select(entry => ((string)entry!["choices"]!, (string)entry["name"]!)).ToList();
        Assert.NotEmpty(golden);
        Assert.Equal(golden, golden.Select(entry => (entry.Item1, Corpus.Hash(ChoiceSequence.Parse(entry.Item1)) + ".txt")));
    }

    [Fact]
    public void The_gitignore_is_the_contracts_byte_for_byte()
    {
        var store = Section("stores").AsArray().Single(entry => (string)entry!["store"]! == "gitignore");
        Assert.Equal(ProjectFolder.Gitignore, (string)store!["text"]!);
    }

    [Fact]
    public void An_entry_is_its_header_choices_fingerprint_and_input()
    {
        Assert.Equal(
            "proptastic.corpus/v1\nchoices=1/1 124/255 0/1\ndomain=3f1c0a9e2b7d4c65\ninput=xs = [124]\\nand on\n",
            Corpus.Text(ChoiceSequence.Parse("1/1 124/255 0/1"), "xs = [124]\nand on", "3f1c0a9e2b7d4c65"));
    }

    [Fact]
    public void Entries_are_read_fewest_choices_first_and_what_isnt_one_is_left_out()
    {
        using var folder = new TemporaryFolder();
        Corpus.Add(folder.Path, ChoiceSequence.Parse("5/9 0/1"), "b", "f");
        Corpus.Add(folder.Path, ChoiceSequence.Parse("7/9"), "c", "f");
        Corpus.Add(folder.Path, ChoiceSequence.Parse("3/9 0/1"), "a", "f");
        File.WriteAllText(Path.Combine(folder.Path, "broken.txt"), "proptastic.corpus/v1\nchoices=01/1\n");
        Corpus.Describe(folder.Path, "Bank.AccountTests#Keeps_the_total", "Integers()[0,9]");
        var choices = Corpus.Entries(folder.Path).Select(entry => entry.Choices.Text);
        Assert.Equal(["7/9", "3/9 0/1", "5/9 0/1"], choices);
    }

    [Fact]
    public void An_entry_there_already_is_kept_unless_its_stale()
    {
        using var folder = new TemporaryFolder();
        var choices = ChoiceSequence.Parse("7/9");
        var file = Path.Combine(folder.Path, Corpus.Hash(choices) + ".txt");
        Corpus.Add(folder.Path, choices, "first", "f1");
        Corpus.Add(folder.Path, choices, "second", "f1");
        Assert.Contains("input=first", File.ReadAllText(file), System.StringComparison.Ordinal);
        Corpus.Add(folder.Path, choices, "third", "f2");
        Assert.Equal(("f2", "third"), (Corpus.Entries(folder.Path).Single().Domain, File.ReadAllLines(file)[3]["input=".Length..]));
    }

    [Fact]
    public void The_description_names_the_key_and_the_domains()
    {
        using var folder = new TemporaryFolder();
        Corpus.Describe(folder.Path, "Bank.AccountTests#Keeps_the_total", "Integers()[0,9]");
        Assert.Equal(
            $"key=Bank.AccountTests#Keeps_the_total\ndomain={Corpus.Fingerprint("Integers()[0,9]")}\nshape=Integers()[0,9]\n",
            File.ReadAllText(Path.Combine(folder.Path, "property.txt")));
    }

    [Fact]
    public void The_first_time_proptastic_makes_its_folder_it_writes_the_gitignore()
    {
        using var project = new TemporaryFolder();
        ProjectFolder.Create(Path.Combine(project.Path, ".proptastic", "corpus", "a"));
        Assert.Equal(ProjectFolder.Gitignore, File.ReadAllText(Path.Combine(project.Path, ".proptastic", ".gitignore")));
    }

    [Fact]
    public void A_gitignore_is_never_written_over_nor_into_a_folder_already_there()
    {
        using var project = new TemporaryFolder();
        var home = Directory.CreateDirectory(Path.Combine(project.Path, ".proptastic")).FullName;
        ProjectFolder.Create(Path.Combine(home, "corpus"));
        Assert.False(File.Exists(Path.Combine(home, ".gitignore")));
        File.WriteAllText(Path.Combine(home, ".gitignore"), "mine\n");
        ProjectFolder.Create(Path.Combine(home, "corpus", "b"));
        Assert.Equal("mine\n", File.ReadAllText(Path.Combine(home, ".gitignore")));
    }

    [Fact]
    public void A_corpus_elsewhere_gets_no_gitignore()
    {
        using var folder = new TemporaryFolder();
        ProjectFolder.Create(Path.Combine(folder.Path, "corpus", "a"));
        Assert.Empty(Directory.GetFiles(folder.Path, ".gitignore", SearchOption.AllDirectories));
    }
}

/// <summary>A temporary folder, deleted with all it holds once disposed.</summary>
internal sealed class TemporaryFolder : System.IDisposable
{
    internal string Path { get; } = Directory.CreateTempSubdirectory("proptastic-test").FullName;

    public void Dispose() => Directory.Delete(Path, recursive: true);
}
