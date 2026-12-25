using System;
using System.Linq;
using System.Numerics;
using Proptastic.Choices;
using Proptastic.Tests.Isolation;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Shrink;

/// <summary>
/// An amount moved between two numbers under unlike bounds, where each is a whole-number domain's
/// own value of one type, with one most value and no value below 0 (decision 202).
/// </summary>
public class WholeKindTests
{
    /// <summary>Where changing two places at once ended, and what it cost.</summary>
    private sealed record End(string Value, int Runs, int Steps);

    /// <summary>A number drawn from the source, whatever its type.</summary>
    private delegate Int128 Number(Source source);

    private static Number Drawn<T>(Domain<T> domain)
        where T : IBinaryInteger<T> => source => Int128.CreateChecked(source.Draw(domain, Label.Draw));

    /// <summary>A choice up to <paramref name="bound"/>, drawn by no domain.</summary>
    private static Number Raw(ulong bound) => source => source.Choice(bound);

    /// <summary>
    /// What changing two places at once takes the choices 60 and 40 to, drawn by
    /// <paramref name="first"/> and <paramref name="second"/>, each candidate failing where the
    /// two values sum to what they did.
    /// </summary>
    private static End SumKept(Number first, Number second)
    {
        (Int128, Int128) Draw(Source source) => (first(source), second(source));
        var begin = Source.Spanned([new Choice(60, ulong.MaxValue), new Choice(40, ulong.MaxValue)]);
        var (one, two) = Draw(begin);
        var sum = one + two;
        var shrunk = Shrinker.Together(begin.Typed, candidate =>
        {
            var source = Source.Spanned(candidate);
            var (left, right) = Draw(source);
            return left + right == sum ? Ran.Failing(source.Typed) : Ran.Passing(source.Drew);
        }, 100);
        var (endFirst, endSecond) = Draw(Source.Replay(shrunk.Choices.Choices));
        return new End($"{endFirst}, {endSecond}", shrunk.Runs, shrunk.Steps);
    }

    [Trait(Needs.Trait, Needs.NetTypes)]
    [Fact]
    public void An_amount_moves_between_one_type_with_one_top_and_neither_below_0()
    {
        // The test-first guide's pair: items at least 0, items a page at least 1.
        Assert.Equal(new End("0, 101", 1, 1), SumKept(Drawn(Integers().AtLeast(0)), Drawn(Integers().AtLeast(1))));
        // Either way round, of any whole-number type, bounded both ways, and stopped at the bound.
        Assert.Equal(new End("1, 100", 1, 1), SumKept(Drawn(Integers<long>().AtLeast(1)), Drawn(Integers<long>().AtLeast(0))));
        Assert.Equal(new End("10, 120", 1, 1), SumKept(Drawn(Integers<byte>().AtLeast(10).AtMost(200)), Drawn(Integers<byte>().AtLeast(20).AtMost(200))));
        Assert.Equal(new End("0, 101", 1, 1), SumKept(Drawn(Integers<nuint>()), Drawn(Integers<nuint>().AtLeast(1))));
        Assert.Equal(new End("0, 101", 1, 1), SumKept(Drawn(Integers<Int128>().AtLeast(0).AtMost(1000)), Drawn(Integers<Int128>().AtLeast(1).AtMost(1000))));
    }

    [Fact]
    public void Under_one_bound_an_amount_moves_as_it_did()
    {
        // Ranges below 0 too: -30 and -20 go to 0 and -50.
        Assert.Equal(new End("0, -50", 1, 1), SumKept(Drawn(Integers()), Drawn(Integers())));
        Assert.Equal(new End("0, 100", 1, 1), SumKept(Raw(1000), Raw(1000)));
    }

    [Fact]
    public void No_amount_moves_between_numbers_that_mean_otherwise()
    {
        // As a byte and a byte up to 99 do: one traded, not an amount.
        (string Why, Number First, Number Second, End End)[] apart =
        [
            ("one goes below 0", Drawn(Integers().AtLeast(-1)), Drawn(Integers().AtLeast(0)), new End("58, 41", 2, 1)),
            ("both go below 0", Drawn(Integers().AtLeast(-1)), Drawn(Integers().AtLeast(-2)), new End("58, 39", 2, 1)),
            ("unlike tops", Drawn(Integers().AtLeast(0).AtMost(1000)), Drawn(Integers().AtLeast(1)), new End("59, 42", 2, 1)),
            ("int and long", Drawn(Integers().AtLeast(0)), Drawn(Integers<long>().AtLeast(1).AtMost(int.MaxValue)), new End("59, 42", 2, 1)),
            ("long and nint", Drawn(Integers<long>().AtLeast(0)), Drawn(Integers<nint>().AtLeast(1)), new End("59, 42", 2, 1)),
            ("byte and ushort", Drawn(Integers<byte>()), Drawn(Integers<ushort>().AtLeast(1).AtMost(255)), new End("59, 42", 2, 1)),
            ("drawn by no domain", Raw(int.MaxValue), Drawn(Integers().AtLeast(1)), new End("59, 42", 2, 1)),
        ];
        Assert.Equal(
            string.Join("\n", apart.Select(pair => (pair.Why, pair.End))),
            string.Join("\n", apart.Select(pair => (pair.Why, SumKept(pair.First, pair.Second)))));
    }

    /// <summary>The kinds said where <paramref name="domain"/> draws a value; null where none was.</summary>
    private static WholeKind[]? KindsOf<T>(Domain<T> domain)
    {
        var source = Source.Random(0x5eed);
        source.Draw(domain, Label.Draw);
        return source.Typed.Kinds?.Values.ToArray();
    }

    private static WholeKind? KindOf<T>(Domain<T> domain) => Assert.Single(KindsOf(domain) ?? []);

    [Trait(Needs.Trait, Needs.NetTypes)]
    [Fact]
    public void A_kind_is_said_for_a_whole_number_domain_s_own_value_in_one_choice()
    {
        Assert.Equal(new WholeKind(typeof(int), Whole.SignBit, Whole.SignBit + int.MaxValue, Whole.SignBit), KindOf(Integers().AtLeast(0)));
        Assert.Equal(typeof(Int128), KindOf(Integers<Int128>().AtLeast(0).AtMost(long.MaxValue))?.Type);
        // A 128-bit number past 64 bits of range takes two choices, a character drawn as a number
        // is a character, and an address's parts, a byte string's bytes, a decimal's digits, a
        // numeral's number and a big integer are each another value's.
        Assert.Null(KindsOf(Integers<Int128>()));
        Assert.Null(KindsOf(Integers<char>()));
        Assert.Null(KindsOf(Internet.IpAddresses()));
        Assert.Null(KindsOf(Bytes().OfSize(4)));
        Assert.Null(KindsOf(Decimals().AtLeast(0).AtMost(10).Places(1)));
        Assert.Null(KindsOf(Numerals()));
        Assert.Null(KindsOf(BigIntegers().AtLeast(0).AtMost(10)));
        // Each element of a list of numbers is the domain's own.
        Assert.Equal(3, KindsOf(Lists(Integers()).OfSize(3))?.Length);
    }
}
