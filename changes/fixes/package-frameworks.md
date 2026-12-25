- **A project on a framework the package lacks is told so at restore.** The package's build step
  sat at the root of `buildTransitive`, which NuGet counts as fitting any framework, so a .NET
  Framework project restored Proptastic, got no library and failed on every name with CS0246. The
  build step now goes under `net10.0` and `netstandard2.1`, as the library does, and restore says
  NU1202, naming the frameworks the package has.
