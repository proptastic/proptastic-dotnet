using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Proptastic.Choices;
using Proptastic.Report;
using Proptastic.Tests.Isolation;
using Xunit;
using static Proptastic.Properties;
using static Proptastic.Tests.Contract.Contract;

namespace Proptastic.Tests.Domains;

/// <summary>
/// The paths domain, ported from Rust's tests (decision 120): each profile draws its hostile names
/// and only those, ordinary paths still come up, its edges are paths its plain draws reach, a
/// failure shrinks to the smallest name that still fails, and the same choices draw what Java's
/// edition draws. Each name is recognised here by rules written apart from the domain's.
/// </summary>
public partial class PathsTests
{
    private static readonly PathProfile[] Profiles = [PathProfile.Posix, PathProfile.Windows, PathProfile.Portable];

    /// <summary>What a name is to a file system, by rules of the test's own.</summary>
    private enum Kind
    {
        DotDot,
        GitCase,
        GitIgnorable,
        GitShort,
        Device,
        Trailing,
        Normalization,
        Separators,
        Long,
    }

    /// <summary>A Windows device name, in capitals.</summary>
    [GeneratedRegex("^(?:CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])$")]
    private static partial Regex DeviceName();

    /// <summary><paramref name="name"/> without its format characters: what HFS+ compares.</summary>
    private static string Visible(string name) => string.Concat(name.Where(each => !Escaping.Escaped(each)));

    /// <summary>Whether two texts are the same but for the case of their ASCII letters.</summary>
    private static bool SameIgnoringAsciiCase(string one, string other) =>
        one.Length == other.Length && one.Zip(other).All(pair => AsciiLower(pair.First) == AsciiLower(pair.Second));

    private static char AsciiLower(char each) => char.IsAsciiLetterUpper(each) ? (char)(each + 32) : each;

    /// <summary>Whether <paramref name="name"/>'s part before its first dot is a device name, in any case.</summary>
    private static bool IsDevice(string name) => DeviceName().IsMatch(name.Split('.')[0].ToUpperInvariant());

    /// <summary>Whether <paramref name="name"/> has an accented letter, composed or with a combining mark.</summary>
    private static bool Accented(string name) => name.Any(each => each is >= '\u0300' and <= '\u036F' || (char.IsLetter(each) && !char.IsAscii(each)));

    /// <summary>The kinds of hostile name <paramref name="name"/> is, <paramref name="other"/> being the separator its path isn't joined with.</summary>
    private static IEnumerable<Kind> KindsOfName(string name, string other)
    {
        var visible = Visible(name);
        (Kind Kind, bool Holds)[] held =
        [
            (Kind.DotDot, name == ".."),
            (Kind.GitCase, SameIgnoringAsciiCase(name, ".git") && name != ".git"),
            (Kind.GitIgnorable, visible != name && SameIgnoringAsciiCase(visible, ".git")),
            (Kind.GitShort, SameIgnoringAsciiCase(name, "git~1")),
            (Kind.Device, IsDevice(name)),
            (Kind.Trailing, name != ".." && (name.EndsWith('.') || name.EndsWith(' '))),
            (Kind.Normalization, Accented(name)),
            (Kind.Separators, name.Contains(other, StringComparison.Ordinal)),
            (Kind.Long, name.Length > 255),
        ];
        return held.Where(each => each.Holds).Select(each => each.Kind);
    }

    /// <summary>The kinds of hostile name <paramref name="path"/>'s names are, under <paramref name="profile"/>.</summary>
    private static SortedSet<Kind> Kinds(string path, PathProfile profile)
    {
        var (separator, other) = Separators(profile);
        return [.. path.Split(separator).SelectMany(name => KindsOfName(name, other))];
    }

    /// <summary>Every kind of hostile name among <paramref name="drawn"/>'s, in order.</summary>
    private static SortedSet<Kind> KindsAmong(IEnumerable<string> drawn, PathProfile profile) =>
        [.. drawn.SelectMany(path => Kinds(path, profile))];

    /// <summary>The separator <paramref name="profile"/> joins with, and the other.</summary>
    private static (string Separator, string Other) Separators(PathProfile profile) =>
        profile == PathProfile.Windows ? ("\\", "/") : ("/", "\\");

    private static List<string> Sampled(Domain<string> domain, ulong seed, int count)
    {
        var source = Source.Random(seed);
        return [.. Enumerable.Range(0, count).Select(_ => source.Draw(domain))];
    }

    /// <summary>2000 paths <paramref name="profile"/> draws at random.</summary>
    private static List<string> Drawn(PathProfile profile) => Sampled(Paths(profile), 0x5eed, 2_000);

    private static (string Text, string Choices) Replayed(Domain<string> domain, string choices)
    {
        var source = Source.Replay([.. choices.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(choice => new Choice(ulong.Parse(choice, CultureInfo.InvariantCulture), ulong.MaxValue))]);
        var text = source.Draw(domain);
        return (text, source.Choices.Text);
    }

    /// <summary>Whether <paramref name="profile"/>'s plain draw reaches <paramref name="path"/>: its choices for it draw it again.</summary>
    private static bool Reaches(PathProfile profile, string path)
    {
        var domain = Paths(profile);
        return domain.PlainChoices(path) is { } plain && Replayed(domain, TextOf(plain)).Text == path;
    }

    /// <summary><paramref name="choices"/> as choices' text, <c>0 3 1</c>.</summary>
    private static string TextOf(IEnumerable<ulong> choices) => string.Join(' ', choices);

    /// <summary>
    /// The counterexample and pin lines of a property over <paramref name="profile"/>'s paths that
    /// fails where <paramref name="holds"/> doesn't, each without its label.
    /// </summary>
    private static (string Counterexample, string Pin) Failure(PathProfile profile, Func<string, bool> holds)
    {
        using var own = OwnFoldersAttribute.Fresh();
        var message = Assert.Throws<PropertyFailedException>(
            () => ForAll(Paths(profile)).Seed(0x5eed).Check(path => Assert.True(holds(path), path))).Message;
        return (Labelled(message, "counterexample:"), Labelled(message, "pin it:"));
    }

    /// <summary>What follows <paramref name="label"/> on the first of <paramref name="message"/>'s lines that has it.</summary>
    private static string Labelled(string message, string label)
    {
        var line = message.Split('\n').First(each => each.Contains(label, StringComparison.Ordinal));
        return line[(line.IndexOf(label, StringComparison.Ordinal) + label.Length)..].Trim();
    }

    [Fact]
    public void Posix_draws_case_ignorables_normalization_backslashes_and_long_names()
    {
        Assert.Equal(
            [Kind.DotDot, Kind.GitCase, Kind.GitIgnorable, Kind.Normalization, Kind.Separators, Kind.Long],
            KindsAmong(Drawn(PathProfile.Posix), PathProfile.Posix));
    }

    [Fact]
    public void Windows_draws_short_names_devices_and_trailing_dots_but_no_ignorables()
    {
        Assert.Equal(
            [Kind.DotDot, Kind.GitCase, Kind.GitShort, Kind.Device, Kind.Trailing, Kind.Normalization, Kind.Separators, Kind.Long],
            KindsAmong(Drawn(PathProfile.Windows), PathProfile.Windows));
    }

    [Fact]
    public void Portable_draws_every_hostile_name_and_is_what_paths_draws()
    {
        var drawn = Drawn(PathProfile.Portable);
        Assert.Equal(Enum.GetValues<Kind>(), KindsAmong(drawn, PathProfile.Portable));
        Assert.Equal(drawn, Sampled(Paths(), 0x5eed, 2_000));
    }

    [Fact]
    public void Ordinary_paths_still_come_up_with_up_to_five_names()
    {
        foreach (var profile in Profiles)
        {
            var drawn = Drawn(profile);
            Assert.True(drawn.Count(path => Kinds(path, profile).Count == 0) > drawn.Count / 2, profile.ToString());
            var (separator, _) = Separators(profile);
            var names = drawn.Select(path => path.Split(separator).Length).ToList();
            Assert.True(names.All(count => count <= 5), profile.ToString());
            Assert.Contains(5, names);
        }
    }

    [Fact]
    public void Each_edge_is_drawn_and_is_a_path_the_plain_draw_reaches()
    {
        foreach (var profile in Profiles)
        {
            var drawn = Drawn(profile);
            foreach (var edge in PathRules.Of(profile).Edges)
            {
                Assert.True(Reaches(profile, edge), $"{profile}: {Escaping.Quoted(edge)}");
                Assert.True(drawn.Contains(edge), $"{profile}: {Escaping.Quoted(edge)}");
            }
        }
    }

    [Fact]
    public void An_edge_says_the_choices_its_plain_draw_draws_it_from()
    {
        var source = Source.Replay(ChoiceSequence.Parse("1 7").Choices);
        Assert.Equal("aux.txt", source.Draw(Paths()));
        Assert.Equal("0 0 0 1 4 2 1 1 19 1 23 1 19 0", TextOf(source.Typed.Plain!.Select(choice => choice.Value)));
    }

    [Fact]
    public void The_plain_draw_reaches_each_path_drawn()
    {
        foreach (var profile in Profiles)
        {
            Assert.All(Drawn(profile), path => Assert.True(Reaches(profile, path), $"{profile}: {Escaping.Quoted(path)}"));
        }
    }

    [Fact]
    public void The_plain_draw_says_nothing_of_a_path_it_cant_draw()
    {
        string[] unreachable =
        [
            "", "a/a/a/a/a/a", "A", ".git", "Con", "a.text", new string('a', 301), "a\\a\\a", ".g\u200C\u200Cit", "gi~1", "a.  . ",
        ];
        Assert.All(unreachable, path => Assert.Null(Paths().PlainChoices(path)));
        Assert.All(["CON", "git~1", "a."], path => Assert.False(Reaches(PathProfile.Posix, path), path));
        Assert.True(Reaches(PathProfile.Posix, new string('a', 256)));
        Assert.True(Reaches(PathProfile.Posix, new string('a', 300)));
    }

    [Fact]
    public void The_same_choices_draw_what_javas_edition_draws()
    {
        (PathProfile Profile, (string Choices, string Path)[] Goldens)[] drawn =
        [
            (PathProfile.Posix, PathsGoldens.PosixDraws),
            (PathProfile.Windows, PathsGoldens.WindowsDraws),
            (PathProfile.Portable, PathsGoldens.PortableDraws),
        ];
        foreach (var (profile, goldens) in drawn)
        {
            foreach (var (choices, wanted) in goldens)
            {
                Assert.Equal((profile, choices, wanted), (profile, choices, Replayed(Paths(profile), choices).Text));
            }
        }
    }

    [Fact]
    public void The_plain_choices_are_javas()
    {
        (PathProfile Profile, (string Path, string? Plain)[] Goldens)[] plain =
        [
            (PathProfile.Posix, PathsGoldens.PosixPlain),
            (PathProfile.Windows, PathsGoldens.WindowsPlain),
            (PathProfile.Portable, PathsGoldens.PortablePlain),
        ];
        foreach (var (profile, goldens) in plain)
        {
            foreach (var (path, wanted) in goldens)
            {
                var said = Paths(profile).PlainChoices(path) is { } choices ? TextOf(choices) : null;
                Assert.Equal((profile, path, wanted), (profile, path, said));
            }
        }
    }

    [Fact]
    public void A_path_shrinks_toward_a()
    {
        foreach (var profile in Profiles)
        {
            var (counterexample, pin) = Failure(profile, _ => false);
            Assert.Equal((profile, "path = \"a\""), (profile, counterexample));
            Assert.Equal((profile, ".Example(\"a\")"), (profile, pin));
        }
    }

    /// <summary>A guard that knows the device names but not that an extension leaves each a device.</summary>
    private static bool RefusesDevices(string path) => path.Split('/').Any(name => DeviceName().IsMatch(name.ToUpperInvariant()));

    [Fact]
    public void A_device_with_an_extension_shrinks_to_the_first_device_and_the_shortest_extension()
    {
        var (counterexample, _) = Failure(
            PathProfile.Portable, path => RefusesDevices(path) || !Kinds(path, PathProfile.Portable).Contains(Kind.Device));
        Assert.Equal("path = \"CON.a\"", counterexample);
    }

    [Fact]
    public void Dot_git_in_another_case_shrinks_to_one_capital()
    {
        var (counterexample, _) = Failure(PathProfile.Windows, path => !Kinds(path, PathProfile.Windows).Contains(Kind.GitCase));
        Assert.Equal("path = \".Git\"", counterexample);
    }

    [Fact]
    public void An_ignorable_code_point_is_escaped_in_the_pin_line()
    {
        var (counterexample, pin) = Failure(PathProfile.Posix, path => !Kinds(path, PathProfile.Posix).Contains(Kind.GitIgnorable));
        Assert.Equal("path = \"\\u200c.git\"", counterexample);
        Assert.Equal(".Example(\"\\u200c.git\")", pin);
    }

    /// <summary>
    /// The domains catalogue's shares for <c>Paths()</c>, as Java's edition measures them over
    /// 40,000 draws from <c>0x5eed</c> (its <c>docs/src/data/drawing.json</c>): <c>..</c> 6.7%, a
    /// <c>.git</c> in disguise 17.8%, a device 7.1%, another hostile name 12.5%, ordinary names
    /// only 55.9%, each path counted by the first that holds, each within a point; and 1.7 names a
    /// path.
    /// </summary>
    [Fact]
    public void The_shares_are_the_catalogues()
    {
        var drawn = Sampled(Paths(), 0x5eed, 40_000);
        (Func<string[], bool> Holds, double Java)[] measures =
        [
            (names => names.Contains(".."), 6.7),
            (names => names.Any(DisguisedGit), 17.8),
            (names => names.Any(IsDevice), 7.1),
            (names => names.Any(OtherHostile), 12.5),
            (_ => true, 55.9),
        ];
        var counts = new int[measures.Length];
        foreach (var names in drawn.Select(path => path.Split('/')))
        {
            counts[Array.FindIndex(measures, measure => measure.Holds(names))]++;
        }
        for (var at = 0; at < measures.Length; at++)
        {
            var measured = 100.0 * counts[at] / drawn.Count;
            Assert.True(Math.Abs(measured - measures[at].Java) < 1.0, $"{measured} against {measures[at].Java}");
        }
        var average = drawn.Average(path => path.Split('/').Length);
        Assert.True(Math.Abs(average - 1.7) < 0.05, average.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>The catalogue's <c>.git</c> in disguise: <c>.Git</c>, <c>git~1</c>, <c>.git.</c> or an ignorable code point.</summary>
    private static bool DisguisedGit(string name)
    {
        var trimmed = name;
        while (trimmed.Length > 0 && (Escaping.Escaped(trimmed[^1]) || trimmed[^1] is '.' or ' '))
        {
            trimmed = trimmed[..^1];
        }
        return name != ".git" && (SameIgnoringAsciiCase(Visible(trimmed), ".git") || SameIgnoringAsciiCase(name, "git~1"));
    }

    /// <summary>The catalogue's other hostile names: trailing dots, an accent, a <c>\</c>, past 255 characters.</summary>
    private static bool OtherHostile(string name) =>
        name.EndsWith('.') || name.EndsWith(' ') || !name.All(char.IsAscii) || name.Contains('\\', StringComparison.Ordinal) || name.Length > 255;

    /// <summary><paramref name="text"/>, hex code points between spaces, <c>0065 0301</c>, as the string they make.</summary>
    private static string FromHex(string text) =>
        string.Concat(text.Split(' ').Select(hex => char.ConvertFromUtf32(int.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture))));

    private static List<string> Texts(System.Text.Json.Nodes.JsonNode node) => [.. node.AsArray().Select(text => (string)text!)];

    [Fact]
    public void Each_profiles_rules_are_the_contracts()
    {
        var contract = Section("paths");
        Assert.Equal(Hazards.Longest, (int)contract["longest"]!);
        Assert.Equal(Hazards.Devices, Texts(contract["devices"]!));
        Assert.Equal(new string(Hazards.Ignorables), FromHex(string.Join(' ', Texts(contract["ignorables"]!))));
        var letters = contract["letters"]!.AsArray();
        Assert.Equal(Hazards.Composed.Length, letters.Count);
        for (var at = 0; at < letters.Count; at++)
        {
            Assert.Equal(Hazards.Composed[at], FromHex((string)letters[at]!["nfc"]!));
            Assert.Equal(Hazards.Decomposed[at], FromHex((string)letters[at]!["nfd"]!));
        }
        var profiles = contract["profiles"]!.AsObject();
        Assert.Equal(Profiles.Length, profiles.Count);
        foreach (var profile in Profiles)
        {
            var rules = PathRules.Of(profile);
            var said = profiles[profile.ToString().ToLowerInvariant()]!;
            Assert.Equal((profile, rules.Separator), (profile, (string)said["separator"]!));
            Assert.Equal((profile, rules.Other), (profile, (string)said["other"]!));
            Assert.Equal(rules.Hazards.Select(hazard => hazard.Word()), Texts(said["hazards"]!));
            Assert.Equal(rules.Edges, Texts(said["edges"]!));
        }
    }

    [Fact]
    public void Each_ignorable_is_a_format_character_and_each_letter_one_code_point_or_two()
    {
        Assert.All(Hazards.Ignorables, point => Assert.True(Escaping.Escaped(point)));
        foreach (var (composed, decomposed) in Hazards.Composed.Zip(Hazards.Decomposed))
        {
            Assert.Single(composed);
            Assert.True(char.IsAsciiLetterLower(decomposed[0]));
            Assert.All(decomposed[1..], mark => Assert.InRange(mark, '\u0300', '\u036F'));
        }
    }

    [Fact]
    public void Every_hazard_has_its_word()
    {
        var hazards = PathRules.Of(PathProfile.Portable).Hazards;
        Assert.Equal(9, hazards.Select(hazard => hazard.Word()).Distinct().Count());
        Assert.Contains(Hazard.Long, hazards);
    }

    /// <summary>The spans a path drawn from <paramref name="text"/>'s choices records, then numbers drawn after it in the same draw, as their text.</summary>
    private static string SpansWithNumbersAfter(string text)
    {
        var source = Source.Spanned(ChoiceSequence.Parse(text).Choices);
        var span = source.Open(Label.Draw);
        source.Draw(Paths());
        source.Draw(Lists(Integers()));
        source.Close(span);
        return source.Typed.Spans.Text;
    }

    [Fact]
    public void A_paths_names_are_a_list_that_ends_with_its_last_name()
    {
        // `a/b`, then numbers: its list ends at the flag that ends it, beside the numbers', not around it.
        Assert.Equal(
            "draw[0,14){list[1,11){element[1,5) element[5,10)} list[11,14){element[11,13)}}",
            SpansWithNumbersAfter("0 0 0 0 0 1 1 0 0 0 0 1 7 0"));
    }

    [Fact]
    public void A_name_that_almost_holds_a_hazard_is_no_hostile_name()
    {
        string[] unreachable = ["A\u00E9", "abcdefghie\u0301", new string('a', 255) + "A", new string('a', 255) + "\u00E9"];
        Assert.All(unreachable, path => Assert.Null(Paths().PlainChoices(path)));
    }
}
