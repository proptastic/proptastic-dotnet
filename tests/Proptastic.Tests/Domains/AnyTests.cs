using System;
using System.Collections.Generic;
using System.Linq;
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

    public record Tagged(string? Note, int? Count, HashSet<string> Tags, Dictionary<string, int> Counts, IReadOnlyList<Point> Path);

    public record Node(int Value, List<Node> Children);

    public record Chain(int Value, Chain? Next);

    public record Cycle(int Value, Cycle Next);

    public record Positive(int Amount)
    {
        public int Amount { get; } = Amount > 0 ? Amount : throw new ArgumentOutOfRangeException(nameof(Amount));
    }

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

    private static string Refusal<T>(Domain<T> domain)
    {
        using var own = OwnFoldersAttribute.Fresh();
        return Assert.ThrowsAny<Exception>(() => ForAll(domain).Check(_ => { })).Message;
    }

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
}
