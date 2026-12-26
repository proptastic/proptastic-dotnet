// What a page keeps of a pass's `slow` warning: the seconds it took are the kept run's, and a page
// that shows no warning isn't given one by a run on a busy machine.
using Proptastic.Docs.Support;
using Xunit;

namespace Proptastic.Docs.Pages;

public class SecondsTests
{
    private const string Followed = "followed spec Reserve 1 on 1,000 runs\n  how sure: 0 of 1,000 runs failed\n";

    private static string Slow(string seconds) =>
        "proptastic: the desk follows the spec drew slowly (seed 0x5eed)\n"
        + $"  ! slow: drawing the first 100 tries' values took {seconds} s, not counting the checks\n"
        + "  ! or say why it's fine: |> allow \"slow\" \"…\"\n";

    [Fact]
    public void A_warning_keeps_the_seconds_of_the_run_that_wrote_it() =>
        Assert.Equal(Slow("6.1"), Seconds.Kept(Slow("6.1"), Slow("2.7")));

    [Fact]
    public void A_page_with_no_warning_gets_none_from_a_busy_machine() =>
        Assert.Equal(Followed, Seconds.Kept(Followed, Slow("1.3") + Followed));

    [Fact]
    public void A_first_capture_keeps_its_warning() =>
        Assert.Equal(Slow("1.3") + Followed, Seconds.Kept("", Slow("1.3") + Followed));

    [Fact]
    public void What_else_changed_is_still_what_the_run_makes_now()
    {
        var now = Slow("1.3") + Followed.Replace("1,000 runs", "2,000 runs", StringComparison.Ordinal);
        Assert.Equal(Followed.Replace("1,000 runs", "2,000 runs", StringComparison.Ordinal), Seconds.Kept(Followed, now));
    }
}
