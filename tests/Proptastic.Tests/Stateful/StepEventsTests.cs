using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json.Nodes;
using Proptastic.Running;
using Proptastic.Stateful;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Stateful;

/// <summary>A spending a step takes, and empties as it takes it: a step value that changes.</summary>
public sealed class Spending
{
    public long Cents { get; set; }

    public override string ToString() => $"Spending({Cents})";
}

/// <summary>A record whose members are set only as it's made.</summary>
public sealed record Fixed(long Cents, string Note);

/// <summary>A record one of whose members can be set after.</summary>
public sealed record Settable
{
    public long Cents { get; set; }
}

/// <summary>A record of init-only members, one a list, whose items can change.</summary>
public sealed record Listing(IReadOnlyList<long> Cents);

/// <summary>A failure's event says each step as it was drawn, though the step changed it after.</summary>
public class StepEventsTests
{
    private static JsonNode Event() =>
        JsonNode.Parse(File.ReadAllText(Assert.Single(Directory.GetFiles(Path.Combine(Settings.Said("PROPTASTIC_DIR")!, "events")))))!;

    [Fact]
    public void A_step_that_changes_its_value_has_it_in_the_event_as_drawn()
    {
        var spendings = Steps(
                () => new Purse(),
                Integers<long>().AtLeast(1).AtMost(100).Map(cents => new Spending { Cents = cents }),
                (purse, spending) =>
                {
                    purse.Cents -= spending.Cents;
                    spending.Cents = 0;
                })
            .Invariant("never in debt", purse => purse.Cents >= 0);
        Assert.Throws<PropertyFailedException>(() => ForAll(spendings).Seed(0x5eed).Check());
        var text = (string)Event()["counterexample"]!["values"]![0]!["text"]!;
        Assert.Equal("1. Spending(1)", text);
    }

    [Theory]
    [InlineData(typeof(Fixed), true)]
    [InlineData(typeof(string), true)]
    [InlineData(typeof(long), true)]
    [InlineData(typeof(System.Collections.Immutable.ImmutableList<Fixed>), true)]
    [InlineData(typeof(System.Collections.Immutable.ImmutableList<Spending>), false)]
    [InlineData(typeof(Spending), false)]
    [InlineData(typeof(Settable), false)]
    [InlineData(typeof(Listing), false)]
    [InlineData(typeof(long[]), false)]
    [InlineData(typeof(object), false)]
    public void Only_a_value_that_cannot_change_is_spelled_once_read(Type type, bool unchanging)
    {
        Assert.Equal(unchanging, Unchanging.Is(type));
    }
}
