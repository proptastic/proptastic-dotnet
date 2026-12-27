- **A release's tag publishes the API reference.** `.github/workflows/reference.yml` builds it with
  DocFX as `just docs` does, adds it to the `gh-pages` branch as `X.Y.Z/`, beside every earlier
  release's, with an index of them and `latest/`, and fails until
  https://proptastic.github.io/proptastic-dotnet/X.Y.Z/ serves, as the contract's D7 asks. A dry
  run stages the site as an artifact and pushes nothing. `just docs` builds the source generators
  first, so it passes on a fresh clone.
