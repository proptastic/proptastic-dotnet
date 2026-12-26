- **The Unity packages on each release.** A GitHub release carries `io.proptastic-X.Y.Z.tgz` and
  `io.proptastic.zones-X.Y.Z.tgz`, which Unity's Package Manager installs with **Install package
  from tarball…**, so a Unity project needs no clone to build them from. `scripts/unity.sh
  tarballs X.Y.Z` packs them from the tag.
