// The models this project follows built before its tests: TLC's graph beside each spec in
// models/tla, and the Lean models in models/lean built. A reader runs it by hand, after a change to
// a model; it never runs with the rest.
using Proptastic;
using Xunit;

namespace Following;

// snippet: models-build
public class BuildTheModels
{
    /// <summary>
    /// Writes each spec's graph and runs <c>lake build</c> in models/lean:
    /// <c>dotnet test --filter-class '*BuildTheModels' --explicit only</c>.
    /// </summary>
    [Fact(Explicit = true)]
    public void Build() => Models.Build();
}
// end snippet
