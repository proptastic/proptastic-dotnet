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
/// reflection, so proptastic depends on no test framework.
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

    /// <summary>The running NUnit test's assertion results, where NUnit is loaded and a test is running.</summary>
    private static IList? Recorded()
    {
        if (NUnitContext?.GetValue(null) is not { } context)
        {
            return null;
        }
        var result = context.GetType().GetProperty("CurrentResult")?.GetValue(context);
        return result?.GetType().GetProperty("AssertionResults")?.GetValue(result) as IList;
    }

    /// <summary>NUnit's <c>TestExecutionContext.CurrentContext</c>, where NUnit is loaded.</summary>
    private static PropertyInfo? Found() =>
        AppDomain.CurrentDomain.GetAssemblies()
            .FirstOrDefault(assembly => assembly.GetName().Name == "nunit.framework")?
            .GetType("NUnit.Framework.Internal.TestExecutionContext")?
            .GetProperty("CurrentContext", BindingFlags.Public | BindingFlags.Static);
}
