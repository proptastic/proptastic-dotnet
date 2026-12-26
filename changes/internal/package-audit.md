- **A package with a known vulnerability fails the build.** NuGet's audit, every package direct
  or transitive at any severity, is an error in each restore, and `just audit`, which CI runs,
  lists any in the library, its tests, the docs and the framework samples. There are none.
