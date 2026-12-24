using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Domains;

public class PicksTests
{
    [Fact]
    public void Elements_of_nothing_are_refused_not_drawn()
    {
        var source = Source.Random(1);
        source.Draw(Elements<int>());
        Assert.Equal("proptastic: Elements(…) needs at least one value", source.Refusal);
    }

    [Fact]
    public void One_of_no_domain_is_refused_not_drawn()
    {
        var source = Source.Random(1);
        source.Draw(OneOf<int>());
        Assert.Equal("proptastic: OneOf(…) needs at least one domain", source.Refusal);
    }
}
