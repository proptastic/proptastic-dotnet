using System.Globalization;

namespace Proptastic;

/// <summary>
/// One end of a size or a length, inclusive: <c>AtLeast(1)</c> or <c>AtMost(50)</c>, as in
/// <c>Lists(Integers()).OfSize(AtLeast(1), AtMost(50))</c>. Made by
/// <see cref="Properties.AtLeast(int)"/>, <see cref="Properties.AtMost(int)"/>,
/// <see cref="Properties.GreaterThan(int)"/> and <see cref="Properties.LessThan(int)"/>.
/// </summary>
public sealed record Bound
{
    internal Bound(bool lower, int size)
    {
        Lower = lower;
        Size = size;
    }

    /// <summary>Whether it's the least, where false is the most.</summary>
    internal bool Lower { get; }

    /// <summary>The size it bounds at, inclusive.</summary>
    internal int Size { get; }

    /// <summary>How it's written, as a refusal quotes it: <c>AtLeast(1)</c> or <c>AtMost(50)</c>.</summary>
    /// <returns>The bound as code.</returns>
    public override string ToString() =>
        (Lower ? "AtLeast(" : "AtMost(") + Size.ToString(CultureInfo.InvariantCulture) + ")";

    /// <summary>The least and most <paramref name="bounds"/> say, each null where none says it; where two say one end, the last.</summary>
    internal static (int? Least, int? Most) Ends(params Bound[] bounds)
    {
        int? least = null;
        int? most = null;
        foreach (var bound in bounds)
        {
            if (bound.Lower)
            {
                least = bound.Size;
            }
            else
            {
                most = bound.Size;
            }
        }
        return (least, most);
    }
}
