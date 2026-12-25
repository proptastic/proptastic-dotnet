using Proptastic.Search;
using Xunit;

namespace Proptastic.Tests.Search;

/// <summary>
/// <see cref="Compares"/> as threads of the code under test reach it: a comparison claims its
/// places, then writes them, and the search may read between the two, or after a thread of an
/// input before has claimed past the table. Each test stops a comparison between its claim and
/// its write by claiming alone.
/// </summary>
[Collection(nameof(OneMap))]
public class ComparesTests
{
    [Fact]
    public void A_string_claimed_but_not_yet_written_is_read_as_none()
    {
        Compares.Keep(true);
        try
        {
            Compares.Equality("drawn", "magic");
            Assert.Equal(1, Compares.ClaimText());
            Compares.Equality("drawn", "other");
            Assert.Equal(["magic", null, "other"], Compares.KeptTexts.ToArray());
            var guide = new Guide(new Proptastic.Random.Splittable(1), []);
            guide.Compared(Compares.KeptNumbers, Compares.KeptTexts);
        }
        finally
        {
            Compares.Keep(false);
        }
    }

    [Fact]
    public void Claims_past_the_table_are_refused_and_never_read()
    {
        Compares.Keep(true);
        try
        {
            for (var claim = 0; claim < Compares.Table; claim++)
            {
                Assert.Equal(claim, Compares.ClaimText());
                Assert.Equal(claim * 2, Compares.ClaimNumbers(2));
            }
            Assert.Equal(-1, Compares.ClaimText());
            Assert.Equal(-1, Compares.ClaimNumbers(1));
            Compares.Equality("drawn", "late");
            Compares.Icmp(1, 2);
            Assert.Equal(Compares.Table, Compares.KeptTexts.Length);
            Assert.Equal(Compares.Table * 2, Compares.KeptNumbers.Length);
        }
        finally
        {
            Compares.Keep(false);
        }
    }

    [Fact]
    public void A_thread_of_the_input_before_that_claims_after_it_ended_never_writes_past_the_table()
    {
        Compares.Keep(true);
        try
        {
            // Counted while the input before ran, and placed once the next had filled the table.
            Assert.True(Compares.Counted());
            Compares.Keep(true);
            for (var comparison = 0; comparison < Compares.Table; comparison++)
            {
                Compares.Icmp(comparison, -1);
            }
            Assert.Equal(-1, Compares.Placed(2));
            Assert.Equal(Compares.Table * 2, Compares.KeptNumbers.Length);
            Assert.Equal(Compares.Table - 1, Compares.KeptNumbers[^2]);
        }
        finally
        {
            Compares.Keep(false);
        }
    }
}
