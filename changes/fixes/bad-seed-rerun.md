- **A bad seed offers the test's rerun line.** `PROPTASTIC_SEED=12345` was refused with
  `PROPTASTIC_SEED=0x12345` alone. It now offers the test's whole rerun line with the seed meant,
  `PROPTASTIC_SEED=0x12345 dotnet test --filter-method '…'`, as every edition does.
