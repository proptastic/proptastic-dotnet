// The test-first guide's steps in F#, each its own Pages: from a stub that returns 0 to the code
// that passes both properties.
// The steps before the last are wrong on purpose, and the first ignore what they're given: 1182,
// a value nothing reads, is the point of a stub here.
#nowarn "1182"

namespace TestFirst.Stub

// snippet: fsharp-test-first-stub
/// How many pages a list of items needs, a number of items to a page.
module Pages =
    let count (items: int) (perPage: int) = 0
// end snippet

namespace TestFirst.Pinned

/// How many pages a list of items needs, a number of items to a page.
module Pages =
    let count (items: int) (perPage: int) = 0

namespace TestFirst.Constant

/// How many pages a list of items needs, a number of items to a page.
module Pages =
    let count (items: int) (perPage: int) = 1

namespace TestFirst.OneEach

// snippet: fsharp-test-first-one-each
/// How many pages a list of items needs, a number of items to a page.
module Pages =
    let count (items: int) (perPage: int) = items
// end snippet

namespace TestFirst.RoundDown

// snippet: fsharp-test-first-round-down
/// How many pages a list of items needs, a number of items to a page.
module Pages =
    let count (items: int) (perPage: int) = items / perPage
// end snippet

namespace TestFirst.RoundUp

// snippet: fsharp-test-first-round-up
/// How many pages a list of items needs, a number of items to a page.
module Pages =
    let count (items: int) (perPage: int) = (items + perPage - 1) / perPage
// end snippet

namespace TestFirst.Green

// snippet: fsharp-test-first-green
/// How many pages a list of items needs, a number of items to a page.
module Pages =
    let count (items: int) (perPage: int) =
        items / perPage + (if items % perPage = 0 then 0 else 1)
// end snippet
