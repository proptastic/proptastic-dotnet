using System;
using System.Collections;
using System.Linq;
using System.Reflection;

namespace Proptastic.Running;

/// <summary>
/// What a test framework keeps of a try that proptastic catches. NUnit records each failed
/// assertion in the running test's result as it throws, so a test that catches one still fails
/// with it, and lists every one it caught: a run that shrank through a hundred candidates would
/// fail "Multiple failures" with a hundred. proptastic forgets those its tries recorded, so the
/// test fails with the one failure it reports. NUnit is found by its assembly's name and read by
/// reflection, so proptastic depends on no test framework; NUnit 4's and NUnit 5's each.
/// </summary>
internal static class Frameworks
{
    private static readonly PropertyInfo? NUnitContext = Found();

    /// <summary>How many assertion results the running NUnit test has recorded: where a try starts; null outside NUnit.</summary>
    internal static int? Mark() => Recorded()?.Count;

    /// <summary>Forgets the assertion results recorded since <paramref name="mark"/>: a try's, which proptastic caught.</summary>
    internal static void ForgetSince(int? mark)
    {
        if (mark is { } kept && Recorded() is { IsReadOnly: false } recorded)
        {
            while (recorded.Count > kept)
            {
                recorded.RemoveAt(recorded.Count - 1);
            }
        }
    }

    /// <summary>
    /// The running NUnit test's assertion results, where NUnit is loaded and a test is running: the
    /// list its result keeps them in. NUnit 4's <c>AssertionResults</c> is that list; NUnit 5's is
    /// a read-only copy, so the list is its result's own field, <c>_assertionResults</c>, which a
    /// base class of the result declares.
    /// </summary>
    private static IList? Recorded()
    {
        if (NUnitContext?.GetValue(null) is not { } context
            || context.GetType().GetProperty("CurrentResult")?.GetValue(context) is not { } result)
        {
            return null;
        }
        return result.GetType().GetProperty("AssertionResults")?.GetValue(result) is IList { IsReadOnly: false } kept
            ? kept
            : Kept(result);
    }

    /// <summary>The list <paramref name="result"/> keeps its assertion results in, a private field of its class or one it derives from.</summary>
    private static IList? Kept(object result)
    {
        for (var type = result.GetType(); type is not null; type = type.BaseType)
        {
            if (type.GetField("_assertionResults", BindingFlags.NonPublic | BindingFlags.Instance) is { } field)
            {
                return field.GetValue(result) as IList;
            }
        }
        return null;
    }

    /// <summary>NUnit's <c>TestExecutionContext.CurrentContext</c>, where NUnit is loaded.</summary>
    private static PropertyInfo? Found() =>
        AppDomain.CurrentDomain.GetAssemblies()
            .FirstOrDefault(assembly => assembly.GetName().Name == "nunit.framework")?
            .GetType("NUnit.Framework.Internal.TestExecutionContext")?
            .GetProperty("CurrentContext", BindingFlags.Public | BindingFlags.Static);
}
