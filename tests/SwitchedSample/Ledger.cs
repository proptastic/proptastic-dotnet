using System.Threading;
using System.Threading.Tasks;

namespace SwitchedSample;

/// <summary>State shared between threads, each way .NET has to guard it.</summary>
public sealed class Ledger : System.IDisposable
{
    private readonly object gate = new();
    private readonly Lock guard = new();
    private readonly SemaphoreSlim slots = new(1);
    private volatile int flag;
    private int count;

    public Proptastic.Sync.Atomic<int> Atomic { get; } = new(0);

    public int Locked()
    {
        lock (gate)
        {
            return ++count;
        }
    }

    public int Guarded()
    {
        lock (guard)
        {
            return ++count;
        }
    }

    public int Entered()
    {
        guard.Enter();
        try
        {
            return ++count;
        }
        finally
        {
            guard.Exit();
        }
    }

    /// <summary>Reads, then writes, a plain field: a race the build step's points before each find.</summary>
    public int Bump() => ++count;

    public int Interlocked() => System.Threading.Interlocked.Increment(ref count);

    public int Volatiles()
    {
        Volatile.Write(ref count, Volatile.Read(ref count) + 1);
        flag = count;
        return flag;
    }

    public void Waits()
    {
        lock (gate)
        {
            while (count == 0)
            {
                Monitor.Wait(gate);
            }
            Monitor.PulseAll(gate);
        }
    }

    public static void Naps() => Thread.Sleep(1);

    public async Task<int> Configured()
    {
        await Task.Yield();
        await Task.Delay(1).ConfigureAwait(false);
        return await Task.FromResult(count).ConfigureAwait(false);
    }

    public Task Spawns() => Task.Run(() => slots.Wait());

    public int Joins()
    {
        var thread = new Thread(() => Locked());
        thread.Start();
        thread.Join();
        ThreadPool.QueueUserWorkItem(_ => Locked());
        Parallel.For(0, 2, _ => Locked());
        return Task.Run(Locked).Result;
    }

    public static void Outside() => Parallel.For(0, 2, (_, state) => state.Stop());

    public void Dispose() => slots.Dispose();
}
