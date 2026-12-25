# Contributing to proptastic-dotnet

This page is how the work on proptastic-dotnet is done, so that it reads the same as in proptastic,
proptastic-rs and proptastic-swift. [AGENTS.md](AGENTS.md) holds the conventions the code is held
to, and `just --list` the commands.

## Reporting a bug or asking for something

Open an [issue](https://github.com/proptastic/proptastic-dotnet/issues/new/choose). For a bug, the
form asks for what helps most: proptastic's version, your .NET SDK, how you ran the property
(`dotnet test` on the testing platform or on VSTest, an IDE's test runner, or the `proptastic`
command), your test framework, and what it printed. The failure's seed, and a small project that
shows the problem, are best of all.

For a security problem, don't open an issue: see [SECURITY.md](SECURITY.md).

Everyone taking part in issues, pull requests and discussions agrees to the
[Code of Conduct](CODE_OF_CONDUCT.md). To report a breach of it, see its
[Enforcement](CODE_OF_CONDUCT.md#enforcement) section.

## Setting up

You need the .NET 10 SDK, the version `global.json` names or a later feature band, on Linux,
Windows or macOS, and [just](https://just.systems) 1.59.0 or later.

```sh
git clone https://github.com/proptastic/proptastic-dotnet.git
cd proptastic-dotnet
just setup
just check
```

`just setup` turns on the commit message hook, once per clone. `just check` runs everything a pull
request needs to pass: the format, every analyzer as an error, the hooks' own cases and the tests.

The tests that compare with the contract's models run only where `PROPTASTIC_TEST_SERVE` names
the program; elsewhere they're reported skipped, and CI runs them on Linux. AGENTS.md says how to
fetch it.

## Making a change

- **Follow [AGENTS.md](AGENTS.md):** the conventions the code is held to, and why.
- **Tests:** a change in behaviour comes with a test that fails without it.
- **The changelog:** a change someone using proptastic would notice gets an entry, as a file of
  its own in `changes/<section>/` ([changes/README.md](changes/README.md)). Don't edit
  `CHANGELOG.md`: a release gathers the files into it ([RELEASING.md](RELEASING.md)).
- **The contract:** a public name, a setting or what a failure prints is proptastic's contract,
  pinned in `contract/`. A change to it starts in proptastic/proptastic, and the pin moves with
  `scripts/pin-contract.sh`.

## Pull requests

- One change per pull request, with a description of what it changes and why. The template asks.
- CI must pass, on Linux and Windows; macOS runs each night, and before a release.

## Commit messages

[Conventional Commits](https://www.conventionalcommits.org) and 42/72:

- **Subject:** `type(scope): subject`, at most 42 characters, imperative ("add", not "adds" or
  "added") and lower case, no full stop at the end.
- **Type:** `feat`, `fix`, `docs`, `test`, `refactor`, `perf`, `build`, `ci`, `chore` or `revert`.
  A breaking change adds `!` before the colon, or a `BREAKING CHANGE:` footer.
- **Scope:** optional and lower case, the area: `core`, `domains`, `contract`, `docs`, `ci` or
  `release`. Leave it out when a change spans several.
- **Body:** after a blank line, wrapped at 72, saying why: what was wrong or missing, and what the
  change does about it. URLs, indented or fenced code, and trailers such as `Co-Authored-By:`
  (last) may run longer.

`.githooks/commit-msg` checks each message as you commit. CI runs the same check on each new
commit (`.githooks/check-commits`); `sh .githooks/test-commit-msg` tests the hook.

A pull request is squash-merged, and its title and " (#<number>)" become the subject on `main`:
keep the title to 42 characters, and the whole subject fits 50. CI checks it
(`.githooks/check-title`), again whenever the title is edited.

A maintainer merges with `.githooks/merge-pr`, not `gh pr merge` by hand. It writes the subject
from the title, takes the body from a file (wrapped at 72) or leaves it empty, checks the whole
message with `commit-msg`, and merges once every check has passed.

```sh
sh .githooks/merge-pr 12            # subject "<title> (#12)", no body
sh .githooks/merge-pr 12 body.txt   # with a body that says why
```

## Licence

proptastic is under the [Apache License 2.0](LICENSE). Contributions are accepted under the same
licence: by opening a pull request, you agree yours is offered under it.
