using System;
using System.Collections.Generic;
using System.Linq;
using Proptastic.Report;
using Proptastic.Running;
using Xunit;

namespace Proptastic.Tests.Report;

/// <summary>How sure a pass is, and the long form <c>PROPTASTIC_EXPLAIN</c> asks for (decision 41).</summary>
public class HowSureTests
{
    [Fact]
    public void No_failure_in_n_tries_bounds_the_failing_share_near_three_over_n()
    {
        Assert.Equal(0.0295, HowSure.Bound(100), 0.0001);
        Assert.Equal(0.00299, HowSure.Bound(1_000), 0.00001);
        Assert.Equal(0.95, HowSure.Bound(1), 1e-9);
        for (var passed = 30; passed <= 10_000; passed *= 3)
        {
            Assert.Equal(3.0 / passed, HowSure.Bound(passed), 0.1 * 3.0 / passed);
        }
    }

    [Fact]
    public void The_share_is_rounded_up_so_under_stays_true()
    {
        Assert.Equal("3", Shares.RoundedUp(HowSure.Bound(100)));
        Assert.Equal("0.3", Shares.RoundedUp(HowSure.Bound(1_000)));
        Assert.Equal("5.9", Shares.RoundedUp(HowSure.Bound(50)));
        Assert.Equal("95", Shares.RoundedUp(HowSure.Bound(1)));
        Assert.True(double.Parse(Shares.RoundedUp(0.0291), System.Globalization.CultureInfo.InvariantCulture) >= 2.91);
    }

    [Fact]
    public void The_line_says_the_bound_is_of_what_was_drawn()
    {
        Assert.Equal(
            "  how sure: 0 of 1,000 tries failed, so under 0.3% of inputs drawn this way fail it (95% confidence)",
            HowSure.Line(1_000, Unit.Tries));
        Assert.Equal(
            "  how sure: 0 of 1 run failed, so under 95% of runs drawn this way fail it (95% confidence)",
            HowSure.Line(1, Unit.Runs));
        Assert.Null(HowSure.Line(0, Unit.Tries));
    }

    [Fact]
    public void The_first_line_in_a_run_says_where_its_explained()
    {
        using var run = HowSure.NewRun();
        var first = HowSure.Told(100, Unit.Tries);
        Assert.Equal(
            "\n  how sure: 0 of 100 tries failed, so under 3% of inputs drawn this way fail it (95% confidence)\n       why: " + HowSure.Guide,
            first);
        Assert.Equal(
            "\n  how sure: 0 of 100 runs failed, so under 3% of runs drawn this way fail it (95% confidence)",
            HowSure.Told(100, Unit.Runs));
        Assert.Equal("", HowSure.Told(0, Unit.Tries));
        using var next = HowSure.NewRun();
        Assert.Equal(first, HowSure.Told(100, Unit.Tries));
    }

    [Fact]
    public void A_run_of_its_own_points_again_whatever_the_process_has_pointed_to()
    {
        HowSure.Told(100, Unit.Tries);
        using (HowSure.NewRun())
        {
            Assert.EndsWith("why: " + HowSure.Guide, HowSure.Told(100, Unit.Tries), StringComparison.Ordinal);
            Assert.DoesNotContain("why:", HowSure.Told(100, Unit.Tries), StringComparison.Ordinal);
        }
        Assert.DoesNotContain("why:", HowSure.Told(100, Unit.Tries), StringComparison.Ordinal);
    }

    [Fact]
    public void The_long_form_says_what_was_counted_and_how_the_bound_is_worked_out() =>
        Assert.Equal(
            """
                the tries: 100, drawn at random, and none failed. Examples and corpus
                  entries were chosen, not drawn, so they aren't counted.
                the bound: if 2.95% of inputs drawn this way failed, all 100 tries would
                  pass only 5% of the time, and less often if more failed. So, at 95%
                  confidence, under 2.95% fail, shown rounded up as 3%. That's
                  1 - 0.05^(1/100), about 3/100: the rule of three.
                drawn this way: from this property's domains, which draw small values and
                  each domain's edges most often. The bound says nothing of inputs they
                  never draw, nor of how often real use meets any input.
                edge cases: a value outside the domains, or one they seldom draw, may never
                  have been tried: widen them, or add it with .Edges(…) or .Example(…).
                shrinking: only runs after a failure, so it has no part in a pass.
            """.ReplaceLineEndings("\n").TrimEnd('\n'),
            string.Join("\n", HowSure.Explained(100, Unit.Tries)));

    [Fact]
    public void On_threads_the_long_form_says_the_schedules_were_searched()
    {
        var lines = HowSure.Explained(1, Unit.ThreadedRuns);
        var said = string.Join("\n", lines);
        Assert.Contains("    the runs: 1, drawn at random, each a sequence of steps", said, StringComparison.Ordinal);
        Assert.Contains("    the schedules: every schedule the first line names", said, StringComparison.Ordinal);
        var unwrapped = string.Join(" ", lines.Select(line => line.Trim()));
        Assert.Contains("the one run would pass only 5% of the time", unwrapped, StringComparison.Ordinal);
        Assert.Contains("That's 1 - 0.05^(1/1). ", unwrapped, StringComparison.Ordinal);
        Assert.Contains("    edge cases: a step or an argument", said, StringComparison.Ordinal);
        Assert.All(lines, line => Assert.True(line.Length <= 80, line));
    }

    [Fact]
    public void Explain_asks_for_the_long_form_under_the_line()
    {
        using var said = Settings.Within(new Dictionary<string, string> { ["PROPTASTIC_EXPLAIN"] = "1" });
        using var run = HowSure.NewRun();
        var told = HowSure.Told(1_000, Unit.Tries);
        Assert.StartsWith(
            "\n  how sure: 0 of 1,000 tries failed, so under 0.3% of inputs drawn this way fail it (95% confidence)\n    the tries: 1,000, drawn at random,",
            told,
            StringComparison.Ordinal);
        Assert.Contains("under 0.299% fail, shown rounded up as 0.3%", told, StringComparison.Ordinal);
        Assert.EndsWith("\n       why: " + HowSure.Guide, told, StringComparison.Ordinal);
    }

    [Fact]
    public void The_long_form_is_painted_dim_on_its_labels()
    {
        var painted = Colour.Paint(string.Join("\n", HowSure.Explained(100, Unit.Tries)));
        Assert.StartsWith("    \u001b[2mthe tries:\u001b[0m 100, drawn", painted, StringComparison.Ordinal);
        Assert.Equal(string.Join("\n", HowSure.Explained(100, Unit.Tries)), Colour.Stripped(painted));
    }
}
