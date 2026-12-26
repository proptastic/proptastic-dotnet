/// Counters kept in a ref cell they're given, each reading the count, then writing it, in two
/// goes: the cell is no field of this assembly, so only its own reads and writes can be points.
module RefCellSample.Counters

/// Reads and writes the cell by its Value.
let byValue (count: int ref) =
    let read = count.Value
    count.Value <- read + 1
    read + 1

/// Reads and writes the cell by its contents field.
let byContents (count: int ref) =
    let read = count.contents
    count.contents <- read + 1
    read + 1

#nowarn "3370" // ! and := are what this counter tests, so F#'s advice to use .Value is beside the point

/// Reads and writes the cell by F#'s operators, ! and :=.
let byOperators (count: int ref) =
    let read = !count
    count := read + 1
    read + 1

/// Counts by F#'s incr, then reads what it counted.
let byIncr (count: int ref) =
    incr count
    count.Value
