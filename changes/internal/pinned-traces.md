- **The shrink traces are pinned with the contract.** `scripts/pin-contract.sh` copies each trace
  the tests follow from proptastic's test resources at the pinned commit and writes its SHA-256 to
  `contract/pin.json`, and a test fails a copy that isn't the file the pin names, until the
  contract carries the traces itself.
