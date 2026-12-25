using System;
using Proptastic.Modelling;
using Proptastic.Stateful;

namespace Proptastic.Tests;

/// <summary>What a failure's message says, read as every edition's tests read it.</summary>
internal static class Failures
{
    /// <summary>
    /// The report after what the failure leads with, where it has a lead, as Java's
    /// <c>PropertyFailure.report()</c> is: proptastic's block alone. What the contract's
    /// conformance compares, and what a test of the report's own lines reads.
    /// </summary>
    internal static string Report(this PropertyFailedException failure)
    {
        var message = failure.Message;
        return Lead(failure) is { } lead && message.StartsWith(lead + "\n\n", StringComparison.Ordinal)
            ? message[(lead.Length + 2)..]
            : message;
    }

    /// <summary>
    /// What leads <paramref name="failure"/>'s message, a blank line between it and the report, as
    /// the run puts it there: a stateful test's or threads' lead (decisions 32 and 39), what a
    /// model said that the code didn't, or the line of the test's source (decision 191); else null.
    /// </summary>
    private static string? Lead(PropertyFailedException failure)
    {
        var message = failure.Message;
        var sourceLineEnd = message.StartsWith("↳ ", StringComparison.Ordinal) ? message.IndexOf("\n\n", StringComparison.Ordinal) : -1;
        return failure.InnerException switch
        {
            Traced traced => traced.Lead,
            Unfollowed unfollowed => unfollowed.Message,
            _ => sourceLineEnd >= 0 ? message[..sourceLineEnd] : null,
        };
    }
}
