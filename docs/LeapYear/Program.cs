// The leap-year rule as a model, run as a process of its own: with "cases" it names the rule's
// four cases as its outcomes, else two, leap and common. Its first line names it and its
// outcomes, then for each line, an array holding a year, it says which outcome that year is and
// whether it's a leap year.
using System.Globalization;
using System.Text.Json;
using LeapYear;

var byCase = args.Length > 0 && args[0] == "cases";
Console.Out.NewLine = "\n";
object[] outcomes = byCase
    ? [.. Enum.GetValues<YearKind>().Select(found => new { name = Rule.Label(found), about = Rule.About(found) })]
    : [new { name = "leap", about = "a leap year" }, new { name = "common", about = "not a leap year" }];
Console.WriteLine(JsonSerializer.Serialize(new { model = "Calendar.IsLeap", outcomes, proved = Array.Empty<string>() }));
Console.Out.Flush();
while (Console.ReadLine() is { } line)
{
    var year = int.Parse(line.Trim('[', ']'), NumberStyles.Integer, CultureInfo.InvariantCulture);
    var found = Rule.Decide(year);
    var leap = Rule.IsLeap(found);
    var said = byCase ? Rule.Label(found) : leap ? "leap" : "common";
    Console.WriteLine(JsonSerializer.Serialize(new { outcome = said, answer = leap }));
    Console.Out.Flush();
}
