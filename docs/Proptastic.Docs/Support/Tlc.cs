// TLC for a page's failure that says which invariants the code's state keeps and breaks: the jar
// scripts/tlc.sh fetches and pins, as PROPTASTIC_TEST_TLC names it. CI always gives it, so there
// those captures never skip; elsewhere they're reported skipped.
namespace Proptastic.Docs.Support;

/// <summary>TLC, where the tests are given it.</summary>
internal static class Tlc
{
    /// <summary>Why a capture that needs TLC was skipped.</summary>
    internal const string Skipped = "PROPTASTIC_TEST_TLC names no TLC: sh scripts/tlc.sh <folder>";

    /// <summary>TLC's tla2tools.jar, or null where the tests aren't given it.</summary>
    internal static string? Jar =>
        Environment.GetEnvironmentVariable("PROPTASTIC_TEST_TLC") is { Length: > 0 } jar ? jar : null;

    /// <summary>The setting a child run takes TLC from.</summary>
    internal static Dictionary<string, string> Setting() => new() { ["PROPTASTIC_TLC"] = Jar ?? "" };
}
