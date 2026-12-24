- **A search `proptastic fuzz` arms is coverage-guided.** Where fuzz rewrote the code under test
  with probes, each input is a kept one's choices changed, or now and then drawn afresh, and an
  input that reaches a branch, or a branch's hit count, no input before it did is kept, so the
  search climbs into the code (decision 69). What it kept goes to `.proptastic/fuzz/`, beside the
  corpus, for the next search to start from, at most `PROPTASTIC_FUZZ_KEEP` inputs a property,
  1,000 unless said, the least useful dropped first. Its answers count the branches reached of
  those loaded.
