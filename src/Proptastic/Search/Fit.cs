using System.Collections.Generic;

namespace Proptastic.Search;

/// <summary>
/// A domain that can say the choices that draw a value a search was compared with (decision 71):
/// an integer's, as the choice its own order gives the number, so 1000 goes into an int's choice
/// as 1999; a string's, as the flags and characters that draw it.
/// </summary>
internal interface IFitting
{
    /// <summary>The choices that draw <paramref name="number"/>; null where this domain can't.</summary>
    IReadOnlyList<ulong>? Fitted(long number);

    /// <summary>The choices that draw <paramref name="text"/>; null where this domain can't.</summary>
    IReadOnlyList<ulong>? Fitted(string text);
}

/// <summary>Where a draw of a domain that can fit a value took its choices: from <paramref name="From"/> to before <paramref name="To"/>.</summary>
internal sealed record Fit(int From, int To, IFitting Domain);
