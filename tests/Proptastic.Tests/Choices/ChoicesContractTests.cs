using System.Linq;
using Proptastic.Choices;
using Xunit;
using static Proptastic.Tests.Contract.Contract;

namespace Proptastic.Tests.Choices;

/// <summary>
/// The choices' text, held to the contract's <c>counterexamples.choices</c>: every example reads
/// as its values and bounds and is written back as a writer writes it, and every refusal is
/// refused.
/// </summary>
public class ChoicesContractTests
{
    [Fact]
    public void Every_example_reads_as_its_values_and_bounds_and_writes_back()
    {
        var examples = Section("counterexamples", "choices", "examples").AsArray();
        Assert.True(examples.Count >= 10, $"{examples.Count}");
        foreach (var example in examples)
        {
            var text = (string)example!["text"]!;
            var choices = ChoiceSequence.Parse(text);
            Assert.Equal(Numbers(example["values"]!), choices.Choices.Select(choice => choice.Value));
            Assert.Equal(Numbers(example["bounds"]!), choices.Choices.Select(choice => choice.Bound));
            var writes = (string?)example["writes"] ?? text;
            Assert.Equal(writes, choices.ToString());
            Assert.Equal(writes, new ChoiceSequence(choices.Choices).Text);
            Assert.Equal(text, choices.Text);
        }
    }

    [Fact]
    public void Every_refusal_is_refused()
    {
        var refused = Section("counterexamples", "choices", "refused").AsArray();
        Assert.True(refused.Count >= 18, $"{refused.Count}");
        foreach (var text in refused)
        {
            Assert.Throws<ChoicesException>(() => ChoiceSequence.Parse((string)text!));
        }
    }

    private static ulong[] Numbers(System.Text.Json.Nodes.JsonNode list) =>
        [.. list.AsArray().Select(number => ulong.Parse((string)number!, System.Globalization.CultureInfo.InvariantCulture))];
}
