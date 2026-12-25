namespace Proptastic.Tests.Isolation;

/// <summary>
/// What a test needs that the library's .NET Standard 2.1 build, Unity's, hasn't: its trait, which
/// `just test-portable` leaves out. Every other test runs against both builds.
/// </summary>
public static class Needs
{
    /// <summary>The trait's name.</summary>
    public const string Trait = "Needs";

    /// <summary>A type .NET Standard 2.1 lacks, Int128, UInt128, Rune, DateOnly or TimeOnly, or what the library draws or writes of one.</summary>
    public const string NetTypes = "net-types";

    /// <summary>The build step's switch points, which Unity's build hasn't until its ILPostProcessor lands.</summary>
    public const string SwitchPoints = "switch-points";
}
