// The deadlock guide's desk: a book's position under its lock, the desk the guide inherits, which
// locks the books in the order it's given them, and the fix, which locks them in one order.
using Proptastic;
using static Proptastic.Properties;
using Lock = Proptastic.Sync.Lock;

namespace Deadlock;

/// <summary>One book's position in a stock, its limit, and the lock that guards them.</summary>
public sealed class Book(string name, long start, long limit, Lock guard)
{
    public Book(string name, long start, long limit)
        : this(name, start, limit, Lock(name))
    {
    }

    public string Name => name;

    public long Position { get; private set; } = start;

    public long Limit => limit;

    // snippet: deadlock-book
    /// <summary>
    /// Runs <c>work</c> holding this book's lock, waiting for it if need be.
    /// </summary>
    public void WhileLocked(Action work)
    {
        using (guard.EnterScope())
        {
            work();
        }
    }

    /// <summary>
    /// Moves <c>quantity</c> to <c>other</c>, if it fits within its limit.
    /// </summary>
    public void GiveTo(Book other, long quantity)
    {
        if (other.Position + quantity <= other.Limit)
        {
            Position -= quantity;
            other.Position += quantity;
        }
    }
    // end snippet
}

/// <summary>What the desk's callers use: a move between two books.</summary>
public interface ITransfers
{
    void Move(Book from, Book into, long quantity);
}

/// <summary>The desk as the guide inherits it: it locks the two books in the order it's given them.</summary>
public sealed class TransferDesk : ITransfers
{
    // snippet: deadlock-desk
    /// <summary>
    /// Moves <c>quantity</c> from one book to the other, holding both.
    /// </summary>
    public void Move(Book from, Book into, long quantity) =>
        from.WhileLocked(
            () => into.WhileLocked(() => from.GiveTo(into, quantity)));
    // end snippet
}

/// <summary>The fix: whichever way a move goes, the books are locked in one order, by name.</summary>
public sealed class OrderedTransferDesk : ITransfers
{
    // snippet: deadlock-fix
    /// <summary>
    /// Moves <c>quantity</c> from one book to the other, holding both, and
    /// always locking the book whose name comes first first.
    /// </summary>
    public void Move(Book from, Book into, long quantity)
    {
        var inOrder = string.CompareOrdinal(from.Name, into.Name) < 0;
        var first = inOrder ? from : into;
        var second = inOrder ? into : from;
        first.WhileLocked(
            () => second.WhileLocked(() => from.GiveTo(into, quantity)));
    }
    // end snippet
}

// snippet: deadlock-booking
/// <summary>
/// What the desk's callers do to the books: one step, a move.
/// </summary>
[StepBuilder]
public interface IBooking
{
    void Move(string from, string into, long quantity);
}
// end snippet

/// <summary>
/// London and New York, each guarded by a lock proptastic schedules, and the desk that moves
/// between them.
/// </summary>
public sealed class Books(ITransfers desk) : IBooking
{
    private readonly Book london = new("London", 80, 100, Lock("London"));
    private readonly Book newYork = new("NewYork", 80, 100, Lock("NewYork"));

    // snippet: deadlock-books
    /// <summary>
    /// Moves <c>quantity</c> between the books named, on the desk.
    /// </summary>
    public void Move(string from, string into, long quantity)
    {
        if (from != into)
        {
            desk.Move(Named(from), Named(into), quantity);
        }
    }

    /// <summary>
    /// Whether both books are within their limits: the spec's Within.
    /// </summary>
    public bool WithinLimits() => Fits(london) && Fits(newYork);

    private static bool Fits(Book book) => book.Position <= book.Limit;

    /// <summary>
    /// Whether <paramref name="obj"/> holds what these books hold: the
    /// books the threads leave are compared, by this, with some order of
    /// the moves, one at a time.
    /// </summary>
    public override bool Equals(object? obj) =>
        obj is Books books
        && books.london.Position == london.Position
        && books.newYork.Position == newYork.Position;

    public override int GetHashCode() =>
        HashCode.Combine(london.Position, newYork.Position);
    // end snippet

    private Book Named(string name) => name == "London" ? london : newYork;

    public override string ToString() =>
        $"London {london.Position}, NewYork {newYork.Position}";
}
