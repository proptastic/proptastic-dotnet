using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Proptastic.Modelling;

namespace Proptastic
{
    /// <summary>
    /// A type of your own that says its TLA+ value itself, for a spec a stateful test follows:
    /// <c>public string Tla => $"[id |-&gt; {Id}, held |-&gt; {{}}]";</c>, written as TLC prints a
    /// value: a number, a <c>"string"</c>, <c>TRUE</c> or <c>FALSE</c>, a model value's name, a
    /// sequence <c>&lt;&lt;…&gt;&gt;</c>, a set <c>{…}</c>, a function <c>(a :&gt; 1 @@ b :&gt; 2)</c>
    /// or a record <c>[a |-&gt; 1]</c>. A state's value that isn't one is compared as a model's JSON
    /// writes it; one that is is compared as it says, wherever it's held, and a step's argument as well.
    /// </summary>
    public interface ITlaValue
    {
        /// <summary>The value, as TLC prints one.</summary>
        string Tla { get; }
    }
}

namespace Proptastic.Specs
{
    /// <summary>A TLA+ value as a model's JSON writes it, which a value read from TLA+ text is given as.</summary>
    internal static class TlaJson
    {
        internal static ModelJson Of(Tla value) => value switch
        {
            Tla.Number number => new ModelJson.Whole(BigInteger.Parse(number.Digits, System.Globalization.CultureInfo.InvariantCulture)),
            Tla.Text text => new ModelJson.Str(text.Value),
            Tla.Other other => new ModelJson.Str(other.Shown),
            Tla.Bool truth => ModelJson.Of(truth.Value),
            Tla.Seq seq => new ModelJson.Arr([.. seq.Items.Select(Of)]),
            Tla.SetOf set => new ModelJson.SetOf([.. set.Members.Select(Of)]),
            Tla.Map map => new ModelJson.Obj([.. map.Entries.Select(entry => (entry.Key, Of(entry.Value)))]),
            _ => ModelJson.Null,
        };

        /// <summary>
        /// <paramref name="variables"/>, each by its name, written as a model's JSON writes them,
        /// without a sum type's tag, and an <see cref="ITlaValue"/> as it says; refused unless
        /// they're an object or a map.
        /// </summary>
        internal static Dictionary<string, Tla> State(object? variables)
        {
            ModelJson written;
            try
            {
                written = Written.Of(variables, tla: true);
            }
            catch (NotWritten unwritten)
            {
                throw new NotTla($"Spec(…)'s variables couldn't be written: {unwritten.Message}");
            }
            if (written is not ModelJson.Obj obj)
            {
                throw new NotTla($"Spec(…)'s variables are an object or a map of each variable's value, and they gave {written.Shown}");
            }
            var state = new Dictionary<string, Tla>();
            foreach (var (name, value) in obj.Members)
            {
                state[name] = Tla.Of(value);
            }
            return state;
        }
    }

    /// <summary>A step's arguments as a spec's <c>last</c> compares them (decision 133).</summary>
    internal static class TlaArguments
    {
        /// <summary>
        /// A step's argument as a plain value: a whole number of any integer type, a string, an
        /// enum's value by its name, a boolean, a set as a set, any other collection as a sequence,
        /// a dictionary as a function by its keys' text, an <see cref="ITlaValue"/> as it says, and
        /// any other value a model's JSON writes as a string, as a date, as that string. Null for
        /// anything else, a record or a floating-point number among them: no step of a spec is
        /// then this one.
        /// </summary>
        internal static Tla? Plain(object? argument)
        {
            try
            {
                return argument switch
                {
                    null => null,
                    bool truth => new Tla.Bool(truth),
                    string text => new Tla.Text(text),
                    ITlaValue said => TlaReader.Read(said.Tla),
                    IDictionary map => Tla.Of(Written.Map(map, tla: true)),
                    _ when Written.Of(argument) is ModelJson.Whole whole => new Tla.Number(whole.Line),
                    _ when Written.Of(argument) is ModelJson.Str text => new Tla.Text(text.Value),
                    IEnumerable items => All(items, Written.Of(argument) is ModelJson.SetOf),
                    _ => null,
                };
            }
            catch (System.Exception unwritten) when (unwritten is NotWritten or NotTla)
            {
                return null;
            }
        }

        private static Tla? All(IEnumerable items, bool set)
        {
            var plain = items.Cast<object?>().Select(Plain).ToList();
            if (NonNull.All(plain) is not { } every)
            {
                return null;
            }
            return set ? new Tla.SetOf(every) : new Tla.Seq(every);
        }

        /// <summary>
        /// Whether a step's argument, as <see cref="Plain"/> gives it, is the spec's value
        /// <paramref name="spec"/> in its <c>last</c>, each only of its own kind (decision 133): so
        /// <c>"1"</c> is never <c>1</c>, nor <c>"true"</c> <c>true</c>.
        /// </summary>
        internal static bool IsArgument(Tla spec, Tla argument) => (spec, argument) switch
        {
            (Tla.Seq items, Tla.Seq given) => items.Items.Count == given.Items.Count && items.Items.Zip(given.Items).All(pair => IsArgument(pair.First, pair.Second)),
            (Tla.SetOf members, Tla.SetOf given) => Tla.Same(members.Members, given.Members, IsArgument),
            (Tla.Map entries, Tla.Map given) => entries.Entries.Count == given.Entries.Count
                && entries.Entries.Zip(given.Entries).All(pair => pair.First.Key == pair.Second.Key && IsArgument(pair.First.Value, pair.Second.Value)),
            (Tla.Seq none, Tla.Map empty) => none.Items.Count == 0 && empty.Entries.Count == 0,
            (Tla.Number, Tla.Number) or (Tla.Text, Tla.Text) or (Tla.Bool, Tla.Bool) => spec == argument,
            _ => false,
        };
    }
}
