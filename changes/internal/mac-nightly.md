- **Macs run each night, not on every pull request.** Pull requests, the merge queue and pushes to
  main run Linux and Windows; every system, macOS too, runs each night and by hand, and a release's
  commit must pass that full run before its tag (`scripts/full-run.sh`).
