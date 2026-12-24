using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Proptastic.Choices;
using Proptastic.Random;
using Proptastic.Running;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Running;

/// <summary><c>Target</c>: from a quarter of the way in, the tries climb toward higher scores (decisions 62 and 177), draw for draw as Java's climb.</summary>
public class TargetTests
{
    private static string Kept => Settings.Said("PROPTASTIC_DIR")!;

    private static string Text(Choice[] choices) => new ChoiceSequence(choices).Text;

    private static Choice[] One(ulong value, ulong bound) => [new(value, bound)];

    /// <summary>What a climb tries from <paramref name="start"/>, each try scored by <paramref name="score"/>.</summary>
    private static List<string> Tries(ulong seed, int count, Choice[] start, Func<Choice[], double> score)
    {
        var random = new Splittable(seed);
        var climb = new Climb();
        climb.Scored(score(start), start);
        var ran = new List<string>();
        for (var run = 0; run < count; run++)
        {
            var next = climb.Next(random);
            ran.Add(Text(next));
            climb.Scored(score(next), next);
        }
        return ran;
    }

    private static double Near700(Choice[] choices) => choices.Length == 0 ? -1_000 : -Math.Abs((double)choices[0].Value - 700);

    private static double First(Choice[] choices) => choices.Length == 0 ? -1 : choices[0].Value;

    private static double Total(Choice[] choices) => choices.Sum(choice => (double)choice.Value);

    /// <summary>The first <paramref name="count"/> of <paramref name="draw"/> from a stream seeded 0x5eed.</summary>
    private static List<T> Drawn<T>(int count, Func<Splittable, T> draw)
    {
        var random = new Splittable(0x5eed);
        return [.. Enumerable.Range(0, count).Select(_ => draw(random))];
    }

    [Fact]
    public void Java_s_SplittableRandom_draws_the_same()
    {
        Assert.Equal<ulong>([0x09f1_fd9d_03f0_a9b4, 0x5532_7416_1bbf_8475, 0x5d5b_ca46_96b3_43b3], Drawn(3, random => random.NextLong()));
        Assert.Equal<int>([2, 1, 2, 2, 2, 1, 1, 2, 1, 2, 2, 1], Drawn(12, random => random.Below(3)));
        Assert.Equal<int>([7, 0, 3, 1, 5, 1, 1, 7, 4, 5, 4, 4], Drawn(12, random => random.Below(8)));
        Assert.Equal<bool>([false, true, false, false, false, true, false, false, true, false, true, true], Drawn(12, random => random.NextBoolean()));
        Assert.Equal<long>([8, 9, 12, 2, 14, 2, 2, 16, 5, 14, 13, 13], Drawn(12, random => random.OneToSixteen()));
        Assert.Equal<double>([0.038_848_734_697_185_194, 0.332_801_108_739_429_8, 0.364_681_856_378_138_2], Drawn(3, random => random.NextDouble()));
        Assert.Equal<long>([6, 2, 5, 8, 6, 5, 4, 2], Drawn(8, random => random.LongBelow(10)));
        Assert.Equal<long>([0x04f8_fece_81f8_54da, 0x2a99_3a0b_0ddf_c23a, 0x2ead_e523_4b59_a1d9], Drawn(3, random => random.LongBelow(0x6000_0000_0000_0000)));
    }

    [Fact]
    public void A_change_that_helped_goes_twice_as_far_then_half()
    {
        Assert.Equal(
            ["", "40/1000", "660/1000", "1000/1000", "661/1000", "662/1000", "664/1000", "668/1000", "676/1000", "692/1000", "724/1000", "708/1000", "700/1000"],
            Tries(3, 13, One(40, 1000), Near700));
    }

    [Fact]
    public void A_change_that_helped_goes_further_down_too()
    {
        Assert.Equal(
            ["346/1000", "402/1000", "", "177/1000", "", "173/1000", "345/1000", "344/1000", "342/1000", "338/1000"],
            Tries(1, 10, One(900, 1000), choices => choices.Length == 0 ? -1e9 : -Math.Abs((double)choices[0].Value - 300)));
    }

    [Fact]
    public void A_change_stops_at_the_most_its_choice_can_be_or_reaches_it()
    {
        Assert.Equal(
            ["606/1000", "0/1000", "619/1000", "632/1000", "658/1000", "710/1000", "814/1000", "", "1000/1000", ""],
            Tries(0, 10, One(600, 1000), First));
        Assert.Equal(
            ["7/1671", "0/1671", "20/1671", "33/1671", "59/1671", "111/1671", "215/1671", "423/1671", "839/1671", "1671/1671", ""],
            Tries(0, 11, One(1, 1671), First));
    }

    [Fact]
    public void A_big_change_is_neither_doubled_nor_wrapped()
    {
        Assert.Equal(
            ["1", "1", "8350974385709173517", "16701948771418347033", "16701948771418347032", "13145571946871622659"],
            Tries(5, 6, One(1, ulong.MaxValue), First).Select(text => text.Replace("/18446744073709551615", "", StringComparison.Ordinal)));
    }

    [Fact]
    public void A_choice_of_every_bit_climbs_past_the_largest_signed_one()
    {
        Assert.Equal(
            [
                "9000000000000000000", "0", "0", "9000000000000000000 9000000000000000000", "0", "", "4500000000000000000",
                "9803848125589857807", "10607696251179715614", "12215392502359431228", "15430785004718862456",
                "13823088753539146842", "13019240627949289035",
            ],
            Tries(7, 13, One(9_000_000_000_000_000_000, ulong.MaxValue), choices => choices.Length == 0 ? -1e30 : -Math.Abs(choices[0].Value - 1.2e19))
                .Select(text => text.Replace("/18446744073709551615", "", StringComparison.Ordinal)));
    }

    [Fact]
    public void A_shorter_best_ends_the_change_that_helped()
    {
        var climb = new Climb();
        climb.Scored(1, [new(3, 9), new(4, 9)]);
        var random = new Splittable(2);
        var changed = climb.Next(random);
        Assert.Equal("3/9 3/9", Text(changed));
        climb.Scored(2, changed);
        climb.Scored(3, One(5, 9));
        Assert.Equal("", Text(climb.Next(random)));
    }

    [Fact]
    public void Good_tries_join()
    {
        Assert.Equal(
            ["3/9 4/9 3/9 4/9", "3/9 4/9", "3/9 4/9 3/9 4/9", "3/9 4/9 1/9 4/9", "", "4/9 4/9 3/9 4/9", "5/9 4/9 3/9 4/9", "7/9 4/9 3/9 4/9"],
            Tries(5, 8, [new(3, 9), new(4, 9)], Total));
    }

    [Fact]
    public void A_try_with_no_score_did_not_help()
    {
        var climb = new Climb();
        climb.Scored(1, One(40, 1000));
        var random = new Splittable(3);
        Assert.Equal(
            ["", "40/1000", "660/1000", "1000/1000", "41/1000", "49/1000", "40/1000", "40/1000 40/1000", "1000/1000", "20/1000", "80/1000", "41/1000"],
            Enumerable.Range(0, 12).Select(_ => Text(climb.Next(random))));
    }

    /// <summary>How many of 40 seeds find a basket of 25,000 or more in 400 tries, scoring each try by its total or not.</summary>
    private static int Found(bool aim)
    {
        var found = 0;
        using var off = Settings.Within(new Dictionary<string, string> { ["PROPTASTIC_DIR"] = Kept, ["PROPTASTIC_REPLAY"] = "false", ["PROPTASTIC_CORPUS"] = "off" });
        for (var seed = 1UL; seed <= 40; seed++)
        {
            try
            {
                ForAll(Lists(Integers().AtLeast(0).AtMost(1000))).Seed(seed).Tries(400).Check(basket =>
                {
                    var total = basket.Sum(price => (long)price);
                    if (aim)
                    {
                        Target(total);
                    }
                    Assert.True(total < 25_000);
                });
            }
            catch (PropertyFailedException)
            {
                found++;
            }
        }
        return found;
    }

    [Fact]
    public void Targeted_tries_find_what_random_ones_miss()
    {
        var random = Found(aim: false);
        var aimed = Found(aim: true);
        Assert.True(random <= 2, $"random tries found {random} of 40");
        Assert.Equal(40, aimed);
    }

    [Fact]
    public void A_score_is_a_number()
    {
        Assert.Throws<ArgumentException>(() => Target(double.NaN));
    }

    [Fact]
    public void A_target_does_not_change_what_the_random_tries_draw()
    {
        var plain = new List<string>();
        var scored = new List<string>();
        using (Isolation.OwnFoldersAttribute.Fresh())
        {
            ForAll(Lists(Integers())).Seed(9).Tries(40).Check(xs => plain.Add(string.Join(',', xs)));
        }
        ForAll(Lists(Integers())).Seed(9).Tries(40).Check(xs =>
        {
            scored.Add(string.Join(',', xs));
            Target(xs.Count);
        });
        Assert.Equal(plain[..10], scored[..10]);
        Assert.NotEqual(plain, scored);
    }

    [Fact]
    public void A_pass_s_event_has_each_label_s_best_score()
    {
        ForAll(Integers().AtLeast(0).AtMost(100)).Seed(1).Tries(40).Check(number =>
        {
            Target(number);
            Target(-number, "low");
        });
        var targets = JsonNode.Parse(File.ReadAllText(Assert.Single(Directory.GetFiles(Path.Combine(Kept, "events")))))!["targets"]!.AsObject();
        Assert.Equal(["", "low"], targets.Select(target => target.Key));
        Assert.Equal(0.0, (double)targets["low"]!);
        Assert.True((double)targets[""]! >= 90, targets.ToJsonString());
    }
}
