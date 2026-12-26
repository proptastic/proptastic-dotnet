using System;
using System.Globalization;

// The leap-year rule as a model: its first line names it and its outcomes, then for each line,
// an array of draws, the first a year, which outcome that year is and whether it's a leap year.
// A line that isn't one says an error; "stop" stops it without a word, as a model that crashed
// would.
Console.Out.NewLine = "\n";
Console.WriteLine("""{"model":"Leap","outcomes":[{"name":"leap","about":"divisible by 4, but not 100 unless 400"},{"name":"common","about":null}],"proved":[]}""");
Console.Out.Flush();
while (Console.ReadLine() is { } line)
{
    if (line == "[\"stop\"]")
    {
        return;
    }
    if (!long.TryParse(line.Trim('[', ']').Split(',')[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var year))
    {
        Console.WriteLine("""{"error":"not a year"}""");
    }
    else
    {
        var leap = year % 4 == 0 && (year % 100 != 0 || year % 400 == 0);
        Console.WriteLine($$"""{"outcome":"{{(leap ? "leap" : "common")}}","answer":{{(leap ? "true" : "false")}}}""");
    }
    Console.Out.Flush();
}
