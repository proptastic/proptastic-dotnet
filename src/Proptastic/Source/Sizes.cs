using System.Collections.Generic;

namespace Proptastic;

// The run's statistics are decision 100.
/// <summary>
/// The sizes a try's sized values came out at, for the run's statistics: a list's,
/// set's or map's elements, a byte string's bytes, a string's code points. A sized domain calls
/// <see cref="Sizing"/> before it draws and <see cref="Sized"/> once it knows its size; the source
/// knows which of the property's draws is drawing, and how many sized values deep it is, so a
/// domain says only its kind and its size.
/// </summary>
public sealed partial class Source
{
    /// <summary>Which of the property's draws is drawing now, by its place: one more for each draw opened.</summary>
    private int drawing = -1;

    /// <summary>How many sized values the value drawing now is inside: 0 for a draw's own value.</summary>
    private int sizedDepth;

    /// <summary>Where this try's sizes go, when the run counts them: none for a shrink candidate, a check or a replay it doesn't count.</summary>
    internal List<SizeDrawn>? Sizes { get; set; }

    /// <summary>Says the property's next draw starts, so the sizes drawn from here are counted under it.</summary>
    private void Drawing()
    {
        drawing++;
        sizedDepth = 0;
    }

    /// <summary>Starts a sized value: the depth it's at, which <see cref="Sized"/> takes once its size is known.</summary>
    internal int Sizing() => sizedDepth++;

    /// <summary>Says the sized value of <paramref name="kind"/> that <see cref="Sizing"/> started at <paramref name="depth"/> has <paramref name="size"/> elements.</summary>
    internal void Sized(int depth, Label kind, int size)
    {
        sizedDepth = depth;
        if (!checking && drawing >= 0)
        {
            Sizes?.Add(new SizeDrawn(drawing, depth == 0, kind, size));
        }
    }
}

/// <summary>One sized value's size: in which of the property's draws, whether it was the draw's own value, and its kind.</summary>
internal readonly record struct SizeDrawn(int Draw, bool Itself, Label Kind, int Size);
