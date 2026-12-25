using System;
using System.Collections.Generic;
using System.Linq;
using Proptastic.Choices;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Domains;

/// <summary><c>Optionals(…)</c>: C#'s own <c>T?</c>, <c>null</c> the simplest, for a struct and a class alike.</summary>
public class OptionalsTests
{
    private static T Drawn<T>(Domain<T> domain, params ulong[] choices) =>
        Source.Replay([.. choices.Select(choice => new Choice(choice, ulong.MaxValue))]).Draw(domain);

    [Fact]
    public void A_flag_of_0_draws_null_and_1_draws_a_value()
    {
        Assert.Null(Drawn(Optionals(Integers()), 0));
        Assert.Equal(-1, Drawn(Optionals(Integers()), 1, 2));
        Assert.Null(Drawn(Optionals(Strings()), 0));
        Assert.Equal("", Drawn(Optionals(Strings()), 1, 0));
    }

    [Fact]
    public void A_struct_draws_its_nullable_and_a_class_its_nullable_reference()
    {
        Domain<int?> numbers = Optionals(Integers());
        Domain<string?> texts = Optionals(Strings());
        Domain<List<int>?> lists = Optionals(Lists(Integers()));
        Assert.NotNull(numbers);
        Assert.NotNull(texts);
        Assert.NotNull(lists);
    }

    [Fact]
    public void Most_tries_have_a_value_and_some_have_none()
    {
        var seen = new List<int?>();
        ForAll(Optionals(Integers())).Seed(0x5eed).Tries(400).Check(maybe => seen.Add(maybe));
        var none = seen.Count(maybe => maybe is null);
        Assert.InRange(none, 50, 150);
    }

    [Fact]
    public void A_failure_shrinks_to_null_and_pins_it()
    {
        var failure = Assert.Throws<PropertyFailedException>(() =>
            ForAll(Optionals(Strings())).Seed(1).Check(maybe => Assert.Fail("fails for any"))).Report().Split('\n');
        Assert.Equal(
            [
                "  shrunk counterexample: maybe = null",
                "          fails for any: maybe",
                "                 pin it: .Example(null)",
            ],
            failure[1..]);
    }

    [Fact]
    public void A_value_shrinks_inside_its_optional()
    {
        var failure = Assert.Throws<PropertyFailedException>(() =>
            ForAll(Optionals(Integers())).Seed(1).Check(maybe => Assert.True(maybe is null or < 10))).Message;
        Assert.Contains("shrunk counterexample: maybe = 10", failure, StringComparison.Ordinal);
        Assert.Contains("pin it: .Example(10)", failure, StringComparison.Ordinal);
    }

    [Fact]
    public void A_domain_with_no_values_refuses_its_optionals_too()
    {
        var refused = Assert.Throws<ArgumentException>(() => ForAll(Optionals(Elements<string>())).Check(maybe => { }));
        Assert.Contains("Elements(…) needs at least one value", refused.Message, StringComparison.Ordinal);
    }
}
