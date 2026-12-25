using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Proptastic.Choices;
using Xunit;
using static Proptastic.Properties;
using static Proptastic.Tests.Contract.Contract;

namespace Proptastic.Tests.Shrink;

/// <summary>
/// Each candidate shrinking tries once its shared passes are stuck, as it brings two draws together
/// (decision 193) and changes two places at once (decisions 202, 203 and 204), and what it ends
/// with, held to Java's traces byte for byte: the same candidates, in the same order, to the same
/// end, at the same cost.
/// </summary>
public class RelateTracesTests
{
    /// <summary>Two numbers, a record's fields, as Java's record writes them.</summary>
    private sealed record Pair(int Left, int Right)
    {
        public override string ToString() => $"Pair[left={Left}, right={Right}]";
    }

    /// <summary>A record holding a record, as Java's writes it.</summary>
    private sealed record Outer(Pair Inner, int Count)
    {
        public override string ToString() => $"Outer[pair={Inner}, count={Count}]";
    }

    /// <summary>A property's draws, failing where <c>fails</c> says, each candidate it runs written down.</summary>
    private sealed class Traced(IReadOnlyList<Func<Source, object>> draws, Func<object[], bool> fails)
    {
        private readonly List<string> lines = [];

        internal Ran Test(Choice[] candidate)
        {
            var source = Source.Spanned(candidate);
            var values = Values(source);
            var failed = source.Rejected is null && fails(values);
            lines.Add(Written(values) + (failed ? " fails" : " passes"));
            return failed ? Ran.Failing(source.Typed) : Ran.Passing(source.Drew);
        }

        internal object[] Values(Source source) => [.. draws.Select(draw => draw(source))];

        /// <summary>The choices that draw <paramref name="choices"/>' values, each draw's span kept, as a failure found gives them.</summary>
        internal Typed Start(params ulong[] choices)
        {
            var replay = Source.Spanned([.. choices.Select(value => new Choice(value, ulong.MaxValue))]);
            Values(replay);
            return replay.Typed;
        }

        /// <summary>The trace of shrinking from <paramref name="start"/>, past the shared passes' first.</summary>
        internal string Trace(Typed start, int budget = 2_000)
        {
            var plain = Shrinker.Shrink(start, Test, budget);
            lines.Clear();
            var related = Shrinker.ShrinkRelated(start, Test, budget);
            var trace = new StringBuilder();
            foreach (var line in lines.Skip(plain.Runs))
            {
                trace.Append(line).Append('\n');
            }
            return trace.Append(Said(related)).ToString();
        }

        internal string Said(Shrunk shrunk) =>
            $"ends at {Written(Values(Source.Replay(shrunk.Choices.Choices)))} after {shrunk.Runs} runs, {shrunk.Steps} steps\n";
    }

    /// <summary>Values as Java's <c>Arrays.deepToString</c> writes them.</summary>
    private static string Written(object? value) => value switch
    {
        bool flag => flag ? "true" : "false",
        IFormattable number => number.ToString(null, CultureInfo.InvariantCulture),
        IEnumerable items and not string => "[" + string.Join(", ", items.Cast<object?>().Select(Written)) + "]",
        _ => value?.ToString() ?? "null",
    };

    private static void AssertTrace(string name, string actual) =>
        Assert.Equal(File.ReadAllText(PathOf($"tests/Proptastic.Tests/Shrink/Traces/{name}.txt")), actual);

    private static Integers<int> Ints() => Integers();

    private static ulong Choice<T>(Domain<T> domain, T value) => domain.PlainChoices(value)![0];

    private static Func<Source, object> Drawing<T>(Domain<T> domain) => source => source.Draw(domain, Label.Draw)!;

    private static Traced IntPair(Func<int, int, bool> fails) =>
        new([Drawing(Ints()), Drawing(Ints())], values => fails((int)values[0], (int)values[1]));

    private static Typed Start(Traced traced, int first, int second) => traced.Start(Choice(Ints(), first), Choice(Ints(), second));

    [Fact]
    public void Draws_one_apart_from_the_ends_of_the_range()
    {
        var traced = IntPair((a, b) => b == unchecked(a + 1));
        AssertTrace("adjacent", traced.Trace(Start(traced, int.MaxValue, int.MinValue)));
    }

    [Fact]
    public void Draws_negated()
    {
        var traced = IntPair((a, b) => a != 0 && b == unchecked(-a));
        AssertTrace("negated", traced.Trace(Start(traced, 1000, -1000)));
    }

    [Fact]
    public void Equal_draws_far_apart()
    {
        var traced = IntPair((a, b) => a == b && a > 5);
        AssertTrace("equal", traced.Trace(Start(traced, 700_000, 700_000)));
    }

    [Fact]
    public void Only_one_input_fails()
    {
        var traced = IntPair((a, b) => a == 5 && b == 3);
        AssertTrace("only", traced.Trace(Start(traced, 5, 3)));
    }

    /// <summary>Once <c>a</c> and <c>b</c> are brought together, <c>c</c>, held at or above <c>a</c>, shrinks again.</summary>
    [Fact]
    public void A_third_draw_shrinks_once_two_are_together()
    {
        var traced = new Traced([Drawing(Ints()), Drawing(Ints()), Drawing(Ints())],
            values => (int)values[1] == unchecked((int)values[0] + 1) && (int)values[2] >= (int)values[0]);
        var start = traced.Start(Choice(Ints(), int.MaxValue), Choice(Ints(), int.MinValue), Choice(Ints(), int.MaxValue));
        AssertTrace("third", traced.Trace(start));
    }

    [Fact]
    public void A_records_fields()
    {
        var pairs = Domain(Ints(), Ints(), (left, right) => new Pair(left, right));
        var traced = new Traced([Drawing(pairs)], values => values[0] is Pair pair && pair.Right == unchecked(pair.Left + 1));
        AssertTrace("record", traced.Trace(traced.Start(Choice(Ints(), int.MaxValue), Choice(Ints(), int.MinValue))));
    }

    [Fact]
    public void Draws_under_other_bounds_stay_apart()
    {
        var bounded = Integers().AtLeast(-1000).AtMost(1000);
        var traced = new Traced([Drawing(Ints()), Drawing(bounded)], values => (int)values[1] == (int)values[0] + 1);
        AssertTrace("unlike", traced.Trace(traced.Start(Choice(Ints(), 500), Choice(bounded, 501))));
    }

    private static Traced OneElementLists(Domain<List<int>> lists, int count) =>
        new([.. Enumerable.Repeat(Drawing(lists), count)], values =>
        {
            var all = values.Cast<List<int>>().ToList();
            if (all.Any(list => list.Count != 1))
            {
                return false;
            }
            return count == 2
                ? all[1][0] == unchecked(all[0][0] + 1)
                : all[2][0] == unchecked(all[1][0] + 1) && all[0][0] >= all[1][0];
        });

    /// <summary>Lists of one byte each: a draw of several choices, brought together by its last.</summary>
    [Fact]
    public void Lists_of_one_byte()
    {
        var traced = OneElementLists(Lists(Integers().AtLeast(0).AtMost(255)), 2);
        AssertTrace("lists", traced.Trace(traced.Start(1, 200, 0, 1, 201, 0)));
    }

    /// <summary>Every budget around where the shared passes stop, and what shrinking ends at within it.</summary>
    [Fact]
    public void The_budget_holds()
    {
        var traced = IntPair((a, b) => b == unchecked(a + 1));
        var start = Start(traced, int.MaxValue, int.MinValue);
        var plain = Shrinker.Shrink(start, traced.Test).Runs;
        var said = new StringBuilder();
        for (var budget = plain - 1; budget <= plain + 12; budget++)
        {
            said.Append(CultureInfo.InvariantCulture, $"{budget}: ").Append(traced.Said(Shrinker.ShrinkRelated(start, traced.Test, budget)));
        }
        AssertTrace("budgets", said.ToString());
    }

    /// <summary>
    /// Draws that must stay one apart, but no lower than 10, going down a step a round: brought
    /// together after the round in which 500 runs have gone by, though the passes aren't stuck, at
    /// budgets that end before that turn, in it and after it.
    /// </summary>
    [Fact]
    public void A_turn_after_each_500_runs()
    {
        var traced = IntPair((a, b) => a >= 10 && Math.Abs(a - b) == 1);
        var start = Start(traced, 300, 299);
        var said = new StringBuilder();
        for (var budget = 490; budget <= 620; budget += 5)
        {
            said.Append(CultureInfo.InvariantCulture, $"{budget}: ").Append(traced.Said(Shrinker.ShrinkRelated(start, traced.Test, budget)));
        }
        said.Append(traced.Said(Shrinker.ShrinkRelated(start, traced.Test, 2_000)));
        AssertTrace("turns", said.ToString());
    }

    /// <summary>Both lowered together as far as still fails, found by halving between none and all.</summary>
    [Fact]
    public void Both_lowered_part_way()
    {
        var traced = IntPair((a, b) => b == unchecked(a + 1) && a >= 1000);
        AssertTrace("halved", traced.Trace(Start(traced, 5000, 5001)));
    }

    /// <summary>
    /// From -1 and 0 bringing the two together gets nowhere: the lower, 0, is at its simplest
    /// already. Lowering one while the other is raised, by one then by two, does (decision 203).
    /// </summary>
    [Fact]
    public void The_earlier_draw_at_its_simplest()
    {
        var traced = IntPair((a, b) => b == unchecked(a + 1));
        AssertTrace("simplest", traced.Trace(Start(traced, -1, 0)));
    }

    /// <summary>Draws of one choice up to 1, where one or two above the simplest is past the bound.</summary>
    [Fact]
    public void Two_booleans()
    {
        var traced = new Traced([Drawing(Booleans()), Drawing(Booleans())], values => (bool)values[0] && !(bool)values[1]);
        AssertTrace("booleans", traced.Trace(traced.Start(1, 0)));
    }

    /// <summary>From [1] and [2], lists all 0 are empty, so the element alone is zeroed: [0] and [1].</summary>
    [Fact]
    public void A_lists_element_at_its_simplest()
    {
        var traced = OneElementLists(Lists(Ints()), 2);
        AssertTrace("list-simplest", traced.Trace(traced.Start(1, 1, 0, 1, 3, 0)));
    }

    /// <summary>From (4, 4) and (4, 5) all four numbers must drop at once: a record's are, to (0, 0).</summary>
    [Fact]
    public void A_record_at_its_simplest()
    {
        var numbers = Integers().AtLeast(0).AtMost(255);
        var pairs = Domain(numbers, numbers, (left, right) => new Pair(left, right));
        var traced = new Traced([Drawing(pairs), Drawing(pairs)], values =>
        {
            var one = (Pair)values[0];
            return one.Left == one.Right && values[1].Equals(new Pair(one.Right, one.Right + 1));
        });
        AssertTrace("record-simplest", traced.Trace(traced.Start(4, 4, 4, 5)));
    }

    /// <summary>A single list's elements aren't draws to bring together, but are ranked together.</summary>
    [Fact]
    public void A_lists_elements_are_only_ranked()
    {
        var traced = new Traced([Drawing(Lists(Integers().AtLeast(0).AtMost(255)))], values =>
            values[0] is List<int> { Count: 2 } xs && xs[1] == xs[0] + 1);
        AssertTrace("elements", traced.Trace(traced.Start(1, 200, 1, 201, 0)));
    }

    /// <summary>
    /// A record's fields are brought together, not the fields of a record inside it: ranking them
    /// brings those near enough for the moves past them.
    /// </summary>
    [Fact]
    public void A_record_inside_a_record()
    {
        var outers = Domain(Domain(Ints(), Ints(), (left, right) => new Pair(left, right)), Ints(), (pair, count) => new Outer(pair, count));
        var traced = new Traced([Drawing(outers)], values => values[0] is Outer { Inner: var pair } && pair.Right == unchecked(pair.Left + 1));
        var start = traced.Start(Choice(Ints(), int.MaxValue), Choice(Ints(), int.MinValue), Choice(Ints(), int.MaxValue));
        AssertTrace("inner", traced.Trace(start));
    }

    /// <summary>Once two draws are brought together, the shared passes shrink a third they held up.</summary>
    [Fact]
    public void The_shared_passes_again()
    {
        var longs = Integers<long>();
        var traced = new Traced([Drawing(Ints()), Drawing(Ints()), Drawing(longs)],
            values => (int)values[1] == unchecked((int)values[0] + 1) && (long)values[2] >= (int)values[0]);
        var start = traced.Start(Choice(Ints(), int.MaxValue), Choice(Ints(), int.MinValue), Choice(longs, int.MaxValue));
        AssertTrace("again", traced.Trace(start));
    }

    /// <summary>A candidate that fails without saying what it drew is never kept.</summary>
    [Fact]
    public void A_failure_that_drew_nothing_known()
    {
        var traced = IntPair((a, b) => b == unchecked(a + 1));
        var start = Start(traced, int.MaxValue, int.MinValue);
        AssertTrace("blind", traced.Said(Shrinker.ShrinkRelated(start, _ => new Ran(true, null))));
    }

    /// <summary>One less than a positive draw: the least pair has the later draw at its simplest.</summary>
    [Fact]
    public void The_later_draw_at_its_simplest()
    {
        var traced = IntPair((a, b) => a > 0 && b == a - 1);
        AssertTrace("later-simplest", traced.Trace(Start(traced, int.MaxValue, int.MaxValue - 1)));
    }

    /// <summary>
    /// From 2 and 3 neither raising nor lowering both reaches 0 and 1, as a number's choices step
    /// between its signs: the lower set to its simplest, and the higher just above it, does.
    /// </summary>
    [Fact]
    public void The_lower_at_its_simplest()
    {
        var traced = IntPair((a, b) => b == unchecked(a + 1));
        AssertTrace("lower-simplest", traced.Trace(Start(traced, 2, 3)));
    }

    /// <summary>
    /// The last two draws brought together from their simplest, the round goes again, and the
    /// first is then brought to the second: what's kept counts as progress.
    /// </summary>
    [Fact]
    public void Another_round_after_the_lower_at_its_simplest()
    {
        var traced = new Traced([Drawing(Ints()), Drawing(Ints()), Drawing(Ints())],
            values => (int)values[2] == unchecked((int)values[1] + 1) && (int)values[0] >= (int)values[1]);
        AssertTrace("another-round", traced.Trace(traced.Start(Choice(Ints(), 1), Choice(Ints(), 1), Choice(Ints(), 2))));
    }

    /// <summary>The same where a list's element alone is what was set to its simplest.</summary>
    [Fact]
    public void Another_round_after_a_lists_element_at_its_simplest()
    {
        var traced = OneElementLists(Lists(Ints()), 3);
        AssertTrace("list-another-round", traced.Trace(traced.Start(1, 1, 0, 1, 1, 0, 1, 3, 0)));
    }
}
