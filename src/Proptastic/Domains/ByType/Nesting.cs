using System;
using System.Collections.Generic;

namespace Proptastic;

/// <summary>
/// The records and sum types one source's draw is inside, and how many times it came back into
/// one it was already inside, whichever: how deep it is, as Rust's and Swift's <c>ByType</c> count.
/// </summary>
internal sealed class Nesting
{
    private readonly List<Type> inside = [];

    /// <summary>Whether the next type entered is the case a sum type just picked, already counted as the sum type.</summary>
    private bool picked;

    /// <summary>How many times the draw came back into a type it was inside.</summary>
    internal int Depth { get; private set; }

    /// <summary>Notes that <paramref name="type"/> is being drawn, and whether that came back into it: then a level deeper.</summary>
    internal bool Enter(Type type)
    {
        var back = !picked && inside.Contains(type);
        picked = false;
        inside.Add(type);
        Depth += back ? 1 : 0;
        return back;
    }

    /// <summary>Notes that the type <see cref="Enter"/> noted is drawn.</summary>
    internal void Leave(bool back)
    {
        inside.RemoveAt(inside.Count - 1);
        Depth -= back ? 1 : 0;
    }

    /// <summary>Notes that the next type entered is the case a sum type picked: marked as drawn, not counted again.</summary>
    internal void Picked() => picked = true;
}
