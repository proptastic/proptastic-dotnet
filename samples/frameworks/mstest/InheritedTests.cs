using static Proptastic.Properties;

// A test two classes inherit is a property of each, named by the class that runs it (decision
// 214): the frameworks script checks each has its own event, as events.txt lists.
public abstract class Sorting
{
    [TestMethod]
    public void Sorting_keeps_the_count() =>
        ForAll(Lists(Integers())).Check(xs => Assert.AreEqual(xs.Count, xs.Order().Count()));
}

[TestClass]
public class ListSorting : Sorting;

[TestClass]
public class ArraySorting : Sorting;
