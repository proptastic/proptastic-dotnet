using System;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using Proptastic.Running;

namespace Proptastic.Modelling;

/// <summary>
/// How a test is skipped whose Lean model can't start (decision 179), as the <c>modelSkip</c>
/// binding (E35) says: by the skip its test framework throws, xUnit v3's <c>Assert.Skip</c>,
/// NUnit's <c>Assert.Ignore</c> or MSTest's <c>Assert.Inconclusive</c>, each found by its
/// assembly's name and called by reflection, so proptastic depends on no test framework. Under
/// none of them, the line goes to the test's output and the test passes with it shown, as Rust's
/// does.
/// </summary>
internal static class ModelSkip
{
    /// <summary>The skips, in the order they're looked for: the assembly, the type and its method that takes the reason.</summary>
    private static readonly (string Assembly, string Type, string Method)[] Skips =
    [
        ("xunit.v3.assert", "Xunit.Assert", "Skip"),
        ("xunit.v3.core", "Xunit.Assert", "Skip"),
        ("nunit.framework", "NUnit.Framework.Assert", "Ignore"),
        ("Microsoft.VisualStudio.TestPlatform.TestFramework", "Microsoft.VisualStudio.TestTools.UnitTesting.Assert", "Inconclusive"),
        ("MSTest.TestFramework", "Microsoft.VisualStudio.TestTools.UnitTesting.Assert", "Inconclusive"),
    ];

    /// <summary>Skips the test running now, saying <paramref name="line"/>: it throws the framework's skip, or, under none, prints the line and returns.</summary>
    internal static void Skip(string line)
    {
        if (Found() is { } skip)
        {
            try
            {
                skip.Invoke(null, [line]);
            }
            catch (TargetInvocationException thrown) when (thrown.InnerException is { } skipped)
            {
                ExceptionDispatchInfo.Throw(skipped);
            }
        }
        Printed.Out.WriteLine(line);
    }

    /// <summary>The first test framework's skip that's loaded.</summary>
    internal static MethodInfo? Found()
    {
        var loaded = AppDomain.CurrentDomain.GetAssemblies();
        return Skips
            .Select(skip => loaded.FirstOrDefault(assembly => assembly.GetName().Name == skip.Assembly)?.GetType(skip.Type)?.GetMethod(skip.Method, [typeof(string)]))
            .FirstOrDefault(method => method is not null);
    }
}
