using System;
using System.Globalization;

namespace Proptastic.Running;

/// <summary>What the environment says a run is: <c>PROPTASTIC_SEED</c>, <c>PROPTASTIC_TRIES</c> and <c>COLUMNS</c>.</summary>
internal static class Settings
{
    /// <summary>The tries a property makes when nothing says.</summary>
    internal const int TriesByDefault = 100;

    /// <summary>The seed <c>PROPTASTIC_SEED</c> says, if it says one; refused where it says something else.</summary>
    internal static Seed? SeedSaid()
    {
        var said = Environment.GetEnvironmentVariable("PROPTASTIC_SEED");
        if (said is null)
        {
            return null;
        }
        return Seed.Parse(said) ?? throw new ArgumentException(Seed.Refusal(said, "PROPTASTIC_SEED"));
    }

    /// <summary>The tries <c>PROPTASTIC_TRIES</c> says, if it says a whole number above 0.</summary>
    internal static int? TriesSaid() =>
        int.TryParse(Environment.GetEnvironmentVariable("PROPTASTIC_TRIES"), NumberStyles.None, CultureInfo.InvariantCulture, out var tries)
            && tries > 0
            ? tries
            : null;

    /// <summary>The width a failure is printed to.</summary>
    internal static int Width() => Report.Block.LineWidth(Environment.GetEnvironmentVariable("COLUMNS"));
}
