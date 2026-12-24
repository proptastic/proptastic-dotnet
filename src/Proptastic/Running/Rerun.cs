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
        if (Setting.Commands.Said() == "proptastic")
        {
            var options = string.Concat(Shaped().Select(said => said.Option is { } option ? $" --{option}={said.Value}" : ""));
            return Variables(option: true) + $"proptastic run --only={Quoted(identity.Id)} --seed={seed}" + options;
        }
        var settings = $"PROPTASTIC_SEED={seed} " + Variables(option: false);
        return host switch
        {
            Host.VsTest => $"{settings}dotnet test --filter {Quoted("FullyQualifiedName=" + identity.FullName)}",
            Host.XunitOnTestingPlatform => $"{settings}dotnet test --filter-method {Quoted(identity.FullName)}",
            _ => null,
        };
    }

    /// <summary>
    /// The settings a seed reproduces a failure only under, in the order a line writes them, each
    /// with the option the CLI takes it as: the tries and the profile, then <c>Require</c>'s two,
    /// which it takes only as variables (decision 142). The budget, shrinking, redraws and the
    /// folders are left out, as the seed reproduces the failure without them.
    /// </summary>
    private static readonly (Setting Setting, string? Option)[] Shaping =
        [(Setting.Tries, "tries"), (Setting.Profile, "profile"), (Setting.Certainty, null), (Setting.Incomplete, null)];

    /// <summary>Each shaping setting the run was given, its value as a shell reads it.</summary>
    private static (Setting Setting, string? Option, string Value)[] Shaped() =>
        [.. Shaping.Where(shaping => shaping.Setting.Said() is not null)
            .Select(shaping => (shaping.Setting, shaping.Option, Shell(shaping.Setting.Said()!)))];

    /// <summary>The shaping settings written as variables before the command, each followed by a space: those it has no option for, where <paramref name="option"/> says it takes options, else all.</summary>
    private static string Variables(bool option) =>
        string.Concat(Shaped().Where(said => !option || said.Option is null).Select(said => $"{said.Setting.Variable}={said.Value} "));

    /// <summary><paramref name="value"/> as a shell reads it: as it is where it's plain, else quoted.</summary>
    private static string Shell(string value) =>
        value.Length > 0 && value.All(character => char.IsAsciiLetterOrDigit(character) || character is '.' or '-' or '_' or '+' or '/')
            ? value
            : Quoted(value);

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
