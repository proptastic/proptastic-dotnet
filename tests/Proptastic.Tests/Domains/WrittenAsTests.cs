using System;
using System.Collections.Generic;
using Proptastic.Tests.Builds;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Domains;

/// <summary>Decision 95: <c>WrittenAs(…)</c> gives a domain's values a source form, so the pin line pins the value.</summary>
public class WrittenAsTests
{
    /// <summary>A type of the test's own, which C# has no literal for: it prints as its text.</summary>
    private sealed class Money(long cents)
    {
        internal long Cents => cents;

        public override string ToString() => $"USD {cents / 100}.{cents % 100:00}";
    }

    private static readonly Domain<Money> Moneys =
        Integers<long>().AtLeast(0).Map(cents => new Money(cents));

    private static string[] Failure(Action property) => Assert.Throws<PropertyFailedException>(property).Report().Split('\n');

    [Fact]
    public void A_value_with_no_literal_pins_the_seed()
    {
        var failure = Failure(() => ForAll(Moneys).Seed(1).Check(amount => Assert.True(amount.Cents < 5)));
        Assert.Equal("  shrunk counterexample: amount = USD 0.05", failure[1]);
        Assert.Contains("                 pin it: .Seed(0x1)  // no source form for this input", failure);
    }

    [Fact]
    public void Its_form_writes_the_pin_line_and_the_counterexample_is_as_before()
    {
        var failure = Failure(() => ForAll(Moneys.WrittenAs(amount => $"new Money({amount.Cents})"))
            .Seed(1)
            .Check(amount => Assert.True(amount.Cents < 5)));
        Assert.Equal(["  shrunk counterexample: amount = USD 0.05", "                 pin it: .Example(new Money(5))"], failure[1..]);
    }

    [Fact]
    public void A_list_holding_one_pins_too()
    {
        var failure = Failure(() => ForAll(Lists(Moneys.WrittenAs(amount => $"new Money({amount.Cents})")))
            .Seed(1)
            .Check(amounts => Assert.True(amounts.Count < 2)));
        var pinned = ThisBuild.Pin("[new Money(0), new Money(0)]", "new List<Money> { new Money(0), new Money(0) }");
        Assert.Equal($"                 pin it: .Example({pinned})", failure[^1]);
    }

    [Fact]
    public void A_form_that_throws_leaves_the_value_with_no_source_form()
    {
        var failure = Failure(() => ForAll(Moneys.WrittenAs(amount => throw new InvalidOperationException("no form")))
            .Seed(1)
            .Check(amount => Assert.True(amount.Cents < 5)));
        Assert.Contains("                 pin it: .Seed(0x1)  // no source form for this input", failure);
    }

    [Fact]
    public void It_draws_exactly_as_its_domain_does_and_asks_its_form_only_for_a_pin()
    {
        var plain = new List<long>();
        var written = new List<long>();
        var asked = 0;
        ForAll(Moneys).Seed(0x5eed).Tries(50).Check(amount => plain.Add(amount.Cents));
        ForAll(Moneys.WrittenAs(amount => $"{++asked}")).Seed(0x5eed).Tries(50).Check(amount => written.Add(amount.Cents));
        Assert.Equal(plain, written);
        Assert.Equal(0, asked);
    }

    [Fact]
    public void It_overrides_a_literal_csharp_has()
    {
        var failure = Failure(() => ForAll(Integers().WrittenAs(number => $"Make({number})"))
            .Seed(1)
            .Check(number => Assert.True(number < 3)));
        Assert.Equal("                 pin it: .Example(Make(3))", failure[^1]);
    }
}
