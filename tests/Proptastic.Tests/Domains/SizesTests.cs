using System.Collections.Generic;
using System.Linq;
using Proptastic.Choices;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Domains;

/// <summary>The sizes a try's sized values came out at, as a source hears them from its domains (decision 100).</summary>
public class SizesTests
{
    private static List<SizeDrawn> Drawn(string choices, params Domain<object>[] draws)
    {
        var source = Proptastic.Source.Replay(ChoiceSequence.Parse(choices).Choices);
        source.Sizes = [];
        foreach (var domain in draws)
        {
            source.Draw(domain, Label.Draw);
        }
        return source.Sizes;
    }

    [Fact]
    public void A_draw_says_its_own_size_and_those_inside_it_by_kind()
    {
        for (ulong seed = 1; seed <= 50; seed++)
        {
            var source = Proptastic.Source.Random(seed);
            source.Sizes = [];
            var list = source.Draw(Lists(Strings()), Label.Draw);
            var text = source.Draw(Strings(), Label.Draw);
            List<SizeDrawn> expected =
            [
                .. list.Select(each => new SizeDrawn(0, false, Label.String, each.EnumerateRunes().Count())),
                new SizeDrawn(0, true, Label.List, list.Count),
                new SizeDrawn(1, true, Label.String, text.EnumerateRunes().Count()),
            ];
            Assert.Equal(expected, source.Sizes);
        }
    }

    [Fact]
    public void Sets_and_maps_say_their_sizes()
    {
        var sizes = Drawn(
            "1/1 5/9 0/1 1/1 3/9 4/9 0/1",
            Sets(Integers().AtLeast(0).AtMost(9)).Map(set => (object)set),
            Maps(Integers().AtLeast(0).AtMost(9), Integers().AtLeast(0).AtMost(9)).Map(map => (object)map));
        Assert.Equal([new SizeDrawn(0, true, Label.Set, 1), new SizeDrawn(1, true, Label.Map, 1)], sizes);
    }

    [Fact]
    public void A_source_not_counting_hears_nothing()
    {
        var source = Proptastic.Source.Replay(ChoiceSequence.Parse("1/1 0/1").Choices);
        source.Draw(Lists(Integers()), Label.Draw);
        Assert.Null(source.Sizes);
    }
}
