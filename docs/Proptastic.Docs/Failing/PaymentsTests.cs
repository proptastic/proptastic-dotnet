// When a write fails: a payment tried again under a key of its own each time, which a bank that
// charged before timing out charges twice, and tried again under the order's one key.
using Proptastic.Docs.Support;
using Xunit;
using static Proptastic.Properties;

namespace FailingWrites;

// snippet: failing-fake-bank
/// <summary>
/// A bank whose first calls fail, before the charge or after it.
/// </summary>
public sealed class Bank(int fails, bool charged)
{
    private readonly Dictionary<string, int> charges = [];
    private int calls;

    /// <summary>Charges once for each key, however often it's asked.</summary>
    public void Charge(string key, int cents)
    {
        var failing = calls++ < fails;
        if (!failing || charged)
        {
            charges[key] = cents;
        }
        if (failing)
        {
            throw new TimeoutException("timed out");
        }
    }

    public int Total => charges.Values.Sum();
}
// end snippet

public class PaymentsTests
{
    // snippet: failing-pay-again
    /// <summary>
    /// Pays the order, trying again when the call times out: up to three tries.
    /// </summary>
    static void Pay(Bank bank, string order, int cents)
    {
        for (var tries = 1; ; tries++)
        {
            try
            {
                bank.Charge($"{order}/{tries}", cents);
                return;
            }
            catch (TimeoutException) when (tries < 3)
            {
                // try again
            }
        }
    }
    // end snippet

    // snippet: failing-charged-once
    [Fact, FailsOnPurpose("failing")]
    public void AnOrderIsChargedOnce()
    {
        ForAll(
                Integers().AtLeast(1).AtMost(100_000),
                Integers().AtLeast(0).AtMost(2),
                Booleans())
            .Check((cents, fails, charged) =>
            {
                var bank = new Bank(fails, charged);
                Pay(bank, "order-1", cents);
                Assert.Equal(cents, bank.Total);
            });
    }
    // end snippet

    // snippet: failing-pay-once
    /// <summary>
    /// Pays the order under one key, so the bank knows a retry: up to three
    /// tries.
    /// </summary>
    static void PayOnce(Bank bank, string order, int cents)
    {
        for (var tries = 1; ; tries++)
        {
            try
            {
                bank.Charge(order, cents);
                return;
            }
            catch (TimeoutException) when (tries < 3)
            {
                // try again
            }
        }
    }
    // end snippet

    [Fact]
    public void AnOrderPaidUnderOneKeyIsChargedOnce()
    {
        ForAll(
                Integers().AtLeast(1).AtMost(100_000),
                Integers().AtLeast(0).AtMost(2),
                Booleans())
            .Check((cents, fails, charged) =>
            {
                var bank = new Bank(fails, charged);
                PayOnce(bank, "order-1", cents);
                Assert.Equal(cents, bank.Total);
            });
    }
}
