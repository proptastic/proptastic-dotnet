// Refactoring with properties: Pages.Count's two divisions made one, which the last-page property
// catches at no items, the fix, and the refactor checked against the code it replaces.
using Proptastic.Docs.Support;
using Xunit;
using static Proptastic.Properties;

namespace TestFirst.Refactor
{
    // snippet: test-first-refactor
    /// <summary>
    /// How many pages a list of items needs, a number of items to a page.
    /// </summary>
    public static class Pages
    {
        public static int Count(int items, int perPage)
        {
            return (items - 1) / perPage + 1;
        }
    }
    // end snippet

    // snippet: test-first-pages-before
    /// <summary>
    /// The pages a list needs, as the code said it before the refactor.
    /// </summary>
    public static class PagesBefore
    {
        public static int Count(int items, int perPage)
        {
            return items / perPage + (items % perPage == 0 ? 0 : 1);
        }
    }
    // end snippet

    /// <summary>The refactor to one division, which the second property catches.</summary>
    public class PagesTests
    {
        [Fact]
        public void EveryItemHasAPlace()
        {
            ForAll(Integers().AtLeast(0), Integers().AtLeast(1))
                .Example(/* items */ 1, /* perPage */ 1)
                .Example(/* items */ 2, /* perPage */ 1)
                .Example(/* items */ 1, /* perPage */ 2)
                .Example(/* items */ 623409131, /* perPage */ 1524074518)
                .Check((items, perPage) =>
                {
                    int pages = Pages.Count(items, perPage);
                    long places = (long)pages * perPage;
                    Assert.True(places >= items, $"{places} places for {items} items");
                });
        }

        [Fact, FailsOnPurpose("test-first")]
        public void TheLastPageIsNeverEmpty()
        {
            ForAll(Integers().AtLeast(0), Integers().AtLeast(1))
                .Example(/* items */ 2, /* perPage */ 2)
                .Check((items, perPage) =>
                {
                    int pages = Pages.Count(items, perPage);
                    long beforeTheLast = (long)(pages - 1) * perPage;
                    Assert.True(
                        beforeTheLast < items, $"{beforeTheLast} before the last page");
                });
        }
    }

    /// <summary>The refactor checked against the code it replaces, which it disagrees with at no items.</summary>
    public class ReferenceTests
    {
        // snippet: test-first-agrees
        [Fact, FailsOnPurpose("test-first")]
        public void AgreesWithTheCodeItReplaces()
        {
            ForAll(Integers().AtLeast(0), Integers().AtLeast(1))
                .Check((items, perPage) =>
                {
                    int before = PagesBefore.Count(items, perPage);
                    Assert.Equal(before, Pages.Count(items, perPage));
                });
        }
        // end snippet
    }
}

namespace TestFirst.Refactored
{
    // snippet: test-first-refactored
    /// <summary>
    /// How many pages a list of items needs, a number of items to a page.
    /// </summary>
    public static class Pages
    {
        public static int Count(int items, int perPage)
        {
            return items == 0 ? 0 : (items - 1) / perPage + 1;
        }
    }
    // end snippet

    /// <summary>The refactor done right: both properties pass, and it agrees with the code it replaces.</summary>
    public class PagesTests
    {
        [Fact]
        public void EveryItemHasAPlace()
        {
            ForAll(Integers().AtLeast(0), Integers().AtLeast(1))
                .Example(/* items */ 1, /* perPage */ 1)
                .Example(/* items */ 2, /* perPage */ 1)
                .Example(/* items */ 1, /* perPage */ 2)
                .Example(/* items */ 623409131, /* perPage */ 1524074518)
                .Check((items, perPage) =>
                {
                    int pages = Pages.Count(items, perPage);
                    long places = (long)pages * perPage;
                    Assert.True(places >= items, $"{places} places for {items} items");
                });
        }

        // snippet: test-first-refactored-last-page
        [Fact]
        public void TheLastPageIsNeverEmpty()
        {
            ForAll(Integers().AtLeast(0), Integers().AtLeast(1))
                .Example(/* items */ 2, /* perPage */ 2)
                .Example(/* items */ 0, /* perPage */ 2)
                .Check((items, perPage) =>
                {
                    int pages = Pages.Count(items, perPage);
                    long beforeTheLast = (long)(pages - 1) * perPage;
                    Assert.True(
                        beforeTheLast < items, $"{beforeTheLast} before the last page");
                });
        }
        // end snippet

        [Fact]
        public void AgreesWithTheCodeItReplaces()
        {
            ForAll(Integers().AtLeast(0), Integers().AtLeast(1))
                .Check((items, perPage) =>
                {
                    int before = Refactor.PagesBefore.Count(items, perPage);
                    Assert.Equal(before, Pages.Count(items, perPage));
                });
        }
    }
}
