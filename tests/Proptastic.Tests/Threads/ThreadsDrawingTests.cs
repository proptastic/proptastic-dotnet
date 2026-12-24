using System.Collections.Generic;
using System.Linq;
using Proptastic.Stateful;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Threads;

/// <summary>A count of what's been opened; spending draws an amount up to it.</summary>
public sealed class Opened
{
    public long Count { get; set; }
}

/// <summary>Counters a step opens, each one an array a step adds to, unguarded.</summary>
public sealed class Counters
{
    private readonly List<int[]> made = [];

    public int[] Open()
    {
        var counter = new int[1];
        made.Add(counter);
        return counter;
    }

    public static void Add(Counters counters, int[] counter)
    {
        var read = counter[0];
        Proptastic.Sync.Switch.Here();
        counter[0] = read + 1;
        Record(counter[0]);
    }

    public override string ToString() => string.Join(", ", made.Select(counter => counter[0]));
}

/// <summary>
/// Steps on threads drawn from the state: each step's precondition is checked on the drawing
/// state, the one the first steps left, before its arguments, so a domain can rely on it; a
/// thread draws the handles the first steps kept (decision 109).
/// </summary>
public sealed class ThreadsDrawingTests
{
    private const int Open = 0;
    private const int Spend = 1;

    /// <summary><c>spend</c>'s domain is empty with nothing opened: only its precondition keeps it drawable.</summary>
    private static Steps<Opened> Spending() =>
        Steps(() => new Opened())
            .Step("open", opened => opened.Count++)
            .Step("spend", FromState((Opened opened) => Integers<long>().AtLeast(1).AtMost(opened.Count)), (_, _) => { })
            .When(opened => opened.Count > 0);

    private static List<Threaded<Opened>> Drawn(int count)
    {
        var domain = new ThreadsDomain<Opened>(Spending(), 2);
        return [.. Enumerable.Range(0, count).Select(each => domain.Draw(Source.Random((ulong)each + 1)))];
    }

    [Fact]
    public void A_threads_step_is_drawn_only_where_its_precondition_holds()
    {
        foreach (var run in Drawn(500))
        {
            var opened = run.First.Count(step => step.Kind == Open);
            foreach (var step in run.Threads.SelectMany(steps => steps).Where(step => step.Kind == Spend))
            {
                Assert.True(opened > 0, run.ToString());
                Assert.InRange((long)step.Arguments[0]!, 1L, opened);
            }
        }
    }

    /// <summary>Not vacuous: a spend on a thread is drawn once the first steps opened something.</summary>
    [Fact]
    public void A_threads_step_is_drawn_where_its_precondition_holds() =>
        Assert.Contains(Drawn(500), run => run.Threads.SelectMany(steps => steps).Any(step => step.Kind == Spend));

    /// <summary>A thread draws what the first steps kept, so a value the setup makes can be raced on.</summary>
    [Fact]
    public void Steps_on_threads_draw_the_handles_the_first_steps_kept()
    {
        var counters = Handles<int[]>("counter");
        var steps = Steps(() => new Counters())
            .Step("open", state => counters.Keep(state.Open()))
            .Step("add", counters, Counters.Add);
        var message = Assert.Throws<PropertyFailedException>(() => ForAll(steps).Threads(2).Seed(1).Check("Raced")).Message;
        Assert.StartsWith("no order of the threads' steps", message);
        Assert.Contains("    first\n    1. var counter1 = open()\n", message);
        Assert.Contains("1. add(counter1)", message);
        Assert.Contains("    .Example(\n        First(Step(\"open\")),\n        Thread(Step(\"add\", Handle(\"counter\", 1))),", message);
    }

    /// <summary>On threads, a domain from the state sees the state the first steps left.</summary>
    [Fact]
    public void FromState_on_threads_sees_the_first_steps() =>
        ForAll(Steps(() => new Account())
                .Step("deposit", Integers<long>().AtLeast(1).AtMost(100), (account, amount) => account.Balance += amount)
                .Step("withdraw", FromState((Account account) => Integers<long>().AtLeast(0).AtMost(account.Balance)), (_, amount) => Assert.True(amount <= 100 + (100 * 5))))
            .Threads(2)
            .Tries(50)
            .Check();

    /// <summary>
    /// On threads, a step's precondition is checked on the state the first steps left before its
    /// arguments: an empty account's withdraw draws nothing, so its domain needn't allow for one.
    /// </summary>
    [Fact]
    public void A_domain_on_threads_can_rely_on_its_precondition() =>
        ForAll(Steps(() => new Account { Balance = 0 })
                .Step("deposit", Integers<long>().AtLeast(1).AtMost(100), (account, amount) => account.Balance += amount)
                .Step("withdraw", FromState((Account account) => Integers<long>().AtLeast(1).AtMost(account.Balance)), (_, amount) => Assert.True(amount >= 1))
                .When(account => account.Balance > 0))
            .Threads(2)
            .Tries(50)
            .Check();
}
