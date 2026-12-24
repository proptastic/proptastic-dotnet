using System;
using System.Linq;
using System.Reflection;

namespace Proptastic.Running;

/// <summary>
/// The <c>rerun</c> fact: the command that runs the one test again with the failing seed, for the
/// hosts the C# edition knows, after the settings that shaped the run (decision 142). With
/// <c>PROPTASTIC_COMMANDS=proptastic</c>, the CLI's line on any host (decision 63); else
/// <c>dotnet test</c>'s, under VSTest by its <c>--filter</c>, and under the Microsoft Testing
/// Platform with xUnit v3 by <c>--filter-method</c>. None where the host isn't known, nor for a
/// chain that fixes its seed, which needs no line to draw the same.
/// </summary>
internal static class Rerun
{
    /// <summary>The line that reruns <paramref name="identity"/> with <paramref name="seed"/>, if the host is known.</summary>
    internal static string? Line(Identity? identity, Seed seed, Host host)
    {
        if (identity is null)
        {
            return null;
        }
        var tries = Settings.TriesSaid();
        if (Environment.GetEnvironmentVariable("PROPTASTIC_COMMANDS") == "proptastic")
        {
            return $"proptastic run --only={Quoted(identity.Id)} --seed={seed}" + (tries is { } count ? $" --tries={count}" : "");
        }
        var settings = $"PROPTASTIC_SEED={seed}" + (tries is { } said ? $" PROPTASTIC_TRIES={said}" : "");
        return host switch
        {
            Host.VsTest => $"{settings} dotnet test --filter {Quoted("FullyQualifiedName=" + identity.FullName)}",
            Host.XunitOnTestingPlatform => $"{settings} dotnet test --filter-method {Quoted(identity.FullName)}",
            _ => null,
        };
    }

    /// <summary><paramref name="text"/> quoted for a POSIX shell: in single quotes, each of its own closed, escaped and opened again.</summary>
    internal static string Quoted(string text) => "'" + text.Replace("'", "'\\''", StringComparison.Ordinal) + "'";
}

/// <summary>What runs the tests, as far as the C# edition can tell.</summary>
internal enum Host
{
    /// <summary>A host it has no line for.</summary>
    Unknown,

    /// <summary><c>dotnet test</c> under VSTest: the tests run in its <c>testhost</c> process.</summary>
    VsTest,

    /// <summary><c>dotnet test</c> under the Microsoft Testing Platform with xUnit v3: the test assembly is the process's own.</summary>
    XunitOnTestingPlatform,
}

/// <summary>Finds the host from the process the tests run in.</summary>
internal static class Hosts
{
    /// <summary>The host running the tests of <paramref name="tests"/>.</summary>
    internal static Host Of(Assembly tests)
    {
        var entry = Assembly.GetEntryAssembly();
        if (entry?.GetName().Name == "testhost")
        {
            return Host.VsTest;
        }
        var xunit = AppDomain.CurrentDomain.GetAssemblies().Any(loaded => loaded.GetName().Name == "xunit.v3.core");
        return entry == tests && xunit ? Host.XunitOnTestingPlatform : Host.Unknown;
    }
}
