using System.Collections.Generic;
using System.IO;
using System.Linq;
using Proptastic.Choices;
using Proptastic.Files;
using Proptastic.Random;
using Proptastic.Running;
using Proptastic.Search;
using Xunit;

namespace Proptastic.Tests.Search;

/// <summary>
/// A coverage-guided search's parts (decision 69): what it counts as new, what it tries next,
/// how it changes a kept input, and what it keeps for the next search (decisions 56 and 99).
/// </summary>
[Collection(nameof(OneMap))]
public class GuideTests
{
    private static Choice[] Of(params ulong[] values) => [.. values.Select(value => new Choice(value, 255))];

    [Fact]
    public void A_hit_count_falls_in_one_of_eight_buckets()
    {
        int[] hits = [1, 2, 3, 4, 7, 8, 15, 16, 31, 32, 127, 128, 255];
        Assert.Equal([0, 1, 2, 3, 3, 4, 4, 5, 5, 6, 6, 7, 7], hits.Select(Reached.Bucket));
    }

    [Fact]
    public void An_edge_reached_more_often_than_before_is_a_feature_but_no_new_edge()
    {
        var reached = new Reached(4);
        Probes.Clear();
        Probes.Hit(0);
        Assert.Equal(1, reached.Took());
        Probes.Clear();
        for (var hit = 0; hit < 5; hit++)
        {
            Probes.Hit(0);
        }
        Assert.Equal(1, reached.Took());
        Assert.Equal((1, 2, 1), (reached.Edges, reached.Features, reached.Branches));
        Probes.Clear();
        Probes.Hit(0);
        Assert.Equal(0, reached.Took());
        Probes.Clear();
    }

    [Fact]
    public void A_guide_replays_what_was_kept_then_draws_afresh_until_it_keeps_one()
    {
        var guide = new Guide(new Splittable(5), [Of(1, 2), Of(3)]);
        Assert.Equal(Of(1, 2), guide.Next());
        guide.Took(Of(1, 2), 0);
        Assert.Equal(Of(3), guide.Next());
        guide.Took(Of(3), 0);
        Assert.Null(guide.Next());
        guide.Took(Of(9), 0);
        Assert.Empty(guide.Kept);
    }

    [Fact]
    public void A_guide_keeps_an_input_that_reached_a_feature_and_changes_it_after()
    {
        var guide = new Guide(new Splittable(5), []);
        Assert.Null(guide.Next());
        guide.Took(Of(7, 8, 9), 3);
        Assert.Equal([Of(7, 8, 9)], guide.Kept);
        Assert.Equal([3], guide.FirstReached);
        var fresh = 0;
        for (var tried = 1; tried < 64; tried++)
        {
            var next = guide.Next();
            fresh += next is null ? 1 : 0;
            Assert.True(next is null || next.All(choice => choice.Bound == 255));
            guide.Took(Of(0), 0);
        }
        Assert.Equal(3, fresh);
    }

    [Fact]
    public void A_change_keeps_each_choice_within_its_bound_and_is_the_seeds()
    {
        Choice[] from = [new(5, 9), new(200, 255), new(0, 1), new(3, 3)];
        List<Choice[]> others = [from, [new(1, 1)], []];
        for (ulong seed = 0; seed < 300; seed++)
        {
            var changed = Mutations.Mutated(new Splittable(seed), from, others);
            Assert.All(changed, choice => Assert.True(choice.Value <= choice.Bound));
            Assert.Equal(changed, Mutations.Mutated(new Splittable(seed), from, others));
        }
        Assert.Equal([new Choice(1, 1)], Mutations.Mutated(new Splittable(1), [], [[new Choice(1, 1)]]));
    }

    [Fact]
    public void A_search_keeps_its_most_useful_inputs_up_to_its_cap()
    {
        var folder = Path.Combine(Settings.Said("PROPTASTIC_DIR")!, "fuzz", "Some.Tests#Keeps");
        FuzzKept.Write(folder, new SearchKept([Of(1), Of(2, 2), Of(3)], [1, 5, 1], Found: false), 2);
        Assert.Equal(["1/255", "2/255 2/255"], FuzzKept.Read(folder).Select(Text).Order());
        FuzzKept.Write(folder, new SearchKept([Of(4)], [9], Found: false), 2);
        Assert.Equal(["2/255 2/255", "4/255"], FuzzKept.Read(folder).Select(Text).Order());
        FuzzKept.Write(folder, new SearchKept([Of(5)], [9], Found: true), 2);
        Assert.Equal(["2/255 2/255", "4/255"], FuzzKept.Read(folder).Select(Text).Order());
        File.WriteAllText(Path.Combine(folder, "broken.txt"), "choices=01 2\n");
        File.WriteAllText(Path.Combine(folder, "other.txt"), "nothing\n");
        Assert.Equal(2, FuzzKept.Read(folder).Count);
        var none = Path.Combine(Settings.Said("PROPTASTIC_DIR")!, "fuzz", "None");
        FuzzKept.Write(none, new SearchKept([Of(1)], [1], Found: false), 0);
        Assert.False(Directory.Exists(none));
        Assert.Empty(FuzzKept.Read(none));
    }

    private static string Text(Choice[] choices) => new ChoiceSequence(choices).Text;

    [Fact]
    public void A_compared_number_fits_a_choice_whose_bound_holds_it()
    {
        Assert.Equal(1000UL, Dictionary.Fitted(1000, 4096));
        Assert.Null(Dictionary.Fitted(1000, 999));
        Assert.Null(Dictionary.Fitted(0, 1));
        Assert.Equal(0xCAUL, Dictionary.Fitted(-54, 0xFF));
        Assert.Null(Dictionary.Fitted(-200, 0xFF));
        Assert.Equal(0xFFFFUL, Dictionary.Fitted(-1, 0xFFFF));
        Assert.Equal(0xFFFF_FFFFUL, Dictionary.Fitted(-1, 0xFFFF_FFFF));
        Assert.Equal(ulong.MaxValue, Dictionary.Fitted(-1, ulong.MaxValue));
        Assert.Equal(1UL << 63, Dictionary.Fitted(long.MinValue, ulong.MaxValue));
        Assert.Null(Dictionary.Fitted(-1, 1000));
    }

    [Fact]
    public void A_compared_number_fits_a_narrow_domain_at_its_width()
    {
        // IL compares a byte and an sbyte as ints: a byte compared with -54 waits for 0xCA, and back
        Assert.Equal((byte)0xCA, Fitted(Properties.Integers<byte>(), -54));
        Assert.Equal((byte)0xCA, Fitted(Properties.Integers<byte>(), 0xCA));
        Assert.Equal((sbyte)-54, Fitted(Properties.Integers<sbyte>(), 0xCA));
        Assert.Equal(ulong.MaxValue, Fitted(Properties.Integers<ulong>(), -1));
        IFitting bytes = Properties.Integers<byte>();
        Assert.Null(bytes.Fitted(-200));
        Assert.Null(bytes.Fitted(256));
        Assert.Null(((IFitting)Properties.Integers<byte>().AtMost(0x7F)).Fitted(-54));
    }

    /// <summary>What <paramref name="domain"/> draws from the choices it fits <paramref name="number"/> to.</summary>
    private static T Fitted<T>(Integers<T> domain, long number)
#if PROPTASTIC_PORTABLE
        where T : struct
#else
        where T : System.Numerics.IBinaryInteger<T>, System.Numerics.IMinMaxValue<T>
#endif
    {
        var choices = ((IFitting)domain).Fitted(number);
        Assert.NotNull(choices);
        return domain.Draw(Source.Replay([.. choices.Select(value => new Choice(value, ulong.MaxValue))]));
    }

    [Fact]
    public void A_domain_says_the_choices_that_draw_a_compared_value()
    {
        IFitting ints = Properties.Integers();
        Assert.Equal([1999UL], ints.Fitted(1000));
        Assert.Equal([2000UL], ints.Fitted(-1000));
        Assert.Null(ints.Fitted(5_000_000_000L));
        Assert.Null(ints.Fitted("1000"));
        Assert.Null(((IFitting)Properties.Integers().AtMost(10)).Fitted(11));
        IFitting text = Properties.Strings();
        var choices = text.Fitted("ab")!;
        Assert.Equal(5, choices.Count);
        Assert.Equal([1UL, 1UL, 0UL], [choices[0], choices[2], choices[4]]);
        Assert.Equal("ab", Properties.Strings().Draw(Source.Replay([.. choices.Select(value => new Choice(value, ulong.MaxValue))])));
        Assert.Null(text.Fitted(7));
        Assert.Null(((IFitting)Properties.Strings().OfLength(3)).Fitted("ab"));
        Assert.Null(((IFitting)Properties.Strings().From("xyz")).Fitted("ab"));
        Assert.Equal([1UL, 2UL, 0UL], ((IFitting)Properties.Strings().From("xyz")).Fitted("z"));
    }

    [Fact]
    public void A_dictionary_puts_its_most_compared_value_where_a_draw_fits_it()
    {
        var dictionary = new Dictionary();
        Assert.Equal(Of(5), dictionary.Into(new Splittable(1), Of(5), []));
        dictionary.Add([1000, 1000, 1000], []);
        IFitting ints = Properties.Integers();
        Choice[] drawn = [new(7, 1), new(3, uint.MaxValue)];
        var into = dictionary.Into(new Splittable(1), drawn, [new Fit(1, 2, ints)]);
        Assert.Equal([7UL, 1999UL], into.Select(choice => choice.Value));
        var text = new Dictionary();
        text.Add([], ["hi"]);
        Choice[] word = [new(1, 1), new(4, 255), new(0, 1)];
        var spelled = text.Into(new Splittable(1), word, [new Fit(0, 3, (IFitting)Properties.Strings())]);
        Assert.Equal("hi", Properties.Strings().Draw(Source.Replay(spelled)));
        Assert.Equal(word, text.Into(new Splittable(1), word, []));
    }

    [Fact]
    public void A_dictionary_keeps_the_most_compared_values()
    {
        var dictionary = new Dictionary();
        dictionary.Add([42, 42], []);
        dictionary.Add([.. Enumerable.Range(0, Dictionary.Most).Select(number => (long)number + 100)], []);
        Choice[] one = [new(0, ulong.MaxValue)];
        for (ulong seed = 0; seed < 64; seed++)
        {
            Assert.InRange(dictionary.Into(new Splittable(seed), one, [])[0].Value, 42UL, 115UL);
        }
    }
}
