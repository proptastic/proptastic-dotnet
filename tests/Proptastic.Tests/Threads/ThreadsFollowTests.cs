using System;
using Proptastic.Stateful;
using Proptastic.Sync;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Threads;

/// <summary>A till with 100 in it, as the model has it: plain, with no lock.</summary>
public class Till
{
    public long Left { get; set; } = 100;

    public virtual bool Pay(long amount)
    {
        if (Left < amount)
        {
            return false;
        }
        Left -= amount;
        return true;
    }
}

/// <summary>A till that's right, its check and its payment under one lock.</summary>
public sealed class HeldTill : Till
{
    private readonly Lock guard = Lock("till");

    public override bool Pay(long amount)
    {
        using (guard.EnterScope())
        {
            return base.Pay(amount);
        }
    }
}

/// <summary>A till that pays more than it has, on any number of threads.</summary>
public sealed class GenerousTill : Till
{
    public override bool Pay(long amount) => true;
}

/// <summary>A till that checks under the lock, then pays under it again: a race.</summary>
public sealed class TornTill : Till
{
    private readonly Lock guard = Lock("till");

    public override bool Pay(long amount)
    {
        using (guard.EnterScope())
        {
            if (Left < amount)
            {
                return false;
            }
        }
        using (guard.EnterScope())
        {
            Left -= amount;
        }
        return true;
    }
}

/// <summary>A count under a lock, equal to another by its value.</summary>
public sealed class Counted(int start)
{
    private readonly Lock guard = Lock("count");
    private int count = start;

    public void Add()
    {
        using (guard.EnterScope())
        {
            count++;
        }
    }

    public override bool Equals(object? obj) => obj is Counted other && other.count == count;

    public override int GetHashCode() => count;
}

/// <summary>Steps on threads that follow a model (decision 209).</summary>
public class ThreadsFollowTests
{
    /// <summary>Payments out of the till <paramref name="till"/> gives, on two threads, each recording whether it paid.</summary>
    private static ThreadedProperty<Till> Paying(Func<Till> till) =>
        ForAll(
                Steps(till).Step("pay", Integers<long>().AtLeast(1).AtMost(200), (paid, amount) => Record(paid.Pay(amount))))
            .Threads(2)
            .Seed(0x5eed)
            .Tries(30);

    /// <summary>What following a plain till throws.</summary>
    private static string Followed(ThreadedProperty<Till> threaded) =>
        Assert.Throws<PropertyFailedException>(() => threaded.Follows(() => new Till(), "Follows")).Message;

    [Fact]
    public void A_till_that_keeps_the_books_follows_the_model() => Paying(() => new HeldTill()).Follows(() => new Till());

    /// <summary>The threads alone can't tell: one at a time, it pays too.</summary>
    [Fact]
    public void A_step_wrong_on_one_thread_passes_alone_and_fails_on_the_model()
    {
        Paying(() => new GenerousTill()).Check();
        Assert.StartsWith(
            """
            no order of the steps, one at a time on the model, gives what they saw
              they saw:       first: pay(101) → true
              on the model:   pay(101) → false
              not a race: one at a time, the code gives these answers too, and the model doesn't
            """,
            Followed(Paying(() => new GenerousTill())));
    }

    [Fact]
    public void A_race_is_still_said_as_a_race() =>
        Assert.StartsWith(
            "no order of the threads' steps, one at a time, gives what they saw",
            Followed(Paying(() => new TornTill())));

    [Fact]
    public void The_model_takes_the_first_steps_first_and_in_their_order()
    {
        var pinned = Paying(() => new GenerousTill()).Tries(0)
            .Example(First(Step("pay", 70L), Step("pay", 20L)), Thread(Step("pay", 5L)), Thread(Step("pay", 30L)));
        var failure = Followed(pinned);
        Assert.Contains(
            """
              they saw:       first: pay(70) → true, pay(20) → true
                              thread 1: pay(5) → true
                              thread 2: pay(30) → true
            """,
            failure);
        Assert.Contains("pay(70) → true, then pay(20) → true, then pay(5) → true, then pay(30) → false", failure);
    }

    /// <summary>A model says its state its own way: only the steps' answers are its to give, not the state.</summary>
    [Fact]
    public void The_state_a_model_ends_in_is_not_compared()
    {
        var adding = Steps(() => new Counted(0)).Step("add", counted => counted.Add());
        var add = StatefulProperty<Counted>.Pinning(adding, [Step("add")]).Steps!;
        var run = new Threaded<Counted>([], [add, add]);
        Assert.True(OnThreads.Play(adding, run, model: adding.On(() => new Counted(7))) > 0);
    }

    [Fact]
    public void A_pass_says_it_fits_the_model_too()
    {
        const string Fits = "each fits an order of its steps, one at a time";
        foreach (var followed in new[] { false, true })
        {
            var searched = new Searched(2, [], followed);
            searched.Add(new Explored(2, 3));
            searched.Counted();
            Assert.Contains(Fits, searched.Claim(), StringComparison.Ordinal);
            Assert.Equal(followed, searched.Claim().Contains(Fits + ", on the code and on the model", StringComparison.Ordinal));
        }
    }
}
