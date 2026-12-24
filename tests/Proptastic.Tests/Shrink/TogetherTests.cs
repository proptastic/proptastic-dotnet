using System;
using System.Collections.Generic;
using System.Linq;
using Proptastic.Choices;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Shrink;

/// <summary>Two places changed in one step once shrinking is stuck (decisions 202, 203 and 204).</summary>
public class TogetherTests
{
    /// <summary>Where changing two places at once ended, and what it cost.</summary>
    private sealed record End(string Value, int Runs, int Steps);

    /// <summary>
    /// What changing two places at once takes the choices <paramref name="start"/> to, drawn by
    /// <paramref name="draw"/>, each candidate failing where <paramref name="fails"/> says.
    /// </summary>
    private static End Together(ulong[] start, Func<Source, byte[]> draw, Func<byte[], bool> fails, int budget = 100)
    {
        var begin = Source.Spanned([.. start.Select(value => new Choice(value, ulong.MaxValue))]);
        Assert.True(fails(draw(begin)));
        var shrunk = Shrinker.Together(begin.Typed, candidate =>
        {
            // Replaying one past its bound would clamp it, and hide it.
            Assert.All(candidate, choice => Assert.True(choice.Value <= choice.Bound));
            var source = Source.Spanned(candidate);
            return fails(draw(source)) ? Ran.Failing(source.Typed) : Ran.Passing(source.Drew);
        }, budget);
        return new End(Text(draw(Source.Replay(shrunk.Choices.Choices))), shrunk.Runs, shrunk.Steps);
    }

    private static string Text(byte[] values) => "[" + string.Join(", ", values) + "]";

    private static End Ended(string value, int runs, int steps) => new(value, runs, steps);

    private static Integers<byte> Byte() => Integers<byte>();

    private static byte[] List(Source source) => [.. source.Draw(Lists(Byte()), Label.Draw)];

    /// <summary>The choices a list of <paramref name="values"/> draws: each a flag and the byte, then the flag that ends it.</summary>
    private static ulong[] Choices(params byte[] values) => [.. values.SelectMany(value => (ulong[])[1, value]), 0];

    /// <summary>As many bytes as said, each a draw of its own.</summary>
    private static Func<Source, byte[]> Bytes(int count) => source => [.. Enumerable.Range(0, count).Select(_ => source.Draw(Byte(), Label.Draw))];

    private static bool Is(byte[] value, params byte[] other) => value.SequenceEqual(other);

    /// <summary>A byte and a byte up to 99, failing at <paramref name="start"/> and where <paramref name="fails"/> says.</summary>
    private static End Unlike(ulong[] start, Func<byte[], bool> fails) =>
        Together(start, source => [source.Draw(Byte(), Label.Draw), source.Draw(Byte().AtMost(99), Label.Draw)],
            pair => pair.Select(value => (ulong)value).SequenceEqual(start) || fails(pair));

    [Fact]
    public void An_element_goes_with_the_numbers_past_it_lowered()
    {
        End Ends(byte[] start, byte[] other) => Together(Choices(start), List, value => Is(value, start) || Is(value, other));
        // All the numbers at once, then each alone.
        Assert.Equal(Ended("[4, 3]", 1, 1), Ends([0, 5, 4], [4, 3]));
        Assert.Equal(Ended("[5, 3]", 3, 1), Ends([7, 5, 4], [5, 3]));
        // A later element, with a number before it.
        Assert.Equal(Ended("[6, 4]", 3, 1), Ends([7, 0, 4], [6, 4]));
    }

    [Fact]
    public void An_amount_moves_to_the_next_number()
    {
        static bool Sum(byte[] pair) => pair[0] + pair[1] == 100;
        Assert.Equal(Ended("[0, 100]", 1, 1), Together([40, 60], Bytes(2), Sum));
        // An odd amount leaves one, as twos keep a number's sign; as much as fails, not all.
        Assert.Equal(Ended("[1, 99]", 1, 1), Together([41, 59], Bytes(2), Sum));
        Assert.Equal(Ended("[8, 92]", 6, 3), Together([40, 60], Bytes(2), pair => pair[0] >= 7 && Sum(pair)));
        // By one, where that's all there is.
        Assert.Equal(Ended("[0, 61]", 1, 1), Together([1, 60], Bytes(2), pair => Is(pair, 1, 60) || Is(pair, 0, 61)));
        // An amount past the next one's bound stops at it.
        Assert.Equal(Ended("[1, 255]", 1, 1), Together([9, 250], Bytes(2), pair => Is(pair, 9, 250) || pair[1] == 255));
    }

    [Fact]
    public void Neighbouring_runs_swap_where_that_puts_the_smaller_first()
    {
        End Ends(params ulong[] start) => Together(start, Bytes(3), value => value.Order().SequenceEqual((byte[])[2, 5, 9]));
        // One number past the two before it, and the last two alone.
        Assert.Equal(Ended("[2, 5, 9]", 13, 1), Ends(5, 9, 2));
        Assert.Equal(Ended("[2, 5, 9]", 5, 1), Ends(2, 9, 5));
        // Nothing to swap: its last fifteen runs trade one for one, or delete one and move another.
        Assert.Equal(Ended("[2, 5, 9]", 22, 0), Ends(2, 5, 9));
    }

    [Fact]
    public void Numbers_under_unlike_bounds_trade_one_not_an_amount()
    {
        // As a date's day and its zone do: no more than one or two moves, and no place is swapped.
        Assert.Equal(Ended("[59, 41]", 2, 1), Unlike([60, 40], pair => pair[0] + pair[1] == 100));
    }

    /// <summary>A number goes to 0 as a later one goes up by one; else down by one, that up by one or two.</summary>
    [Fact]
    public void A_number_is_lowered_as_a_later_one_is_raised()
    {
        static End To(ulong[] start, byte[] other) => Unlike(start, pair => Is(pair, other));
        Assert.Equal(Ended("[0, 4]", 1, 1), To([7, 3], [0, 4]));
        Assert.Equal(Ended("[6, 4]", 2, 1), To([7, 3], [6, 4]));
        Assert.Equal(Ended("[6, 5]", 3, 1), To([7, 3], [6, 5]));
        Assert.Equal(Ended("[1, 5]", 3, 1), To([2, 3], [1, 5]));
        // One lower than 1 is 0, which goes with one more alone, and nothing is lower than 0.
        Assert.Equal(Ended("[1, 3]", 3, 0), To([1, 3], [0, 5]));
        Assert.Equal(Ended("[0, 3]", 2, 0), To([0, 3], [0, 4]));
    }

    [Fact]
    public void A_choice_is_raised_no_further_than_its_bound()
    {
        // One from its bound, 99: by one, never by two.
        static End To(ulong[] start, byte[] other) => Unlike(start, pair => Is(pair, other));
        Assert.Equal(Ended("[7, 98]", 4, 0), To([7, 98], [9, 9]));
        Assert.Equal(Ended("[7, 99]", 2, 0), To([7, 99], [9, 9]));
        Assert.Equal(Ended("[6, 99]", 3, 1), To([7, 97], [6, 99]));
    }

    /// <summary>A run of choices goes as one after it moves by one, down before up.</summary>
    [Fact]
    public void A_run_goes_as_a_choice_after_it_moves_by_one()
    {
        // The first number deleted, the next is the first, and the last is drawn at its simplest.
        static End To(ulong[] start, byte[] other) => Unlike(start, pair => Is(pair, other));
        Assert.Equal(Ended("[39, 0]", 4, 1), To([50, 40], [39, 0]));
        Assert.Equal(Ended("[41, 0]", 5, 1), To([50, 40], [41, 0]));
        // An element with its flag, where the number left goes up.
        var up = Together(Choices(5, 7), List, value => Is(value, 5, 7) || Is(value, 8));
        Assert.Equal(("[8]", 1), (up.Value, up.Steps));
    }

    [Fact]
    public void The_longest_run_goes_first()
    {
        // Four numbers go as the last goes up, or one as the next does: the four go.
        byte[][] fails = [[8, 1, 2, 3, 4], [5, 0, 0, 0, 0], [2, 2, 3, 4, 0]];
        var four = Together([8, 1, 2, 3, 4], Bytes(5), value => fails.Any(value.SequenceEqual), budget: 400);
        Assert.Equal(("[5, 0, 0, 0, 0]", 1), (four.Value, four.Steps));
    }

    [Fact]
    public void A_choice_after_a_deleted_run_may_pass_its_old_bound()
    {
        // Its bound was 99, and is 255 once the number before it goes.
        var past = Unlike([200, 99], pair => Is(pair, 100, 0));
        Assert.Equal(("[100, 0]", 1), (past.Value, past.Steps));
    }

    [Fact]
    public void A_choice_after_a_deleted_run_never_wraps()
    {
        // The largest choice has none higher, and 0 none lower.
        foreach (var start in new ulong[][] { [0, ulong.MaxValue], [0, 0] })
        {
            var typed = new Typed([.. start.Select(value => new Choice(value, ulong.MaxValue))], Spans.None);
            Assert.Equal(1, Shrinker.Together(typed, _ => Ran.Passing(), 100).Runs);
        }
    }

    [Fact]
    public void The_first_step_ends_the_moves()
    {
        // The last two could swap next, but every other move goes first; by twos, then by one.
        static bool Sum(byte[] three) => three.Sum(value => value) == 100;
        foreach (var start in new ulong[][] { [10, 60, 30], [1, 69, 30] })
        {
            Assert.Equal(Ended("[0, 70, 30]", 1, 1), Together(start, Bytes(3), Sum));
        }
    }

    [Fact]
    public void A_move_looks_at_no_more_than_400_candidates()
    {
        // Deleting any of the nines is one candidate, but each is looked at: 20 times 21.
        byte[] start = [.. Enumerable.Repeat((byte)9, 20), 5];
        byte[] eights = [.. Enumerable.Repeat((byte)8, 20)];
        var kept = Together(Choices(start), List, value => Is(value, start) || Is(value, eights), budget: 2000);
        Assert.Equal((Text(start), 0), (kept.Value, kept.Steps));
    }

    [Fact]
    public void An_element_alone_is_not_deleted_with_nothing_to_lower()
    {
        // Every pass before these tried that: its first four runs are swaps.
        Assert.Equal(Ended("[0, 0]", 24, 0), Together(Choices(0, 0), List, value => Is(value, 0, 0)));
    }

    [Fact]
    public void Nothing_runs_past_the_budget()
    {
        byte[] nines = [.. Enumerable.Repeat((byte)9, 40)];
        Assert.Equal(Ended(Text(nines), 5, 0), Together(Choices(nines), List, value => Is(value, nines), budget: 5));
        // A long input has more pairs than the moves' own limit.
        Assert.Equal(Ended(Text(nines), 400, 0), Together(Choices(nines), List, value => Is(value, nines), budget: 2000));
    }

    /// <summary>
    /// 1 and 0, brought together at the end, are what changing two places at once has two moves
    /// for: tried once shrinking is stuck there, not straight after the step that reached them.
    /// </summary>
    [Fact]
    public void Two_places_change_only_once_bringing_together_is_stuck()
    {
        var (begin, test) = TwoInts(int.MaxValue, int.MaxValue - 1, (first, second) => first > 0 && second == first - 1);
        var shrunk = Shrinker.ShrinkRelated(begin, test);
        Assert.Equal(("1 0", 11, 2), (string.Join(" ", Values(shrunk)), shrunk.Runs, shrunk.Steps));
    }

    [Fact]
    public void Shrinking_goes_on_from_draws_brought_together()
    {
        var (begin, test) = TwoInts(int.MaxValue, int.MinValue, (first, second) => second == unchecked(first + 1));
        var shrunk = Shrinker.ShrinkRelated(begin, test);
        Assert.Equal(("0 1", 24, 2), (string.Join(" ", Values(shrunk)), shrunk.Runs, shrunk.Steps));
        // Ranking the two takes a step at once; bringing them together, once shrinking is stuck,
        // takes one at 15, and shrinking again, bringing together again and changing both at once
        // end at 24. Within a budget, each phase has what the ones before it left.
        List<ulong> start = [.. begin.Choices.Select(choice => choice.Value)];
        foreach (var (budget, steps, values) in new[] { (0, 0, start), (1, 1, [1, 3]), (14, 1, [1, 3]), (15, 2, [0, 1]), (21, 2, [0, 1]) })
        {
            var spent = Shrinker.ShrinkRelated(begin, test, budget);
            Assert.Equal((budget, steps, string.Join(' ', values)), (spent.Runs, spent.Steps, string.Join(' ', Values(spent))));
        }
        Assert.NotEqual([0UL, 1UL], Values(Shrinker.Shrink(begin, test)));
    }

    /// <summary>Two whole numbers from their choices, and a test failing where <paramref name="fails"/> says.</summary>
    private static (Typed Begin, Func<Choice[], Ran> Test) TwoInts(int first, int second, Func<int, int, bool> fails)
    {
        (int, int) Draw(Source source) => (source.Draw(Integers(), Label.Draw), source.Draw(Integers(), Label.Draw));
        var begin = Source.Spanned([.. new[] { first, second }.Select(value => new Choice(Integers().PlainChoices(value)![0], ulong.MaxValue))]);
        Draw(begin);
        return (begin.Typed, candidate =>
        {
            var source = Source.Spanned(candidate);
            var (one, two) = Draw(source);
            return fails(one, two) ? Ran.Failing(source.Typed) : Ran.Passing(source.Drew);
        }
        );
    }

    private static List<ulong> Values(Shrunk shrunk) => [.. shrunk.Choices.Choices.Select(choice => choice.Value)];
}
