using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Proptastic.Choices;
using Proptastic.Explain;
using Proptastic.Report;
using Proptastic.Running;
using Proptastic.Tests.Isolation;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Explain;

/// <summary>A named draw said by an earlier one it follows (decision 193). The pin line keeps every value.</summary>
public class RelationsTests
{
    /// <summary>The counterexample and pin lines of the failure <paramref name="property"/> throws.</summary>
    private static string[] Facts(Action property)
    {
        using var own = OwnFoldersAttribute.Fresh();
        return Said(property);
    }

    /// <summary>The counterexample and pin lines of the failure <paramref name="property"/> throws, in the folders it's given.</summary>
    private static string[] Said(Action property)
    {
        var lines = Assert.Throws<PropertyFailedException>(property).Message.Split('\n');
        return [.. lines.Where(line => line.Contains("counterexample:", StringComparison.Ordinal) || line.Contains("pin it:", StringComparison.Ordinal))
            .Select(line => line.Trim())];
    }

    private static Property<int, int> Ab() => ForAll(Integers().Named("a"), Integers().Named("b")).Seed(0x5eed).Tries(1_000);

    [Fact]
    public void An_equal_draw_is_said_by_the_earlier()
    {
        Assert.Equal(
            ["shrunk counterexample: a = 0, b = a", "pin it: .Example(/* a */ 0, /* b */ 0)"],
            Facts(() => Ab().Check((a, b) => Assert.NotEqual(a, b))));
    }

    [Fact]
    public void No_redraws_say_each_value()
    {
        var folder = Directory.CreateTempSubdirectory("proptastic-test").FullName;
        try
        {
            using var scope = Settings.Within(new Dictionary<string, string>
            {
                ["PROPTASTIC_REDRAWS"] = "0",
                ["PROPTASTIC_DIR"] = Path.Combine(folder, "run"),
                ["PROPTASTIC_CORPUS"] = Path.Combine(folder, "corpus"),
            });
            Assert.Equal(
                ["shrunk counterexample: a = 0, b = 0", "pin it: .Example(/* a */ 0, /* b */ 0)"],
                Said(() => Ab().Check((a, b) => Assert.NotEqual(a, b))));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void A_draw_one_more_one_less_or_negated_is_said_by_the_earlier()
    {
        Assert.Equal("shrunk counterexample: a = 0, b = a + 1", Facts(() => Ab().Check((a, b) => Assert.NotEqual(unchecked(a + 1), b)))[0]);
        // Lowering both by twos stops at 1 and 0: the one less can't go below 0 with the other at
        // 1, where the two would have to move apart.
        Assert.Equal("shrunk counterexample: a = 1, b = a - 1", Facts(() => Ab().Check((a, b) => Assert.NotEqual(unchecked(a - 1), b)))[0]);
    }

    /// <summary>A seed whose first failure isn't the smallest, so it shrinks and its draws are explained.</summary>
    [Fact]
    public void A_negated_draw_is_said_by_the_earlier()
    {
        Assert.Equal("shrunk counterexample: a = 1, b = -a",
            Facts(() => Ab().Seed(3).Check((a, b) => Assert.True(a == 0 || b != unchecked(-a))))[0]);
    }

    /// <summary><c>a = 1000, b = a</c> would read as failing for any <c>a</c>, which it doesn't.</summary>
    [Fact]
    public void A_relation_that_holds_only_for_some_values_is_not_said()
    {
        Assert.Equal("shrunk counterexample: a = 1000, b = 1000",
            Facts(() => Ab().Check((a, b) => Assert.True(a != b || a < 1000)))[0]);
    }

    [Fact]
    public void Draws_without_names_or_of_other_types_are_not_related()
    {
        Assert.Equal("shrunk counterexample: 0, 0",
            Facts(() => ForAll(Integers(), Integers()).Seed(0x5eed).Check((_, _) => Assert.Fail()))[0]);
        Assert.Equal("shrunk counterexample: a = 0, 0",
            Facts(() => ForAll(Integers().Named("a"), Integers()).Seed(0x5eed).Check((a, _) => Assert.NotEqual(0, a)))[0]);
        Assert.Equal("shrunk counterexample: a = 0, b = 0",
            Facts(() => ForAll(Integers().Named("a"), Integers<long>().Named("b")).Seed(0x5eed).Check((a, b) => Assert.NotEqual(a, b)))[0]);
    }

    /// <summary>
    /// Two strings, as a failure that shrank to two equal ones leaves them: said by the earlier
    /// where every fresh one fails when the later is equal to it.
    /// </summary>
    [Fact]
    public void Text_is_related_only_when_equal()
    {
        object?[] Draw(Source source) => [source.Draw(Strings(), Label.Draw), source.Draw(Strings(), Label.Draw)];
        var shrunk = Source.Spanned(ChoiceSequence.Parse("1/1 1/1114111 0/1 1/1 1/1114111 0/1").Choices);
        var values = Draw(shrunk);
        Assert.Equal(values[0], values[1]);
        Outcome Tried(Source source, Func<object?, object?, bool> fails)
        {
            var drawn = Draw(source);
            return fails(drawn[0], drawn[1]) ? new Outcome(Came.Failed, []) : Outcome.Passed;
        }
        Redrawing Redrawing(Func<object?, object?, bool> fails) => new(source => Tried(source, fails), shrunk.Typed.Choices, 0x5eed, 20);
        Spelled?[] none = [null, null];
        var equal = Relations.General(Redrawing(Equals), Draw, ["a", "b"], ([], none));
        Assert.Equal([null, new Text("a")], equal);
        var unrelated = Relations.General(Redrawing((first, _) => Equals(first, values[0])), Draw, ["a", "b"], ([], none));
        Assert.Equal(none, unrelated);
    }

    /// <summary>A draw whose parts are left out says its parts, though another follows it.</summary>
    [Fact]
    public void A_draw_with_parts_left_out_is_not_related()
    {
        var digits = Lists(Integers().AtLeast(0).AtMost(1)).OfSize(2);
        Assert.Equal("shrunk counterexample: xs = [_, 0], ys = [_, 0]",
            Facts(() => ForAll(digits, digits).Seed(0x5eed).Check((xs, ys) => Assert.NotEqual(xs[1], ys[1])))[0]);
    }

    [Fact]
    public void Each_relation_is_found_between_two_values_as_an_event_writes_them()
    {
        Assert.Equal(Relation.Same, Relations.Between("7", "7", whole: true));
        Assert.Equal(Relation.Same, Relations.Between("\"a\"", "\"a\"", whole: false));
        Assert.Equal(Relation.Next, Relations.Between("7", "8", whole: true));
        Assert.Equal(Relation.Previous, Relations.Between("7", "6", whole: true));
        Assert.Equal(Relation.Negated, Relations.Between("7", "-7", whole: true));
        Assert.Null(Relations.Between("7", "9", whole: true));
        // Only whole numbers are one apart.
        Assert.Null(Relations.Between("7", "8", whole: false));
    }

    [Fact]
    public void A_relation_saying_nothing_new_is_none()
    {
        Assert.Null(Relations.Applied(Relation.Negated, "0"));
        Assert.Equal("3", Relations.Applied(Relation.Negated, "-3"));
        Assert.Equal("18446744073709551616", Relations.Applied(Relation.Next, ulong.MaxValue.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        Assert.Null(Relations.Applied(Relation.Next, "1.5"));
        Assert.Equal("1.5", Relations.Applied(Relation.Same, "1.5"));
    }

    [Fact]
    public void A_relation_is_said_by_the_earlier_draws_name()
    {
        Assert.Equal(
            ["a", "a + 1", "a - 1", "-a"],
            new[] { Relation.Same, Relation.Next, Relation.Previous, Relation.Negated }.Select(relation => Relations.Saying(relation, "a")));
    }

    [Fact]
    public void A_later_draw_is_nudged_only_within_its_last_choices_bound()
    {
        Choice[] choices = [new(3, 9), new(8, 9)];
        Assert.Equal(new Choice(9, 9), Relations.Nudged(choices, 1)![^1]);
        Assert.Null(Relations.Nudged(choices, 2));
        Assert.Equal([3UL, 4UL], Relations.Nudged(choices, -4)!.Select(choice => choice.Value));
        Assert.Null(Relations.Nudged([new Choice(1, 9)], -2));
        Assert.Equal(new Choice(0, 9), Relations.Nudged([new Choice(1, 9)], -1)![^1]);
        Assert.Null(Relations.Nudged([new Choice(ulong.MaxValue, ulong.MaxValue)], 1));
        Assert.Null(Relations.Nudged([], 0));
    }

    [Trait(Needs.Trait, Needs.NetTypes)]
    [Fact]
    public void Whole_numbers_of_every_width_compare_as_numbers()
    {
        object[] wholes = [(sbyte)1, (byte)1, (short)1, (ushort)1, 1, 1u, 1L, 1UL, (Int128)1, (UInt128)1, new System.Numerics.BigInteger(1)];
        Assert.All(wholes, whole => Assert.True(Relations.IsWhole(whole)));
        Assert.False(Relations.IsWhole(1.0));
        Assert.False(Relations.IsWhole("1"));
    }
}
