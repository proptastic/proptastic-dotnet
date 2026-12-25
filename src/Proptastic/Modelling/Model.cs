using System.Collections.Generic;
using System.Text;
using Proptastic.Modelling;

namespace Proptastic
{
    /// <summary>
    /// A model a property follows, <c>.Follows(model, …)</c>: from <see cref="Properties.Lean(string)"/>,
    /// the program Lean's Lake built, or <see cref="Properties.Command"/>, any executable that speaks
    /// the model protocol. It runs once for the property's every try, as a process of its own,
    /// saying for each try's values what the code should answer and which of its outcomes that is.
    /// </summary>
    public sealed class Model
    {
        internal Model(Program program) => Started = program;

        /// <summary>What it runs.</summary>
        internal Program Started { get; }

        /// <summary>The program it runs: <c>dotnet models/Leap.dll</c>, or a Lean model's name.</summary>
        public override string ToString() => Started.ToString();

        /// <summary>
        /// The program Lake builds for a model: <c>Trading</c> is <c>trading</c>,
        /// <c>TradingDesk</c> <c>trading-desk</c>, as <c>lake new</c> names an executable.
        /// </summary>
        internal static string Executable(string name)
        {
            var written = new StringBuilder();
            char? before = null;
            foreach (var character in name)
            {
                if (before is { } previous && (char.IsAsciiLetterLower(previous) || char.IsAsciiDigit(previous)) && char.IsAsciiLetterUpper(character))
                {
                    written.Append('-');
                }
                written.Append(char.IsAsciiLetterUpper(character) ? char.ToLowerInvariant(character) : character);
                before = character;
            }
            return written.ToString();
        }
    }

    public static partial class Properties
    {
        /// <summary>
        /// A model in any language: an executable that speaks the model protocol, then its
        /// arguments, <c>Command("python3", "models/desk.py")</c>. A path is taken from the test
        /// project's folder, and a name with no <c>/</c> is looked for on the <c>PATH</c>.
        /// </summary>
        /// <example>
        /// <code>
        /// // The leap-year rule, a program of the repository's own that speaks the model protocol.
        /// var rule = Command("dotnet", "models/leap/Leap.dll");
        /// Assert.Equal("dotnet models/leap/Leap.dll", rule.ToString());
        /// // Once it's built, a property follows it:
        /// // ForAll(Integers().AtLeast(1).AtMost(3_000))
        /// //     .Follows(rule, year => DateTime.IsLeapYear(year));
        /// </code>
        /// </example>
        public static Model Command(string executable, params string[] arguments) =>
            new(new Program.Command(executable, [.. arguments]));

        /// <summary>
        /// A Lean model, which Lean's Lake built, by its name: the program Lake built in
        /// <c>models/lean</c>, <c>Lean("TradingDesk")</c>, the program being the name in lower case
        /// with a hyphen where a lower-case letter or a digit meets a capital, as <c>lake new</c>
        /// names one (<c>TradingDesk</c> is <c>trading-desk</c>); <c>PROPTASTIC_MODELS</c> moves the
        /// directory. A model that isn't built skips the property, naming how to build it, or fails
        /// it under <c>CI</c> or where <c>PROPTASTIC_MODEL_UNAVAILABLE_SKIP=off</c>.
        /// </summary>
        /// <example>
        /// <code>
        /// var desk = Lean("TradingDesk");
        /// Assert.Equal("Lean(TradingDesk)", desk.ToString());
        /// // ForAll(orders).Follows(desk, order => …) runs it, once Lake has built models/lean.
        /// </code>
        /// </example>
        public static Model Lean(string name) => new(new Program.Lean(null, Model.Executable(name), name));

        /// <summary>
        /// A Lean model by a Lake project's path, from the test project's folder, and the
        /// executable in it: <c>Lean("models/lean", "trading-desk")</c>, which a skip calls by its
        /// executable's name.
        /// </summary>
        public static Model Lean(string project, string executable) => new(new Program.Lean(project, executable, executable));
    }
}

namespace Proptastic.Modelling
{
    /// <summary>What a model runs.</summary>
    internal abstract record Program
    {
        /// <summary>An executable and its arguments.</summary>
        internal sealed record Command(string Executable, IReadOnlyList<string> Arguments) : Program
        {
            public override string ToString() => string.Join(' ', [Executable, .. Arguments]);
        }

        /// <summary>
        /// A Lake project's executable: the project, or where models go when it's null, and the
        /// model's name, which a skip says when the program can't start (decision 179).
        /// </summary>
        internal sealed record Lean(string? Project, string Executable, string Name) : Program
        {
            public override string ToString() => $"Lean({Name})";
        }
    }
}
