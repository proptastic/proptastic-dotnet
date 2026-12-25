using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Proptastic.Running;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Report;

/// <summary>The <c>rerun</c> fact, and the test's id it's made from, its class read from the stack.</summary>
public class RerunTests
{
    private static readonly Identity Sorting = new(typeof(RerunTests), "Sorting_keeps_size");

    private static string[] Facts(Action property) => Assert.Throws<PropertyFailedException>(property).Message.Split('\n')[1..];

    [Fact]
    public void A_failure_under_xunit_on_the_testing_platform_ends_with_dotnet_tests_line()
    {
        var facts = Facts(() => ForAll(Integers()).Check(number => Assert.True(number < 100)));
        Assert.Matches(
            "^ +rerun: PROPTASTIC_SEED=0x[0-9a-f]+ dotnet test --filter-method "
            + "'Proptastic.Tests.Report.RerunTests.A_failure_under_xunit_on_the_testing_platform_ends_with_dotnet_tests_line'$",
            facts[^1]);
    }

    [Fact]
    public void A_chain_that_fixes_its_seed_has_no_rerun_line()
    {
        var facts = Facts(() => ForAll(Integers()).Seed(1).Check(number => Assert.True(number < 100)));
        Assert.DoesNotContain(facts, fact => fact.Contains("rerun:", StringComparison.Ordinal));
    }

    [Fact]
    public async Task An_async_check_is_named_by_the_class_it_is_written_in()
    {
        var failure = await Assert.ThrowsAsync<PropertyFailedException>(
            () => ForAll(Integers()).CheckAsync(async number => { await Task.Yield(); Assert.True(number < 100); }));
        Assert.Contains(
            "--filter-method 'Proptastic.Tests.Report.RerunTests.An_async_check_is_named_by_the_class_it_is_written_in'",
            failure.Message,
            StringComparison.Ordinal);
    }

    [Fact]
    public void The_test_calling_is_found_from_a_lambda_in_it()
    {
        Identity? found = null;
        Action inLambda = () => found = Identity.Of("The_test_calling_is_found_from_a_lambda_in_it");
        inLambda();
        Assert.Equal("Proptastic.Tests.Report.RerunTests#The_test_calling_is_found_from_a_lambda_in_it", found?.Id);
    }

    [Fact]
    public void A_nested_class_is_named_after_its_outer_one()
    {
        Assert.Equal("Proptastic.Tests.Report.RerunTests+Nested#Inside", Nested.Found()?.Id);
    }

    [Fact]
    public void Each_host_has_its_own_line()
    {
        var seed = new Seed(0x5eed);
        Assert.Equal(
            "PROPTASTIC_SEED=0x5eed dotnet test --filter 'FullyQualifiedName=Proptastic.Tests.Report.RerunTests.Sorting_keeps_size'",
            Rerun.Line(Sorting, seed, Host.VsTest));
        Assert.Equal(
            "PROPTASTIC_SEED=0x5eed dotnet test --filter-method 'Proptastic.Tests.Report.RerunTests.Sorting_keeps_size'",
            Rerun.Line(Sorting, seed, Host.XunitOnTestingPlatform));
        Assert.Equal(
            "PROPTASTIC_SEED=0x5eed dotnet test --filter 'FullyQualifiedName=Proptastic.Tests.Report.RerunTests.Sorting_keeps_size'",
            Rerun.Line(Sorting, seed, Host.NUnitOnTestingPlatform));
        Assert.Equal(
            "PROPTASTIC_SEED=0x5eed dotnet test --filter 'FullyQualifiedName=Proptastic.Tests.Report.RerunTests.Sorting_keeps_size'",
            Rerun.Line(Sorting, seed, Host.MSTestOnTestingPlatform));
        Assert.Null(Rerun.Line(Sorting, seed, Host.Unknown));
        Assert.Null(Rerun.Line(null, seed, Host.VsTest));
    }

    [Fact]
    public void The_host_is_found_from_the_entry_assembly_and_the_framework_loaded()
    {
        Assert.Equal(Host.VsTest, Hosts.Of("testhost", entryIsTests: false, new HashSet<string> { "nunit.framework" }));
        Assert.Equal(Host.XunitOnTestingPlatform, Hosts.Of("Bank.Tests", entryIsTests: true, new HashSet<string> { "xunit.v3.core" }));
        Assert.Equal(
            Host.XunitOnTestingPlatform,
            Hosts.Of("Bank.Tests", entryIsTests: true, new HashSet<string> { "xunit.v3.core" }, ["Bank.Tests.dll", "--internal-msbuild-node", "x"]));
        Assert.Equal(Host.VsTest, Hosts.Of("Bank.Tests", entryIsTests: true, new HashSet<string> { "xunit.v3.core" }, ["Bank.Tests.dll", "@@", "/tmp/a.tmp"]));
        Assert.Equal(Host.VsTest, Hosts.Of("Bank.Tests", entryIsTests: true, new HashSet<string> { "xunit.v3.core" }, ["Bank.Tests.dll", "-automated"]));
        Assert.Equal(Host.NUnitOnTestingPlatform, Hosts.Of("Bank.Tests", entryIsTests: true, new HashSet<string> { "nunit.framework" }));
        Assert.Equal(
            Host.MSTestOnTestingPlatform,
            Hosts.Of("Bank.Tests", entryIsTests: true, new HashSet<string> { "Microsoft.VisualStudio.TestPlatform.TestFramework" }));
        Assert.Equal(Host.MSTestOnTestingPlatform, Hosts.Of("Bank.Tests", entryIsTests: true, new HashSet<string> { "MSTest.TestFramework" }));
        Assert.Equal(Host.Unknown, Hosts.Of("Bank.Tests", entryIsTests: true, new HashSet<string> { "TUnit.Core" }));
        Assert.Equal(Host.Unknown, Hosts.Of("ReSharperTestRunner", entryIsTests: false, new HashSet<string> { "nunit.framework" }));
    }

    [Fact]
    public void This_run_is_xunit_on_the_testing_platform() =>
        Assert.Equal(Host.XunitOnTestingPlatform, Hosts.Of(typeof(RerunTests).Assembly));

    [Fact]
    public void A_quote_is_closed_escaped_and_opened_again()
    {
        Assert.Equal("'it'\\''s'", Rerun.Quoted("it's"));
    }

    private static class Nested
    {
        internal static Identity? Found() => Identity.Of("Inside");
    }
}
