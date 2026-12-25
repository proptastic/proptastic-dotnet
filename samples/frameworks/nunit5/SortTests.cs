// NUnit 5 gives out a read-only copy of the failed assertions NUnit 4 gave out as its own list,
// so it has a sample of its own: its failure must be the one the property reports.
using NUnit.Framework;
using static Proptastic.Properties;

public class SortTests
{
    [Test]
    public void Sort_keeps_size() =>
        ForAll(Lists(Integers())).Check(xs => Assert.That(Sort(xs), Has.Count.EqualTo(xs.Count)));

    /// <summary>A sort with a bug: a set drops repeated values.</summary>
    private static List<int> Sort(IReadOnlyList<int> xs) => [.. new SortedSet<int>(xs)];
}
