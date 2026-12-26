using System;
using System.Collections.Generic;
using System.Text;

namespace Proptastic;

/// <summary>
/// Path text under a <see cref="PathProfile"/>'s rules: made by <c>Paths()</c> and
/// <c>Paths(PathProfile.Windows)</c>. A <see cref="string"/>, never a <c>FileInfo</c>: the bugs are
/// in code that takes text, and some of these names are no path on the system the test runs on.
/// Provisional: which system's rules count is contested, so a minor release may change what it
/// draws.
/// </summary>
public sealed class Paths : Domain<string>
{
    /// <summary>How often a path is one of its profile's edges: one try in 8, as every domain's edges.</summary>
    private const double Edge = 1.0 / 8.0;

    /// <summary>How often a path goes on to another name.</summary>
    private const double More = 0.4;

    /// <summary>The most names a path has.</summary>
    private const int MostNames = 5;

    private readonly PathProfile profile;

    internal Paths(PathProfile profile) => this.profile = profile;

    internal override string Shape => $"Paths(PathProfile.{profile})";

    private PathRules Rules => PathRules.Of(profile);

    /// <summary>Whether it's an edge, then each name, each past the first after a flag.</summary>
    public override string Draw(Source source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var rules = Rules;
        var mark = source.Mark;
        if (source.Edge(Edge))
        {
            var edge = rules.Edges[(int)source.Even((ulong)rules.Edges.Length - 1)];
            source.Plainly(mark, source.Checked(this, edge, PlainChoices(edge)));
            return edge;
        }
        var names = new PathNames(rules);
        var span = source.Open(Label.List);
        var path = new StringBuilder(source.Draw(names, Label.Element));
        for (var count = 1; count < MostNames; count++)
        {
            var flag = source.Mark;
            if (!source.Flag(More))
            {
                break;
            }
            path.Append(rules.Separator).Append(source.Draw(names, Label.Element, flag));
        }
        source.Close(span);
        return path.ToString();
    }

    /// <summary>No edge, then each name's choices, each past the first after a flag, then the end's flag.</summary>
    internal override IReadOnlyList<ulong>? PlainChoices(string value)
    {
        var rules = Rules;
        var parts = value.Split(rules.Separator);
        if (parts.Length > MostNames)
        {
            return null;
        }
        if (NamesChoices(rules, parts) is not { } names)
        {
            return null;
        }
        List<ulong> choices = [0, .. names];
        if (parts.Length < MostNames)
        {
            choices.Add(0);
        }
        return choices;
    }

    /// <summary>Each name's choices under <paramref name="rules"/>, each past the first after a flag; null where one can't be drawn.</summary>
    private static List<ulong>? NamesChoices(PathRules rules, string[] parts)
    {
        var choices = new List<ulong>();
        for (var at = 0; at < parts.Length; at++)
        {
            if (PathNames.Choices(rules, parts[at]) is not { } name)
            {
                return null;
            }
            if (at > 0)
            {
                choices.Add(1);
            }
            choices.AddRange(name);
        }
        return choices;
    }
}

/// <summary>One name of a path under a profile's rules: an ordinary one, or one of its hostile ones.</summary>
internal sealed class PathNames(PathRules rules) : Domain<string>
{
    /// <summary>How often a name is a hostile one.</summary>
    private const double Hostile = 0.25;

    internal override string Shape => "PathNames()";

    /// <summary>An ordinary name, then whether it's hostile and, if so, which hazard draws from it.</summary>
    public override string Draw(Source source)
    {
        var name = OrdinaryNames.NameOf(source);
        if (!source.Flag(Hostile))
        {
            return source.Flag(OrdinaryNames.Extension) ? name + "." + OrdinaryNames.ExtensionOf(source) : name;
        }
        var hazard = rules.Hazards[(int)source.Even((ulong)rules.Hazards.Length - 1)];
        return hazard.Draw(source, name, rules.Other);
    }

    /// <summary>
    /// The choices a name is drawn from under <paramref name="rules"/>, or null if it can't be: as
    /// a hostile name if it's one, so an edge such as <c>aux.txt</c>, which an ordinary name can
    /// spell too, shrinks among the devices.
    /// </summary>
    internal static List<ulong>? Choices(PathRules rules, string name)
    {
        for (var index = 0; index < rules.Hazards.Length; index++)
        {
            if (rules.Hazards[index].Choices(name, rules.Other) is { } split)
            {
                return [.. split.Name, 1, (ulong)index, .. split.Rest];
            }
        }
        return OrdinaryChoices(name);
    }

    /// <summary>The choices an ordinary name, <c>a.txt</c>, is drawn from, or null if it isn't one.</summary>
    private static List<ulong>? OrdinaryChoices(string text)
    {
        var dot = text.IndexOf('.', StringComparison.Ordinal);
        var name = dot < 0 ? text : text[..dot];
        var extension = dot < 0 ? null : OrdinaryNames.ExtensionChoices(text[(dot + 1)..]);
        if ((dot >= 0 && extension is null) || OrdinaryNames.NameChoices(name) is not { } choices)
        {
            return null;
        }
        choices.Add(0);
        choices.AddRange(extension is null ? [0] : [1, .. extension]);
        return choices;
    }
}
