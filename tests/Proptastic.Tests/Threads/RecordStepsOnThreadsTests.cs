using System;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Threads;

/// <summary>One thing done to an account, as a value: what steps as records draw on threads.</summary>
public abstract record Banking
{
    /// <summary>Does it to <paramref name="account"/>.</summary>
    public abstract void Apply(Account account);
}

/// <summary>Takes <paramref name="Amount"/> out, where the account holds it.</summary>
public sealed record Withdrawing(long Amount) : Banking
{
    public override void Apply(Account account) => account.Withdraw(Amount);
}

/// <summary>Puts <paramref name="Amount"/> in.</summary>
public sealed record Depositing(long Amount) : Banking
{
    public override void Apply(Account account) => account.Balance += Amount;
}

/// <summary>Steps as records on threads: pinned as the records themselves, in <c>Thread(…)</c> and <c>First(…)</c>.</summary>
public class RecordStepsOnThreadsTests
{
    private static Steps<Account> Bank() =>
        Steps(
                () => new Account(),
                OneOf(
                    Integers<long>().AtLeast(1).AtMost(100).Map(amount => (Banking)new Withdrawing(amount)),
                    Integers<long>().AtLeast(1).AtMost(100).Map(amount => (Banking)new Depositing(amount))),
                (account, banking) => banking.Apply(account))
            .Invariant("never overdrawn", account => account.Balance >= 0);

    /// <summary>The <c>pin it:</c> lines of <paramref name="failure"/>, joined.</summary>
    private static string Pin(string failure) =>
        failure[(failure.IndexOf("pin it:", StringComparison.Ordinal) + "pin it:".Length)..].Trim();

    [Fact]
    public void A_race_of_record_steps_pins_each_thread_s_records()
    {
        var failure = ThreadsTests.Failure(ForAll(Bank()).Threads(2), "RecordRace");
        Assert.Equal(".Example(Thread(new Withdrawing(1L)), Thread(new Withdrawing(100L)))", Pin(failure));
    }

    [Fact]
    public void The_printed_pin_compiles_and_replays_the_race()
    {
        // the pin the race above prints, as written in a test
        var pinned = ForAll(Bank()).Threads(2)
            .Example(Thread(new Withdrawing(1L)), Thread(new Withdrawing(100L)))
            .Tries(0);
        var replayed = ThreadsTests.Failure(pinned, "RecordReplay");
        Assert.StartsWith("invariant \"never overdrawn\" broke after the threads' steps\n", replayed, StringComparison.Ordinal);
        Assert.Contains("RecordReplay failed on example 1 of 1", replayed, StringComparison.Ordinal);
        Assert.Contains("    1. Withdrawing { Amount = 1 }\n", replayed, StringComparison.Ordinal);
    }

    [Fact]
    public void Records_taken_first_are_pinned_before_the_threads_and_shown_first()
    {
        var pinned = ForAll(Bank()).Threads(2)
            .Example(First(new Depositing(50L)), Thread(new Withdrawing(100L)), Thread(new Withdrawing(100L)))
            .Tries(0);
        var replayed = ThreadsTests.Failure(pinned, "RecordFirst");
        Assert.Contains("\n    first\n    1. Depositing { Amount = 50 }\n    thread 1 ", replayed, StringComparison.Ordinal);
    }

    [Fact]
    public void A_record_of_another_type_on_a_thread_is_refused()
    {
        var refused = Assert.Throws<ArgumentException>(() => ForAll(Bank()).Threads(1).Example(Thread("withdraw")).Tries(0).Check());
        Assert.StartsWith("proptastic: step \"step\" takes (Banking)", refused.Message, StringComparison.Ordinal);
    }
}
