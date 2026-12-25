# proptastic zones for Unity

Region time zones for proptastic's Unity package, `io.proptastic`: `Zones()` draws NodaTime's
`DateTimeZone`, and `DateTimes().InZones(Zones())` a `ZonedDateTime`, a zone's transitions among
its edges. Their rules are NodaTime's bundled copy of the tz database, never the system's, so a run
draws the same in the editor, in a player and on .NET 10.

```csharp
using NodaTime;
using NUnit.Framework;
using static Proptastic.Properties;
using static Proptastic.Regions;

public class OpeningHoursTests
{
    [Test]
    public void A_shop_opens_once_a_day()
    {
        ForAll(DateTimes().InZones(Zones())).Check(at =>
        {
            var opening = at.Date.AtStartOfDayInZone(at.Zone).PlusHours(9);
            Assert.AreEqual(at.Date, opening.Date);
        });
    }
}
```

It's apart from `io.proptastic` because it brings NodaTime, which a project may have already or
not want. The package holds `Plugins/Proptastic.Zones.dll`, built for .NET Standard 2.1, and
`Plugins/NodaTime.dll`, NodaTime's .NET Standard 2.0 build (Apache License 2.0). A test assembly
that uses it lists both in its asmdef's `precompiledReferences`, beside `Proptastic.dll` and
`Proptastic.Sync.dll`.

`scripts/unity.sh package` builds both into `Plugins`, as it builds `io.proptastic`'s.

## Third-party notices

`Plugins/NodaTime.dll` is Noda Time (https://nodatime.org), copyright the Noda Time authors,
under the Apache License 2.0. Its licence and NOTICE file are beside it, in
`Plugins/NodaTime/LICENSE.txt` and `Plugins/NodaTime/NOTICE.txt`, copied from Noda Time's repository
at the tag of the version the package holds. proptastic's own code is under its own licence,
linked from `package.json`.
