using Proptastic.Running;
using Xunit;

namespace Proptastic.Tests.Running;

/// <summary>What a test framework keeps of a caught try: nothing to forget outside NUnit. Under NUnit, the framework samples hold it.</summary>
public class FrameworksTests
{
    [Fact]
    public void Outside_nunit_there_is_no_mark_and_nothing_to_forget()
    {
        Assert.Null(Frameworks.Mark());
        Frameworks.ForgetSince(null);
        Frameworks.ForgetSince(3);
    }
}
