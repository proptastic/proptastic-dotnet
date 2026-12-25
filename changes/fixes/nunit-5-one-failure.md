- **Under NUnit 5, a property fails with its one report.** NUnit 5 gives out a copy of the failed
  assertions it records, so the tries proptastic caught weren't forgotten: the test failed with
  "Multiple failures or warnings in test", every failing try and shrink listed, the property's
  report last among them. They're now forgotten from NUnit 5's own list, as from NUnit 4's.
