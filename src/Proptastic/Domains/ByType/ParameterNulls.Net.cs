using System.Reflection;

namespace Proptastic;

/// <summary>Whether a parameter takes null, by .NET 10's reading of its nullable annotations: Portable/ParameterNulls.cs reads them for .NET Standard 2.1.</summary>
internal static class ParameterNulls
{
    /// <summary>Whether <paramref name="parameter"/>, of a reference type, is annotated to take null.</summary>
    internal static bool MayBeNull(ParameterInfo parameter) =>
        new NullabilityInfoContext().Create(parameter).WriteState == NullabilityState.Nullable;
}
