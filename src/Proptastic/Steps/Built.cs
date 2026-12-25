using System;

namespace Proptastic;

/// <summary>
/// Marks an interface of steps, from whose methods a step builder writes typed steps and typed
/// pins: beside <c>IBanking</c> it writes <c>BankingSteps</c>, a typed method per method of the
/// interface that takes an <see cref="Argument{T}"/> per parameter and calls that method on the
/// state, started by <c>BankingSteps.Steps(() =&gt; new Bank())</c>; and <c>BankingStep</c>, a
/// static method per step that pins it, as a failure's <c>pin it:</c> line writes it. Each method
/// with no body is a step, named as it is, drawn and shrunk exactly as the same step written by
/// hand with <c>.Step(…)</c>. A method that can't be a step is a compile error saying why:
/// overloaded, as a pin names a step by its name; generic; past six parameters; with a
/// <c>ref</c>, <c>out</c> or <c>params</c> parameter; or named <c>Steps</c>, <c>Step</c>,
/// <c>When</c> or <c>Invariant</c>. A generic interface, or one with no step, is refused.
/// </summary>
[AttributeUsage(AttributeTargets.Interface, Inherited = false)]
public sealed class StepBuilderAttribute : Attribute
{
}

/// <summary>
/// Marks handles in an interface of steps: on a method, <c>[Handle("account")] long Open();</c>
/// keeps what its step returns; on a parameter, <c>void Deposit([Handle("account")] long to, long
/// amount);</c> draws it from the handles, so the typed method takes no argument for it. The step
/// builder then writes a reference per name in the pins' type, <c>Account(1)</c>, which a typed
/// pin takes where the step drew a handle. The name is a word a number can follow, and holds one
/// type.
/// </summary>
/// <param name="name">The handles' name, which each prints with: <c>account1</c>.</param>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Parameter | AttributeTargets.ReturnValue, Inherited = false)]
public sealed class HandleAttribute(string name) : Attribute
{
    /// <summary>The handles' name.</summary>
    public string Name => name;
}

/// <summary>
/// Steps a step builder wrote, <c>BankingSteps&lt;Bank&gt;</c>: the steps its typed methods
/// added, with their preconditions and invariants, which <c>ForAll(…)</c> runs.
/// </summary>
/// <typeparam name="TState">The state the steps are taken on.</typeparam>
/// <param name="steps">The steps.</param>
public abstract class BuiltSteps<TState>(Steps<TState> steps)
{
    /// <summary>The steps the typed methods added.</summary>
    public Steps<TState> Steps => steps;
}

public static partial class Properties
{
    /// <summary>
    /// A stateful test of steps a step builder wrote:
    /// <c>ForAll(BankingSteps.Steps(() =&gt; new Bank()).Deposit(People(), Amounts()))</c>, then
    /// <c>.Check()</c>, as <c>ForAll(steps)</c> does.
    /// </summary>
    public static StatefulProperty<TState> ForAll<TState>(BuiltSteps<TState> built)
    {
        ArgumentNullException.ThrowIfNull(built);
        return new(built.Steps);
    }
}
