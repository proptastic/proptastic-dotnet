using System;
using System.Globalization;
using System.Linq;
using Proptastic.Choices;
using Proptastic.Tests.Isolation;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Domains.Calendar;

/// <summary>
/// <c>Offsets()</c>, held to what Java's edition draws from the same choices, as Rust's tests are,
/// within the ±14:00 a <see cref="DateTimeOffset"/> takes (N2).
/// </summary>
public class OffsetsTests
{
    private static (TimeSpan Offset, string Choices) Replayed(string choices)
    {
        var source = Source.Replay([.. choices.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(choice => new Choice(ulong.Parse(choice, CultureInfo.InvariantCulture), ulong.MaxValue))]);
        var offset = source.Draw(Offsets());
        return (offset, source.Choices.Text);
    }

    /// <summary>An offset as <c>java.time</c> writes it, <c>Z</c>, <c>+05:30</c>.</summary>
    private static string Written(TimeSpan offset) =>
        offset == TimeSpan.Zero ? "Z" : (offset < TimeSpan.Zero ? "-" : "+") + offset.Duration().ToString(@"hh\:mm", CultureInfo.InvariantCulture);

    [Fact]
    public void An_offset_draws_from_its_choices_as_javas_edition_does()
    {
        (string Choices, string Wanted)[] goldens =
        [
            ("", "Z"), ("0 1", "+00:01"), ("0 2", "-00:01"), ("0 1080", "-09:00"), ("0 1680", "-14:00"), ("1 0", "Z"), ("1 1", "-03:30"),
            ("1 2", "+05:30"), ("1 7", "+14:00"), ($"0 {ulong.MaxValue}", "-14:00"),
        ];
        Assert.All(goldens, golden => Assert.Equal(golden.Wanted, Written(Replayed(golden.Choices).Offset)));
        Assert.Equal("0/0 0/1680", Replayed("").Choices);
    }

    [Fact]
    public void An_offsets_plain_choices_are_its_minutes_from_utc()
    {
        Assert.Equal([0UL, 659], Offsets().PlainChoices(new TimeSpan(5, 30, 0)));
        Assert.Equal([0UL, 2], Offsets().PlainChoices(TimeSpan.FromMinutes(-1)));
        Assert.Null(Offsets().PlainChoices(TimeSpan.FromSeconds(30)));
        Assert.Null(Offsets().PlainChoices(TimeSpan.FromHours(15)));
        var source = Source.Replay([new(1, 1), new(2, 7)]);
        source.Draw(Offsets());
        Assert.Equal("0/0 659/1680", new ChoiceSequence(source.Typed.Plain!).Text);
    }

    [Fact]
    public void Each_is_whole_minutes_a_date_time_offset_takes_and_an_edge_about_one_try_in_five()
    {
        var drawn = Enumerable.Range(0, 40_000).Select(draw => Source.Random(0x5eed + (ulong)draw).Draw(Offsets())).ToList();
        Assert.All(drawn, offset => Assert.True(offset.Ticks % TimeSpan.TicksPerMinute == 0 && offset.Duration() <= TimeSpan.FromHours(14)));
        var edges = Proptastic.Offsets.EdgeOffsets.ToHashSet();
        Assert.InRange(100.0 * drawn.Count(edges.Contains) / drawn.Count, 19.0, 21.0);
        Assert.Contains(TimeSpan.FromHours(-14), drawn);
        Assert.All(drawn, offset => _ = new DateTimeOffset(2001, 1, 1, 0, 0, 0, offset));
    }

    [Fact]
    public void A_failure_shrinks_toward_utc()
    {
        using var own = OwnFoldersAttribute.Fresh();
        var failure = Assert.Throws<PropertyFailedException>(() =>
            ForAll(Offsets()).Seed(0x5eed).Check(offset => Assert.True(offset < TimeSpan.FromHours(5)))).Message;
        Assert.Contains("offset = PT5H\n", failure, StringComparison.Ordinal);
        Assert.Contains(".Example(TimeSpan.FromSeconds(18000))", failure, StringComparison.Ordinal);
    }
}
