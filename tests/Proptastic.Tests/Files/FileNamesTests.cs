using System.Linq;
using Proptastic.Files;
using Xunit;
using static Proptastic.Tests.Contract.Contract;

namespace Proptastic.Tests.Files;

/// <summary>The names of what's kept for a property, held to the contract's goldens (decision 90).</summary>
public class FileNamesTests
{
    [Fact]
    public void Each_golden_property_has_the_contracts_name()
    {
        var golden = Section("names", "golden").AsArray().Select(entry => ((string)entry!["property"]!, (string)entry["name"]!)).ToList();
        Assert.NotEmpty(golden);
        Assert.Equal(golden, golden.Select(entry => (entry.Item1, FileNames.Of(entry.Item1))));
    }

    [Fact]
    public void A_csharp_id_keeps_its_dots_and_writes_its_hash_and_plus_as_underscores()
    {
        Assert.StartsWith("Bank.AccountTests_Inner_Keeps_the_total-", FileNames.Of("Bank.AccountTests+Inner#Keeps_the_total"), System.StringComparison.Ordinal);
    }
}
