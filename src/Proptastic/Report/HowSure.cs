using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading;
using Proptastic.Running;

namespace Proptastic.Report;

/// <summary>What a pass counted: a property's tries, a stateful test's runs, or runs on threads; <paramref name="Json"/> is its name in an event's <c>howSure</c>.</summary>
internal sealed record Unit(string One, string Many, string Drawn, string Json)
{
    /// <summary>A property's tries, each drawn input counted once.</summary>
    internal static readonly Unit Tries = new("try", "tries", "inputs", "tries");

    /// <summary>A stateful test's runs, each a sequence of steps.</summary>
    internal static readonly Unit Runs = new("run", "runs", "runs", "runs");

    /// <summary>A stateful test's runs with its steps on threads.</summary>
    internal static readonly Unit ThreadedRuns = new("run", "runs", "runs", "threadedRuns");

    /// <summary><paramref name="passed"/> of the unit, grouped by commas: <c>1,000 tries</c>.</summary>
    internal string Counted(int passed) => $"{passed.ToString("N0", CultureInfo.InvariantCulture)} {(passed == 1 ? One : Many)}";
}

/// <summary>
/// How sure a pass is, and of what (decision 41): with no failure in <c>n</c> independent random
/// draws, the share of inputs drawn the same way that fail is below <c>1 - 0.05^(1/n)</c> at 95%
/// confidence, about <c>3/n</c>, the rule of three. It's a bound on the domains' distribution only,
/// so the line says "drawn this way" to keep that in view.
/// </summary>
internal static class HowSure
{
    /// <summary>"How sure is a pass?", which the <c>how sure:</c> line points to.</summary>
    internal const string Guide = "https://docs.proptastic.io/concepts/how-sure-is-a-pass/";

    /// <summary>The confidence the bound is stated at.</summary>
    private const double Confidence = 0.95;

    /// <summary>The fewest draws from which 3/n is within a tenth of the exact bound.</summary>
    private const int RuleOfThreeFrom = 20;

    /// <summary>The widest a line of the long form is, so it reads in a terminal without wrapping.</summary>
    private const int Width = 80;

    private const string DrawnInputs =
        "from this property's domains, which draw small values and each domain's edges most often."
        + " The bound says nothing of inputs they never draw, nor of how often real use meets any input.";

    private const string InputEdges =
        "a value outside the domains, or one they seldom draw, may never have been tried: widen them,"
        + " or add it with .Edges(…) or .Example(…).";

    private const string DrawnSteps =
        "steps and their arguments as this property draws them. The bound says nothing of sequences"
        + " it never draws, nor of how often real use takes any.";

    private const string StepEdges =
        "a step or an argument the steps never draw was never tried: the counts on the first line say which came up.";

    /// <summary>The guides this run has pointed to already: a run is the process the tests run in.</summary>
    private static readonly ConcurrentDictionary<string, bool> Pointed = new();

    /// <summary>The guides a run of its own has pointed to, for the code it runs; null outside one.</summary>
    private static readonly AsyncLocal<ConcurrentDictionary<string, bool>?> Scoped = new();

    /// <summary>The upper bound on the failing share, after <paramref name="passed"/> draws with no failure.</summary>
    internal static double Bound(int passed) => 1 - Math.Pow(1 - Confidence, 1.0 / passed);

    /// <summary><c>how sure: 0 of 100 tries failed, so under 3% of inputs drawn this way fail it (95% confidence)</c>; null when no random try ran.</summary>
    internal static string? Line(int passed, Unit unit) =>
        passed <= 0
            ? null
            : $"  how sure: 0 of {unit.Counted(passed)} failed, so under {Shares.RoundedUp(Bound(passed))}% of {unit.Drawn} drawn this way fail it (95% confidence)";

    /// <summary>
    /// What a pass prints of how sure it is: the <see cref="Line"/>, the long form under it when
    /// <c>PROPTASTIC_EXPLAIN</c> asks, and, the first time in a run, where the guide to it is. Each
    /// line starts with a line break, to follow the claim; nothing when no random try ran.
    /// </summary>
    internal static string Told(int passed, Unit unit)
    {
        if (Line(passed, unit) is not { } line)
        {
            return "";
        }
        var lines = new List<string> { line };
        if (Setting.Explain.On())
        {
            lines.AddRange(Explained(passed, unit));
        }
        if (Once(Guide) is { } why)
        {
            lines.Add(why);
        }
        return "\n" + string.Join("\n", lines);
    }

    /// <summary><c>why: &lt;guide&gt;</c>, right-aligned under a <c>how sure:</c> line, the first time this run asks for the guide; null after that.</summary>
    internal static string? Once(string guide) =>
        (Scoped.Value ?? Pointed).TryAdd(guide, true) ? "       why: " + guide : null;

    /// <summary>
    /// A run of its own for what follows, until disposed: it has pointed to nothing yet, so its
    /// first line points again, as a run's first does. Each async flow has its own, so a test of
    /// the first line isn't raced by the properties that pass beside it.
    /// </summary>
    internal static IDisposable NewRun()
    {
        var outer = Scoped.Value;
        Scoped.Value = new ConcurrentDictionary<string, bool>();
        return new Restore(() => Scoped.Value = outer);
    }

    /// <summary>The long form: what was counted, how the bound is worked out, what "drawn this way" covers and doesn't, and why shrinking has no part in it.</summary>
    internal static List<string> Explained(int passed, Unit unit)
    {
        var each = unit == Unit.Tries ? "" : unit == Unit.Runs ? " each a whole sequence of steps," : " each a sequence of steps for every thread,";
        var lines = Fact(
            "the " + unit.Many,
            $"{passed.ToString("N0", CultureInfo.InvariantCulture)}, drawn at random,{each} and none failed. Examples and corpus entries were chosen, not drawn, so they aren't counted.");
        if (unit == Unit.ThreadedRuns)
        {
            lines.AddRange(Fact(
                "the schedules",
                "every schedule the first line names was run, in a fixed order, not drawn: that part is a search, not a sample, so it needs no bound. The bound is over the runs."));
        }
        lines.AddRange(TheBound(passed, unit));
        lines.AddRange(Fact("drawn this way", unit == Unit.Tries ? DrawnInputs : DrawnSteps));
        lines.AddRange(Fact("edge cases", Dialect.Hinted(unit == Unit.Tries ? InputEdges : StepEdges)));
        lines.AddRange(Fact("shrinking", "only runs after a failure, so it has no part in a pass."));
        return lines;
    }

    /// <summary>The bound, worked out: the exact share, and the rule of three it's close to.</summary>
    private static List<string> TheBound(int passed, Unit unit)
    {
        var exact = Shares.Exact(Bound(passed));
        var all = passed == 1 ? "the one " + unit.One : "all " + unit.Counted(passed);
        // A non-breaking space keeps the formula on one line.
        var formula = $"1\u00a0-\u00a00.05^(1/{passed})";
        var rule = passed < RuleOfThreeFrom ? "" : $", about 3/{passed}: the rule of three";
        return Fact(
            "the bound",
            $"if {exact}% of {unit.Drawn} drawn this way failed, {all} would pass only 5% of the time, and less often if more failed."
            + $" So, at 95% confidence, under {exact}% fail, shown rounded up as {Shares.RoundedUp(Bound(passed))}%. That's {formula}{rule}.");
    }

    /// <summary><c>key: text</c>, wrapped at 80 columns with each line after the first indented under the key.</summary>
    private static List<string> Fact(string key, string text)
    {
        var lines = new List<string>();
        var line = new StringBuilder("    " + key + ":");
        foreach (var word in text.Split(' '))
        {
            if (line.Length + 1 + word.Length > Width)
            {
                lines.Add(line.ToString());
                line = new StringBuilder("     ");
            }
            line.Append(' ').Append(word.Replace('\u00a0', ' '));
        }
        lines.Add(line.ToString());
        return lines;
    }

    /// <summary>Puts the outer run back when a run of its own ends.</summary>
    private sealed class Restore(Action restore) : IDisposable
    {
        public void Dispose() => restore();
    }
}
