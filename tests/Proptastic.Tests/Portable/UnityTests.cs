using System;
using System.Collections.Generic;
using System.Linq;
using Proptastic.Choices;
using Proptastic.Modelling;
using Proptastic.Report;
using Proptastic.Stateful;
using Proptastic.Tests.Isolation;
using Xunit;
using static Proptastic.Properties;
using Proptastic.Tests.Builds;

namespace Proptastic.Tests.Portable;

/// <summary>
/// What the library's .NET Standard 2.1 build, Unity's, does its own way: Dates() and Times() as
/// DateTime and TimeSpan, and a type Integers can't draw refused when the property runs. Each is a
/// registered difference; every other test holds this build to what .NET 10's does.
/// </summary>
public class UnityTests
{
    public record Booking(DateTime Day, TimeSpan Opens, TimeSpan Lasts);

    private static readonly Domain<Booking> Bookings = Any<Booking>()
        .With(booking => booking.Day, Dates())
        .With(booking => booking.Opens, Times())
        .With(booking => booking.Lasts, Durations());

    private static List<T> Drawn<T>(Domain<T> domain) =>
        [.. Enumerable.Range(0, 200).Select(draw => Source.Random(0x5eed + (ulong)draw).Draw(domain))];

    private static string Failure<T>(Domain<T> domain, Action<T> check)
    {
        using var own = OwnFoldersAttribute.Fresh();
        return Assert.Throws<PropertyFailedException>(() => ForAll(domain).Seed(0x5eed).Check(check)).Message;
    }

    [Fact]
    public void Dates_draws_a_date_time_at_midnight_and_times_a_time_of_day()
    {
        Assert.All(Drawn(Dates()), day => Assert.Equal(TimeSpan.Zero, day.TimeOfDay));
        Assert.All(Drawn(Times()), time => Assert.InRange(time, TimeSpan.Zero, TimeSpan.FromDays(1) - TimeSpan.FromTicks(1)));
    }

    [Fact]
    public void By_type_a_date_time_and_a_time_span_are_still_date_times_and_durations()
    {
        Assert.Equal(Drawn(DateTimes()), Drawn(Any<DateTime>()));
        Assert.Equal(Drawn(Durations()), Drawn(Any<TimeSpan>()));
        Assert.NotEqual(Drawn(Dates()), Drawn(Any<DateTime>()));
    }

    [Fact]
    public void A_date_and_a_time_take_the_choices_net_10s_take()
    {
        Assert.Equal([0UL, 1], Dates().PlainChoices(new DateTime(2001, 1, 2)));
        Assert.Equal([0UL, 43_200, 0], Times().PlainChoices(TimeSpan.FromHours(12)));
        var source = Source.Replay([new(1, 1), new(5, 11)]);
        source.Draw(Times());
        Assert.Equal("0/0 43200/86399 0/1", new ChoiceSequence(source.Typed.Plain!).Text);
        var last = Source.Replay([new(1, 1), new(11, 11)]);
        Assert.Equal(TimeSpan.FromDays(1) - TimeSpan.FromTicks(1), last.Draw(Times()));
        Assert.Equal("0/0 86399/86399 1/1 999999900/999999999", new ChoiceSequence(last.Typed.Plain!).Text);
    }

    [Fact]
    public void A_model_reads_a_date_as_a_date_time_and_a_time_as_a_duration()
    {
        Assert.Equal("\"2024-02-29T00:00:00.0000000\"", Written.Of(new DateTime(2024, 2, 29)).Line);
        Assert.Equal("\"PT12H30M\"", Written.Of(new TimeSpan(12, 30, 0)).Line);
    }

    [Fact]
    public void A_time_prints_as_a_duration_beside_one_and_a_date_as_a_date_time()
    {
        var failure = Failure(Bookings, booking => Assert.False(booking.Opens >= TimeSpan.FromHours(12) && booking.Lasts >= TimeSpan.FromHours(1)));
        Assert.Contains("    booking = Booking { Day = _, Opens = PT12H, Lasts = PT1H }\n", failure, StringComparison.Ordinal);
        Assert.Contains(
            "        new DateTime(2001, 1, 1, 0, 0, 0),\n        TimeSpan.FromSeconds(43200),\n        TimeSpan.FromSeconds(3600)\n",
            failure,
            StringComparison.Ordinal);
    }

    [Fact]
    public void A_list_of_dates_prints_each_as_a_date_time()
    {
        var failure = Failure(Lists(Dates()), days => Assert.DoesNotContain(days, day => day.Year < 2002));
        Assert.Contains("shrunk counterexample: days = [2001-01-01T00:00]\n", failure, StringComparison.Ordinal);
        Assert.Contains("pin it: .Example(new List<DateTime> { new DateTime(2001, 1, 1, 0, 0, 0) })", failure, StringComparison.Ordinal);
    }

    [Fact]
    public void A_pinned_leap_day_replays_its_choices_and_prints_as_the_drawn_one()
    {
        var leapDay = new DateTime(2024, 2, 29);
        Assert.Equal(leapDay, Source.Replay([.. Dates().PlainChoices(leapDay)!.Select(choice => new Choice(choice, ulong.MaxValue))]).Draw(Dates()));
        var drawn = Failure(Dates().AtLeast(leapDay).AtMost(leapDay), day => Assert.NotEqual(leapDay, day));
        using var own = OwnFoldersAttribute.Fresh();
        var pinned = Assert.Throws<PropertyFailedException>(() =>
            ForAll(Dates()).Example(leapDay).Seed(0x5eed).Check(day => Assert.NotEqual(leapDay, day))).Message;
        Assert.Contains("shrunk counterexample: day = 2024-02-29T00:00\n", drawn, StringComparison.Ordinal);
        Assert.Contains("pin it: .Example(new DateTime(2024, 2, 29, 0, 0, 0))", drawn, StringComparison.Ordinal);
        Assert.EndsWith("  counterexample: day = 2024-02-29T00:00", pinned, StringComparison.Ordinal);
    }

    [Fact]
    public void A_type_integers_cant_draw_is_refused_naming_it()
    {
        Assert.Equal(
            "proptastic: Integers<DateTime>() can't draw a DateTime: it takes sbyte, byte, short, ushort, int, uint, long, ulong, nint and nuint.",
            Refused(Integers<DateTime>()));
        Assert.Equal(
            "proptastic: Integers<Guid>() can't draw a Guid: it takes sbyte, byte, short, ushort, int, uint, long, ulong, nint and nuint.",
            Refused(Integers<Guid>()));
        Assert.Equal(
            "proptastic: Integers<double>() can't draw a double: it takes sbyte, byte, short, ushort, int, uint, long, ulong, nint and nuint.",
            Refused(Integers<double>()));
    }

    [Fact]
    public void Steps_on_threads_say_what_to_do_where_the_tests_have_no_switch_points()
    {
        Assert.Equal(
            "proptastic: steps on threads need the editor: run Game.Tests in EditMode or PlayMode there. A player's code never has switch points added.",
            Rewriting.InUnity("Game.Tests", editor: false, rewritten: false));
        Assert.Equal(
            "proptastic: steps on threads need switch points in the code Game.Tests tests, and the editor hasn't added them yet: "
                + "let it compile again, which it starts on its own, then run Game.Tests again. If this comes back, define PROPTASTIC_SWITCH_POINTS for that code.",
            Rewriting.InUnity("Game.Tests", editor: true, rewritten: true));
        Assert.Equal(
            "proptastic: steps on threads need switch points, which the io.proptastic package adds as the editor compiles Game.Tests, "
                + "and it didn't: read the Console for its post-processor's error, then let the editor compile again.",
            Rewriting.InUnity("Game.Tests", editor: true, rewritten: false));
    }


    [Fact]
    public void A_lone_surrogate_is_pinned_as_a_string_made_as_it_runs()
    {
        // made as the test runs: a string literal, or an attribute's, loses a lone surrogate in
        // IL2CPP, and the compiler folds a constant char joined to a literal into the literal
        var (high, low) = (new string((char)0xD800, 1), new string((char)0xDC00, 1));
        Assert.Equal("new string(new[] { (char)0xD800 })", Escaping.Pinned(high));
        Assert.Equal("\"a\" + new string(new[] { (char)0xD800 }) + \"b\"", Escaping.Pinned("a" + high + "b"));
        Assert.Equal("\"a\" + new string(new[] { (char)0xDC00 })", Escaping.Pinned("a" + low));
        Assert.Equal("new string(new[] { (char)0xDC00, (char)0xD800 }) + \"\\n\"", Escaping.Pinned(low + high + "\n"));
        Assert.Equal("\"a😀\\u202e\"", Escaping.Pinned("a😀\u202e"));
        Assert.Equal("\"\"", Escaping.Pinned(""));
    }

    [Fact]
    public void A_lone_surrogates_pin_replays_it()
    {
        var lone = "a" + new string((char)0xD800, 1) + "b";
        var drawn = Failure(Elements(lone), text => Assert.DoesNotContain((char)0xD800, text));
        using var own = OwnFoldersAttribute.Fresh();
        var pinned = Assert.Throws<PropertyFailedException>(() =>
            ForAll(Strings()).Example("a" + new string(new[] { (char)0xD800 }) + "b").Seed(0x5eed).Check(text => Assert.DoesNotContain((char)0xD800, text))).Message;
        Assert.Contains("shrunk counterexample: text = \"a\\ud800b\"\n", drawn, StringComparison.Ordinal);
        Assert.Contains("pin it: .Example(\"a\" + new string(new[] { (char)0xD800 }) + \"b\")", drawn, StringComparison.Ordinal);
        Assert.EndsWith("  counterexample: text = \"a\\ud800b\"", pinned, StringComparison.Ordinal);
    }

    private static string Refused<T>(Domain<T> domain)
    {
        using var own = OwnFoldersAttribute.Fresh();
        return Assert.ThrowsAny<Exception>(() => ForAll(domain).Check(_ => { })).Message;
    }
}
