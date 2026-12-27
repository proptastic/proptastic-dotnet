namespace Proptastic.Tests.Builds;

/// <summary>What differs between the library's two builds, as a test of either expects it.</summary>
internal static class ThisBuild
{
    /// <summary>
    /// A pin holding a collection as this build writes it: <paramref name="net10"/>, a collection
    /// expression; or on .NET Standard 2.1, which Unity compiles as C# 9, <paramref name="csharp9"/>,
    /// an array creation or a collection initializer.
    /// </summary>
    internal static string Pin(string net10, string csharp9) =>
#if PROPTASTIC_PORTABLE
        csharp9;
#else
        net10;
#endif
}
