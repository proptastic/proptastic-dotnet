// Over rule 16's 25 lines when the limit came: recorded, to split, outside the page's snippet.
// fsharplint:disable MaxLinesInFunction
// snippet: fsharp-follows-model
// The model of the desk's decision: a program that says, for each order,
// whether it fits. Its first line names it and its outcomes; then, for
// each line in, an array holding one order, it says which outcome the
// order is and whether it fits.
module DeskModel.Program

open System
open System.Text.Json
open System.Text.Json.Nodes

/// One of the order's parts, a whole number in the JSON.
let number (order: JsonNode) (part: string) =
    match order[part] with
    | null -> raise (InvalidOperationException part)
    | value -> value.GetValue<int64>()

/// The decision, written to be obviously right.
let fits order =
    number order "held" + number order "quantity" <= number order "limit"

let say (said: obj) =
    Console.WriteLine(JsonSerializer.Serialize said)
    Console.Out.Flush()

[<EntryPoint>]
let main _ =
    Console.Out.NewLine <- "\n"

    say
        {|
            model = "Desk.canExecute"
            outcomes =
                [
                    {|
                        name = "fits"
                        about = "the order fits within the limit"
                    |}
                    {|
                        name = "breach"
                        about = "the order would breach the limit"
                    |}
                ]
        |}

    let mutable line = Console.ReadLine()

    while not (isNull line) do
        let order = JsonNode.Parse(line)[0]
        let fits = fits order
        let outcome = if fits then "fits" else "breach"
        say {| outcome = outcome; answer = fits |}
        line <- Console.ReadLine()

    0
// end snippet
// fsharplint:enable MaxLinesInFunction
