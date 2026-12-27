/// The leap-year rule as a model, run as a process of its own: with "cases" it names the rule's
/// four cases as its outcomes, else two, leap and common. Its first line names it and its
/// outcomes, then for each line, an array holding a year, it says which outcome that year is and
/// whether it's a leap year.
module LeapYear.Program

open System
open System.Globalization
open System.Text.Json
open LeapYear.Rule

let private outcomes byCase : obj list =
    if byCase then
        [
            for found in [ Common; Leap; Century; Every400th ] ->
                box
                    {|
                        name = label found
                        about = about found
                    |}
        ]
    else
        [
            box
                {|
                    name = "leap"
                    about = "a leap year"
                |}
            box
                {|
                    name = "common"
                    about = "not a leap year"
                |}
        ]

let private say (said: obj) =
    Console.WriteLine(JsonSerializer.Serialize said)
    Console.Out.Flush()

// Over rule 16's 25 lines when the limit came: recorded, to split.
// fsharplint:disable-next-line MaxLinesInFunction
[<EntryPoint>]
let main args =
    let byCase = args.Length > 0 && args[0] = "cases"
    Console.Out.NewLine <- "\n"

    say
        {|
            model = "Calendar.isLeap"
            outcomes = outcomes byCase
            proved = Array.empty<string>
        |}

    let mutable line = Console.ReadLine()

    while not (isNull line) do
        let year =
            Int32.Parse(
                line.Trim('[', ']'),
                NumberStyles.Integer,
                CultureInfo.InvariantCulture
            )

        let found = decide year
        let leap = isLeap found

        let said =
            if byCase then label found
            elif leap then "leap"
            else "common"

        say {| outcome = said; answer = leap |}
        line <- Console.ReadLine()

    0
