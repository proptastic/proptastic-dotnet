// The domains guide's domains: numbers, strings, collections, map and filter, records and
// their kinds.
module Desk.Drawn

open Proptastic.FSharp

// snippet: fsharp-quantities-and-prices
let quantities = integers () |> Domain.atLeast 1 |> Domain.atMost 10_000

let pricesInCents =
    integers () |> Domain.greaterThan 0 |> Domain.lessThan 1_000_000
// end snippet

// snippet: fsharp-symbols-and-sides
let symbols = elements [ "AAPL"; "MSFT"; "NVDA" ]

let sides = any<Side>()
// end snippet

// snippet: fsharp-notes
let notes = strings () |> Domain.ofLength (AtMost 20)
// end snippet

// snippet: fsharp-alphabets
let tickers =
    strings ()
    |> Domain.from [ Alphabets.uppercase ]
    |> Domain.ofLength (AtLeast 1, AtMost 5)

let orderIds =
    strings ()
    |> Domain.from [ Alphabets.uppercase; Alphabets.digits ]
    |> Domain.ofLength 12
// end snippet

// snippet: fsharp-non-blank
let accountNames =
    strings ()
    |> Domain.nonBlank
    |> Domain.singleLine
    |> Domain.ofLength (AtMost 40)
// end snippet

// snippet: fsharp-collections
let baskets = lists symbols |> Domain.ofSize (AtLeast 1, AtMost 5)

let watchlists = sets symbols

let holdings = maps symbols quantities
// end snippet

// snippet: fsharp-round-lots
let roundLots =
    integers ()
    |> Domain.atLeast 1
    |> Domain.atMost 100
    |> Domain.map (fun lots -> lots * 100)

let roundLotsByFilter =
    quantities |> Domain.filter (fun quantity -> quantity % 100 = 0)
// end snippet

// snippet: fsharp-trades
let trades =
    domain {
        let! symbol = symbols
        and! side = sides
        and! quantity = quantities
        and! price = pricesInCents

        return
            {
                Symbol = symbol
                Side = side
                Quantity = quantity
                PriceInCents = price
            }
    }
// end snippet

// snippet: fsharp-trades-by-name
let tradesByName =
    Domain.ofSource (fun source ->
        {
            Symbol = source.Draw symbols
            Side = source.Draw sides
            Quantity = source.Draw quantities
            PriceInCents = source.Draw pricesInCents
        })
// end snippet

// snippet: fsharp-any-trades
let anyTrades =
    any<Trade>()
    |> Domain.withMember <@ fun trade -> trade.Symbol @> symbols
    |> Domain.withMember <@ fun trade -> trade.Quantity @> quantities
    |> Domain.withMember <@ fun trade -> trade.PriceInCents @> pricesInCents
// end snippet

// snippet: fsharp-orders
let marketOrders =
    domain {
        let! symbol = symbols
        and! quantity = quantities
        return MarketOrder(symbol, quantity)
    }

let limitOrders =
    domain {
        let! symbol = symbols
        and! quantity = quantities
        and! limit = pricesInCents
        return LimitOrder(symbol, quantity, limit)
    }

let orders = oneOf [ marketOrders; limitOrders ]
// end snippet

/// value brought into low to high.
let clamp value low high = min (max value low) high
