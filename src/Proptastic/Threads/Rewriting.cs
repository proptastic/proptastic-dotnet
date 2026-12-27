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
        var rewritten = tests.IsDefined(typeof(SwitchPointsAttribute));
        return (rewritten && !Unlisted(tests)) || (!rewritten && Kept(tests))
            ? null
            // a loaded assembly's name always has its simple name
            : InUnity(tests.GetName().Name!, InEditor(), rewritten);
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

    /// <summary>
    /// Why steps on threads can't run with the tests named <paramref name="tests"/>, in Unity's
    /// editor, <paramref name="editor"/>, or a player, and <paramref name="rewritten"/> or not:
    /// rewritten in the editor, they were compiled before the code they test was listed.
    /// </summary>
    internal static string InUnity(string tests, bool editor, bool rewritten) => (editor, rewritten) switch
    {
        (false, _) => $"proptastic: steps on threads need the editor: run {tests} in EditMode or PlayMode there. "
            + "A player's code never has switch points added.",
        (true, true) => $"proptastic: steps on threads need switch points in the code {tests} tests, and the editor hasn't added them yet: "
            + $"let it compile again, which it starts on its own, then run {tests} again. "
            + "If this comes back, define PROPTASTIC_SWITCH_POINTS for that code.",
        (true, false) => $"proptastic: steps on threads need switch points, which the io.proptastic package adds as the editor compiles {tests}, "
            + "and it didn't: read the Console for its post-processor's error, then let the editor compile again.",
    };

    /// <summary>Whether the tests were compiled before the code they test was listed, so it has no switch points.</summary>
    internal static bool Unlisted(Assembly tests) =>
        tests.GetCustomAttributes<AssemblyMetadataAttribute>().Any(metadata => metadata.Key == "Proptastic.CodeUnderTest" && metadata.Value == "unlisted");

    /// <summary>Whether this runs in Unity's editor, which has its own assemblies loaded: not in a player.</summary>
    internal static bool InEditor() =>
        System.AppDomain.CurrentDomain.GetAssemblies().Any(assembly => assembly.GetName().Name is "UnityEditor" or "UnityEditor.CoreModule");

    /// <summary>Whether the build said to keep <paramref name="tests"/> as compiled: <c>&lt;ProptasticRewrite&gt;false&lt;/ProptasticRewrite&gt;</c>.</summary>
    internal static bool Kept(Assembly tests) =>
        tests.GetCustomAttributes<AssemblyMetadataAttribute>().Any(metadata => metadata.Key == "Proptastic.Rewrite" && metadata.Value == "false");
}
