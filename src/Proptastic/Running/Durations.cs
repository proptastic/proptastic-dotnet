using System;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml;

namespace Proptastic.Running;

/// <summary>A budget's duration, as <c>PROPTASTIC_BUDGET</c> takes it and as a run says it back.</summary>
internal static partial class Durations
{
    /// <summary><c>500ms</c>, <c>2s</c>, <c>1m</c> or <c>1h</c>, or ISO-8601's <c>PT2S</c>; null for anything else.</summary>
    internal static TimeSpan? Read(string said)
    {
        if (Short().Match(said) is { Success: true } match)
        {
            var amount = long.Parse(match.Groups["amount"].Value, NumberStyles.None, CultureInfo.InvariantCulture);
            return match.Groups["unit"].Value switch
            {
                "ms" => TimeSpan.FromMilliseconds(amount),
                "s" => TimeSpan.FromSeconds(amount),
                "m" => TimeSpan.FromMinutes(amount),
                _ => TimeSpan.FromHours(amount),
            };
        }
        try
        {
            return said.StartsWith('P') ? XmlConvert.ToTimeSpan(said) : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    /// <summary>A budget as a run says it: whole seconds as <c>2s</c>, else milliseconds, <c>500ms</c>.</summary>
    internal static string Said(TimeSpan budget)
    {
        var milliseconds = (long)budget.TotalMilliseconds;
        return milliseconds % 1000 == 0
            ? (milliseconds / 1000).ToString(CultureInfo.InvariantCulture) + "s"
            : milliseconds.ToString(CultureInfo.InvariantCulture) + "ms";
    }

    [GeneratedRegex("^(?<amount>[0-9]{1,15})(?<unit>ms|s|m|h)$", RegexOptions.CultureInvariant)]
    private static partial Regex Short();
}
