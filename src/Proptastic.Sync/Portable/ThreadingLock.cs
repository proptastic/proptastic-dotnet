using System;
using System.Threading;

namespace Proptastic.Sync.Portable;

/// <summary>
/// <see cref="Monitor"/> as .NET's <c>System.Threading.Lock</c> reads, which .NET Standard 2.1
/// lacks: the lock <see cref="Sync.Lock"/> and <see cref="Atomic{T}"/> hold beneath, named
/// <c>ThreadingLock</c> on either.
/// </summary>
internal sealed class ThreadingLock
{
    /// <summary>Whether the calling thread holds it.</summary>
    public bool IsHeldByCurrentThread => Monitor.IsEntered(this);

    /// <summary>Takes it, waiting while another thread holds it.</summary>
    public void Enter() => Monitor.Enter(this);

    /// <summary>Takes it if no thread holds it: whether it did.</summary>
    public bool TryEnter() => Monitor.TryEnter(this);

    /// <summary>Takes it if it can in <paramref name="millisecondsTimeout"/>: whether it did.</summary>
    public bool TryEnter(int millisecondsTimeout) => Monitor.TryEnter(this, millisecondsTimeout);

    /// <summary>Takes it if it can in <paramref name="timeout"/>: whether it did.</summary>
    public bool TryEnter(TimeSpan timeout) => Monitor.TryEnter(this, timeout);

    /// <summary>Lets it go.</summary>
    public void Exit() => Monitor.Exit(this);
}
