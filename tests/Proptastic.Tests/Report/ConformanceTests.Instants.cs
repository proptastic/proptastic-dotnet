using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Proptastic.Choices;
using Xunit;
using static Proptastic.Properties;
using static Proptastic.Tests.Contract.Contract;

namespace Proptastic.Tests.Report;

/// <summary>
/// How far an instant shrinks across midnight (decision 227): the contract's
/// <c>shrinks.instants</c>, which every edition's shrink comes to run for run.
/// </summary>
public partial class ConformanceTests
{
    /// <summary>2038-01-19T03:14:08Z, the first second past what a signed 32-bit number of them since 1970 holds.</summary>
    private static readonly DateTimeOffset Past = DateTimeOffset.FromUnixTimeSeconds(int.MaxValue + 1L);

    /// <summary>1901-12-13T20:45:52Z, the first it holds.</summary>
    private static readonly DateTimeOffset First = DateTimeOffset.FromUnixTimeSeconds(int.MinValue);

    /// <summary>The instant <paramref name="at"/> says, as <c>2030-01-01T00:00:00Z</c>.</summary>
    private static DateTimeOffset Utc(string at) => DateTimeOffset.Parse(at, CultureInfo.InvariantCulture);

    /// <summary>Each of the contract's instants shrinks, by its name.</summary>
    private static readonly Dictionary<string, Func<IReadOnlyList<Choice>, Shrunk>> InstantsByName = new()
    {
        ["one side"] = start => ShrunkFrom(start, OnSeconds(), Late),
        ["either side"] = start => ShrunkFrom(start, OnSeconds(), at => Late(at) || at < First),
        ["past the shorter side"] = start => ShrunkFrom(start, OnSeconds().AtLeast(Utc("2030-01-01T00:00:00Z")), Late),
        ["any time"] = start => ShrunkFrom(start, Instants(), Late),
        ["a bound's own day"] = start => ShrunkFrom(start, OnSeconds().AtMost(Utc("2038-01-20T00:00:00Z")), Late),
        ["two instants"] = start =>
            ShrunkFrom(start, Domain(OnSeconds(), OnSeconds(), (one, two) => (one, two)), both => Late(both.one) && Late(both.two)),
        ["the anchor's own day"] = start => ShrunkFrom(start, OnSeconds(), at => at >= Utc("2001-01-01T23:59:59Z")),
        ["before 2001"] = start => ShrunkFrom(start, OnSeconds(), at => at < First),
    };

    private static Instants OnSeconds() => Instants().Every(TimeSpan.FromSeconds(1));

    private static bool Late(DateTimeOffset at) => at >= Past;

    [Fact]
    public void An_instants_shrink_is_every_editions_shrink()
    {
        var names = new HashSet<string>();
        foreach (var each in Section("shrinks", "instants", "shrinks").AsArray())
        {
            var name = (string)each!["name"]!;
            names.Add(name);
            var ended = InstantsByName[name](ChoiceSequence.Parse((string)each["from"]!).Choices);
            Assert.Equal(
                (name, (string)each["found"]!, (int)each["runs"]!, (int)each["steps"]!),
                (name, new ChoiceSequence(ended.Choices.Choices).Text, ended.Runs, ended.Steps));
        }
        Assert.Equal(InstantsByName.Keys.Order(), names.Order());
    }

    /// <summary>An edge's member says nothing of the day before, and a run that keeps no spans keeps no days.</summary>
    [Fact]
    public void Only_a_day_drawn_from_its_place_is_said()
    {
        static IReadOnlyList<int> Days(Source source)
        {
            source.Draw(Instants());
            return source.Typed.Days;
        }
        Assert.Equal([1], Days(Source.Spanned(ChoiceSequence.Parse("0/0 5/73413 7/86399 0/1").Choices)));
        Assert.Empty(Days(Source.Spanned(ChoiceSequence.Parse("1/1 0/6 0/1 7/86399 0/1").Choices)));
        Assert.Empty(Days(Source.Replay(ChoiceSequence.Parse("0/0 5/73413 7/86399 0/1").Choices)));
    }

    /// <summary>What a property's shrink takes <paramref name="start"/>, which fails, to.</summary>
    private static Shrunk ShrunkFrom<T>(IReadOnlyList<Choice> start, Domain<T> domain, Func<T, bool> fails)
    {
        Ran Run(Source source) =>
            fails(source.Draw(domain, Label.Draw)) ? Ran.Failing(source.Typed) : Ran.Passing(source.Typed);
        var first = Run(Source.Spanned(start));
        Assert.True(first.Failed);
        return Shrinker.ShrinkRelated(first.Drawn!, candidate => Run(Source.Spanned(candidate)));
    }
}
