// The README's check that awaits: a store whose round trip keeps what it's given, so the property
// passes, as the README shows it.
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Docs.Readme;

public class SavedOrdersTests
{
    private readonly Store store = new();

    // snippet: readme-async
    [Fact]
    public async Task SavedOrdersLoad()
    {
        await ForAll(Lists(Integers()))
            .CheckAsync(async xs => Assert.Equal(xs, await store.RoundTrip(xs)));
    }
    // end snippet

    /// <summary>A store that saves a list and loads it back, as one with a disk or a database would.</summary>
    private sealed class Store
    {
        private List<int> saved = [];

        internal async Task<List<int>> RoundTrip(List<int> orders)
        {
            await Task.Yield();
            saved = [.. orders];
            return [.. saved];
        }
    }
}
