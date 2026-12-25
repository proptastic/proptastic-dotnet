using System;
using System.Collections.Generic;
using System.Linq;
using Proptastic.Choices;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Shrink;

/// <summary>Two draws drawn alike brought together once shrinking is stuck (decision 193).</summary>
public class RelateTests
{
    /// <summary>Where bringing two draws together ended, and what it cost.</summary>
    private sealed record Reached<T>(T First, T Second, int Runs, int Steps);

    /// <summary>
    /// What bringing the draws together reaches from the choices <paramref name="start"/>, each
    /// two draws of <paramref name="domain"/> failing where <paramref name="fails"/> says.
    /// </summary>
    private static Reached<T> Related<T>(Domain<T> domain, string start, Func<T, T, bool> fails, int budget = 100)
    {
        (T, T) Draw(Source source) => (source.Draw(domain, Label.Draw), source.Draw(domain, Label.Draw));
        var begin = Source.Spanned(ChoiceSequence.Parse(start).Choices);
        var first = Draw(begin);
        Assert.True(fails(first.Item1, first.Item2), $"{start} fails");
        var shrunk = Shrinker.Related(begin.Typed, candidate =>
        {
            var source = Source.Spanned(candidate);
            var pair = Draw(source);
            return fails(pair.Item1, pair.Item2) ? Ran.Failing(source.Typed) : Ran.Passing(source.Drew);
        }, budget);
        var end = Draw(Source.Replay(shrunk.Choices.Choices));
        return new Reached<T>(end.Item1, end.Item2, shrunk.Runs, shrunk.Steps);
    }

    /// <summary>A byte, one choice.</summary>
    private static Integers<byte> Bytes() => Integers<byte>();

    /// <summary>The choices of two 32-bit numbers, as text: index 0 is 0, then 1, -1, 2, -2…</summary>
    private static string Ints(int first, int second)
    {
        static long Index(int value) => value > 0 ? (2L * value) - 1 : -2L * value;
        return $"{Index(first)}/4294967295 {Index(second)}/4294967295";
    }

    private static Domain<byte[]> BytePairs() => Domain(Bytes(), Bytes(), (first, second) => new[] { first, second });

    [Fact]
    public void The_higher_draw_is_set_equal_to_the_lower()
    {
        var later = Related(Bytes(), "3/255 40/255", (first, second) => first == second || (first, second) == (3, 40));
        Assert.Equal(new Reached<byte>(3, 3, 1, 1), later);
        var earlier = Related(Bytes(), "40/255 3/255", (first, second) => first == second || (first, second) == (40, 3));
        Assert.Equal(new Reached<byte>(3, 3, 1, 1), earlier);
    }

    /// <summary>From [1] and [2], lists all 0 are empty, so the element alone is zeroed: [0] and [1].</summary>
    [Fact]
    public void A_lists_element_is_set_to_its_simplest()
    {
        var end = Related(Lists(Integers()), "1/1 1/4294967295 0/1 1/1 3/4294967295 0/1",
            (xs, ys) => xs.Count == 1 && ys.Count == 1 && ys[0] == unchecked(xs[0] + 1));
        Assert.Equal("[0] [1]", Both(end));
        Assert.Equal((8, 1), (end.Runs, end.Steps));
    }

    /// <summary>From [4, 4] and [4, 5], all four numbers must drop at once: a draw's are, to [0, 0].</summary>
    [Fact]
    public void A_draws_choices_are_all_set_to_their_simplest()
    {
        var end = Related(Lists(Bytes()).OfSize(2), "4/255 4/255 4/255 5/255",
            (first, second) => first[0] == first[1] && second[0] == first[1] && second[1] == (byte)(first[1] + 1));
        Assert.Equal("[0, 0] [0, 1]", Both(end));
        Assert.Equal((7, 1), (end.Runs, end.Steps));
    }

    [Fact]
    public void The_higher_is_set_one_or_two_above_the_lower()
    {
        var one = Related(Bytes(), "3/255 40/255", (first, second) => second == (byte)(first + 1) || (first, second) == (3, 40));
        Assert.Equal((0, 1), (one.First, one.Second));
        var two = Related(Bytes(), "3/255 40/255", (first, second) => second == (byte)(first + 2) || (first, second) == (3, 40));
        Assert.Equal((0, 2), (two.First, two.Second));
    }

    [Fact]
    public void A_draw_is_never_raised_past_where_it_was()
    {
        // 4 and 5: equal passes, and 6, two above, would be larger than 5.
        var kept = Related(Bytes(), "4/255 5/255", (first, second) => second > first && second - first <= 2 && first >= 4);
        Assert.Equal(new Reached<byte>(4, 5, 6, 0), kept);
    }

    [Fact]
    public void Draws_a_choice_apart_are_lowered_together()
    {
        // A choice up is a number's other sign, so b = a + 1 is two choices up, and lowering both
        // by twos keeps it.
        var next = Related(Integers(), Ints(37, 38), (first, second) => second == unchecked(first + 1));
        Assert.Equal(new Reached<int>(0, 1, 8, 2), next);
        var least = Related(Integers(), Ints(37, 38), (first, second) => second == unchecked(first + 1) && first >= 20);
        Assert.Equal(new Reached<int>(20, 21, 20, 4), least);
    }

    [Fact]
    public void Draws_are_lowered_by_ones_where_twos_pass()
    {
        var odd = Related(Bytes(), "5/255 6/255", (first, second) => second == (byte)(first + 1) && first % 2 == 1);
        Assert.Equal((1, 2), (odd.First, odd.Second));
    }

    [Fact]
    public void The_lower_is_set_to_its_simplest_where_lowering_both_cant_reach_it()
    {
        var pair = Related(Bytes(), "1/255 3/255", (first, second) => (first, second) is (1, 3) or (0, 1));
        Assert.Equal(new Reached<byte>(0, 1, 5, 1), pair);
    }

    [Fact]
    public void Only_draws_drawn_alike_are_related()
    {
        Assert.Equal(new Reached<byte>(3, 3, 0, 0), Related(Bytes(), "3/255 3/255", (_, _) => true));
        var mixed = Source.Spanned(ChoiceSequence.Parse("3/255 40/65535").Choices);
        mixed.Draw(Bytes(), Label.Draw);
        mixed.Draw(Integers<ushort>(), Label.Draw);
        Ran Failing(Choice[] candidate) => Ran.Failing(mixed.Typed);
        Assert.Equal((0, 0), Cost(Shrinker.Related(mixed.Typed, Failing, 100)));
        var one = Source.Spanned(ChoiceSequence.Parse("3/255").Choices);
        one.Draw(Bytes(), Label.Draw);
        Assert.Equal(0, Shrinker.Related(one.Typed, Failing, 100).Runs);
    }

    [Fact]
    public void The_fields_of_one_draws_record_are_its_draws()
    {
        var pairs = Domain(Bytes(), Bytes(), (first, second) => (first, second));
        var begin = Source.Spanned(ChoiceSequence.Parse("3/255 40/255").Choices);
        begin.Draw(pairs, Label.Draw);
        var shrunk = Shrinker.Related(begin.Typed, candidate =>
        {
            var source = Source.Spanned(candidate);
            var pair = source.Draw(pairs, Label.Draw);
            return pair.Item1 == pair.Item2 || pair == (3, 40) ? Ran.Failing(source.Typed) : Ran.Passing(source.Drew);
        }, 100);
        Assert.Equal([3UL, 3UL], shrunk.Choices.Choices.Select(choice => choice.Value));
    }

    [Fact]
    public void Two_draws_of_records_are_related_whole()
    {
        var records = Related(BytePairs(), "3/255 40/255 3/255 41/255",
            (first, second) => first.SequenceEqual(second) || (first.SequenceEqual((byte[])[3, 40]) && second.SequenceEqual((byte[])[3, 41])));
        Assert.Equal("[3, 40] [3, 40]", Both(records));
    }

    /// <summary>
    /// Draws of several choices are raised and lowered at the last choice where they differ, so
    /// two that differ in their first choice relate by it, not by their last.
    /// </summary>
    [Fact]
    public void Draws_of_several_choices_relate_where_they_differ()
    {
        var records = Related(BytePairs(), "3/255 40/255 9/255 40/255",
            (first, second) => (second[0] == (byte)(first[0] + 1) && second[1] == first[1])
                || (first.SequenceEqual((byte[])[3, 40]) && second.SequenceEqual((byte[])[9, 40])));
        Assert.Equal("[0, 0] [1, 0]", Both(records));
    }

    /// <summary>
    /// Lowered together at the choice where they differ, in each draw's own place: the second
    /// draw's choices start after the first's, and its first choice can't be lowered.
    /// </summary>
    [Fact]
    public void Draws_of_several_choices_are_lowered_together_where_they_differ()
    {
        var records = Related(BytePairs(), "5/255 40/255 5/255 41/255",
            (first, second) => first[0] == 5 && second[0] == 5 && second[1] == (byte)(first[1] + 1));
        Assert.Equal("[5, 0] [5, 1]", Both(records));
    }

    [Fact]
    public void The_last_differing_choice_is_where_draws_are_related()
    {
        static Choice[] Choices(params ulong[] values) => [.. values.Select(value => new Choice(value, 255))];
        Assert.Equal(0, Shrinker.Differs(Choices(3, 40), Choices(9, 40)));
        Assert.Equal(1, Shrinker.Differs(Choices(3, 40), Choices(3, 41)));
        Assert.Equal(-1, Shrinker.Differs(Choices(1, 2, 3), Choices(1, 2, 3)));
        Assert.Equal(-1, Shrinker.Differs(Choices(1, 2), [new Choice(1, 255), new Choice(3, 99)]));
        Assert.Equal(-1, Shrinker.Differs(Choices(1), Choices(1, 2)));
        Assert.Equal([4UL, 40UL], Shrinker.Raised(Choices(3, 40), 0, 1)!.Select(choice => choice.Value));
    }

    [Fact]
    public void A_choice_at_its_bound_is_not_raised()
    {
        Assert.Equal(255UL, Shrinker.Raised([new Choice(255, 255)], 0, 0)![0].Value);
        Assert.Equal(255UL, Shrinker.Raised([new Choice(254, 255)], 0, 1)![0].Value);
        Assert.Null(Shrinker.Raised([new Choice(255, 255)], 0, 1));
        Assert.Null(Shrinker.Raised([new Choice(ulong.MaxValue, ulong.MaxValue)], 0, 1));
    }

    [Fact]
    public void Relating_stops_when_its_budget_is_spent()
    {
        var spent = Related(Bytes(), "100/255 101/255", (first, second) => second == (byte)(first + 1), budget: 1);
        Assert.Equal(1, spent.Runs);
        Assert.NotEqual((0, 1), (spent.First, spent.Second));
    }

    /// <summary>
    /// The first two draws, under unlike bounds, go down a step a round whatever the turns do, and
    /// the third gives each turn something to try, so the runs count the turns. A round ends on 500
    /// runs exactly here, and has its turn; the next comes 500 runs after that one ends.
    /// </summary>
    [Fact]
    public void Each_turn_comes_500_runs_after_the_last()
    {
        var lower = Integers().AtLeast(0).AtMost(1000);
        var higher = Integers().AtLeast(0).AtMost(1001);
        int[] Draw(Source source) => [.. new[] { lower, higher, lower }.Select(domain => source.Draw(domain, Label.Draw))];
        static bool Fails(int[] three) => Math.Abs(three[0] - three[1]) == 1 && three[2] >= 16;
        var begin = Source.Spanned(ChoiceSequence.Parse("130/1000 131/1001 64/1000").Choices);
        Assert.True(Fails(Draw(begin)));
        foreach (var (budget, end, steps) in new[] { (511, new[] { 120, 119, 16 }, 23), (2000, [86, 87, 16], 90) })
        {
            var shrunk = Shrinker.ShrinkRelated(begin.Typed, candidate =>
            {
                var source = Source.Spanned(candidate);
                return Fails(Draw(source)) ? Ran.Failing(source.Typed) : Ran.Passing(source.Drew);
            }, budget);
            Assert.Equal(end, Draw(Source.Replay(shrunk.Choices.Choices)));
            Assert.Equal((budget, steps), Cost(shrunk));
        }
    }

    /// <summary>
    /// Two draws one apart from the ends of the range: the shared passes alone stop short of
    /// <c>0, 1</c>, which bringing them together reaches.
    /// </summary>
    [Fact]
    public void A_propertys_shrink_brings_its_draws_together()
    {
        (int, int) Draw(Source source) => (source.Draw(Integers(), Label.Draw), source.Draw(Integers(), Label.Draw));
        var begin = Source.Spanned(ChoiceSequence.Parse(Ints(37, 38) + " 9/255").Choices);
        Draw(begin);
        begin.Draw(Bytes(), Label.Draw);
        Ran Test(Choice[] candidate)
        {
            var source = Source.Spanned(candidate);
            var (first, second) = Draw(source);
            var third = source.Draw(Bytes(), Label.Draw);
            var fails = second == unchecked(first + 1) && (third == 9 || first == 0);
            return fails ? Ran.Failing(source.Typed) : Ran.Passing(source.Drew);
        }
        Assert.NotEqual([0UL, 1UL, 0UL], Values(Shrinker.Shrink(begin.Typed, Test)));
        Assert.Equal([0UL, 1UL, 0UL], Values(Shrinker.ShrinkRelated(begin.Typed, Test)));
    }

    /// <summary>The two lists reached, as <c>[0, 0] [0, 1]</c>.</summary>
    private static string Both<T>(Reached<T> reached)
        where T : System.Collections.IEnumerable =>
        $"{Listed(reached.First)} {Listed(reached.Second)}";

    private static string Listed(System.Collections.IEnumerable items) => "[" + string.Join(", ", items.Cast<object>()) + "]";

    private static (int Runs, int Steps) Cost(Shrunk shrunk) => (shrunk.Runs, shrunk.Steps);

    private static List<ulong> Values(Shrunk shrunk) => [.. shrunk.Choices.Choices.Select(choice => choice.Value)];
}
