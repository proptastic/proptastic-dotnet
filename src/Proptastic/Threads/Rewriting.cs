using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Proptastic.Sync;

namespace Proptastic.Stateful;

/// <summary>
/// Whether plain code has the switch points steps on threads need: the tests' assembly marked by
/// proptastic's build step, or the build said to keep it as compiled. Where neither, steps on
/// threads refuse to run, rather than run without seeing the code's locks, saying why.
/// </summary>
internal static class Rewriting
{
    /// <summary>Why steps on threads can't run with <paramref name="tests"/> as built: none when they can.</summary>
    internal static string? Refusal(Assembly tests)
    {
#if !NET
        // .NET Standard 2.1 is Unity's: its editor's compiles are rewritten, by the package's
        // post-processor, and a player's never
        return tests.IsDefined(typeof(SwitchPointsAttribute)) || Kept(tests)
            ? null
            : $"proptastic: steps on threads switch inside plain code as proptastic's post-processor rewrites it in Unity's editor, "
                + $"and {tests.GetName().Name} wasn't rewritten: run the tests in the editor, as a player's code never is";
#else
        if (!RuntimeFeature.IsDynamicCodeSupported)
        {
            return "proptastic: steps on threads switch inside plain code as proptastic's build step rewrites it, "
                + "and NativeAOT code isn't rewritten: run the tests from a build, with dotnet test";
        }
        if (tests.IsDefined(typeof(SwitchPointsAttribute)) || Kept(tests))
        {
            return null;
        }
        return $"proptastic: steps on threads switch inside plain code as proptastic's build step rewrites it, and {tests.GetName().Name} "
            + "wasn't rewritten: run the tests from a build, with dotnet test, not published or trimmed; or set "
            + "<ProptasticRewrite>false</ProptasticRewrite> to switch only at Proptastic.Sync's locks and atomics";
#endif
    }

    /// <summary>Whether the build said to keep <paramref name="tests"/> as compiled: <c>&lt;ProptasticRewrite&gt;false&lt;/ProptasticRewrite&gt;</c>.</summary>
    internal static bool Kept(Assembly tests) =>
        tests.GetCustomAttributes<AssemblyMetadataAttribute>().Any(metadata => metadata.Key == "Proptastic.Rewrite" && metadata.Value == "false");
}
