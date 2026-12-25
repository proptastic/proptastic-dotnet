// Run as `Proptastic.Docs.Examples <out> <documentation.xml>...`, before Proptastic.Docs compiles:
// each type whose doc comments show an example becomes a test class in `out`, which the docs'
// project compiles and `dotnet test` runs, so an example that stops compiling or passing fails the
// build. A file is written only when it changes, and one no type makes any more is taken out.
using System.Xml.Linq;
using Proptastic.Docs.Examples;

var output = args[0];
Directory.CreateDirectory(output);
var written = new HashSet<string>(StringComparer.Ordinal);
var commented = args.Skip(1).SelectMany(file => Documented.Read(XDocument.Load(file)));
foreach (var type in commented.Where(each => each.Examples.Count > 0).GroupBy(each => each.Type))
{
    var file = Path.Combine(output, ExampleClass.Name(type.Key) + ".g.cs");
    if (!written.Add(file))
    {
        throw new InvalidOperationException($"two types' examples would both be {file}");
    }
    var source = ExampleClass.Source(type.Key, type);
    if (!File.Exists(file) || File.ReadAllText(file) != source)
    {
        File.WriteAllText(file, source);
    }
}
foreach (var stale in Directory.GetFiles(output, "*.g.cs").Where(file => !written.Contains(file)))
{
    File.Delete(stale);
}
