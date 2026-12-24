using System;

namespace Proptastic;

/// <summary>
/// A property that failed: its message is the failure as every edition prints it, the shrunk
/// counterexample and the line that pins it, and its inner exception is what the check threw.
/// </summary>
public sealed class PropertyFailedException : Exception
{
    /// <summary>A failure with no check's exception under it.</summary>
    public PropertyFailedException()
    {
    }

    /// <summary>A failure, as <paramref name="message"/> prints it.</summary>
    public PropertyFailedException(string message)
        : base(message)
    {
    }

    /// <summary>A failure, as <paramref name="message"/> prints it, that <paramref name="inner"/> caused.</summary>
    public PropertyFailedException(string message, Exception inner)
        : base(message, inner)
    {
    }
}
