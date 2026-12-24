using Xunit;

namespace Proptastic.Tests;

public class LibraryTests
{
    [Fact]
    public void The_vocabulary_is_one_static_class_in_its_own_namespace()
    {
        var vocabulary = typeof(Properties);
        Assert.True(vocabulary.IsAbstract && vocabulary.IsSealed);
        Assert.Equal("Proptastic", vocabulary.Namespace);
    }
}
