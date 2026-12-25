using System;
using System.Collections.Generic;
using System.Linq;
using Proptastic.Choices;
using Proptastic.Report;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Domains;

/// <summary>Decision 163: <c>Strings().LoneSurrogates()</c>, half a surrogate pair alone, opt-in.</summary>
public class LoneSurrogatesTests
{
    private static string Replayed(Domain<string> domain, params ulong[] choices) =>
        Source.Replay([.. choices.Select(choice => new Choice(choice, ulong.MaxValue))]).Draw(domain);

    private static List<string> Sampled(Domain<string> domain, int count) =>
        [.. Enumerable.Range(0, count).Select(draw => Source.Random(0x5eed + (ulong)draw).Draw(domain))];

    private static bool HasLone(string text)
    {
        for (var at = 0; at < text.Length; at++)
        {
            if (char.IsHighSurrogate(text[at]) && at + 1 < text.Length && char.IsLowSurrogate(text[at + 1]))
            {
                at++;
            }
            else if (char.IsSurrogate(text[at]))
            {
                return true;
            }
        }
        return false;
    }

    [Fact]
    public void The_surrogates_come_after_every_scalar_in_order()
    {
        var lone = Strings().LoneSurrogates();
        Assert.Equal("\ud800", Replayed(lone, 1, StringOrder.Bound + 1, 0));
        Assert.Equal("\udfff", Replayed(lone, 1, StringOrder.Bound + 2048, 0));
        Assert.Equal(Replayed(Strings(), 1, StringOrder.Bound, 0), Replayed(lone, 1, StringOrder.Bound, 0));
        Assert.Equal("a", Replayed(lone, 1, 0, 0));
    }

    [Fact]
    public void Without_the_switch_the_order_and_every_choice_are_as_before()
    {
        Assert.Equal(Replayed(Strings(), 1, StringOrder.Bound, 0), Replayed(Strings(), 1, StringOrder.Bound + 1, 0));
        Assert.DoesNotContain(Sampled(Strings(), 3_000), HasLone);
    }

    [Fact]
    public void At_random_each_end_of_the_high_and_low_halves_turns_up()
    {
        var drawn = Sampled(Strings().LoneSurrogates(), 3_000);
        string[] ends = ["\ud800", "\udbff", "\udc00", "\udfff"];
        Assert.All(ends, end => Assert.Contains(drawn, text => text.Contains(end, StringComparison.Ordinal)));
        Assert.Contains(drawn, HasLone);
    }

    [Fact]
    public void A_lone_surrogate_counts_one_toward_a_strings_length_and_prints_escaped()
    {
        var drawn = Sampled(Strings().LoneSurrogates().OfLength(3), 500);
        Assert.All(drawn.Where(text => !text.Any(char.IsHighSurrogate)), text => Assert.Equal(3, text.Length));
        Assert.Equal("\"a\\ud800\"", Shown.Of("a\ud800").Flat);
    }

    [Fact]
    public void A_failure_on_one_shrinks_toward_a_and_prints_it_escaped()
    {
        var failure = Assert.Throws<PropertyFailedException>(() =>
            ForAll(Strings().LoneSurrogates()).Seed(0x5eed).Tries(1_000).Check(text => Assert.False(HasLone(text)))).Message;
        Assert.Contains("\\ud", failure, StringComparison.Ordinal);
#if PROPTASTIC_PORTABLE
        // a pin builds a lone surrogate as it runs, as IL2CPP keeps a string literal as UTF-8
        Assert.Contains(".Example(new string(new[] { (char)0xD", failure, StringComparison.Ordinal);
#else
        Assert.Contains(".Example(\"\\ud", failure, StringComparison.Ordinal);
#endif
    }
}
