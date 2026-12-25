using System;

namespace Proptastic.Running;

/// <summary>
/// A try the check itself rejected, as <see cref="Properties.Assume"/> does: thrown out of the
/// check, and taken as a discarded try, never as a failure.
/// </summary>
internal sealed class Rejection(string by) : Exception($"{by} rejected the input")
{
    /// <summary>What <see cref="Properties.Assume"/> rejects a try as.</summary>
    internal const string Assumed = "Assume";

    /// <summary>What rejected the try, as the person wrote it.</summary>
    internal string By => by;
}
