using Proptastic.Running;
using Xunit;

namespace Proptastic.Tests.Running;

/// <summary>The line a chain over several lines starts on: its <c>ForAll(</c>, read up from its <c>Check</c>.</summary>
public class ChainStartTests
{
    private static readonly string[] Chain =
    [
        "    [Fact]",
        "    public void SortKeepsSize()",
        "    {",
        "        ForAll(Lists(Integers()))",
        "            .Example([0, 0])",
        "            .Check(xs =>",
        "            {",
    ];

    [Fact]
    public void A_check_below_its_ForAll_is_at_the_ForAll() => Assert.Equal(4, ChainStart.Line(Chain, 6));

    [Fact]
    public void A_chain_on_one_line_is_at_its_line() =>
        Assert.Equal(1, ChainStart.Line(["        ForAll(Integers()).Check(number => { });"], 1));

    [Fact]
    public void A_check_not_in_a_chain_is_at_its_own_line() =>
        Assert.Equal(2, ChainStart.Line(["        var property = ForAll(Integers());", "        property.Check(number => { });"], 2));

    [Fact]
    public void A_chain_broken_by_another_statement_is_at_the_check() =>
        Assert.Equal(3, ChainStart.Line(["ForAll(Integers())", "Console.WriteLine();", "    .Check(number => { });"], 3));

    [Fact]
    public void An_fsharp_check_below_its_forAll_is_at_the_forAll() =>
        Assert.Equal(2, ChainStart.Line(
            [
                "let ``splitting a bill keeps every cent`` () =",
                "    forAll (bills, people)",
                "    |> example (1L, 2)",
                "    |> check (fun totalInCents people ->",
            ], 4));

    [Theory]
    [InlineData("    forAll(bills)")]
    [InlineData("    forAll bills")]
    public void An_fsharp_forAll_is_found_however_its_domains_follow(string call) =>
        Assert.Equal(1, ChainStart.Line([call, "    |> check ignore"], 2));

    [Theory]
    [InlineData("    forAllOf witness bills")]
    [InlineData("    Domain.forAll bills")]
    [InlineData("    let forAllBills = bills")]
    public void Another_word_with_forAll_in_it_starts_no_chain(string other) =>
        Assert.Equal(2, ChainStart.Line([other, "    |> check ignore"], 2));

    [Fact]
    public void A_line_past_the_file_is_itself() => Assert.Equal(9, ChainStart.Line(Chain, 9));

    [Fact]
    public void An_unread_file_leaves_the_line() => Assert.Equal(6, ChainStart.Line("/nowhere/at/all.cs", 6));
}
