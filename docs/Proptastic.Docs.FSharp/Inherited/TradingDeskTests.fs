// The inherited desk's own tests: each passes.
module Inherited.TradingDeskTests

open Xunit

// snippet: fsharp-inherited-tests
[<Fact>]
let ``an order that fits is executed`` () =
    let desk = TradingDesk(80L, 15L, 100L)
    desk.Check "A"
    desk.Execute "A"
    Assert.Equal(95L, desk.Position)
    Assert.Equal<string list>([ "A" ], desk.Fills())

[<Fact>]
let ``an order past the limit is rejected`` () =
    let desk = TradingDesk(90L, 15L, 100L)
    desk.Check "A"
    Assert.Equal(Rejected, desk.Status "A")

[<Fact>]
let ``the second order sees the first`` () =
    let desk = TradingDesk(80L, 15L, 100L)
    desk.Check "A"
    desk.Execute "A"
    desk.Check "B"
    Assert.Equal(Rejected, desk.Status "B")
// end snippet
