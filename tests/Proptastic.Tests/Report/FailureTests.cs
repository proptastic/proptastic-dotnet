using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Proptastic.Tests.Builds;
using Proptastic.Tests.Isolation;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Report;

/// <summary>What a failure prints: the test's name, the draws' names, the pin line, and nothing on a pass.</summary>
public class FailureTests
{
    private static string Failure(Action property) => Assert.Throws<PropertyFailedException>(property).Report();

    [Fact]
    public void The_header_names_the_test_and_its_seed()
    {
        var failure = Failure(() => ForAll(Integers()).Seed(0x5eed).Check(number => Assert.True(number < 100)));
        Assert.StartsWith("The_header_names_the_test_and_its_seed failed after ", failure, StringComparison.Ordinal);
        Assert.Contains("(seed 0x5eed)", failure, StringComparison.Ordinal);
    }

    [Fact]
    public void Each_draw_is_named_by_its_parameter_and_the_pin_comments_each()
    {
        var failure = Failure(() => ForAll(Integers(), Lists(Integers())).Seed(1)
            .Check((limit, xs) => Assert.True(xs.Count <= limit)));
        Assert.Equal(
            [
                "  shrunk counterexample: limit = -1, xs = []",
                "          fails for any: xs",
                "                 pin it: .Example(/* limit */ -1, /* xs */ " + ThisBuild.Pin("[]", "new List<int>()") + ")",
            ],
            failure.Split('\n')[1..]);
    }

    [Fact]
    public void A_value_with_no_source_form_pins_the_seed()
    {
        var failure = Failure(() => ForAll(Integers().Map(number => new object())).Seed(0x5eed).Check(thing => Assert.Fail("never")));
        Assert.Equal(
            [
                "          fails for any: thing",
                "                 pin it: .Seed(0x5eed)  // no source form for this input",
            ],
            failure.Split('\n')[2..4]);
    }

    [Fact]
    public void A_double_prints_as_java_writes_it_and_pins_as_csharp_does()
    {
        var infinite = Failure(() => ForAll(Doubles()).Seed(1).Check(number => Assert.False(double.IsInfinity(number))));
        Assert.Equal(
            ["  shrunk counterexample: number = Infinity", "                 pin it: .Example(double.PositiveInfinity)"],
            infinite.Split('\n')[1..]);
        var small = Failure(() => ForAll(Floats().AtLeast(0.5f).AtMost(2.0f)).Seed(1).Check(number => Assert.True(number < 1.0f)));
        Assert.Equal(
            ["  shrunk counterexample: number = 1.0", "                 pin it: .Example(1.0f)"],
            small.Split('\n')[1..]);
    }

    [Fact]
    public void A_pinned_example_runs_before_the_random_tries()
    {
        var tried = new List<int>();
        ForAll(Integers()).Example(-1).Example(7).Tries(1).Check(tried.Add);
        Assert.Equal([-1, 7], tried.Take(2));
    }

    [Fact]
    public void The_check_s_own_exception_is_kept_under_the_failure()
    {
        var failure = Assert.Throws<PropertyFailedException>(
            () => ForAll(Integers()).Seed(1).Check(number => throw new InvalidOperationException("no " + number)));
        Assert.Equal("no 0", Assert.IsType<InvalidOperationException>(failure.InnerException).Message);
    }

    [Fact]
    public void A_lambda_that_only_throws_fails_check_before_it_returns()
    {
        var returned = false;
        Assert.Throws<PropertyFailedException>(() =>
        {
            ForAll(Integers()).Seed(1).Check(number => throw new InvalidOperationException());
            returned = true;
        });
        Assert.False(returned);
    }

    [Fact]
    public async Task An_async_check_fails_as_a_plain_one_does()
    {
        var failure = await Assert.ThrowsAsync<PropertyFailedException>(() => ForAll(Lists(Integers())).Seed(1).CheckAsync(async xs =>
        {
            await Task.Yield();
            Assert.Equal(xs.Count, xs.Distinct().Count());
        }));
        Assert.Equal(["  shrunk counterexample: xs = [0, 0]", "                 pin it: .Example(" + ThisBuild.Pin("[0, 0]", "new List<int> { 0, 0 }") + ")"], failure.Report().Split('\n')[1..]);
    }

    [Fact]
    public async Task An_async_check_of_two_draws_names_both()
    {
        var failure = await Assert.ThrowsAsync<PropertyFailedException>(() => ForAll(Integers(), Strings()).Seed(1).CheckAsync(async (limit, text) =>
        {
            await Task.Delay(0);
            Assert.True(text.Length <= limit);
        }));
        Assert.Contains("limit = -1, text = \"\"", failure.Report(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_async_check_that_holds_completes()
    {
        var tried = 0;
        await ForAll(Integers()).Tries(20).Allow("nondeterministic", "counts its checks").CheckAsync(async number =>
        {
            await Task.Yield();
            Interlocked.Increment(ref tried);
        });
        Assert.Equal(20, tried);
    }

    [Fact]
    public void A_shrink_keeps_to_the_failure_it_found()
    {
        var failure = Failure(() => ForAll(Integers()).Seed(1).Check(number =>
        {
            Assert.True(number is < 10 or > 1_000);
            Assert.True(number < 5_000, "far");
        }));
        Assert.Contains("number = 10\n", failure + "\n", StringComparison.Ordinal);
    }

    [Fact]
    public void A_value_with_no_literal_is_shown_and_pins_the_seed()
    {
        var failure = Failure(() => ForAll(Integers().Map(number => new Uri("http://x/" + number))).Seed(1).Check(uri => Assert.Fail()));
        Assert.Equal(
            [
                "  shrunk counterexample: uri = http://x/0",
                "          fails for any: uri",
                "                 pin it: .Seed(0x1)  // no source form for this input",
            ],
            failure.Split('\n')[1..^1]);
        Assert.Matches("^                 replay: PROPTASTIC_REPLAY=pt1_[0-9a-f]{8}_0 dotnet test ", failure.Split('\n')[^1]);
    }

    [Fact]
    public void A_record_prints_as_csharp_prints_one_and_pins_by_its_constructor()
    {
        var failure = Failure(() => ForAll(Domain(Integers(), Strings(), (x, name) => new Point(x, name))).Seed(1)
            .Check(point => Assert.True(point.X < 3 || point.Name.Length > 0)));
        Assert.Equal(
            ["  shrunk counterexample: point = Point { X = 3, Name = \"\" }", "                 pin it: .Example(new Point(3, \"\"))"],
            failure.Split('\n')[1..]);
    }

    [Fact]
    public void A_record_with_a_computed_property_pins_by_its_constructor()
    {
        var failure = Failure(() => ForAll(Domain(Integers(), Integers(), (quantity, price) => new Order(quantity, price))).Seed(1)
            .Check(order => Assert.True(order.Quantity < 3)));
        Assert.Contains("                 pin it: .Example(new Order(3, 0))", failure.Split('\n'));
    }

    [Fact]
    public void A_record_with_a_property_its_constructor_doesnt_set_pins_it_in_an_object_initializer()
    {
        var failure = Failure(() => ForAll(Integers().Map(quantity => new Tagged(quantity) { Tag = "x" })).Seed(1)
            .Check(tagged => Assert.True(tagged.Quantity < 3)));
        Assert.Contains("                 pin it: .Example(new Tagged(3) { Tag = \"x\" })", failure.Split('\n'));
    }

    [Fact]
    public void A_record_with_a_property_only_it_can_set_has_no_constructor_pin()
    {
        var failure = Failure(() => ForAll(Integers().Map(quantity => new Kept(quantity))).Seed(1)
            .Check(kept => Assert.True(kept.Quantity < 3)));
        Assert.DoesNotContain("new Kept(", failure, StringComparison.Ordinal);
    }

    [Fact]
    public void A_property_that_holds_returns()
    {
        ForAll(Lists(Integers())).Seed(1).Check(xs => Assert.Equal(xs.Count, xs.ToArray().Length));
    }

    [Fact]
    public void The_same_seed_finds_the_same_failure()
    {
        // Each run has folders of its own, so the second draws afresh rather than replaying the first's.
        string Run()
        {
            using var own = OwnFoldersAttribute.Fresh();
            return Failure(() => ForAll(Lists(Strings())).Seed(7).Check(texts => Assert.True(texts.Count < 3)));
        }
        Assert.Equal(Run(), Run());
    }

    internal sealed record Point(int X, string Name);

    internal sealed record Order(int Quantity, int Price)
    {
        public long Total => (long)Quantity * Price;
    }

    internal sealed record Tagged(int Quantity)
    {
        public string Tag { get; init; } = "";
    }

    internal sealed record Kept(int Quantity)
    {
        public int Twice { get; private set; } = Quantity * 2;
    }
}
