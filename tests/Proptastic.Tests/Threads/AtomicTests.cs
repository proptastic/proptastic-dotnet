using Proptastic.Sync;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Threads;

/// <summary>A count held in an atomic: read, then written, or incremented whole.</summary>
public sealed class Hits
{
    public Atomic<int> Count { get; } = new(0);

    /// <summary>Reads, then writes: another thread can go on between.</summary>
    public int Torn()
    {
        var read = Count.Read();
        Count.Write(read + 1); // the torn write
        return read + 1;
    }

    /// <summary>Adds one whole.</summary>
    public int Whole() => Count.Increment();

    public override string ToString() => $"Hits({Count})";
}

/// <summary><c>Atomic</c>: each operation a point on a schedule, named by its verb and where it's called; plain off one.</summary>
public sealed class AtomicTests
{
    private static readonly int TornWrite = System.Array.FindIndex(
        System.IO.File.ReadAllLines(Here()), line => line.Contains("// the torn write", System.StringComparison.Ordinal)) + 1;

    private static string Here([System.Runtime.CompilerServices.CallerFilePath] string file = "") => file;

    [Fact]
    public void Off_a_schedule_it_reads_and_changes_as_interlocked_does()
    {
        var count = new Atomic<long>(long.MaxValue);
        Assert.Equal(long.MinValue, count.Increment());
        Assert.Equal(long.MaxValue, count.Decrement());
        Assert.Equal(long.MinValue + 4, count.Add(5));
        Assert.Equal(long.MinValue + 4, count.Exchange(7));
        Assert.Equal(7, count.CompareExchange(9, 8));
        Assert.Equal(7, count.CompareExchange(9, 7));
        Assert.Equal(9, count.Read());
        count.Write(3);
        Assert.Equal("3", count.ToString());
        var names = new Atomic<string?>(null);
        Assert.Null(names.CompareExchange("alice", null));
        Assert.Equal("alice", names.Read());
    }

    [Fact]
    public void A_read_then_a_write_is_a_race_named_where_it_paused() =>
        Assert.Contains(
            $"paused before it writes at AtomicTests.cs:{TornWrite}",
            ThreadsTests.Failure(ForAll(Steps(() => new Hits()).Step("hit", hits => Record(hits.Torn()))).Threads(2), "Torn"),
            System.StringComparison.Ordinal);

    [Fact]
    public void An_increment_is_whole() =>
        ForAll(Steps(() => new Hits()).Step("hit", hits => Record(hits.Whole()))).Threads(2).Tries(20).Check();
}
