using Proptastic.Report;

namespace Proptastic.Running;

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
        Printed.Out.WriteLine(Colour.Painted(following.Claim() + HowSure.Told(count.Random, Unit.Tries)));
    }
}
