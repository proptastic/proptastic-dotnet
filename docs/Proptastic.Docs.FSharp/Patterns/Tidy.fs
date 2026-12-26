// The idempotence page's code: a name tidied for display.
namespace Patterns

/// Names as people type them, tidied for display.
module Names =
    // snippet: fsharp-tidy
    /// The name without spaces at either end, and one space between words.
    let tidy (name: string) = name.Trim().Replace("  ", " ")
    // end snippet
