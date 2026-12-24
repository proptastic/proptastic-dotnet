using System;
using System.Globalization;

namespace Proptastic.Report.Spellings;

/// <summary>A <c>Guid</c> as its text, lower case, and written as it parses: <c>Guid.Parse("67e55044-10b1-426f-9247-bb680e5fe0c8")</c>, as a UUID has no literal.</summary>
internal sealed class GuidSpelling : Spelling<Guid>
{
    protected override Spelled Of(Guid value) => new Text(value.ToString("D", CultureInfo.InvariantCulture));

    protected override Spelled Written(Guid value) => new Text($"Guid.Parse(\"{value.ToString("D", CultureInfo.InvariantCulture)}\")");
}
