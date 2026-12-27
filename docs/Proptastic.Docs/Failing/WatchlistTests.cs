// When a write fails: a watchlist saved in place, which a failed save empties, and saved beside
// then renamed over, which a failed save leaves as it was.
using Proptastic;
using Proptastic.Docs.Support;
using Xunit;
using static Proptastic.Properties;

namespace FailingWrites;

// snippet: failing-disk
/// <summary>What the watchlist needs of a disk. Any call can throw.</summary>
public interface IDisk
{
    void Create(string file);

    void Append(string file, string line);

    void Rename(string source, string target);

    IReadOnlyList<string> Lines(string file);
}
// end snippet

// snippet: failing-fake-disk
/// <summary>A disk in memory, one of whose calls fails.</summary>
public sealed class FlakyDisk : IDisk
{
    private readonly Dictionary<string, List<string>> files = [];
    private int left = int.MaxValue;

    /// <summary>Lets <paramref name="calls"/> work, then fails one.</summary>
    public void FailAfter(int calls) => left = calls;

    private void Call()
    {
        if (left-- == 0)
        {
            throw new IOException("No space left on device");
        }
    }

    public void Create(string file)
    {
        Call();
        files[file] = [];
    }

    public void Append(string file, string line)
    {
        Call();
        files[file].Add(line);
    }

    public void Rename(string source, string target)
    {
        Call();
        files.Remove(source, out var lines);
        files[target] = lines!;
    }

    public IReadOnlyList<string> Lines(string file) =>
        files.GetValueOrDefault(file, []);
}
// end snippet

/// <summary>The watchlist, saved to a disk.</summary>
public static class Watchlist
{
    // snippet: failing-save-in-place
    /// <summary>Saves the watchlist, a symbol a line.</summary>
    public static void Save(IDisk disk, List<string> symbols)
    {
        disk.Create("watchlist");
        foreach (var symbol in symbols)
        {
            disk.Append("watchlist", symbol);
        }
    }
    // end snippet

    // snippet: failing-save-beside
    /// <summary>
    /// Saves beside the watchlist, then puts the whole of it in place.
    /// </summary>
    public static void SaveWhole(IDisk disk, List<string> symbols)
    {
        disk.Create("watchlist.new");
        foreach (var symbol in symbols)
        {
            disk.Append("watchlist.new", symbol);
        }
        disk.Rename("watchlist.new", "watchlist");
    }
    // end snippet
}

public class WatchlistTests
{
    // snippet: failing-property
    static Domain<List<string>> Watchlists() =>
        Lists(Elements("AAPL", "MSFT", "NVDA"));

    [Fact, FailsOnPurpose("failing")]
    public void AFailedSaveKeepsTheOldList()
    {
        ForAll(Watchlists(), Watchlists(), Integers().AtLeast(0).AtMost(9))
            .Check((old, updated, worked) =>
            {
                var disk = new FlakyDisk();
                Watchlist.Save(disk, old);

                disk.FailAfter(worked);
                var failed = false;
                try
                {
                    Watchlist.Save(disk, updated);
                }
                catch (IOException)
                {
                    failed = true;
                }

                Assert.Equal(failed ? old : updated, disk.Lines("watchlist"));
            });
    }
    // end snippet

    // snippet: failing-whole-property
    [Fact]
    public void AFailedSaveOfTheWholeKeepsTheOldList()
    {
        ForAll(Watchlists(), Watchlists(), Integers().AtLeast(0).AtMost(9))
            .Check((old, updated, worked) =>
            {
                var disk = new FlakyDisk();
                Watchlist.SaveWhole(disk, old);

                disk.FailAfter(worked);
                var failed = false;
                try
                {
                    Watchlist.SaveWhole(disk, updated);
                }
                catch (IOException)
                {
                    failed = true;
                }

                Require(25, failed, "the save failed");
                Assert.Equal(failed ? old : updated, disk.Lines("watchlist"));
            });
    }
    // end snippet
}
