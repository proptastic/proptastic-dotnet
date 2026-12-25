// snippet: follows-model
// The model of the desk's decision: a program that says, for each order,
// whether it fits. Its first line names it and its outcomes; then, for
// each line in, an array holding one order, it says which outcome the
// order is and whether it fits.
using System.Text.Json;
using System.Text.Json.Nodes;

Console.Out.NewLine = "\n";
Console.WriteLine(JsonSerializer.Serialize(new
{
    model = "Desk.CanExecute",
    outcomes = new[]
    {
        new { name = "fits", about = "the order fits within the limit" },
        new { name = "breach", about = "the order would breach the limit" },
    },
}));
Console.Out.Flush();
while (Console.ReadLine() is { } line)
{
    var order = JsonNode.Parse(line)![0]!;
    var fits = Fits(order);
    var outcome = fits ? "fits" : "breach";
    Console.WriteLine(JsonSerializer.Serialize(new { outcome, answer = fits }));
    Console.Out.Flush();
}

// The decision, written to be obviously right.
static bool Fits(JsonNode order) =>
    Number(order, "held") + Number(order, "quantity") <= Number(order, "limit");

// One of the order's components, a whole number in the JSON.
static long Number(JsonNode order, string component) =>
    order[component]?.GetValue<long>()
        ?? throw new InvalidDataException(component);
// end snippet
