// The test-first guide's properties, step by step: each step's tests check its own Pages, and the
// failures the guide shows are captured.
using Proptastic.Docs.Support;
using Xunit;
using static Proptastic.Properties;

namespace TestFirst.Stub
{
    [FailsOnPurpose("test-first")]
    public class PagesTests
    {
        // snippet: test-first-every-item
        [Fact]
        public void EveryItemHasAPlace()
        {
            ForAll(Integers().AtLeast(0), Integers().AtLeast(1))
                .Check((items, perPage) =>
                {
                    int pages = Pages.Count(items, perPage);
                    long places = (long)pages * perPage;
                    Assert.True(places >= items, $"{places} places for {items} items");
                });
        }
        // end snippet
    }
}

namespace TestFirst.Pinned
{
    [FailsOnPurpose("test-first")]
    public class PagesTests
    {
        // snippet: test-first-pinned
        [Fact]
        public void EveryItemHasAPlace()
        {
            ForAll(Integers().AtLeast(0), Integers().AtLeast(1))
                .Example(/* items */ 1, /* perPage */ 1)
                .Check((items, perPage) =>
                {
                    int pages = Pages.Count(items, perPage);
                    long places = (long)pages * perPage;
                    Assert.True(places >= items, $"{places} places for {items} items");
                });
        }
        // end snippet
    }
}

namespace TestFirst.Constant
{
    [FailsOnPurpose("test-first")]
    public class PagesTests
    {
        [Fact]
        public void EveryItemHasAPlace()
        {
            ForAll(Integers().AtLeast(0), Integers().AtLeast(1))
                .Example(/* items */ 1, /* perPage */ 1)
                .Check((items, perPage) =>
                {
                    int pages = Pages.Count(items, perPage);
                    long places = (long)pages * perPage;
                    Assert.True(places >= items, $"{places} places for {items} items");
                });
        }
    }
}

namespace TestFirst.OneEach
{
    public class PagesTests
    {
        [Fact]
        public void EveryItemHasAPlace()
        {
            ForAll(Integers().AtLeast(0), Integers().AtLeast(1))
                .Example(/* items */ 1, /* perPage */ 1)
                .Example(/* items */ 2, /* perPage */ 1)
                .Check((items, perPage) =>
                {
                    int pages = Pages.Count(items, perPage);
                    long places = (long)pages * perPage;
                    Assert.True(places >= items, $"{places} places for {items} items");
                });
        }
    }

    [FailsOnPurpose("test-first")]
    public class LastPageTests
    {
        // snippet: test-first-last-page
        [Fact]
        public void TheLastPageIsNeverEmpty()
        {
            ForAll(Integers().AtLeast(0), Integers().AtLeast(1))
                .Check((items, perPage) =>
                {
                    int pages = Pages.Count(items, perPage);
                    long beforeTheLast = (long)(pages - 1) * perPage;
                    Assert.True(
                        beforeTheLast < items, $"{beforeTheLast} before the last page");
                });
        }
        // end snippet
    }
}

namespace TestFirst.RoundDown
{
    [FailsOnPurpose("test-first")]
    public class PagesTests
    {
        [Fact]
        public void EveryItemHasAPlace()
        {
            ForAll(Integers().AtLeast(0), Integers().AtLeast(1))
                .Example(/* items */ 1, /* perPage */ 1)
                .Example(/* items */ 2, /* perPage */ 1)
                .Check((items, perPage) =>
                {
                    int pages = Pages.Count(items, perPage);
                    long places = (long)pages * perPage;
                    Assert.True(places >= items, $"{places} places for {items} items");
                });
        }
    }

    public class LastPageTests
    {
        [Fact]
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
}

namespace TestFirst.RoundUp
{
    [FailsOnPurpose("test-first")]
    public class PagesTests
    {
        [Fact]
        public void EveryItemHasAPlace()
        {
            ForAll(Integers().AtLeast(0), Integers().AtLeast(1))
                .Example(/* items */ 1, /* perPage */ 1)
                .Example(/* items */ 2, /* perPage */ 1)
                .Example(/* items */ 1, /* perPage */ 2)
                .Check((items, perPage) =>
                {
                    int pages = Pages.Count(items, perPage);
                    long places = (long)pages * perPage;
                    Assert.True(places >= items, $"{places} places for {items} items");
                });
        }
    }
}

namespace TestFirst.Green
{
    public class PagesTests
    {
        // snippet: test-first-green-every-item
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
        // end snippet

        // snippet: test-first-green-last-page
        [Fact]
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
        // end snippet
    }
}

namespace TestFirst
{
    public class TestFirstPageTests
    {
        /// <summary>The setting a coding agent runs the tests under.</summary>
        private static readonly Dictionary<string, string> Agent = new() { ["PROPTASTIC_AGENT"] = "1" };

        [Fact]
        public void The_failures_are_the_test_first_pages() =>
            Failing.Capture(
                "test-first",
                new Failing("stub", "TestFirst.Stub.PagesTests.EveryItemHasAPlace"),
                new Failing("agent", "TestFirst.Stub.PagesTests.EveryItemHasAPlace") { Under = Agent },
                new Failing("pinned", "TestFirst.Pinned.PagesTests.EveryItemHasAPlace"),
                new Failing("constant", "TestFirst.Constant.PagesTests.EveryItemHasAPlace"),
                new Failing("last-page", "TestFirst.OneEach.LastPageTests.TheLastPageIsNeverEmpty"),
                new Failing("round-down", "TestFirst.RoundDown.PagesTests.EveryItemHasAPlace"),
                new Failing("round-up", "TestFirst.RoundUp.PagesTests.EveryItemHasAPlace"),
                new Failing("refactor", "TestFirst.Refactor.PagesTests.TheLastPageIsNeverEmpty"),
                new Failing("agrees", "TestFirst.Refactor.ReferenceTests.AgreesWithTheCodeItReplaces"));
    }
}
