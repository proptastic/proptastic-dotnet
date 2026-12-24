using System.Text.Json.Nodes;
using Proptastic.Report;

namespace Proptastic.Running;

/// <summary>What a run follows, a model or a spec: its counts taken on each counted try, judged once the tries pass, and its claim told.</summary>
internal interface IFollowed
{
    /// <summary>Counts the try just run, which the run counted.</summary>
    void Counted();

    /// <summary>What the run fails with when the tries said less than a pass would claim, saying how to see it again; null when they didn't.</summary>
    string? Floor(Seed seed, string? rerun);

    /// <summary>What a pass checked, and how sure it is from the <paramref name="random"/> tries it passed.</summary>
    string Claim(int random);

    /// <summary>What its claim's how sure counts: a model's tries, or a spec's runs.</summary>
    Unit Unit { get; }

    /// <summary>Writes what a pass's event says of what was followed into <paramref name="event"/>.</summary>
    void Said(JsonObject @event);
}

/// <summary>A run that follows a model: once the tries pass, its outcomes judged, then its claim printed.</summary>
internal sealed partial class Run
{
    /// <summary>A try counted, a corpus entry's among them, and where the property follows a model, the outcome it reached.</summary>
    private void Counted(Count count, bool fromEntry)
    {
        count.Tried++;
        count.Entries += fromEntry ? 1 : 0;
        asked.Following?.Counted();
    }

    /// <summary>
    /// Where the property follows a model, fails when its outcomes say the pass would claim more
    /// than the tries showed (decision 77), else prints the claim and how sure it is, over the
    /// random tries it passed (decision 37).
    /// </summary>
    private void Followed(Seed seed, Count count)
    {
        if (asked.Following is not { } following)
        {
            return;
        }
        var rerun = RerunFacts(seed) is [{ } line] ? line.Value : null;
        if (following.Floor(seed, rerun) is { } failure)
        {
            throw new PropertyFailedException(failure);
        }
        Printed.Out.WriteLine(Colour.Painted(following.Claim(count.Random)));
    }
}
