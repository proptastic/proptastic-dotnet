using System.IO;
using System.Reflection;
using System.Runtime.Loader;
using NodaTime;
using Proptastic.Report;
using Xunit;

namespace Proptastic.Tests.Domains.Calendar;

/// <summary>
/// A zoned value printed by a fresh copy of the library, loaded in a context of its own, where
/// nothing of Proptastic.Zones has run: so no earlier test can have set its spellings up for it.
/// </summary>
public class ZonesLoadTests
{
    private const BindingFlags Internal = BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic;

    [Fact]
    public void A_zoned_value_is_spelled_before_any_of_the_zones_package_runs()
    {
        var at = new LocalDateTime(2026, 1, 1, 0, 0, 0).InZoneStrictly(DateTimeZone.ForOffset(Offset.FromHoursAndMinutes(5, 30)));
        var fresh = new FreshLibrary();
        try
        {
            Assert.Equal("2026-01-01T00:00+05:30", fresh.Printed(at));
        }
        finally
        {
            fresh.Unload();
        }
    }

    /// <summary>The library and its zones package loaded again, beside the one copy of NodaTime the test made its value with.</summary>
    private sealed class FreshLibrary() : AssemblyLoadContext("fresh proptastic", isCollectible: true)
    {
        private static readonly string Folder = Path.GetDirectoryName(typeof(Shown).Assembly.Location)!;

        /// <summary><paramref name="value"/> as the fresh library prints it, on one line.</summary>
        internal string Printed(object value)
        {
            var library = LoadFromAssemblyName(typeof(Shown).Assembly.GetName());
            var spelled = library.GetType(typeof(Shown).FullName!, throwOnError: true)!
                .GetMethod(nameof(Shown.Of), Internal, [typeof(object)])!
                .Invoke(null, [value])!;
            return (string)spelled.GetType().GetProperty(nameof(Spelled.Flat), Internal)!.GetValue(spelled)!;
        }

        protected override Assembly? Load(AssemblyName name) =>
            name.Name is "Proptastic" or "Proptastic.Zones" ? LoadFromAssemblyPath(Path.Combine(Folder, name.Name + ".dll")) : null;
    }
}
