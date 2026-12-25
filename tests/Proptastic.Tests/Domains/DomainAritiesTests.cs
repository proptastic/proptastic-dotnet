using Proptastic.Choices;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Domains;

/// <summary>
/// <c>Domain(…)</c> combines one to six domains, as Java's does: each a field of one record, drawn in
/// the order written.
/// </summary>
public class DomainAritiesTests
{
    [Fact]
    public void One_domain_is_a_record_of_one_field() =>
        Assert.Equal(
            ("draw[0,1){record[0,1){field[0,1)}}", -3),
            Drawn("6/4294967295", Domain(Integers(), number => number)));

    [Fact]
    public void Six_domains_are_six_fields_drawn_in_order() =>
        Assert.Equal(
            ("draw[0,6){record[0,6){field[0,1) field[1,2) field[2,3) field[3,4) field[4,5) field[5,6)}}", "-1 1 -2 2 -3 3"),
            Drawn(
                "2/4294967295 1/4294967295 4/4294967295 3/4294967295 6/4294967295 5/4294967295",
                Domain(Integers(), Integers(), Integers(), Integers(), Integers(), Integers(), (a, b, c, d, e, f) => $"{a} {b} {c} {d} {e} {f}")));

    [Fact]
    public void Four_and_five_domains_make_from_each() =>
        ForAll(
                Domain(Integers(), Integers(), Integers(), Integers(), (a, b, c, d) => (a, b, c, d)),
                Domain(Integers(), Integers(), Integers(), Integers(), Integers(), (a, b, c, d, e) => (a, b, c, d, e)))
            .Tries(20)
            .Check((four, five) => Assert.Equal(five.d, five.Item4));

    [Fact]
    public void A_refused_part_refuses_the_whole() =>
        Assert.NotNull(Domain(Integers(), Integers(), Integers(), Integers().AtLeast(2).AtMost(1), (a, b, c, d) => a).Refusal);

    /// <summary>The spans and the value <paramref name="domain"/> draws from <paramref name="choices"/>, as a property's only draw.</summary>
    private static (string Spans, T Value) Drawn<T>(string choices, Domain<T> domain)
    {
        var source = Source.Spanned(ChoiceSequence.Parse(choices).Choices);
        var span = source.Open(Label.Draw);
        var value = source.Draw(domain);
        source.Close(span);
        return (source.Typed.Spans.Text, value);
    }
}
