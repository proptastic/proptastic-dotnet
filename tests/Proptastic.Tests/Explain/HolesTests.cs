using System.Linq;
using Proptastic.Choices;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Explain;

/// <summary>A replay with a part drawn afresh: the part's choices drawn anew, the replay going on after them.</summary>
public class HolesTests
{
    private static readonly Domain<System.Collections.Generic.List<int>> Numbers = Lists(Integers());

    /// <summary>The choices of <c>[5, 6]</c>, and the span of each element.</summary>
    private static (Choice[] Choices, Spans Spans) FiveSix()
    {
        ulong[] fiveSix = [1, 9, 1, 11, 0];
        var source = Source.Replay([.. fiveSix.Select(choice => new Choice(choice, ulong.MaxValue))]);
        var drawn = source.Draw(Numbers, Label.Draw);
        Assert.Equal([5, 6], drawn);
        var spanned = Source.Spanned(source.Choices.Choices);
        spanned.Draw(Numbers, Label.Draw);
        return ([.. source.Choices.Choices], spanned.Typed.Spans);
    }

    private static Hole Element(Spans spans, int place, ulong? seed)
    {
        var element = Enumerable.Range(0, spans.Count).Where(span => spans.LabelOf(span) == Label.Element).ElementAt(place);
        return new Hole(spans.From(element), spans.To(element), Label.Element, spans.Depth(element), seed);
    }

    [Fact]
    public void A_hole_with_no_seed_draws_the_parts_simplest_value_and_the_rest_as_they_were()
    {
        var (choices, spans) = FiveSix();
        Assert.Equal([0, 6], Source.Holed(choices, [Element(spans, 0, null)]).Draw(Numbers, Label.Draw));
        Assert.Equal([5, 0], Source.Holed(choices, [Element(spans, 1, null)]).Draw(Numbers, Label.Draw));
    }

    [Fact]
    public void A_hole_with_a_seed_draws_the_part_afresh_from_it()
    {
        var (choices, spans) = FiveSix();
        var fresh = Source.Holed(choices, [Element(spans, 0, 7)]).Draw(Numbers, Label.Draw);
        var again = Source.Holed(choices, [Element(spans, 0, 7)]).Draw(Numbers, Label.Draw);
        Assert.Equal(fresh, again);
        Assert.Equal(2, fresh.Count);
        Assert.Equal(6, fresh[1]);
    }

    [Fact]
    public void A_hole_matches_only_the_span_it_names()
    {
        var (choices, spans) = FiveSix();
        var elsewhere = Element(spans, 0, null) with { Label = Label.Field };
        Assert.Equal([5, 6], Source.Holed(choices, [elsewhere]).Draw(Numbers, Label.Draw));
    }
}
