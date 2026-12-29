using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Proptastic.Report;
using Proptastic.Running;
using Proptastic.Stateful;
using Proptastic.Sync;

namespace Proptastic;

public static partial class Properties
{
    /// <summary>
    /// One thread's steps, in order, for <c>.Example(…)</c> on steps run on threads, a
    /// <c>Thread(…)</c> for each thread: <c>Thread(Step("withdraw", 60L))</c>, as a failure's
    /// <c>pin it:</c> line gives them.
    /// </summary>
    /// <example>
    /// <code>
    /// public sealed class Wallet
    /// {
    ///     private readonly Proptastic.Sync.Lock guard = Lock("wallet");
    ///     private long balance = 100;
    ///
    ///     public bool Withdraw(long amount)
    ///     {
    ///         using (guard.EnterScope())
    ///         {
    ///             if (balance &lt; amount)
    ///             {
    ///                 return false;
    ///             }
    ///             balance -= amount;
    ///             return true;
    ///         }
    ///     }
    /// }
    ///
    /// var wallets = Steps(() => new Wallet())
    ///     .Step("withdraw", Integers&lt;long&gt;().AtLeast(1).AtMost(100),
    ///         (wallet, amount) => Record(wallet.Withdraw(amount)));
    /// ForAll(wallets).Threads(2)
    ///     .Example(Thread(Step("withdraw", 60L)), Thread(Step("withdraw", 60L)))
    ///     .Tries(0)
    ///     .Check();
    /// </code>
    /// </example>
    public static Part Thread(params Step[] steps) => new(false, [.. steps]);

    /// <summary>
    /// One thread's steps as records, in order, for <c>.Example(…)</c> on steps run on threads:
    /// each a value of the domain <c>Steps(start, domain, take)</c> draws them from,
    /// <c>Thread(new Withdrawal(60L))</c>, as a failure's <c>pin it:</c> line gives them.
    /// </summary>
    public static Part Thread(params object?[] records) => new(false, Records(records));

    /// <summary>
    /// The steps taken on one thread before the threads start, for <c>.Example(…)</c> on steps run
    /// on threads, before the <c>Thread(…)</c>s: <c>First(Step("deposit", 100L))</c>.
    /// </summary>
    /// <example>
    /// <code>
    /// public sealed class Till
    /// {
    ///     private readonly Proptastic.Sync.Lock guard = Lock("till");
    ///     private long cash;
    ///
    ///     public void Deposit(long amount)
    ///     {
    ///         using (guard.EnterScope())
    ///         {
    ///             cash += amount;
    ///         }
    ///     }
    ///
    ///     public bool Withdraw(long amount)
    ///     {
    ///         using (guard.EnterScope())
    ///         {
    ///             if (cash &lt; amount)
    ///             {
    ///                 return false;
    ///             }
    ///             cash -= amount;
    ///             return true;
    ///         }
    ///     }
    /// }
    ///
    /// var amounts = Integers&lt;long>().AtLeast(1).AtMost(100);
    /// var tills = Steps(() => new Till())
    ///     .Step("deposit", amounts, (till, amount) => till.Deposit(amount))
    ///     .Step("withdraw", amounts, (till, amount) => Record(till.Withdraw(amount)));
    /// ForAll(tills).Threads(2)
    ///     .Example(
    ///         First(Step("deposit", 100L)),
    ///         Thread(Step("withdraw", 60L)),
    ///         Thread(Step("withdraw", 60L)))
    ///     .Tries(0)
    ///     .Check();
    /// </code>
    /// </example>
    public static Part First(params Step[] steps) => new(true, [.. steps]);

    /// <summary>
    /// The steps as records taken on one thread before the threads start, for <c>.Example(…)</c>
    /// on steps run on threads, before the <c>Thread(…)</c>s: <c>First(new Deposit(100L))</c>.
    /// </summary>
    public static Part First(params object?[] records) => new(true, Records(records));

    /// <summary><paramref name="records"/> pinned as steps as records, each itself.</summary>
    private static Step[] Records(object?[] records)
    {
        ArgumentNullException.ThrowIfNull(records);
        return [.. records.Select(Proptastic.Step.Of)];
    }

    /// <summary>
    /// Inside a step, what the step saw, which the steps one at a time must give too, in some
    /// order, when they run on threads: <c>Record(account.Withdraw(amount))</c>. It's compared by
    /// its type's <c>Equals</c>. Anywhere else it does nothing.
    /// </summary>
    /// <example>
    /// <code>
    /// public sealed class Counter
    /// {
    ///     private readonly Proptastic.Sync.Lock guard = Lock("counter");
    ///     private int count;
    ///
    ///     public int Next()
    ///     {
    ///         using (guard.EnterScope())
    ///         {
    ///             return ++count;
    ///         }
    ///     }
    /// }
    ///
    /// var counters = Steps(() => new Counter()).Step("next", counter => Record(counter.Next()));
    /// ForAll(counters).Threads(2).Tries(20).Check();
    /// </code>
    /// </example>
    public static void Record(object? value) => Recording.Record(value);

    /// <summary>
    /// A lock named <paramref name="name"/> for the state of steps run on threads: taking it is a
    /// point where another thread may run, a thread asking for it while another holds it waits,
    /// and a deadlock is found and named, <c>deadlock: thread 1 holds "London", waits for
    /// "Paris"</c>. Anywhere else it's a plain <see cref="System.Threading.Lock"/>.
    /// </summary>
    /// <example>
    /// <code>
    /// sealed class Account
    /// {
    ///     private readonly Proptastic.Sync.Lock guard = Lock("account");
    ///     private long balance = 100;
    ///
    ///     internal bool Withdraw(long amount)
    ///     {
    ///         using (guard.EnterScope())
    ///         {
    ///             if (balance &lt; amount) return false;
    ///             balance -= amount;
    ///             return true;
    ///         }
    ///     }
    /// }
    ///
    /// var accounts = Steps(() => new Account())
    ///     .Step("withdraw", Integers&lt;long&gt;().AtLeast(1).AtMost(100),
    ///         (account, amount) => Record(account.Withdraw(amount)));
    /// ForAll(accounts).Threads(2).Tries(20).Check();
    /// </code>
    /// </example>
    public static Lock Lock(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return new Lock(new LockName(Report.Escaping.Quoted(name)));
    }
}

/// <summary>Steps pinned for one part of a run on threads, made by <c>Thread(…)</c> or <c>First(…)</c>.</summary>
/// <param name="IsFirst">Whether it's the steps taken before the threads.</param>
/// <param name="Steps">Its steps, in order.</param>
public sealed record Part(bool IsFirst, IReadOnlyList<Step> Steps);

/// <summary>
/// A stateful test's steps on threads, from <c>ForAll(steps).Threads(n)</c>: <c>.Tries</c>,
/// <c>.Seed</c> and <c>.Example</c> as on any property, then <c>.Check()</c>. Each method returns a
/// new property.
/// </summary>
/// <typeparam name="TState">The state the threads share: an object the code under test guards itself.</typeparam>
public sealed record ThreadedProperty<TState>
{
    /// <summary>The tries a property on threads makes unless said: each plays many schedules.</summary>
    internal const int TriesByDefault = 100;

    private readonly Steps<TState> steps;
    private readonly int count;
    private ImmutableList<Example> examples = [];
    private Seed? seed;
    private int? tries;
    private string? refusal;

    internal ThreadedProperty(Steps<TState> steps, int count, (int? Tries, Seed? Seed) set, string? refusal)
    {
        this.steps = steps;
        this.count = count;
        (tries, seed) = set;
        this.refusal = refusal;
    }

    /// <summary>How many random tries to make: 100 unless said. <c>PROPTASTIC_TRIES</c> wins over it.</summary>
    public ThreadedProperty<TState> Tries(int count) => this with { tries = count };

    /// <summary>The seed the random tries are drawn from: a new one each run unless said. <c>PROPTASTIC_SEED</c> wins over it.</summary>
    public ThreadedProperty<TState> Seed(ulong value) => this with { seed = new Seed(value) };

    /// <summary>
    /// Steps to take before the random tries, as a failure's <c>pin it:</c> line gives them:
    /// perhaps a <c>First(…)</c>, then a <c>Thread(…)</c> for each thread. A pin holds no
    /// schedule: it runs on every schedule too.
    /// </summary>
    public ThreadedProperty<TState> Example(params Part[] parts)
    {
        ArgumentNullException.ThrowIfNull(parts);
        var (run, why) = Pinned(parts);
        return run is null ? this with { refusal = refusal ?? why } : this with { examples = examples.Add(new Example([run])) };
    }

    /// <summary>
    /// Where the example before came from, <c>.Example(Thread(…), Thread(…)).Via("issue 123")</c>:
    /// a failure on it says so, as on any property. <c>proptastic example</c> pins a counterexample
    /// with it.
    /// </summary>
    /// <exception cref="InvalidOperationException">No example comes before it.</exception>
    public ThreadedProperty<TState> Via(string text) => refusal is null ? this with { examples = Chain.Saying(examples, text) } : this;

    /// <summary>
    /// Runs it now: the examples, then the random tries, each on every schedule. A try fails on a
    /// deadlock, a thread that doesn't come back to a point in 10 seconds, a step's own failure,
    /// an invariant broken on the state the threads left, or answers no order of the steps, one at
    /// a time, gives; it throws a <see cref="PropertyFailedException"/> with the steps shrunk and
    /// their interleaving. The test's name, <paramref name="test"/>, keys the random stream; the
    /// compiler gives it, and the file and line.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public void Check([CallerMemberName] string test = "", [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        Checked(Assembly.GetCallingAssembly(), (test, file, line), (Steps<TState>?)null);

    /// <summary>
    /// Runs it now, as <c>Check()</c> does, and checks each step's answer against a model too:
    /// some order of the steps, one at a time on a state <paramref name="model"/> gives, must end
    /// every step as it ended on the code. The model is a plain version of the state's class, with
    /// no locks, as only one thread uses it: a class the code derives from, or one both derive
    /// from. It finds what the threads can't: a step that's wrong on one thread as well. Only the
    /// steps' answers are compared with the model's, so a step has to <c>Record(…)</c> what it saw.
    /// A race is said as a race, and a failure only the model shows says it isn't one.
    /// </summary>
    /// <example>
    /// <code>
    /// class Tickets
    /// {
    ///     protected int sold;
    ///
    ///     public virtual int Sell() => ++sold;
    /// }
    ///
    /// sealed class Booth : Tickets
    /// {
    ///     private readonly Proptastic.Sync.Lock guard = Lock("booth");
    ///
    ///     public override int Sell()
    ///     {
    ///         using (guard.EnterScope()) return base.Sell();
    ///     }
    /// }
    ///
    /// var booth = Steps&lt;Tickets&gt;(() => new Booth()).Step("sell", tickets => Record(tickets.Sell()));
    /// ForAll(booth).Threads(2).Follows(() => new Tickets());
    /// </code>
    /// </example>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public void Follows(Func<TState> model, [CallerMemberName] string test = "", [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        ArgumentNullException.ThrowIfNull(model);
        Checked(Assembly.GetCallingAssembly(), (test, file, line), steps.On(model));
    }

    /// <summary>Runs it, as <c>Check()</c> or, with <paramref name="model"/>, <c>Follows</c> does, for the test in <paramref name="tests"/> at <paramref name="at"/>: as another language's entry points run it.</summary>
    internal void Checked(Assembly tests, (string Test, string File, int Line) at, Func<TState>? model) =>
        Checked(tests, at, model is null ? null : steps.On(model));

    /// <summary>Runs it, its tests in <paramref name="tests"/>, each schedule's answers <paramref name="model"/>'s too where there's one.</summary>
    private void Checked(Assembly tests, (string Test, string File, int Line) at, Steps<TState>? model)
    {
        if (refusal is not null)
        {
            throw new ArgumentException(Dialect.Hinted(refusal));
        }
        if (Rewriting.Refusal(tests) is { } unrewritten)
        {
            throw new InvalidOperationException(unrewritten);
        }
        var searched = new Searched(count, [.. steps.Invariants.Select(invariant => invariant.Name)], model is not null);
        new Run(Asked(tests, at, searched, model)).Check();
    }

    internal Asked Asked(Assembly tests, (string Test, string File, int Line) at, Searched searched, Steps<TState>? model)
    {
        var domain = new ThreadsDomain<TState>(steps, count);
        return new(
            at.Test,
            source => [source.Draw(domain, Label.Draw)],
            values => OnThreads.Play(steps, values.At<Threaded<TState>>(0), searched, model),
            [null],
            examples,
            seed,
            tries ?? TriesByDefault,
            tests,
            Identity.Of(at.Test),
            (at.File, at.Line),
            domain.Shape)
        { Following = searched, HintsExhaustively = false };
    }

    /// <summary>The run <paramref name="parts"/> pin: perhaps a <c>First(…)</c>, then a <c>Thread(…)</c> for each thread; or why not.</summary>
    private (Threaded<TState>? Run, string? Refusal) Pinned(Part[] parts)
    {
        var first = parts.Length > 0 && parts[0].IsFirst ? parts[0] : null;
        var threads = parts.Skip(first is null ? 0 : 1).ToList();
        if (threads.Any(part => part.IsFirst))
        {
            return (null, "proptastic: First(…) goes before the Thread(…)s, once");
        }
        if (threads.Count != count)
        {
            return (null, $"proptastic: an example of steps on {Run.Counted(count, "thread", "threads")} is {count} Thread(…)s: {threads.Count} given");
        }
        var pinned = new List<List<DrawnStep<TState>>>();
        foreach (var part in threads.Prepend(first ?? new Part(true, [])))
        {
            var (drawn, why) = StatefulProperty<TState>.Pinning(steps, part.Steps);
            if (drawn is null)
            {
                return (null, why);
            }
            pinned.Add(drawn);
        }
        return (new Threaded<TState>(pinned[0], [.. pinned.Skip(1)]), null);
    }

    /// <summary>Why <paramref name="steps"/> can't run on <paramref name="count"/> threads, with <paramref name="examples"/> pinned on one: none when they can.</summary>
    internal static string? Refused(Steps<TState> steps, int count, int examples) =>
        count is < 1 or > Threaded<TState>.MostThreads ? $"proptastic: .Threads(n) takes 1 to {Threaded<TState>.MostThreads} threads: {count}"
        : examples > 0 ? "proptastic: an example of steps on threads is Thread(…)s, after .Threads(n)"
        : typeof(TState).IsValueType ? $"proptastic: steps on threads share one state, so it's a class: {Types.Named(typeof(TState))} is a struct"
        : null;
}
