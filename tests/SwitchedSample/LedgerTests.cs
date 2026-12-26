namespace SwitchedSample;

/// <summary>A class that calls proptastic, as a test class does: in the tests' own assembly, its fields get no point.</summary>
public sealed class LedgerTests
{
    private int runs;

    public object Run()
    {
        runs++;
        return Proptastic.Properties.Integers();
    }

    public int Runs() => runs;
}
