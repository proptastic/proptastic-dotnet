using System.IO;
using System.Reflection;
using System.Text;

namespace Proptastic.Running;

/// <summary>
/// The running xUnit v3 test's output, <c>TestContext.Current.TestOutputHelper</c>, read by
/// reflection so the library needs no xUnit: where xUnit v3 keeps what a test writes, and the only
/// place <c>dotnet test</c> shows it from, as it shows none of a test's console. NUnit and MSTest
/// show a test's console as its output, so under them, and outside a test, there's none.
/// </summary>
internal static class TestOutput
{
    /// <summary>The running test's output as a writer; null outside an xUnit v3 test.</summary>
    internal static TextWriter? Running() =>
        TestClasses.Read("xunit.v3.core", "Xunit.TestContext", "Current", "TestOutputHelper") is { } helper
        && helper.GetType().GetMethod("WriteLine", [typeof(string)]) is { } writeLine
            ? new Helped(helper, writeLine)
            : null;

    /// <summary>A writer that hands each line it's given to the helper's <c>WriteLine</c>.</summary>
    private sealed class Helped(object helper, MethodInfo writeLine) : TextWriter
    {
        private readonly StringBuilder line = new();

        public override Encoding Encoding => Encoding.UTF8;

        public override void Write(char value)
        {
            if (value == '\n')
            {
                Emit();
                return;
            }
            if (value != '\r')
            {
                line.Append(value);
            }
        }

        public override void WriteLine(string? value)
        {
            Write(value);
            Emit();
        }

        public override void Flush()
        {
            if (line.Length > 0)
            {
                Emit();
            }
        }

        /// <summary>Hands the line so far to the helper.</summary>
        private void Emit()
        {
            var text = line.ToString();
            line.Clear();
            try
            {
                writeLine.Invoke(helper, [text]);
            }
            catch (TargetInvocationException)
            {
                // the test has ended, and its output with it: the line has nowhere to go
            }
        }
    }
}
