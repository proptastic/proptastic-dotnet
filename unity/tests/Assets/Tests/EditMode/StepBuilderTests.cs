using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using static Proptastic.Properties;

namespace Proptastic.Tests
{
    /// <summary>A bank's steps, written by the step builder, the generator the package labels RoslynAnalyzer.</summary>
    [StepBuilder]
    public interface IBanking
    {
        void Deposit(string person, long amount);

        long Withdraw(long amount, string from);
    }

    public sealed class Bank : IBanking
    {
        public Dictionary<string, long> Balances { get; } = new Dictionary<string, long>();

        public void Deposit(string person, long amount) => Balances[person] = Held(person) + amount;

        public long Withdraw(long amount, string from) => Balances[from] = Held(from) - amount;

        private long Held(string person) => Balances.TryGetValue(person, out var held) ? held : 0;
    }

    public class StepBuilderTests
    {
        [Test]
        public void A_built_step_draws_its_arguments_and_pins_as_a_typed_call()
        {
            var failure = Assert.Throws<PropertyFailedException>(() =>
                ForAll(
                    BankingSteps.Steps(() => new Bank())
                        .Deposit(Elements("alice"), Integers<long>().AtLeast(0).AtMost(100))
                        .Withdraw(Integers<long>().AtLeast(0).AtMost(100), Elements("alice"))
                        .Invariant("never overdrawn", bank => bank.Balances.Values.All(cents => cents >= 0)))
                    .Seed(1)
                    .Check());
            StringAssert.Contains("1. Withdraw(1, \"alice\")", failure.Message);
            StringAssert.Contains(".Example(Withdraw(1L, \"alice\"))", failure.Message);
        }
    }
}
