/// The docs' mark, in the namespace the quickstart's module is in, so the file as a reader types it,
/// which opens no namespace of the docs', can carry it.
namespace Sorting.Tests

/// Skips the test it marks unless the docs' failures are being captured: the docs' own.
type FailsOnPurposeAttribute(page: string) =
    inherit Proptastic.Docs.Support.FailsOnPurposeAttribute(page)
