// The idempotence page's code: a name tidied for display.
namespace Patterns;

/// <summary>Names as people type them, tidied for display.</summary>
public static class Names
{
    // snippet: tidy
    /// <summary>
    /// The name without spaces at either end, and one space between words.
    /// </summary>
    public static string Tidy(string name) => name.Trim().Replace("  ", " ");
    // end snippet
}
