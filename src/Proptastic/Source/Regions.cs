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
}
