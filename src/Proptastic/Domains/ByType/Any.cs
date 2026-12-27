using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;

namespace Proptastic;

/// <summary>
/// <c>Any&lt;T&gt;()</c>: a domain found from the type, whose records' properties can each be given
/// a domain of their own: <c>Any&lt;Trade&gt;().With(trade =&gt; trade.Quantity, Integers().AtLeast(1))</c>.
/// </summary>
/// <typeparam name="T">What it draws.</typeparam>
public sealed class Any<T> : Domain<T>
{
    private readonly IReadOnlyDictionary<Type, IReadOnlyDictionary<string, Domain<object?>>> overrides;

    private readonly Domain<object?>? made;

    private readonly string? refusal;

    internal Any()
        : this(new Dictionary<Type, IReadOnlyDictionary<string, Domain<object?>>>(), null)
    {
    }

    private Any(IReadOnlyDictionary<Type, IReadOnlyDictionary<string, Domain<object?>>> overrides, string? refusal)
    {
        this.overrides = overrides;
        (made, var byType) = ByType.Of(typeof(T), overrides);
        this.refusal = refusal ?? byType;
    }

    internal override string? Refusal => refusal ?? made?.Refusal;

    internal override string Shape => made?.Shape ?? $"Any<{ByType.Named(typeof(T))}>()";

    /// <summary>The type's concrete cases, where it's a sum type, an F# union or an enum; otherwise one.</summary>
    internal override int Cases => Proptastic.Cases.Of(typeof(T));

    /// <summary>
    /// This domain with <paramref name="property"/>, a property of the record it draws, drawn from
    /// <paramref name="domain"/>: <c>Any&lt;Trade&gt;().With(trade =&gt; trade.Quantity, Integers().AtLeast(1))</c>.
    /// </summary>
    /// <typeparam name="TProperty">What the property holds.</typeparam>
    /// <param name="property">The property, named as <c>trade =&gt; trade.Quantity</c>.</param>
    /// <param name="domain">What to draw it from.</param>
    /// <returns>The domain.</returns>
    /// <example>
    /// <code>
    /// public record Trade(string Symbol, int Quantity);
    ///
    /// ForAll(Any&lt;Trade>().With(trade => trade.Quantity, Integers().AtLeast(1)))
    ///     .Check(trade => Assert.True(trade.Quantity >= 1));
    /// </code>
    /// </example>
    public Any<T> With<TProperty>(Expression<Func<T, TProperty>> property, Domain<TProperty> domain) => With<T, TProperty>(property, domain);

    /// <summary>
    /// This domain with <paramref name="property"/> drawn from <paramref name="domain"/>, wherever its
    /// record is drawn, however deep: <c>Any&lt;Order&gt;().With((Line line) =&gt; line.Quantity, Integers().AtLeast(1))</c>.
    /// </summary>
    /// <typeparam name="TRecord">The record whose property it is.</typeparam>
    /// <typeparam name="TProperty">What the property holds.</typeparam>
    /// <param name="property">The property, named as <c>trade =&gt; trade.Quantity</c>.</param>
    /// <param name="domain">What to draw it from.</param>
    /// <returns>The domain.</returns>
    public Any<T> With<TRecord, TProperty>(Expression<Func<TRecord, TProperty>> property, Domain<TProperty> domain)
    {
        ArgumentNullException.ThrowIfNull(property);
        ArgumentNullException.ThrowIfNull(domain);
        var copy = overrides.ToDictionary(record => record.Key, record => (IReadOnlyDictionary<string, Domain<object?>>)new Dictionary<string, Domain<object?>>(record.Value));
        if (Named(property) is not { } name)
        {
            return new Any<T>(copy, $"proptastic: With() names a record's property, such as trade => trade.Quantity, but was given {property}");
        }
        var properties = new Dictionary<string, Domain<object?>>(copy.GetValueOrDefault(typeof(TRecord)) ?? new Dictionary<string, Domain<object?>>())
        {
            [name] = Scalars.Boxed(domain),
        };
        copy[typeof(TRecord)] = properties;
        return new Any<T>(copy, refusal);
    }

    /// <summary>The property or field <paramref name="property"/> reads straight off its parameter; null for any other expression.</summary>
    private static string? Named<TRecord, TProperty>(Expression<Func<TRecord, TProperty>> property) =>
        property.Body is MemberExpression { Member: System.Reflection.PropertyInfo or System.Reflection.FieldInfo } member && member.Expression == property.Parameters[0]
            ? member.Member.Name
            : null;

    /// <summary>A value of the type, drawn as its domain draws.</summary>
    /// <param name="source">Where the choices come from.</param>
    /// <returns>The value.</returns>
    public override T Draw(Source source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (made is null)
        {
            // ByType.Of says why wherever it makes no domain, so a domain made none is refused
            source.Stop(Refusal!);
            // refused: the try stops on the refusal, so the value drawn is never seen
            return default!;
        }
        return Untyped.As<T>(source.Draw(made));
    }
}
