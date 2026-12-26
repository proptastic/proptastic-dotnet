using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using Proptastic.Tests.Isolation;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Domains;

/// <summary>Decision 84's <c>Any&lt;T&gt;()</c> and <c>With</c>: Java's by-type, override and recursive tests, ported.</summary>
public class AnyTests
{
    public enum Side
    {
        Buy,
        Sell,
    }

    public record Trade(string Sku, int Quantity, Side Side);

    public record Line(string Sku, int Quantity);

    public record Order(List<Line> Lines, Line? Gift);

    public record Packet(sbyte Flags, short Port, char Code, Rune Letter, float Ratio, byte[] Body, ulong Id);

    public record struct Point(int X, int Y);

    public record Booking(DateOnly Day, TimeOnly At, DateTime Local, DateTimeOffset Booked, TimeSpan Hold, decimal Price, Guid Id);

    public record Tagged(string? Note, int? Count, HashSet<string> Tags, Dictionary<string, int> Counts, IReadOnlyList<Point> Path);

    public record Node(int Value, List<Node> Children);

    public record Chain(int Value, Chain? Next);

    public record Tree(int Value, Tree? Left, Tree? Right);

    public record Grove(Stand? Stand);

    public record Shelf(List<int> Books, int? Label, Shelf? Next);

    public record Stand(List<Grove> Groves);

    public record Hour(Minute? First, Minute? Second);

    public record Minute(Second? Next);

    public record Second(Hour? Next);

    public record Folder(Files? Files);

    public record Files(Folder? Folder);

    public abstract record Plot;

    public record Wood(Forest Forest) : Plot;

    public record Copse(Forest Forest) : Plot;

    public record Forest(List<Forest> Trees);

    public record Cycle(int Value, Cycle Next);

    public record Positive(int Amount)
    {
        public int Amount { get; } = Amount > 0 ? Amount : throw new ArgumentOutOfRangeException(nameof(Amount));
    }

    public abstract record Bid(string Sku);

    public record Market(string Sku, int Quantity) : Bid(Sku);

    public record Limit(string Sku, int Quantity, int Most) : Bid(Sku);

    public abstract record Unbuilt;

    public record Saved
    {
        public required string Name { get; init; }

        public required int Level { get; set; }

        public string Note { get; init; } = "";
    }

    public record Loaded(string Name)
    {
        public required int Level { get; init; }
    }

    public record struct Spot
    {
        public required int X { get; init; }

        public required int Y { get; init; }
    }

    public abstract record Expr;

    public record Number(int Value) : Expr;

    public record Sum(Expr Left, Expr Right) : Expr;

    public abstract record Endless;

    public record Again(Endless Next) : Endless;

    public sealed class Plain(int value)
    {
        public int Value => value;
    }

    private static List<T> Drawn<T>(Domain<T> domain, int tries = 2_000) =>
        [.. Enumerable.Range(0, tries).Select(draw => Source.Random(0x5eed + (ulong)draw).Draw(domain))];

    private static string Failure<T>(Domain<T> domain)
    {
        using var own = OwnFoldersAttribute.Fresh();
        return Assert.Throws<PropertyFailedException>(() => ForAll(domain).Check(_ => Assert.Fail("no"))).Message;
    }

    private static string Failure<T>(Domain<T> domain, Func<T, bool> holds)
    {
        using var own = OwnFoldersAttribute.Fresh();
        return Assert.Throws<PropertyFailedException>(() => ForAll(domain).Check(value => Assert.True(holds(value)))).Message;
    }

    private static string Failure<T>(Domain<T> domain, ulong seed, Func<T, bool> holds)
    {
        using var own = OwnFoldersAttribute.Fresh();
        return Assert.Throws<PropertyFailedException>(() => ForAll(domain).Seed(seed).Check(value => Assert.True(holds(value)))).Message;
    }

    private static List<T> Checked<T>(Property<T> property)
    {
        using var own = OwnFoldersAttribute.Fresh();
        var seen = new List<T>();
        property.Tries(2).Check(seen.Add);
        return [.. seen.Take(2)];
    }

    private static string Refusal<T>(Domain<T> domain)
    {
        using var own = OwnFoldersAttribute.Fresh();
        return Assert.ThrowsAny<Exception>(() => ForAll(domain).Check(_ => { })).Message;
    }

    private static int Depth(Tree? tree) => tree is null ? 0 : 1 + Math.Max(Depth(tree.Left), Depth(tree.Right));

    private static int Depth(Grove grove) => 1 + (grove.Stand?.Groves.Select(Depth).DefaultIfEmpty(0).Max() ?? 0);

    private static int Row(Hour? hour) => hour is null ? 0 : 1 + Math.Max(Row(hour.First), Row(hour.Second));

    private static int Row(Minute? minute) => minute is null ? 0 : 1 + Row(minute.Next);

    private static int Row(Second? second) => second is null ? 0 : 1 + Row(second.Next);

    private static int Row(Folder? folder) => folder is null ? 0 : 1 + Row(folder.Files);

    private static int Row(Files? files) => files is null ? 0 : 1 + Row(files.Folder);

    private static int Depth(Node node) => 1 + node.Children.Select(Depth).DefaultIfEmpty(0).Max();

    [Fact]
    public void A_record_draws_each_property_from_its_types_word()
    {
        var trades = Drawn(Any<Trade>());
        Assert.Contains(trades, trade => trade.Side == Side.Sell);
        Assert.Contains(trades, trade => trade.Quantity == int.MinValue);
        Assert.Contains(trades, trade => trade.Sku.Length > 0);
        var failure = Failure(Any<Trade>());
        Assert.Contains("counterexample: Trade { Sku = \"\", Quantity = 0, Side = Buy }\n", failure, StringComparison.Ordinal);
        Assert.Contains("pin it: .Example(new Trade(\"\", 0, Side.Buy))", failure, StringComparison.Ordinal);
    }

    [Trait(Needs.Trait, Needs.NetTypes)]
    [Fact]
    public void Every_scalar_is_drawn()
    {
        var packets = Drawn(Any<Packet>());
        Assert.Contains(packets, packet => packet.Flags == sbyte.MinValue);
        Assert.Contains(packets, packet => packet.Port == short.MaxValue);
        Assert.DoesNotContain(packets, packet => char.IsSurrogate(packet.Code));
        Assert.Contains(packets, packet => !packet.Letter.IsBmp);
        Assert.Contains(packets, packet => packet.Body.Length > 0);
        var failure = Failure(Any<Packet>());
        Assert.Contains("Packet { Flags = 0, Port = 0, Code = 'a', Letter = 'a', Ratio = 0.0, Body = [], Id = 0 }\n", failure, StringComparison.Ordinal);
        Assert.Contains(".Example(new Packet((sbyte)0, (short)0, 'a', new Rune('a'), 0.0f, [], 0UL))", failure, StringComparison.Ordinal);
    }

    [Trait(Needs.Trait, Needs.NetTypes)]
    [Fact]
    public void A_char_and_a_rune_draw_as_strings_draw_a_character()
    {
        Assert.Equal('a', Source.Replay([]).Draw(Any<char>()));
        Assert.Equal(new Rune('a'), Source.Replay([]).Draw(Any<Rune>()));
        var units = Drawn(Any<char>());
        Assert.DoesNotContain(units, char.IsSurrogate);
        Assert.Contains(units, char.IsAsciiLetter);
        Assert.Contains(units, unit => unit > 0x7F);
    }

    [Fact]
    public void Nullable_types_and_collections_draw_from_their_element_types()
    {
        var tagged = Drawn(Any<Tagged>());
        Assert.Contains(tagged, each => each.Note is null);
        Assert.Contains(tagged, each => each.Note is { Length: > 0 });
        Assert.Contains(tagged, each => each.Count is null);
        Assert.Contains(tagged, each => each.Count is not null);
        Assert.Contains(tagged, each => each.Tags.Count > 1);
        Assert.Contains(tagged, each => each.Counts.Count > 1);
        Assert.Contains(tagged, each => each.Path.Count > 1 && each.Path[0] != default);
    }

    // C# warns of a nullable key, CS8714, but a project may not treat it as an error, and F# doesn't
    // check it: the dictionary is made all the same, so is drawn, its keys never null.
#pragma warning disable CS8714
    [Fact]
    public void A_dictionary_of_nullable_keys_draws_each_key_present()
    {
        var maps = Drawn(Any<Dictionary<int?, string>>(), 200);
        Assert.Contains(maps, map => map.Count > 1);
        Assert.All(maps, map => Assert.DoesNotContain(null, map.Keys));
    }
#pragma warning restore CS8714

    [Fact]
    public void An_enum_draws_its_values_the_first_the_simplest()
    {
        Assert.Equal(Side.Buy, Source.Replay([]).Draw(Any<Side>()));
        Assert.Equal([Side.Buy, Side.Sell], Drawn(Any<Side>(), 200).Distinct().Order());
    }

    [Fact]
    public void A_property_is_drawn_from_its_own_domain()
    {
        var trades = Drawn(Any<Trade>().With(trade => trade.Quantity, Integers().AtLeast(1).AtMost(5)));
        Assert.All(trades, trade => Assert.InRange(trade.Quantity, 1, 5));
    }

    [Fact]
    public void An_override_reaches_its_record_wherever_it_is_drawn()
    {
        var orders = Drawn(Any<Order>().With((Line line) => line.Quantity, Integers().AtLeast(1).AtMost(5)));
        Assert.All(orders.SelectMany(order => order.Lines.Append(order.Gift).OfType<Line>()), line => Assert.InRange(line.Quantity, 1, 5));
        Assert.Contains(orders, order => order.Lines.Count > 0);
    }

    [Fact]
    public void A_property_is_named_by_reading_it_and_must_be_drawn()
    {
        Assert.Equal(
            "proptastic: With() names a record's property, such as trade => trade.Quantity, but was given trade => (trade.Quantity + 1)",
            Refusal(Any<Trade>().With(trade => trade.Quantity + 1, Integers())));
        Assert.Equal(
            "proptastic: Line.Quantity is never drawn: Trade doesn't hold one",
            Refusal(Any<Trade>().With((Line line) => line.Quantity, Integers())));
    }

    [Fact]
    public void A_recursive_record_ends_and_shrinks_to_a_leaf()
    {
        var nodes = Drawn(Any<Node>());
        Assert.Contains(nodes, node => Depth(node) >= 3);
        Assert.All(nodes, node => Assert.InRange(Depth(node), 1, 12));
        var failure = Failure(Any<Node>());
        Assert.Contains("counterexample: Node { Value = 0, Children = [] }\n", failure, StringComparison.Ordinal);
        Assert.Contains("pin it: .Example(new Node(0, []))", failure, StringComparison.Ordinal);
        Assert.Empty(Source.Replay([]).Draw(Any<Node>()).Children);
        Assert.Contains(Drawn(Any<Chain>()), chain => chain.Next?.Next is not null);
    }

    [Fact]
    public void A_record_that_may_hold_itself_twice_ends_past_four_levels()
    {
        // two children, each there three times in four, would grow without end two times in three
        var trees = Drawn(Any<Tree>());
        Assert.Contains(trees, tree => Depth(tree) == ByType.Deep + 1);
        Assert.All(trees, tree => Assert.InRange(Depth(tree), 1, ByType.Deep + 1));
        Assert.Contains("counterexample: Tree { Value = 0, Left = null, Right = null }\n", Failure(Any<Tree>()), StringComparison.Ordinal);
    }

    [Fact]
    public void A_nullable_member_that_reaches_its_record_through_another_ends_past_four_levels()
    {
        // a grove's stand holds groves again: past four levels a grove holds no stand, as in Rust and Swift
        var groves = Drawn(Any<Grove>());
        Assert.Contains(groves, grove => Depth(grove) >= 3);
        Assert.All(groves, grove => Assert.InRange(Depth(grove), 1, ByType.Deep + 1));
    }

    [Fact]
    public void Coming_back_into_any_type_of_a_ring_is_a_level_deeper()
    {
        // an hour, a minute and a second, then each again a level deeper: past four, an hour holds no minute, as in Rust and Swift
        Assert.Equal(7, Drawn(Any<Hour>(), 4_000).Max(Row));
    }

    [Fact]
    public void Two_types_that_hold_each_other_end_six_deep()
    {
        // a folder and its files, then each again a level deeper: past four, files hold no folder, as in Rust
        Assert.Equal(6, Drawn(Any<Folder>(), 4_000).Max(Row));
    }

    [Fact]
    public void What_doesnt_reach_the_type_again_is_drawn_as_ever_past_four_levels()
    {
        // only the shelf past four levels holds no next: its books and label are drawn as the first's
        var fifths = Drawn(Any<Shelf>(), 4_000).Select(shelf => shelf.Next?.Next?.Next?.Next).OfType<Shelf>().ToList();
        Assert.All(fifths, fifth => Assert.Null(fifth.Next));
        Assert.InRange(fifths.Average(fifth => fifth.Books.Count), 5.5, 8.5);
        Assert.InRange(fifths.Count(fifth => fifth.Label is not null) / (double)fifths.Count, 0.65, 0.85);
    }

    [Fact]
    public void A_sum_type_whose_records_hold_a_type_that_holds_itself_ends_a_draw()
    {
        // a forest holds forests, not a plot, so a wood and a copse each end a plot's draw
        var plots = Drawn(Any<Plot>(), 200);
        Assert.Contains(plots, plot => plot is Wood);
        Assert.Contains(plots, plot => plot is Copse);
    }

    [Fact]
    public void A_record_that_holds_itself_with_no_way_to_stop_is_refused() =>
        Assert.Equal(
            "proptastic: Cycle.Next is a Cycle, which holds itself with no way to stop: make it nullable or a list",
            Refusal(Any<Cycle>()));

    [Fact]
    public void A_type_with_no_domain_is_refused_naming_it()
    {
        Assert.StartsWith("proptastic: no domain for Plain: a scalar, an enum, a record", Refusal(Any<Plain>()), StringComparison.Ordinal);
        Assert.StartsWith("proptastic: no domain for Domain<Int32>:", Refusal(Any<List<Domain<int>>>()), StringComparison.Ordinal);
    }

    [Fact]
    public void A_record_its_constructor_refuses_discards_the_try()
    {
        var sources = Enumerable.Range(0, 200).Select(draw => Source.Random(0x5eed + (ulong)draw)).ToList();
        var drawn = sources.Select(source => (Source: source, Positive: source.Draw(Any<Positive>()))).ToList();
        Assert.All(drawn.Where(each => each.Source.Rejected is null), each => Assert.True(each.Positive.Amount > 0));
        Assert.Contains(drawn, each => each.Source.Rejected is not null);
        Assert.Contains(drawn, each => each.Source.Rejected is null);
    }

    /// <summary>Each value <paramref name="domain"/> draws from the first tries' seeds, as <paramref name="word"/> draws from the same seeds.</summary>
    private static void DrawsAsItsWord<T>(Domain<T> domain, Domain<T> word) => Assert.Equal(Drawn(word, 200), Drawn(domain, 200));

    [Trait(Needs.Trait, Needs.NetTypes)]
    [Fact]
    public void Each_date_time_decimal_and_guid_type_draws_as_its_word()
    {
        DrawsAsItsWord(Any<decimal>(), Decimals());
        DrawsAsItsWord(Any<Guid>(), Uuids());
        DrawsAsItsWord(Any<BigInteger>(), BigIntegers());
        DrawsAsItsWord(Any<DateOnly>(), Dates());
        DrawsAsItsWord(Any<TimeOnly>(), Times());
        DrawsAsItsWord(Any<DateTime>(), DateTimes());
        DrawsAsItsWord(Any<DateTimeOffset>(), Instants());
        DrawsAsItsWord(Any<TimeSpan>(), Durations());
    }

    [Trait(Needs.Trait, Needs.NetTypes)]
    [Fact]
    public void A_record_of_them_draws_each_and_pins()
    {
        var bookings = Drawn(Any<Booking>());
        Assert.Contains(bookings, booking => booking.Day.Year < 2000);
        Assert.Contains(bookings, booking => booking.At != TimeOnly.MinValue);
        Assert.Contains(bookings, booking => booking.Booked.Offset == TimeSpan.Zero && booking.Booked.Year > 2001);
        Assert.Contains(bookings, booking => booking.Hold < TimeSpan.Zero);
        Assert.Contains(bookings, booking => booking.Price != 0m);
        Assert.Contains(bookings, booking => booking.Id == Guid.Empty);
        Assert.Contains(bookings, booking => booking.Id.Version == 4);
        var failure = Failure(Any<Booking>());
        Assert.Contains(
            """
                .Example(new Booking(
                    new DateOnly(2001, 1, 1),
                    new TimeOnly(0, 0),
                    new DateTime(2001, 1, 1, 0, 0, 0),
                    new DateTimeOffset(2001, 1, 1, 0, 0, 0, TimeSpan.Zero),
                    TimeSpan.Zero,
                    0m,
                    Guid.Parse("00000000-0000-4000-8000-000000000000")
                ))
            """,
            failure,
            StringComparison.Ordinal);
    }

    [Fact]
    public void With_reaches_a_date_and_gives_a_length_of_time_the_offsets()
    {
        var weekdays = Drawn(Any<Booking>().With(booking => booking.Day, Dates().Excluding(DayOfWeek.Saturday, DayOfWeek.Sunday)));
        Assert.DoesNotContain(weekdays, booking => booking.Day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday);
        var offsets = Drawn(Any<Booking>().With(booking => booking.Hold, Offsets()));
        Assert.All(offsets, booking => Assert.InRange(booking.Hold, TimeSpan.FromHours(-18), TimeSpan.FromHours(18)));
        Assert.All(offsets, booking => Assert.Equal(0, booking.Hold.Ticks % TimeSpan.TicksPerMinute));
    }

    [Fact]
    public void An_abstract_record_is_one_of_the_records_that_derive_from_it() =>
        Assert.Equal([typeof(Limit), typeof(Market)], Drawn(Any<Bid>(), 200).Select(bid => bid.GetType()).Distinct().OrderBy(type => type.Name));

    [Fact]
    public void Its_first_record_is_the_simplest() =>
        Assert.Contains("Market", Failure(Any<Bid>()), StringComparison.Ordinal);

    [Fact]
    public void A_record_draws_its_required_members_as_its_types_say_and_pins_them_in_an_initializer()
    {
        var saves = Drawn(Any<Saved>());
        Assert.Contains(saves, saved => saved.Name.Length > 0);
        Assert.Contains(saves, saved => saved.Level == int.MinValue);
        Assert.All(saves, saved => Assert.Equal("", saved.Note));
        var failure = Failure(Any<Saved>());
        Assert.Contains("counterexample: Saved { Name = \"\", Level = 0, Note = \"\" }\n", failure, StringComparison.Ordinal);
        Assert.Contains("pin it: .Example(new Saved { Name = \"\", Level = 0, Note = \"\" })", failure, StringComparison.Ordinal);
        Assert.Contains("pin it: .Example(new Loaded(\"\") { Level = 0 })", Failure(Any<Loaded>()), StringComparison.Ordinal);
        Assert.Contains(Drawn(Any<Spot>(), 200), spot => spot.X != 0 && spot.Y != 0);
        Assert.Contains(Drawn(Any<List<Loaded>>(), 200), loaded => loaded.Any(each => each.Level != 0));
    }

    [Fact]
    public void A_long_pin_breaks_its_initializer_over_lines_after_the_constructors_call()
    {
        var name = new string('a', 100);
        Assert.Contains(
            $$"""
              pin it:
                .Example(new Loaded("{{name}}") {
                    Level = 0,
                })
            """,
            Failure(Any<Loaded>().With(loaded => loaded.Name, Elements(name))),
            StringComparison.Ordinal);
    }

    [Fact]
    public void A_pinned_record_with_required_members_compiles_and_draws_first() =>
        Assert.Equal(
            [new Saved { Name = "", Level = 0, Note = "" }, new Saved { Name = "a", Level = 1, Note = "" }],
            Checked(ForAll(Any<Saved>()).Example(new Saved { Name = "", Level = 0, Note = "" }).Example(new Saved { Name = "a", Level = 1, Note = "" })));

    [Fact]
    public void A_required_member_shrinks_and_its_seed_draws_the_same_every_run()
    {
        // a seed of its own: about one seed in sixty first fails on the simplest input, Name "" and
        // Level 1, which shrinks to nothing smaller, so nothing is drawn afresh and Name is shown
        Assert.Contains(
            "shrunk counterexample: value = Saved { Name = _, Level = 1, Note = \"\" }\n                 pin it: .Example(new Saved { Name = \"\", Level = 1, Note = \"\" })",
            Failure(Any<Saved>(), 0x5eed, saved => saved.Level <= 0),
            StringComparison.Ordinal);
        Assert.Contains(
            "counterexample: value = Saved { Name = \"\", Level = 1, Note = \"\" }\n",
            Failure(Any<Saved>(), 0xa021ff08e5f87669, saved => saved.Level <= 0),
            StringComparison.Ordinal);
        Assert.Equal(Drawn(Any<Saved>(), 200), Drawn(Any<Saved>(), 200));
        Assert.Equal(Drawn(Any<RequiredSample.SlotSave>(), 200), Drawn(Any<RequiredSample.SlotSave>(), 200));
    }

    [Fact]
    public void With_gives_a_required_member_a_domain_of_its_own()
    {
        Assert.All(Drawn(Any<Saved>().With(saved => saved.Level, Integers().AtLeast(1)), 200), saved => Assert.True(saved.Level >= 1));
        Assert.All(Drawn(Any<Loaded>().With(loaded => loaded.Level, Elements(7)), 200), loaded => Assert.Equal(7, loaded.Level));
        Assert.All(Drawn(Any<RequiredSample.Save>().With(save => save.Hard, Elements(true)), 200), save => Assert.True(save.Hard));
    }

    [Fact]
    public void Required_members_marked_as_a_unity_project_marks_them_are_drawn_a_base_types_too()
    {
        var saves = Drawn(Any<RequiredSample.SlotSave>());
        Assert.Contains(saves, save => save.Name.Length > 0);
        Assert.Contains(saves, save => save.Level != 0);
        Assert.Contains(saves, save => save.Hard);
        Assert.Contains(saves, save => save.Slot != 0);
        var failure = Failure(Any<RequiredSample.SlotSave>());
        Assert.Contains("counterexample: SlotSave { Name = \"\", Level = 0, Hard = false, Slot = 0 }\n", failure, StringComparison.Ordinal);
        Assert.Contains("pin it: .Example(new SlotSave { Name = \"\", Level = 0, Hard = false, Slot = 0 })", failure, StringComparison.Ordinal);
        _ = ForAll(Any<RequiredSample.SlotSave>()).Example(new RequiredSample.SlotSave { Name = "", Level = 0, Hard = false, Slot = 0 });
    }

    [Fact]
    public void A_constructor_that_sets_the_required_members_is_a_constructor_as_any_other()
    {
        Assert.Contains(Drawn(Any<RequiredSample.Restored>()), restored => restored.Level != 0);
        Assert.Contains("pin it: .Example(new Restored(\"\", 0))", Failure(Any<RequiredSample.Restored>()), StringComparison.Ordinal);
        Assert.All(Drawn(Any<RequiredSample.Fresh>(), 50), fresh => Assert.Equal(new RequiredSample.Fresh(), fresh));
        Assert.StartsWith("proptastic: Fresh.Level is never drawn", Refusal(Any<RequiredSample.Fresh>().With(fresh => fresh.Level, Integers())), StringComparison.Ordinal);
    }

    [Fact]
    public void An_abstract_record_with_no_records_of_its_own_is_refused() =>
        Assert.StartsWith("proptastic: no domain for Unbuilt", Refusal(Any<Unbuilt>()), StringComparison.Ordinal);

    [Fact]
    public void A_sum_type_that_holds_itself_draws_its_records_and_every_draw_ends()
    {
        var drawn = Drawn(Any<Expr>(), 500);
        Assert.Contains(drawn, expr => expr is Sum);
        Assert.Contains(drawn, expr => expr is Number);
        Assert.InRange(drawn.Max(Depth), 1, ByType.Deep + 2);
    }

    [Fact]
    public void A_sum_type_that_holds_itself_shrinks_to_its_simplest_record()
    {
        var failure = Failure(Any<Expr>());
        Assert.Contains("Number", failure, StringComparison.Ordinal);
        Assert.DoesNotContain("Sum", failure, StringComparison.Ordinal);
    }

    [Fact]
    public void A_sum_type_whose_every_record_holds_it_is_refused() =>
        Assert.Equal(
            "proptastic: Endless has no record that ends a draw: each holds a Endless again, so give it one that doesn't",
            Refusal(Any<Endless>()));

    private static int Depth(Expr expr) => expr is Sum sum ? 1 + Math.Max(Depth(sum.Left), Depth(sum.Right)) : 1;
}
