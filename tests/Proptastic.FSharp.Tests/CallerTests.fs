module Proptastic.FSharp.Tests.CallerTests

open Proptastic.FSharp
open Xunit

[<Fact>]
let ``a frame's file is its path`` () =
    Assert.Equal(Some "/src/Game.Tests/InventoryTests.fs", Caller.file "/src/Game.Tests/InventoryTests.fs")

[<Fact>]
let ``an il2cpp player's frame without symbols names no file`` () =
    Assert.Equal(None, Caller.file "<00000000000000000000000000000000>")

[<Fact>]
let ``a frame with no file names none`` () = Assert.Equal(None, Caller.file null)
