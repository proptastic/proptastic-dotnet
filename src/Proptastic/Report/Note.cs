using System;

namespace Proptastic.Report;

/// <summary>
/// A value <c>WrittenAs(…)</c> said how to write, noted as it was drawn again for a pin line: its
/// type, how it's shown, and its source, null when the form threw. A value is found by its type and
/// how it's shown, the two things it carries wherever it ends up: in a list, a record, a map.
/// </summary>
internal sealed record Note(Type Kind, string Shown, string? Source);
