namespace Proptastic.FSharp

open System
open System.IO

/// The expression a check that returned false returned it from, read from the check's source: so
/// the failure's ↳ line is that expression, `xs = distinct`, and its own line, not the whole
/// lambda joined onto one line.
module internal Returned =

    // Over rule 16's 25 lines when the limit came: recorded, to split.
    // fsharplint:disable-next-line MaxLinesInFunction
    /// Each character of <paramref name="text"/> with whether it's code: outside a string, a char
    /// literal or a // comment.
    let private code (text: string) =
        let mutable inString = false
        let mutable escaped = false
        let mutable comment = false

        [|
            for at in 0 .. text.Length - 1 do
                let ch = text[at]

                if comment then
                    yield false
                elif inString then
                    if escaped then
                        escaped <- false
                    elif ch = '\\' then
                        escaped <- true
                    elif ch = '"' then
                        inString <- false

                    yield false
                elif ch = '"' then
                    inString <- true
                    yield false
                elif ch = '/' && at + 1 < text.Length && text[at + 1] = '/' then
                    comment <- true
                    yield false
                else
                    yield true
        |]

    /// <paramref name="text"/> without its // comment, trailing space gone.
    let private uncommented (text: string) =
        let isCode = code text
        let mutable ends = text.Length

        for at in text.Length - 1 .. -1 .. 0 do
            if not isCode[at] && text[at] = '/' && at + 1 < text.Length && text[at + 1] = '/' then
                ends <- at

        text.Substring(0, ends).TrimEnd()

    /// The infix operators a line of an expression can start with, continuing the line above.
    let private continues (line: string) =
        [
            "&&"
            "||"
            "|>"
            "<|"
            ">>"
            "<<"
            "="
            "<>"
            "<"
            ">"
            "+"
            "-"
            "*"
            "/"
            "@"
            "::"
            "^"
        ]
        |> List.exists (fun infix -> line.StartsWith(infix + " ", StringComparison.Ordinal))

    // Over rule 16's 25 lines when the limit came: recorded, to split.
    // fsharplint:disable-next-line MaxLinesInFunction
    /// The body of the lambda <c>(fun … -> …)</c> that starts at or after <paramref name="first"/>
    /// of <paramref name="lines"/>, each piece with its line number, up to the bracket that closes
    /// it; none where there's no such lambda.
    let private body (lines: string array) (first: int) =
        let rec find at =
            if at >= lines.Length || at > first + 2 then
                None
            else
                let checking = lines[at].IndexOf("check (fun ", StringComparison.Ordinal)

                let start =
                    if checking >= 0 then
                        checking + "check ".Length
                    else
                        lines[at].IndexOf("(fun ", StringComparison.Ordinal)

                match start with
                | -1 -> find (at + 1)
                | opened ->
                    match lines[at].IndexOf("->", opened, StringComparison.Ordinal) with
                    | -1 -> None
                    | arrow -> Some(at, opened, arrow + 2)

        find first
        // Over rule 16's 25 lines when the limit came: recorded, to split.
        // fsharplint:disable-next-line MaxLinesInLambdaFunction
        |> Option.bind (fun (at, opened, starts) ->
            let pieces = ResizeArray<int * string>()
            let mutable depth = 0
            let mutable closed = false
            let mutable line = at

            while not closed && line < lines.Length do
                let text = lines[line]
                let isCode = code text
                let from = if line = at then opened else 0
                let mutable ends = text.Length
                // Over rule 16's complexity of 10 when the limit came: recorded, to split.
                // fsharplint:disable-next-line CyclomaticComplexity
                let mutable column = from

                while not closed && column < text.Length do
                    if isCode[column] then
                        match text[column] with
                        | '('
                        | '['
                        | '{' -> depth <- depth + 1
                        | ')'
                        | ']'
                        | '}' ->
                            depth <- depth - 1

                            if depth = 0 then
                                closed <- true
                                ends <- column
                        | _ -> ()

                    column <- column + 1

                let piece =
                    if line = at then
                        text.Substring(starts, max 0 (ends - starts))
                    else
                        text.Substring(0, ends)

                pieces.Add(line + 1, piece)
                line <- line + 1

            if closed then Some(List.ofSeq pieces) else None)

    /// The last expression of <paramref name="pieces"/>, a lambda's body by line: the last line at
    /// the body's own indent that doesn't continue the one above, with the lines after it.
    let private last (pieces: (int * string) list) =
        let lines =
            pieces
            |> List.map (fun (line, text) -> line, uncommented text)
            |> List.filter (fun (_, text) -> text.Trim() <> "")

        match lines with
        | [] -> None
        | [ (line, text) ] -> Some(text.Trim(), line)
        | (_, opening) :: _ ->
            let indent (text: string) = text.Length - text.TrimStart().Length
            let own = lines |> List.skip (if opening.Trim() = "" then 0 else 1)

            let starts =
                match own with
                | [] -> lines
                | (_, first) :: _ ->
                    let at = indent first

                    let begins =
                        own
                        |> List.tryFindIndexBack (fun (_, text) -> indent text <= at && not (continues (text.Trim())))
                        |> Option.defaultValue 0

                    own |> List.skip begins

            match starts with
            | [] -> None
            | (line, _) :: _ -> Some(String.Join(" ", starts |> List.map (fun (_, text) -> text.Trim())), line)

    /// What the check at <paramref name="line"/> of <paramref name="file"/> returned false from,
    /// and its line; none where the file can't be read or the check isn't a lambda written there.
    let from (file: string) (line: int) : Func<Nullable<struct (string * int)>> =
        Func<_>(fun () ->
            try
                let lines = File.ReadAllLines file

                match body lines (line - 1) |> Option.bind last with
                | Some(expression, at) -> Nullable(struct (expression, at))
                | None -> Nullable()
            with
            | :? IOException
            | :? UnauthorizedAccessException
            | :? ArgumentException
            | :? NotSupportedException -> Nullable())
