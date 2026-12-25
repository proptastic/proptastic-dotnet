using System.Reflection;
using System.Reflection.Emit;
using Proptastic.Search;
using Xunit;

namespace Proptastic.Tests.Search;

/// <summary>The tests that count into <see cref="Probes"/>, the process's one map, which run one at a time.</summary>
[CollectionDefinition(nameof(OneMap), DisableParallelization = true)]
public sealed class OneMap;

/// <summary><see cref="Probes"/>: edges counted into 65,536 counters, each saturating (decision 66).</summary>
[Collection(nameof(OneMap))]
public class ProbesTests
{
    [Fact]
    public void An_edge_is_counted_from_the_probe_before()
    {
        Probes.Clear();
        Probes.Hit(10);
        Probes.Hit(20);
        Assert.Equal(1, Probes.Live[10]);
        Assert.Equal(1, Probes.Live[20 ^ 5]);
        Assert.Equal(2, Count());
        Probes.Clear();
        Assert.Equal(0, Count());
    }

    [Fact]
    public void A_counter_saturates_rather_than_wrapping()
    {
        Probes.Clear();
        for (var time = 0; time < 300; time++)
        {
            Probes.Hit(0);
        }
        Assert.Equal(255, Probes.Live[0]);
        Probes.Clear();
    }

    [Fact]
    public void A_search_counts_each_edge_once_however_often_it_is_reached()
    {
        var reached = new Reached(4);
        Probes.Clear();
        Probes.Hit(10);
        Probes.Hit(20);
        Assert.Equal(2, reached.Took());
        Probes.Clear();
        Probes.Hit(10);
        Probes.Hit(30);
        Assert.Equal(1, reached.Took());
        Assert.Equal(3, reached.Edges);
        Probes.Clear();
    }

    [Fact]
    public void A_search_with_no_probes_loaded_reads_nothing()
    {
        var reached = new Reached(0);
        Probes.Clear();
        Probes.Hit(10);
        Assert.False(reached.Counting);
        Assert.Equal(0, reached.Took());
        Assert.Equal(0, reached.Edges);
        Probes.Clear();
    }

    [Fact]
    public void The_probes_loaded_are_the_rewritten_assemblies()
    {
        Assert.Equal(0, Probes.Loaded(typeof(ProbesTests).Assembly));
        var probed = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("Probed"), AssemblyBuilderAccess.Run);
        probed.SetCustomAttribute(new CustomAttributeBuilder(typeof(ProbedAttribute).GetConstructor([typeof(int)])!, [7]));
        Assert.Equal(7, Probes.Loaded(probed));
    }

    private static int Count()
    {
        var reached = 0;
        foreach (var count in Probes.Live)
        {
            reached += count == 0 ? 0 : 1;
        }
        return reached;
    }
}
