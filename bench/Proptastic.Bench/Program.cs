using System;
using System.Linq;
using Proptastic.Bench;
using static Proptastic.Bench.Scenario;
using static Proptastic.Properties;

// The seed every scenario draws from, so two runs time the same work.
const ulong seed = 0x5eed;

return Bench.Run(
    [
        Passes("integer", () => ForAll(Integers()).Id("integer").Seed(seed).Check(n => Holds(n == n + 0))),
        Passes("integers", FourIntegers),
        Passes("list", () => ForAll(Lists(Integers())).Id("list").Seed(seed)
            .Check(list => Holds(list.Order().Count() == list.Count))),
        Passes("string", () => ForAll(Strings()).Id("string").Seed(seed)
            .Check(text => Holds(text.EnumerateRunes().Count() <= text.Length))),
        Passes("strings", () => ForAll(Lists(Strings())).Id("strings").Seed(seed)
            .Check(texts => Holds(texts.All(text => text.Length <= string.Concat(texts).Length)))),
        Passes("pattern", () => ForAll(Strings().Matching("[a-z]{1,8}@[a-z]{1,8}\\.(com|org)"))
            .Id("pattern").Seed(seed).Check(address => Holds(address.Contains('@')))),
        Passes("map", () => ForAll(Integers().Map(n => new[] { n, n })).Id("map").Seed(seed)
            .Check(pair => Holds(pair.Length == 2))),
        Passes("filter", () => ForAll(Integers().Filter(n => n % 2 == 0)).Id("filter").Seed(seed)
            .Check(n => Holds(n % 2 == 0))),
        Passes("assume", Assumed),
        Passes("steps", () => Counter("steps", "never below 0", total => total.Value >= 0)),
        Passes("every-state", () => Shop(5)),
        Passes("suite", Suite),
        FailsOn("shrink-integer", () => ForAll(Integers()).Id("shrink-integer").Seed(seed)
            .Check(n => Holds(n < 1_000))),
        FailsOn("shrink-list", () => ForAll(Lists(Integers())).Id("shrink-list").Seed(seed)
            .Check(list => Holds(list.Sum(n => (long)n) < 1_000))),
        FailsOn("shrink-string", () => ForAll(Strings()).Id("shrink-string").Seed(seed)
            .Check(text => Holds(text.EnumerateRunes().Count() < 5))),
        FailsOn("shrink-steps", () => Counter("shrink-steps", "under 20", total => total.Value < 20)),
        new("every-state-100", Fails: false, Slow: true, () => Shop(100)),
    ],
    args);

static void Holds(bool held)
{
    if (!held)
    {
        throw new InvalidOperationException("it doesn't hold");
    }
}

// As many properties as a large project has, one try each: what each costs besides its tries.
static void Suite()
{
    foreach (var index in Enumerable.Range(0, 300))
    {
        ForAll(Integers()).Id($"suite-{index}").Seed(seed).Tries(1).Check(n => Holds(n == n + 0));
    }
}

static void FourIntegers() =>
    ForAll(Integers(), Integers(), Integers(), Integers())
        .Id("integers")
        .Seed(seed)
        .Check((a, b, c, d) => Holds((a ^ b ^ c ^ d) == (d ^ c ^ b ^ a)));

static void Assumed() =>
    ForAll(Integers()).Id("assume").Seed(seed).Check(n =>
    {
        Assume(n % 2 == 0);
        Holds(n % 2 == 0);
    });

static void Counter(string id, string invariant, Func<Total, bool> holds) =>
    ForAll(Steps(() => new Total())
            .Step("add", Integers<long>().AtLeast(0).AtMost(9), (total, n) => total.Value += n)
            .Step("clear", total => total.Value = 0)
            .Invariant(invariant, holds))
        .Seed(seed)
        .Check(id);

static void Shop(long most)
{
    var gold = Integers<long>().AtLeast(1).AtMost(most);
    ForAll(Steps(() => new Purchase())
            .Step("pay", gold, (purchase, paid) =>
            {
                Assume(purchase.Paid + paid <= most * 4);
                purchase.Paid += paid;
            })
            .Step("refund", gold, (purchase, back) => purchase.Refund(back))
            .Invariant("never refund more than was paid", shop => shop.Refunded <= shop.Paid))
        .Seed(seed)
        .InEveryState(shop => (shop.Paid, shop.Refunded))
        .Limit(100_000_000)
        .Check("every-state");
}

/// <summary>A running total.</summary>
internal sealed class Total
{
    public long Value { get; set; }
}

/// <summary>What a shop took and gave back.</summary>
internal sealed class Purchase
{
    public long Paid { get; set; }

    public long Refunded { get; private set; }

    public void Refund(long gold)
    {
        if (gold <= Paid - Refunded)
        {
            Refunded += gold;
        }
    }
}
