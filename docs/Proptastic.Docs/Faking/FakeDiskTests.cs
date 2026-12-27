// Testing a fake: a disk in memory and a folder on the real disk, given the same calls, and the
// call they answer differently; then the fake, fixed to refuse what the real disk refuses.
using Proptastic;
using Proptastic.Docs.Support;
using Xunit;
using static Proptastic.Properties;

namespace Faking;

// snippet: faking-disk
/// <summary>
/// What the watchlist needs of a disk. A call it refuses throws an IOException.
/// </summary>
public interface IDisk
{
    void Create(string file);

    void Append(string file, string line);

    void Rename(string source, string target);

    IReadOnlyList<string> Lines(string file);
}
// end snippet

// snippet: faking-fake
/// <summary>A disk in memory, for fast tests.</summary>
public sealed class FakeDisk : IDisk
{
    private readonly Dictionary<string, List<string>> files = [];

    public void Create(string file) => files[file] = [];

    public void Append(string file, string line) =>
        files[file] = [.. Lines(file), line];

    public void Rename(string source, string target)
    {
        files.Remove(source, out var lines);
        files[target] = lines ?? [];
    }

    public IReadOnlyList<string> Lines(string file) =>
        files.GetValueOrDefault(file, []);
}
// end snippet

// snippet: faking-real
/// <summary>A folder on the real disk.</summary>
public sealed class RealDisk(string folder) : IDisk
{
    public void Create(string file) => File.WriteAllText(At(file), "");

    public void Append(string file, string line) =>
        File.AppendAllLines(At(file), [line]);

    public void Rename(string source, string target) =>
        File.Move(At(source), At(target), overwrite: true);

    public IReadOnlyList<string> Lines(string file) =>
        File.Exists(At(file)) ? File.ReadAllLines(At(file)) : [];

    private string At(string file) => Path.Combine(folder, file);

    public override string ToString() => "a folder";
}
// end snippet

/// <summary>A folder for each real disk, each removed with these.</summary>
public sealed class Folders : IDisposable
{
    private readonly DirectoryInfo root = Directory.CreateTempSubdirectory("faking-");
    private int made;

    /// <summary>A real disk in a folder of its own.</summary>
    public RealDisk Next() => new(root.CreateSubdirectory($"{made++}").FullName);

    public void Dispose() => root.Delete(recursive: true);
}

// snippet: faking-both
/// <summary>A real disk and a fake one, given the same calls.</summary>
public sealed class Both(IDisk real, IDisk fake)
{
    public static readonly string[] Files = ["watchlist", "watchlist.new"];

    /// <summary>
    /// Makes the call on each, and checks a caller couldn't tell them apart.
    /// </summary>
    public void Check(Action<IDisk> call)
    {
        Assert.Equal(Said(real, call), Said(fake, call));
        foreach (var file in Files)
        {
            Assert.Equal(real.Lines(file), fake.Lines(file));
        }
    }

    private static string Said(IDisk disk, Action<IDisk> call)
    {
        try
        {
            call(disk);
            return "worked";
        }
        catch (IOException)
        {
            return "refused";
        }
    }
}
// end snippet

/// <summary>The fake, refusing what a real disk refuses.</summary>
public sealed class FixedDisk : IDisk
{
    private readonly Dictionary<string, List<string>> files = [];

    public void Create(string file) => files[file] = [];

    public void Append(string file, string line) =>
        files[file] = [.. Lines(file), line];

    // snippet: faking-fixed
    public void Rename(string source, string target)
    {
        if (!files.Remove(source, out var lines))
        {
            throw new FileNotFoundException("No such file", source);
        }
        files[target] = lines;
    }
    // end snippet

    public IReadOnlyList<string> Lines(string file) =>
        files.GetValueOrDefault(file, []);
}

public class FakeDiskTests
{
    // snippet: faking-steps
    /// <summary>The calls to make on both disks.</summary>
    static Steps<Both> Calls(Func<Both> start)
    {
        var files = Elements(Both.Files);
        var symbols = Elements("AAPL", "MSFT", "NVDA");
        return Steps(start)
            .Step("create", files,
                (Both both, string file) =>
                    both.Check(disk => disk.Create(file)))
            .Step("append", files, symbols,
                (Both both, string file, string symbol) =>
                    both.Check(disk => disk.Append(file, symbol)))
            .Step("rename", files, files,
                (Both both, string source, string target) =>
                    both.Check(disk => disk.Rename(source, target)));
    }
    // end snippet

    // snippet: faking-property
    [Fact, FailsOnPurpose("faking")]
    public void TheFakeDoesWhatTheRealDiskDoes()
    {
        using var folders = new Folders();
        ForAll(Calls(() => new Both(folders.Next(), new FakeDisk()))).Check();
    }
    // end snippet

    [Fact]
    public void TheFixedFakeDoesWhatTheRealDiskDoes()
    {
        using var folders = new Folders();
        ForAll(Calls(() => new Both(folders.Next(), new FixedDisk()))).Check();
    }
}
