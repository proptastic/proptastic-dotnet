using System;
using Proptastic.Choices;

namespace Proptastic;

/// <summary>The shrink a property's failure takes, where the contract's traces take <see cref="Shrink"/>.</summary>
internal sealed partial class Shrinker
{
    /// <summary>
    /// The smallest failing choices a property's failure shrinks to from <paramref name="start"/>
    /// within <paramref name="budget"/> runs of <paramref name="test"/>: the shared passes, as
    /// <see cref="Shrink"/> runs them, and in time what the property's draws bring besides,
    /// which the traces leave out so they're every edition's.
    /// </summary>
    internal static Shrunk ShrinkRelated(Typed start, Func<Choice[], Ran> test, int budget = Budget) => Shrink(start, test, budget);
}
