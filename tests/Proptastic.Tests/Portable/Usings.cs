// The library's .NET Standard 2.1 build names these types its own way (Usings.cs in its Portable
// folder), so the tests name them that way too when they run against it: a test that draws a
// DateOnly draws a DateTime there, as Dates() does on Unity. Int128 and Rune aren't in its API,
// so a test of one keeps .NET 10's, and a test that hands one to the library names its own.
global using DateOnly = System.DateTime;
global using TimeOnly = System.TimeSpan;
