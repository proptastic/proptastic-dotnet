using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Proptastic.Running;

/// <summary>
/// The <c>rerun</c> fact: the command that runs the one test again with the failing seed, for the
/// hosts the C# edition knows, after the settings that shaped the run (decision 142). With
/// <c>PROPTASTIC_COMMANDS=proptastic</c>, the CLI's line on any host (decision 63); else
/// <c>dotnet test</c>'s, under VSTest by its <c>--filter</c>, and under the Microsoft Testing
/// Platform with xUnit v3 by <c>--filter-method</c>, and with NUnit or MSTest by the
/// <c>--filter</c> their runners take as VSTest's. None where the host isn't known, nor for a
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
        return Command(identity, host) is { } command ? $"PROPTASTIC_SEED={seed} " + Variables(option: false) + command : null;
    }

    /// <summary>
    /// The line that runs the input <paramref name="token"/> holds, and no other: before the
    /// host's command in <c>PROPTASTIC_REPLAY</c>, or an option of the CLI's; the variable alone
    /// where the command isn't known. No other setting is kept, as the token holds the input whole.
    /// </summary>
    internal static string Replay(Identity? identity, Files.Token token, Host host)
    {
        if (identity is not null && Setting.Commands.Said() == "proptastic")
        {
            return $"proptastic run --only={Quoted(identity.Id)} --replay={token}";
        }
        var variable = $"{Setting.Replay.Variable}={token}";
        return identity is not null && Command(identity, host) is { } command ? variable + " " + command : variable;
    }

    /// <summary>The host's command that runs <paramref name="identity"/>'s test alone, if the host is known.</summary>
    private static string? Command(Identity identity, Host host) => host switch
    {
        Host.VsTest or Host.NUnitOnTestingPlatform or Host.MSTestOnTestingPlatform => $"dotnet test --filter {Quoted("FullyQualifiedName=" + identity.FullName)}",
        Host.XunitOnTestingPlatform => $"dotnet test --filter-method {Quoted(identity.FullName)}",
        _ => null,
    };

    /// <summary>
    /// The settings a seed reproduces a failure only under, in the order a line writes them, each
    /// with the option the CLI takes it as: the tries and the profile, then <c>Require</c>'s two,
    /// which it takes only as variables (decision 142). The budget, shrinking, redraws and the
    /// folders are left out, as the seed reproduces the failure without them.
    /// </summary>
    private static readonly (Setting Setting, string? Option)[] Shaping =
        [(Setting.Tries, "tries"), (Setting.Profile, "profile"), (Setting.Certainty, null), (Setting.Incomplete, null)];

    /// <summary>Each shaping setting the run was given, its value as a shell reads it.</summary>
    private static (Setting Setting, string? Option, string Value)[] Shaped()
    {
        List<(Setting Setting, string? Option, string Value)> shaped = [];
        foreach (var (setting, option) in Shaping)
        {
            if (setting.Said() is { } said)
            {
                shaped.Add((setting, option, Shell(said)));
            }
        }
        return [.. shaped];
    }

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

    /// <summary><c>dotnet test</c> under the Microsoft Testing Platform with NUnit's runner.</summary>
    NUnitOnTestingPlatform,

    /// <summary><c>dotnet test</c> under the Microsoft Testing Platform with MSTest's runner.</summary>
    MSTestOnTestingPlatform,
}

/// <summary>Finds the host from the process the tests run in.</summary>
internal static class Hosts
{
    /// <summary>The host running the tests of <paramref name="tests"/>.</summary>
    internal static Host Of(Assembly tests)
    {
        var entry = Assembly.GetEntryAssembly();
        var loaded = AppDomain.CurrentDomain.GetAssemblies().Select(assembly => assembly.GetName().Name ?? "").ToHashSet();
        return Of(entry?.GetName().Name, entry == tests, loaded, Environment.GetCommandLineArgs());
    }

    /// <summary>
    /// The host, from the process's entry assembly, whether that's the tests' own, as it is on the
    /// Microsoft Testing Platform, the assemblies loaded, each test framework's own, and the
    /// process's <paramref name="arguments"/>: an xUnit v3 test app is its own process under
    /// VSTest too, started by xUnit's adapter with its runner's <c>@@</c> or <c>-automated</c>.
    /// </summary>
    internal static Host Of(string? entry, bool entryIsTests, ISet<string> loaded, IReadOnlyCollection<string>? arguments = null)
    {
        if (entry == "testhost")
        {
            return Host.VsTest;
        }
        if (!entryIsTests)
        {
            return Host.Unknown;
        }
        if (loaded.Contains("xunit.v3.core") && arguments is not null && arguments.Any(argument => argument is "@@" or "-automated"))
        {
            return Host.VsTest;
        }
        return loaded.Contains("xunit.v3.core") ? Host.XunitOnTestingPlatform
            : loaded.Contains("nunit.framework") ? Host.NUnitOnTestingPlatform
            : loaded.Contains("MSTest.TestFramework") || loaded.Contains("Microsoft.VisualStudio.TestPlatform.TestFramework") ? Host.MSTestOnTestingPlatform
            : Host.Unknown;
    }
}
