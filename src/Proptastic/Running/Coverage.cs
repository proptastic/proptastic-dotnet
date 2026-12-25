using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using Proptastic.Report;

namespace Proptastic.Running;

/// <summary>Whether a label's share is told: too rare, enough, or not yet.</summary>
internal enum Standing
{
    Enough,
    TooRare,
    Unsure,
}

/// <summary>
/// A label the tries can't yet tell: its count, what was asked, which way it leans, and
/// <paramref name="Chance"/>, the most the lean could be wrong, as the run's certainty counts it.
/// </summary>
internal sealed record Unsure(string Label, int Held, int Tries, double Asked, bool LeansShort, double Chance)
{
    /// <summary>A lean wrong more often than this is no lean.</summary>
    private const double Even = 0.5;

    /// <summary>Which way it leans, as an event says it: <c>neither</c> past even odds.</summary>
    internal string Leans => Chance > Even ? "neither" : LeansShort ? "tooRare" : "enough";
}

/// <summary>What the tries say of the labels asked for.</summary>
internal sealed record Verdict(IReadOnlyList<string> TooRare, IReadOnlyList<Unsure> Unsure);

/// <summary>
/// Whether the tries held each label <c>Require</c> asked for often enough (decisions 45 and 107):
/// a sequential test that calls a share enough or too rare only when the tries make it sure, at a
/// line nine tenths of the share asked, by Chernoff and Hoeffding's bound, <c>exp(-n·D(q‖t))</c>;
/// otherwise the run draws as many tries again, doubling up to 64 times, at most 7 looks, each at
/// the certainty over 7, so a run calls a label wrongly at most the certainty of the time.
/// </summary>
internal sealed class Coverage(IReadOnlyDictionary<string, double> required, double certainty, bool exact)
{
    /// <summary>The line, as a share of the share asked: a tenth below it is still fine.</summary>
    internal const double Tolerance = 0.9;

    /// <summary>At most this many times the tries asked for, drawn while a share is unsure.</summary>
    internal const int More = 64;

    /// <summary>The most times a run judges: after the tries, then each doubling up to <see cref="More"/>.</summary>
    internal static readonly int Looks = BitOperations.TrailingZeroCount(More) + 1;

    /// <summary>The <c>!</c> line under a label too rare: how to draw it more often, or check one input of it every run.</summary>
    internal const string Hint =
        "draw it more often: Weighted(…), .Edges(…), AverageSize(…) or a domain of its own\n"
        + "or check one input you know every run: .Example(…), in place of Require";

    /// <summary>The <c>!</c> line under an incomplete label: what settles it.</summary>
    internal const string Settle =
        "more tries settle it, .Tries(…), and so does drawing it more often: Weighted(…), .Edges(…),\n"
        + "AverageSize(…), or a share asked for that the tries clear";

    /// <summary>The <c>!</c> line when an incomplete label passes: how to fail on it.</summary>
    internal const string ToFail = "PROPTASTIC_INCOMPLETE=fail fails the property on it, as for CI";

    private readonly HashSet<string> enough = [];

    /// <summary>Each label asked for, judged on its count in <paramref name="counts"/> of <paramref name="tries"/>; one called enough stays so.</summary>
    internal Verdict Look(IReadOnlyDictionary<string, int> counts, int tries)
    {
        var tooRare = new List<string>();
        var unsure = new List<Unsure>();
        foreach (var (label, asked) in required)
        {
            if (tries == 0 || enough.Contains(label))
            {
                continue;
            }
            var held = counts.TryGetValue(label, out var count) ? count : 0;
            var standing = exact ? ((double)held / tries < asked / 100 ? Standing.TooRare : Standing.Enough) : StandingOf(held, tries, asked / 100, certainty);
            if (standing == Standing.Enough)
            {
                enough.Add(label);
            }
            else if (standing == Standing.TooRare)
            {
                tooRare.Add(label);
            }
            else
            {
                unsure.Add(UnsureOf(label, held, tries, asked));
            }
        }
        return new Verdict(tooRare, unsure);
    }

    /// <summary>A label the tries can't tell: which way it leans, and the chance the lean is wrong, over all its looks.</summary>
    internal static Unsure UnsureOf(string label, int held, int tries, double asked)
    {
        var line = Tolerance * asked / 100;
        return new Unsure(label, held, tries, asked, held < line * tries, Math.Min(1, Looks * Chance(held, tries, line)));
    }

    /// <summary><paramref name="held"/> of <paramref name="tries"/> against <paramref name="share"/>, at one look of a run whose calls are each wrong at most <paramref name="certainty"/> of the time.</summary>
    internal static Standing StandingOf(int held, int tries, double share, double certainty)
    {
        var line = Tolerance * share;
        if (Chance(held, tries, line) > certainty / Looks)
        {
            return Standing.Unsure;
        }
        return held < line * tries ? Standing.TooRare : Standing.Enough;
    }

    /// <summary>The most chance a true share on the far side of <paramref name="line"/> gives a count as far to this side as <paramref name="held"/> of <paramref name="tries"/>.</summary>
    internal static double Chance(int held, int tries, double line) => Math.Exp(-tries * Divergence((double)held / tries, line));

    /// <summary>The relative entropy <c>D(q‖t)</c> of a share <c>q</c> from <c>t</c>, in nats.</summary>
    internal static double Divergence(double observed, double line) => Part(observed, line) + Part(1 - observed, 1 - line);

    private static double Part(double share, double against) => share == 0 ? 0 : share * Math.Log(share / against);

    /// <summary><c>"a full basket" in 3 of 1,600 tries (0.188%), needs 10%</c>: a label's count as a fact says it.</summary>
    internal static string Told(string label, int held, int tries, double asked) =>
        $"\"{label}\" in {held.ToString("N0", CultureInfo.InvariantCulture)} of {tries.ToString("N0", CultureInfo.InvariantCulture)} tries "
        + $"({Shares.Exact((double)held / tries)}%), needs {Shares.Exact(asked / 100)}%";

    /// <summary>The facts for labels still unsure at the cap: what each held, and which way it leans.</summary>
    internal static IEnumerable<Fact> Incomplete(IEnumerable<Unsure> labels, double certainty) =>
        labels.SelectMany(label => new[]
        {
            new Fact("incomplete", Told(label.Label, label.Held, label.Tries, label.Asked)),
            new Fact("leaning", Leaning(label.Leans, label.Chance, certainty)),
        });

    /// <summary><c>too rare, wrong at most 1 time in 2,100; a call needs 1 in 1,000,000,000</c>: which way a label leans, how sure the tries got, and how sure a call must be.</summary>
    internal static string Leaning(string leans, double chance, double certainty)
    {
        var needs = "a call needs 1 in " + Shares.Times(certainty);
        return leans switch
        {
            "tooRare" => $"too rare, wrong at most 1 time in {Shares.Times(chance)}; {needs}",
            "enough" => $"enough, wrong at most 1 time in {Shares.Times(chance)}; {needs}",
            _ => "neither way yet; " + needs,
        };
    }
}
