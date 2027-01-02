# Releasing proptastic-dotnet

Nothing is released yet. This is how a release will be made, as the other editions make theirs, so
the first follows the same steps. Making a release, its tag and publishing to NuGet are the
maintainer's call ([AGENTS.md](AGENTS.md)).

A release is the `Proptastic` package on NuGet, built from a commit whose `CHANGELOG.md` has the
release's section, the tag `vX.Y.Z` on that commit, and a GitHub release whose notes are written
for it ([Release notes](#release-notes)).

The version is the train's, the same as the Java, Rust and Swift editions' where they release
together: the C# edition's first is numbered as the train whose features it ships.

## Before a release

- **The changelog:** X.Y.Z has entries waiting in `changes/`, or its section in `CHANGELOG.md`
  (`scripts/changelog.sh check --for X.Y.Z`).
- **The release notes:** `release-notes/X.Y.Z.md` is there and keeps its rules, and once
  `CHANGELOG.md` has X.Y.Z's section, `scripts/changelog.sh notes X.Y.Z` prints them.
- **The contract's release rule:** nothing in C#'s adoption is pending for X.Y.Z or earlier
  (`node scripts/contract.mjs release csharp X.Y.Z --contract <this repository>/contract/v1.json`,
  run from a proptastic checkout). An entry that is is finished first, or given a later target in
  proptastic's contract, in a pull request that says why.
- **The docs site:** no side of it is still coming for C# in X.Y.Z (proptastic's
  `docs/scripts/check-editions.mjs --release --edition csharp --version X.Y.Z`).

## Each release

1. **The release commit,** `chore(release): version X.Y.Z`, in a pull request: the changelog's
   section for it, `scripts/changelog.sh release X.Y.Z`, which gathers the entries in `changes/`
   and deletes them ([changes/README.md](changes/README.md)); the release notes,
   `release-notes/X.Y.Z.md`, written from that section ([Release notes](#release-notes)); and the
   package's version.
2. **The full run,** once the pull request is merged: pull requests and pushes to main run no
   Mac, so the squash commit must pass the full run, Linux, Windows and macOS, before anything is
   tagged or built. The nightly runs main; to run it now, start it from main while main is still
   that commit, or from a branch made at it. `scripts/full-run.sh` stops the release, naming what
   to run, until a full run passed on that exact commit (where it runs in a workflow, its job
   needs `permissions: actions: read`):
   ```sh
   gh workflow run ci.yml --ref main
   GITHUB_REPOSITORY=proptastic/proptastic-dotnet sh scripts/full-run.sh <release commit> ci.yml
   ```
3. **The tag,** on the squash commit, once the full run passed on it:
   ```sh
   git tag vX.Y.Z <release commit> && git push origin vX.Y.Z
   ```
4. **The API reference,** published by the tag: `.github/workflows/reference.yml` builds it
   with DocFX as `just docs` does, adds it to the `gh-pages` branch as `X.Y.Z/`, beside every
   earlier release's, and waits for https://proptastic.github.io/proptastic-dotnet/X.Y.Z/ to
   serve, the contract's D7. The release isn't done until that run passes. A run that failed, or
   a tag pushed before the workflow could see it, is run again by hand:
   ```sh
   gh workflow run reference.yml -f tag=vX.Y.Z
   ```
5. **The packages,** by the tag too: `.github/workflows/release.yml` stops unless the full run
   passed on the commit, packs the five NuGet packages and Unity's two tarballs, `io.proptastic`
   and `io.proptastic.zones`, which its Package Manager installs with **Install package from
   tarball…**, and checks each says X.Y.Z. Then it waits for the `release` environment's
   reviewer. Once they approve, it pushes the packages to NuGet, where a version can never be
   replaced, and makes the GitHub release, its notes `release-notes/X.Y.Z.md` and a link to the
   changelog's section, with the tarballs attached. A re-run pushes only what NuGet lacks.

   NuGet takes them by [trusted publishing](https://learn.microsoft.com/nuget/nuget-org/trusted-publishing),
   so no key is kept: a policy on nuget.org names this repository, `release.yml` and the `release`
   environment, and that environment's variable `NUGET_USER` is the profile name of whoever made
   the policy.
6. **The docs site,** in a proptastic pull request, which pins the site's C# snippets and captures
   again and moves its released version to X.Y.Z, so the `<NewIn>` badges for what X.Y.Z brings
   show nothing.

## Release notes

The changelog is the complete record: every change, said plainly and exactly. The release notes are
what a developer reads on the release's page: the few changes they'll feel, said warmly. So they're
written for each release, as `release-notes/X.Y.Z.md` in the release commit, and the release
publishes that file, never the changelog's section. `scripts/changelog.sh notes X.Y.Z` prints them,
with a link to the changelog's section after, and fails when the file is missing, has no item, or
names a pull request, an issue or a decision by number; `scripts/changelog.sh check` holds every
file in `release-notes/` to the same.

Write them from the changelog's section (`scripts/changelog.sh preview X.Y.Z`), for someone who
uses proptastic and has never seen this repository:

- **Benefit first, for something new.** Say what the reader can now do, not how it works, and vary
  the voice: "Now you can …", "Meet …", "Your failing test now …".
- **Before and after, for a fix.** "Previously …; now …".
- **Only shipped bugs.** A fix is in the notes only if its bug was in a release someone could
  install. A bug made and fixed between two releases gets no line, so compare with the release
  before this one, not with `main` last week.
- **Curated, not complete.** The changes a reader will feel, the most felt first; the changelog has
  the rest. Leave out what only someone working on proptastic sees.
- **Plain words.** No file names, issue or pull request numbers, decision numbers, contract ids or
  card names. Name a type, setting or command where the reader needs it to use the change.
- **Warm and short.** Each item is a bold headline of a few words, then one or two sentences. An
  optional sentence above the items can say what the release is about.

## A patch from a release branch

A patch to a release main has moved past is cut from a branch made from the release's tag,
`release/X.Y.x`:

1. The fix, in a pull request to `release/X.Y.x`, with its changelog entry; the same fix goes to
   main in a pull request of its own.
2. The release commit, `chore(release): version X.Y.Z`, on `release/X.Y.x`, then the tag, the
   API reference, the package and the GitHub release, as above.
3. **The changelog back on main,** in a pull request whose subject has the `release` scope, the
   one change to `CHANGELOG.md` a pull request may make (`scripts/changelog.sh check`): X.Y.Z's
   section exactly as the patch has it, and any entry in `changes/` that X.Y.Z already released
   deleted, or the next release lists it again.
