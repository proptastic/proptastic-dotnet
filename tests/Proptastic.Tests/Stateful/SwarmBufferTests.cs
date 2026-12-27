using System.Collections.Generic;
using Proptastic.Tests.Isolation;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Stateful;

/// <summary>A buffer that holds 8 items and loses the 9th, the last overwritten: a bug only a run of mostly pushes finds.</summary>
public sealed class Buffer
{
    private const int Holds = 8;

    private readonly List<int> items = [];
    private int pushed;

    /// <summary>Whether it holds every item pushed and not taken.</summary>
    public bool KeepsEveryItem => items.Count == pushed;

    public int Count => items.Count;

    public void Push(int item)
    {
        if (items.Count < Holds)
        {
            items.Add(item);
        }
        else
        {
            items[^1] = item;
        }
        pushed++;
    }

    public void Pop()
    {
        if (items.Count > 0)
        {
            items.RemoveAt(0);
            pushed--;
        }
    }

    public void Clear() => (pushed, _) = (0, items.RemoveAll(_ => true));

    public int Peek(int at) => at < items.Count ? items[at] : 0;
}

/// <summary>One thing done to a buffer, as a value: steps as records.</summary>
public abstract record Chore
{
    public abstract void Apply(Buffer buffer);
}

public sealed record Pop : Chore
{
    public override void Apply(Buffer buffer) => buffer.Pop();
}

public sealed record Peek : Chore
{
    public override void Apply(Buffer buffer) => buffer.Peek(0);
}

public sealed record Size : Chore
{
    public override void Apply(Buffer buffer) => _ = buffer.Count;
}

public sealed record Clear : Chore
{
    public override void Apply(Buffer buffer) => buffer.Clear();
}

public sealed record Push(int Item) : Chore
{
    public override void Apply(Buffer buffer) => buffer.Push(Item);
}

/// <summary>
/// The buffer's bug, found from every seed, as a random run keeps some of its steps (decision
/// 222): with every step picked as likely in every run, few runs push 9 items.
/// </summary>
public class SwarmBufferTests
{
    /// <summary>The buffer's 5 steps by name, pushing last.</summary>
    internal static Steps<Buffer> Named() =>
        Steps(() => new Buffer())
            .Step("pop", buffer => buffer.Pop())
            .Step("peek", buffer => buffer.Peek(0))
            .Step("count", buffer => _ = buffer.Count)
            .Step("clear", buffer => buffer.Clear())
            .Step("push", Integers(), (buffer, item) => buffer.Push(item))
            .Invariant("keeps every item", buffer => buffer.KeepsEveryItem);

    /// <summary>The buffer's 5 steps as records.</summary>
    internal static Steps<Buffer> AsRecords() =>
        Steps(() => new Buffer(), Any<Chore>(), (buffer, chore) => chore.Apply(buffer))
            .Invariant("keeps every item", buffer => buffer.KeepsEveryItem);

    /// <summary>The buffer's 5 steps by name, one peeking where the buffer has items, so drawn as the run goes.</summary>
    internal static Steps<Buffer> AsItGoes() =>
        Steps(() => new Buffer())
            .Step("pop", buffer => buffer.Pop())
            .Step("peek", FromState((Buffer held) => Integers().AtLeast(0).AtMost(held.Count)), (buffer, at) => buffer.Peek(at))
            .Step("count", buffer => _ = buffer.Count)
            .Step("clear", buffer => buffer.Clear())
            .Step("push", Integers(), (buffer, item) => buffer.Push(item))
            .Invariant("keeps every item", buffer => buffer.KeepsEveryItem);

    public static TheoryData<string> Ways => ["named", "records", "as it goes"];

    [Theory]
    [MemberData(nameof(Ways))]
    public void The_buffer_is_filled_from_each_of_20_seeds(string way)
    {
        var steps = way switch
        {
            "named" => Named(),
            "records" => AsRecords(),
            _ => AsItGoes(),
        };
        for (var seed = 1UL; seed <= 20; seed++)
        {
            using var own = OwnFoldersAttribute.Fresh();
            var failure = Assert.Throws<PropertyFailedException>(() => ForAll(steps).Seed(seed).Check("Filled"));
            Assert.StartsWith("invariant \"keeps every item\" broke after step 9", failure.Message, System.StringComparison.Ordinal);
        }
    }
}
