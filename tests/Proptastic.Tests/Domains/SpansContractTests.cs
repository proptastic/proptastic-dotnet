using System;
using System.Collections.Generic;
using System.Linq;
using Proptastic.Choices;
using Xunit;
using static Proptastic.Properties;
using static Proptastic.Tests.Contract.Contract;

namespace Proptastic.Tests.Domains;

/// <summary>
/// Draw spans held to the contract's <c>counterexamples.spans</c> (decision 108): each example's
/// domain, as C# writes it, drawn from its choices, draws its spans.
/// </summary>
public class SpansContractTests
{
    /// <summary>Each example's domain as C# writes it, drawn as a property's only draw: the span tree it draws.</summary>
    private static readonly Dictionary<string, Func<Source, object?>> Domains = new()
    {
        ["lists(integers())"] = Drawing(Lists(Integers())),
        ["lists(integers()).ofSize(atLeast(1))"] = Drawing(Lists(Integers()).OfSize(atLeast: 1)),
        ["lists(lists(integers()))"] = Drawing(Lists(Lists(Integers()))),
        ["sets(integers())"] = Drawing(Sets(Integers())),
        ["maps(integers(), strings())"] = Drawing(Maps(Integers(), Strings())),
        ["strings()"] = Drawing(Strings()),
        ["domain(integers(), strings(), constructor)"] = Drawing(Domain(Integers(), Strings(), (number, text) => (number, text))),
        ["oneOf(integers(), strings())"] = Drawing(OneOf(Integers().Map(number => (object)number), Strings().Map(text => (object)text))),
        ["integers().filter(even)"] = Drawing(Integers().Filter(number => number % 2 == 0)),
        ["recursive(integers(), inner -> domain(inner, inner, sum))"] =
            Drawing(Recursion.Of(Integers(), inner => Domain(inner, inner, (left, right) => unchecked(left + right)))),
        ["recursive(1, (left, inner) -> left == 0 ? integers() : inner(left - 1))"] =
            Drawing(Recursion.From<int, int>(1, (left, inner) => left == 0 ? Integers() : inner(left - 1))),
    };

    /// <summary>The examples whose domains the C# edition doesn't have yet.</summary>
    private static readonly string[] NotYet =
    [
        "optionals(integers())",
        "steps(start).step(\"add\", integers(), add).step(\"clear\", clear)",
    ];

    [Fact]
    public void Each_example_draws_its_spans()
    {
        foreach (var example in Examples().Where(example => Domains.ContainsKey(example.Domain)))
        {
            var source = Source.Spanned(ChoiceSequence.Parse(example.Choices).Choices);
            var span = source.Open(Label.Draw);
            Domains[example.Domain](source);
            source.Close(span);
            Assert.Equal((example.Domain, example.Spans), (example.Domain, source.Typed.Spans.Text));
        }
    }

    [Fact]
    public void Every_example_is_drawn_or_said_not_yet()
    {
        var domains = Examples().Select(example => example.Domain).ToHashSet();
        Assert.Equal(domains.Order(), Domains.Keys.Concat(NotYet).Distinct().Order());
    }

    private static Func<Source, object?> Drawing<T>(Domain<T> domain) => source => source.Draw(domain);

    private static IEnumerable<(string Domain, string Choices, string Spans)> Examples() =>
        Section("counterexamples", "spans", "examples").AsArray()
            .Select(example => ((string)example!["domain"]!, (string)example["choices"]!, (string)example["spans"]!));
}
