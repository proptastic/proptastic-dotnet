// What .NET Standard 2.1 lacks, by the names the library's code calls it on .NET 10.
global using Proptastic.Portable;
global using BitOperations = Proptastic.Portable.BitOperations;
// Dates() and Times() draw these on .NET Standard 2.1, which has no DateOnly or TimeOnly: a
// registered difference (DayNumbers.cs gives them the members the library reads).
global using DateOnly = System.DateTime;
global using Int128 = Proptastic.Portable.Int128;
global using ReferenceEqualityComparer = Proptastic.Sync.Portable.ReferenceEqualityComparer;
global using Rune = Proptastic.Portable.Rune;
global using ThreadingLock = Proptastic.Sync.Portable.ThreadingLock;
global using TimeOnly = System.TimeSpan;
global using UInt128 = Proptastic.Portable.UInt128;

// The namespaces the library's files name, so a file reads the same on either target, though on
// .NET Standard 2.1 their types are Proptastic.Portable's.
#pragma warning disable IDE0161, SA1403 // namespaces, each declared only to be there
namespace System.Collections.Immutable
{
}

namespace System.Collections.Frozen
{
}
