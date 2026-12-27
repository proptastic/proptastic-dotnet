using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace Proptastic.Running;

/// <summary>
/// A test framework's own assumptions, which discard a try inside a check as
/// <see cref="Properties.Assume"/> does, rather than skip the whole test: xUnit v3's
/// <c>Assert.Skip</c>, <c>SkipUnless</c> and <c>SkipWhen</c>, NUnit's <c>Assume.That</c> and
/// MSTest's <c>Assert.Inconclusive</c>, as Java's edition takes JUnit's <c>assumeTrue</c>. Each is
/// found by its exception's type name, so proptastic depends on no test framework.
/// </summary>
internal static class Assumptions
{
    /// <summary>What a framework's assumption that <paramref name="thrown"/> is rejects the try as; null for any other exception.</summary>
    internal static string? Of(Exception thrown) =>
        thrown.GetType().FullName is { } type && Rejecting.TryGetValue(type, out var by) ? by : null;

    /// <summary>Whether <paramref name="by"/> names a framework's assumption, as <see cref="Of"/> gives it.</summary>
    internal static bool Names([NotNullWhen(true)] string? by) => by is not null && Rejecting.ContainsValue(by);

    /// <summary>Each framework's assumption: its exception's type, and what it rejects a try as.</summary>
    private static readonly Dictionary<string, string> Rejecting = new()
    {
        ["Xunit.Sdk.SkipException"] = "Assert.Skip",
        ["NUnit.Framework.InconclusiveException"] = "Assume.That",
        ["Microsoft.VisualStudio.TestTools.UnitTesting.AssertInconclusiveException"] = "Assert.Inconclusive",
    };
}
