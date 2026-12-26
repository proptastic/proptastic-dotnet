using System;
using System.Collections.Generic;
using System.Linq;
using Proptastic.Stateful;
using Proptastic.Sync;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Threads;

/// <summary>How steps on threads are refused, searched and counted, and what a lock does off a schedule.</summary>
public class SchedulesTests
{
    private static Steps<Tally> Tallies() => Steps(() => new Tally()).Step("add", tally => tally.Add());

    private static string Refusal<TState>(ThreadedProperty<TState> property) =>
        Assert.Throws<ArgumentException>(() => property.Check()).Message;

    [Theory]
    [InlineData(0)]
    [InlineData(9)]
    public void Threads_take_1_to_8(int count) =>
        Assert.Equal($"proptastic: .Threads(n) takes 1 to 8 threads: {count}", Refusal(ForAll(Tallies()).Threads(count)));

    [Fact]
    public void An_example_on_threads_is_a_thread_for_each()
    {
        Assert.Equal(
            "proptastic: an example of steps on 2 threads is 2 Thread(…)s: 1 given",
            Refusal(ForAll(Tallies()).Threads(2).Example(Thread(Step("add")))));
        Assert.Equal(
            "proptastic: First(…) goes before the Thread(…)s, once",
            Refusal(ForAll(Tallies()).Threads(1).Example(Thread(Step("add")), First(Step("add")))));
        Assert.Equal(
            "proptastic: an example of steps on threads is Thread(…)s, after .Threads(n)",
            Refusal(ForAll(Tallies()).Example(Step("add")).Threads(2)));
        Assert.Equal(
            "proptastic: there's no step called \"take\"",
            Refusal(ForAll(Tallies()).Threads(1).Example(Thread(Step("take")))));
    }

    [Fact]
    public void Steps_on_threads_share_a_class()
    {
        Assert.Equal(
            "proptastic: steps on threads share one state, so it's a class: int is a struct",
            Refusal(ForAll(Steps(() => 0).Step("noop", _ => { })).Threads(2)));
    }

    /// <summary>A run of <paramref name="tallies"/>' <c>add</c> on each of <paramref name="threads"/> threads, each taken <paramref name="steps"/> times.</summary>
    private static Threaded<Tally> Adds(Steps<Tally> tallies, int threads, int steps)
    {
        var add = StatefulProperty<Tally>.Pinning(tallies, [Step("add")]).Steps![0];
        IReadOnlyList<DrawnStep<Tally>> each = [.. Enumerable.Repeat(add, steps)];
        return new Threaded<Tally>([], [.. Enumerable.Repeat(each, threads)]);
    }

    [Theory]
    [InlineData(2, 1, 6, "every schedule with up to 2 preemptions: 2")]
    [InlineData(4, 3, 1000, "every schedule with up to 1 preemption: 312")]
    [InlineData(7, 3, 1000, "the first 1,000 schedules: 1,000")]
    public void A_run_plays_every_schedule_within_the_bound_up_to_1_000(int threads, int steps, int played, string bounds)
    {
        var plain = Steps(() => new Tally()).Step("add", tally => tally.Count++);
        var searched = new Searched(threads, []);
        Assert.Equal(played, OnThreads.Play(plain, Adds(plain, threads, steps), searched));
        searched.Counted();
        Assert.Equal(bounds, searched.Bounds);
    }

    [Fact]
    public void A_pass_says_what_it_searched_and_checked()
    {
        var searched = new Searched(2, ["never overdrawn"]);
        searched.Add(new Explored(2, 4));
        searched.Counted();
        searched.Add(new Explored(2, 6));
        searched.Counted();
        searched.Add(new Explored(1, 1000));
        searched.Counted();
        Assert.Equal(
            "passed on 2 threads, 3 runs (every schedule with up to 2 preemptions on 2 runs, up to 1 on 1 run: 1,010) · no deadlock"
            + " · held \"never overdrawn\" · each fits an order of its steps, one at a time",
            searched.Claim());
    }

    [Fact]
    public void Off_a_schedule_a_lock_is_a_plain_lock()
    {
        var guard = Lock("plain");
        using (guard.EnterScope())
        {
            Assert.True(guard.IsHeldByCurrentThread);
            Assert.True(guard.TryEnter());
            guard.Exit();
        }
        Assert.False(guard.IsHeldByCurrentThread);
        var made = new Lock();
        Assert.True(made.TryEnter());
        made.Exit();
        Switch.Here();
        Record(1);
    }

    [Fact]
    public void A_schedule_names_each_lock_once_numbering_those_of_one_name()
    {
        var locks = new Locks();
        var first = new LockName("\"account\"");
        var second = new LockName("\"account\"");
        Assert.Equal("\"account\"", locks.Named(first));
        Assert.Equal("\"account\" #2", locks.Named(second));
        Assert.Equal("\"account\"", locks.Named(first));
        locks.Take(first.Serial, 0);
        locks.Take(second.Serial, 0);
        Assert.Equal("\"account\" and \"account\" #2", locks.HeldBy(0));
        Assert.Equal("nothing", locks.HeldBy(1));
        Assert.False(locks.LetGo(first.Serial, 1));
        Assert.True(locks.LetGo(first.Serial, 0));
        Assert.True(locks.Free(first.Serial));
    }

    [Fact]
    public void A_lock_made_without_a_name_is_named_where_it_was_made()
    {
        var made = new Lock();
        Assert.Equal($"Lock made at SchedulesTests.cs:{Line() - 1}", new Locks().Named(made.Name));
    }

    private static int Line([System.Runtime.CompilerServices.CallerLineNumber] int line = 0) => line;

    [Fact]
    public void Locks_taken_and_let_go_with_nothing_between_are_one_line()
    {
        List<Move> events =
        [
            new Move.Started(0, 1),
            new Move.Held(0, "locks", "\"a\""),
            new Move.Held(0, "unlocks", "\"a\""),
            new Move.Held(0, "locks", "\"a\""),
            new Move.Detail(0, "paused"),
            new Move.Held(0, "unlocks", "\"a\""),
        ];
        Assert.Equal(
            [
                new Move.Started(0, 1),
                new Move.Held(0, "locks and unlocks", "\"a\""),
                new Move.Detail(0, "locks"),
                new Move.Detail(0, "paused"),
                new Move.Detail(0, "unlocks"),
            ],
            Interleaving.Compacted(events));
    }

    [Fact]
    public void An_ending_is_shown_as_it_ended()
    {
        Assert.Null(Took.Done.Shown);
        Assert.Equal("skipped", Took.Skipped.Shown);
        Assert.Equal("true", new Took(Ended.Answered, Answer.Of(true)).Shown);
        Assert.Equal("threw TooMuch: 60", new Took(Ended.Threw, Error: "TooMuch: 60").Shown);
        Assert.False(new Took(Ended.Failed).Same(new Took(Ended.Failed)));
        Assert.True(new Took(Ended.Answered, Answer.Of(1)).Same(new Took(Ended.Answered, Answer.Of(1))));
    }

    [Fact]
    public void The_explorer_moves_to_the_next_pick_within_the_bound()
    {
        var explorer = new Explorer(0);
        Assert.Equal(0, explorer.Choose(2, preempts: false));
        Assert.Equal(0, explorer.Choose(2, preempts: true));
        Assert.True(explorer.Next());
        Assert.Equal(1, explorer.Choose(2, preempts: false));
        Assert.Equal(0, explorer.Choose(3, preempts: true));
        Assert.False(explorer.Next());
        var again = new Explorer(1);
        Assert.Equal(0, again.Choose(2, preempts: true));
        Assert.True(again.Next());
        Assert.Null(again.Choose(3, preempts: true));
    }

    [Fact]
    public void The_search_gives_up_past_its_budget()
    {
        var recorded = Steps(() => new Tally()).Step("add", tally => Record(tally.Add()));
        var run = Adds(recorded, 2, 1);
        var answer = new Took(Ended.Answered, Answer.Of(1));
        var result = new Scheduled<Tally>(new Tally { Count = 1 }, new Pool())
        {
            Calls = [new Call(0, 1, 0, answer) { End = 3 }, new Call(1, 1, 1, answer) { End = 2 }],
        };
        Assert.NotNull(new Linearizer<Tally>(recorded, run, result).Check());
        var thrown = Assert.Throws<Unsearchable>(() => new Linearizer<Tally>(recorded, run, result) { Budget = 1 }.Check());
        Assert.Equal("too many orders of the threads' steps to search: fewer threads or steps would do", thrown.Message);
    }

    [Fact]
    public void Steps_that_didn_t_overlap_are_ordered_as_they_ran()
    {
        var recorded = Steps(() => new Tally()).Step("add", tally => Record(tally.Add()));
        var run = Adds(recorded, 2, 1);
        var (one, two) = (new Took(Ended.Answered, Answer.Of(1)), new Took(Ended.Answered, Answer.Of(2)));
        var result = new Scheduled<Tally>(new Tally { Count = 2 }, new Pool())
        {
            Calls = [new Call(0, 1, 0, two) { End = 1 }, new Call(1, 1, 2, one) { End = 3 }],
        };
        var linearizer = new Linearizer<Tally>(recorded, run, result);
        Assert.Equal(
            """
            no order of the threads' steps, one at a time, gives what they saw
              they saw:       thread 1: add() → 2
                              thread 2: add() → 1
              one at a time:  add() → 1
              no two of the threads' steps overlapped, yet run again in that order they ended otherwise: they
              use something outside their state, such as what every run shares, a clock, a random number or the
              thread they run on
            """,
            NoOrder.Of(linearizer)?.Message);
    }
    [Fact]
    public void Steps_that_didn_t_overlap_and_broke_an_invariant_one_at_a_time_say_only_so()
    {
        var recorded = Steps(() => new Tally()).Step("add", tally => Record(tally.Add())).Invariant("below 2", tally => tally.Count < 2);
        var run = Adds(recorded, 2, 1);
        var (one, two) = (new Took(Ended.Answered, Answer.Of(1)), new Took(Ended.Answered, Answer.Of(2)));
        var result = new Scheduled<Tally>(new Tally { Count = 2 }, new Pool())
        {
            Calls = [new Call(0, 1, 0, one) { End = 1 }, new Call(1, 1, 2, two) { End = 3 }],
        };
        Assert.EndsWith(
            """
              one at a time:  add() → 1, then add() → broke invariant "below 2"
              no two of the threads' steps overlapped
            """,
            NoOrder.Of(new Linearizer<Tally>(recorded, run, result))?.Message);
    }

    [Fact]
    public void Why_steps_that_didn_t_overlap_fit_no_order_folds_between_words_where_narrow()
    {
        var recorded = Steps(() => new Tally()).Step("add", tally => Record(tally.Add()));
        var (one, two) = (new Took(Ended.Answered, Answer.Of(1)), new Took(Ended.Answered, Answer.Of(2)));
        var result = new Scheduled<Tally>(new Tally { Count = 2 }, new Pool())
        {
            Calls = [new Call(0, 1, 0, two) { End = 1 }, new Call(1, 1, 2, one) { End = 3 }],
        };
        var linearizer = new Linearizer<Tally>(recorded, Adds(recorded, 2, 1), result);
        Assert.EndsWith(
            """
              no two of the threads' steps overlapped, yet run again in
              that order they ended otherwise: they use something
              outside their state, such as what every run shares, a
              clock, a random number or the thread they run on
            """,
            NoOrder.Said(linearizer, linearizer.Check()!, 60));
    }
}
