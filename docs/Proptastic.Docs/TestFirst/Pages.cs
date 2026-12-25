// The test-first guide's steps, each its own Pages: from a stub that returns 0 to the code that
// passes both properties.

namespace TestFirst.Stub
{
    // snippet: test-first-stub
    /// <summary>
    /// How many pages a list of items needs, a number of items to a page.
    /// </summary>
    public static class Pages
    {
        public static int Count(int items, int perPage)
        {
            return 0;
        }
    }
    // end snippet
}

namespace TestFirst.Pinned
{
    /// <summary>
    /// How many pages a list of items needs, a number of items to a page.
    /// </summary>
    public static class Pages
    {
        public static int Count(int items, int perPage)
        {
            return 0;
        }
    }
}

namespace TestFirst.Constant
{
    /// <summary>
    /// How many pages a list of items needs, a number of items to a page.
    /// </summary>
    public static class Pages
    {
        public static int Count(int items, int perPage)
        {
            return 1;
        }
    }
}

namespace TestFirst.OneEach
{
    // snippet: test-first-one-each
    /// <summary>
    /// How many pages a list of items needs, a number of items to a page.
    /// </summary>
    public static class Pages
    {
        public static int Count(int items, int perPage)
        {
            return items;
        }
    }
    // end snippet
}

namespace TestFirst.RoundDown
{
    // snippet: test-first-round-down
    /// <summary>
    /// How many pages a list of items needs, a number of items to a page.
    /// </summary>
    public static class Pages
    {
        public static int Count(int items, int perPage)
        {
            return items / perPage;
        }
    }
    // end snippet
}

namespace TestFirst.RoundUp
{
    // snippet: test-first-round-up
    /// <summary>
    /// How many pages a list of items needs, a number of items to a page.
    /// </summary>
    public static class Pages
    {
        public static int Count(int items, int perPage)
        {
            return (items + perPage - 1) / perPage;
        }
    }
    // end snippet
}

namespace TestFirst.Green
{
    // snippet: test-first-green
    /// <summary>
    /// How many pages a list of items needs, a number of items to a page.
    /// </summary>
    public static class Pages
    {
        public static int Count(int items, int perPage)
        {
            return items / perPage + (items % perPage == 0 ? 0 : 1);
        }
    }
    // end snippet
}
