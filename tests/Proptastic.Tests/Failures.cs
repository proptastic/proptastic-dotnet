namespace Proptastic.Tests;

/// <summary>What a failure's message says, read as every edition's tests read it.</summary>
internal static class Failures
{
    /// <summary>
    /// The report after the line the failure leads with, where it has one (decision 191): what
    /// the contract's conformance compares, and what a test of the report's own lines reads.
    /// </summary>
    internal static string Report(this PropertyFailedException failure)
    {
        var message = failure.Message;
        var after = message.IndexOf("\n\n", System.StringComparison.Ordinal);
        return message.StartsWith("↳ ", System.StringComparison.Ordinal) && after >= 0 ? message[(after + 2)..] : message;
    }
}
