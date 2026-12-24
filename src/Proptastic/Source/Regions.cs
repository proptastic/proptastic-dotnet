using System.Collections.Generic;
using System.Linq;

namespace Proptastic;

/// <summary>Whether a try drew a value in a region zone, whose rules come from a tz database.</summary>
public sealed partial class Source
{
    /// <summary>Whether a value drawn so far was in a region zone.</summary>
    private bool regionZone;

    /// <summary>Whether a value drawn so far was in a region zone: so a failure names the tz database (decision 91).</summary>
    internal bool DrewRegionZones => regionZone;

    /// <summary>Says that the value being drawn is in a region zone, whose offset changes.</summary>
    internal void DrewRegionZone() => regionZone = true;

    /// <summary>The values of the choices drawn from <paramref name="mark"/> on: what drew a zone, so an edge in it can say its plain choices.</summary>
    internal List<ulong> Since(int mark) => [.. drawn.Skip(mark).Select(choice => choice.Value)];
}
