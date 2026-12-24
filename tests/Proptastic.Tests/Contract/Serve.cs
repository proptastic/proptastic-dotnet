using System;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;

namespace Proptastic.Tests.Contract;

/// <summary>
/// The contract's models as a program, <c>serve</c>, running for a whole test: a try's value in as
/// a line, the model's answer out.
/// </summary>
internal sealed class Serve : IDisposable
{
    private readonly Process process;

    private Serve(Process process) => this.process = process;

    /// <summary>
    /// <c>PROPTASTIC_TEST_SERVE</c>, the path <c>scripts/fetch-serve.sh</c> prints, or null where
    /// it's unset, or <c>off</c>, as a mutation run says it.
    /// </summary>
    internal static string? Path =>
        Environment.GetEnvironmentVariable("PROPTASTIC_TEST_SERVE") is { Length: > 0 } said && said != "off" ? said : null;

    /// <summary>
    /// Whether the tests that ask it run: where a serve is given, and always in CI on Linux, which
    /// fails them without one. There's none for some systems, so elsewhere they're reported skipped.
    /// </summary>
    internal static bool Runs =>
        Path is not null
        || (RuntimeInformation.IsOSPlatform(OSPlatform.Linux) && Environment.GetEnvironmentVariable("CI") is not null
            && Environment.GetEnvironmentVariable("PROPTASTIC_TEST_SERVE") != "off");

    /// <summary>Why the tests that ask it are skipped.</summary>
    internal const string Skipped =
        "PROPTASTIC_TEST_SERVE names no serve: sh scripts/fetch-serve.sh contract/serve/SHA256SUMS";

    /// <summary><c>serve</c> with <paramref name="arguments"/>, its first line, the model's name, read.</summary>
    internal static Serve Started(params string[] arguments)
    {
        var serve = Path ?? throw new InvalidOperationException("CI gives PROPTASTIC_TEST_SERVE");
        var start = new ProcessStartInfo(serve) { RedirectStandardInput = true, RedirectStandardOutput = true };
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }
        var process = Process.Start(start) ?? throw new InvalidOperationException($"{serve} didn't start");
        process.StandardOutput.ReadLine();
        return new Serve(process);
    }

    /// <summary>Every line <c>serve</c> writes with <paramref name="arguments"/>, read to its end.</summary>
    internal static string[] Lines(params string[] arguments)
    {
        var start = new ProcessStartInfo(Path ?? throw new InvalidOperationException("CI gives PROPTASTIC_TEST_SERVE"))
        {
            RedirectStandardOutput = true,
        };
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }
        using var process = Process.Start(start)!;
        var lines = process.StandardOutput.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries);
        process.WaitForExit();
        return lines;
    }

    /// <summary>The model's answer for <paramref name="number"/>: how it's shown and how it's pinned.</summary>
    internal (string Shown, string Source) Ask(IFormattable number)
    {
        process.StandardInput.WriteLine("[" + number.ToString(null, CultureInfo.InvariantCulture) + "]");
        process.StandardInput.Flush();
        var reply = JsonNode.Parse(process.StandardOutput.ReadLine()!)!;
        if (reply["error"] is { } error)
        {
            throw new InvalidOperationException($"serve: {error}");
        }
        return ((string)reply["answer"]![0]!, (string)reply["answer"]![1]!);
    }

    public void Dispose()
    {
        process.StandardInput.Close();
        process.WaitForExit();
        process.Dispose();
    }
}
