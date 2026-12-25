using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Proptastic.Choices;

namespace Proptastic.Files;

/// <summary>
/// A counterexample a property's last run saved: its id, the seed that found it, the choices that
/// replay it, and the tz database's version where it drew a value in a region zone (decision 91).
/// </summary>
internal sealed record Saved(string Id, Seed Seed, ChoiceSequence Choices, string? Tzdb = null);

/// <summary>
/// The counterexamples, <c>counterexamples/&lt;name&gt;.txt</c> in proptastic's folder, the name
/// the property's (<see cref="FileNames"/>): the one a property's last run saved, replayed first next
/// time, and deleted once the property passes. One file a property, as the contract's
/// <c>counterexamples.file</c> pins it:
/// <code>
/// id=ca87c5637
/// seed=-6148914691236517206
/// choices=1/1 0/4294967295 1/1 0/4294967295 0/1
/// </code>
/// then <c>tzdb=2026f</c> where it drew a value in a region zone (decision 91).
/// The id is made once, when the counterexample is first saved, and kept (decisions 52 and 67).
/// </summary>
internal static class Counterexamples
{
    /// <summary>The counterexamples' folder, in proptastic's folder.</summary>
    internal const string Folder = "counterexamples";

    /// <summary>The file of the property whose exact id is <paramref name="property"/>, in proptastic's folder <paramref name="folder"/>.</summary>
    internal static string File(string folder, string property) =>
        Path.Combine(folder, Folder, FileNames.Of(property) + ".txt");

    /// <summary>The counterexample saved for <paramref name="property"/>; null where there's none, or its file is refused, which counts as none.</summary>
    internal static Saved? Read(string folder, string property) =>
        Writing.ReadIfThere(File(folder, property)) is { } text ? Parse(text, property) : null;

    /// <summary>
    /// Saves a counterexample of <paramref name="property"/> over the one saved before, with that
    /// one's id where it holds the same choices, value for value, else a new one; its id.
    /// <paramref name="tzdb"/> is the tz database's version where it drew a value in a region zone.
    /// </summary>
    internal static string Save(string folder, string property, (Seed Seed, ChoiceSequence Choices) found, string? tzdb = null)
    {
        var (seed, choices) = found;
        var id = IdFor(Read(folder, property), property, choices);
        Writing.Replace(File(folder, property), Text(id, seed, choices, tzdb));
        return id;
    }

    /// <summary>Deletes the counterexample saved for <paramref name="property"/>, which passed; none there is no error.</summary>
    internal static void Delete(string folder, string property) => System.IO.File.Delete(File(folder, property));

    /// <summary>
    /// A counterexample's id (decision 52): <c>c</c> and the first 8 hex digits of the SHA-256 of
    /// the property's id, a line feed, and the choices' text.
    /// </summary>
    internal static string Id(string property, string choices) => "c" + FileNames.Hex(property + "\n" + choices, 4);

    /// <summary>
    /// The file's text: <c>id=</c>, <c>seed=</c>, written signed, and <c>choices=</c>, then
    /// <c>tzdb=</c> where there's a <paramref name="tzdb"/>, each ended by a line feed.
    /// </summary>
    internal static string Text(string id, Seed seed, ChoiceSequence choices, string? tzdb = null) =>
        $"id={id}\nseed={((long)seed.Value).ToString(CultureInfo.InvariantCulture)}\nchoices={choices}\n"
        + (tzdb is null ? "" : $"tzdb={tzdb}\n");

    /// <summary>
    /// A counterexample file's text; null where it's refused: an <c>id=</c> that isn't <c>c</c>
    /// and 8 lower-case hex digits, choices that break their grammar, a <c>format=</c> line, or
    /// no seed or choices. A carriage return before a line feed is taken, and a line it doesn't
    /// know skipped. A file with no <c>id=</c>, from before ids, takes the hash of its
    /// <c>choices=</c> line as written, after <paramref name="property"/>'s id.
    /// </summary>
    internal static Saved? Parse(string text, string property)
    {
        var lines = text.Split('\n').Select(line => line.EndsWith('\r') ? line[..^1] : line).ToList();
        if (lines.Any(line => line.StartsWith("format=", StringComparison.Ordinal)))
        {
            return null;
        }
        var id = Field(lines, "id=");
        var seed = Field(lines, "seed=") is { } written ? SeedOf(written) : null;
        var choices = Field(lines, "choices=") is { } said ? ChoicesOf(said) : null;
        if (seed is null || choices is null || (id is not null && !IsId(id)))
        {
            return null;
        }
        return new Saved(id ?? Id(property, choices.Text), seed.Value, choices, Field(lines, "tzdb="));
    }

    /// <summary>Whether <paramref name="id"/> is a counterexample's: <c>c</c> and 8 lower-case hex digits.</summary>
    internal static bool IsId(string id) =>
        id.Length == 9 && id[0] == 'c' && id[1..].All(digit => char.IsAsciiDigit(digit) || digit is >= 'a' and <= 'f');

    private static string IdFor(Saved? saved, string property, ChoiceSequence choices) =>
        saved is not null && saved.Choices.Choices.Select(choice => choice.Value).SequenceEqual(choices.Choices.Select(choice => choice.Value))
            ? saved.Id
            : Id(property, choices.Text);

    private static string? Field(List<string> lines, string name) =>
        lines.FirstOrDefault(line => line.StartsWith(name, StringComparison.Ordinal))?[name.Length..];

    /// <summary>A seed as the file writes it: a signed decimal, or unsigned; ASCII digits after an optional <c>-</c>.</summary>
    private static Seed? SeedOf(string written)
    {
        var digits = written.StartsWith('-') ? written[1..] : written;
        if (digits.Length == 0 || !digits.All(char.IsAsciiDigit))
        {
            return null;
        }
        if (ulong.TryParse(written, NumberStyles.None, CultureInfo.InvariantCulture, out var unsigned))
        {
            return new Seed(unsigned);
        }
        return long.TryParse(written, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var signed)
            ? new Seed((ulong)signed)
            : null;
    }

    private static ChoiceSequence? ChoicesOf(string said)
    {
        try
        {
            return ChoiceSequence.Parse(said);
        }
        catch (ChoicesException)
        {
            return null;
        }
    }
}
