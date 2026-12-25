# Security

## Supported versions

Nothing is released yet. Once it is, fixes ship as a patch release of the latest minor version,
and older minor versions aren't patched: upgrade to the latest to get a fix.

## Reporting a vulnerability

Please report it privately, through GitHub's
[private vulnerability reporting](https://github.com/proptastic/proptastic-dotnet/security/advisories/new)
(the repository's *Security* tab, then *Report a vulnerability*), rather than in a public issue.

Say what's affected, how to reproduce it, and what it lets someone do. You'll get an acknowledgement
within a week, and we'll keep you informed while it's fixed. Once a fix is released, the advisory
is published, crediting you unless you'd rather not be.

## What proptastic tells an agent

A failure quotes your project and what proptastic drew for it: the counterexample, the failed
assertion's message, the test's name. A coding agent reads it, often with no person in between,
so text planted in a project (a string literal or a comment, a test's name or data, a vendored
file, a pull request) could read as an instruction. proptastic shows it plainly:

- **Hidden characters are shown.** Control, format and direction characters in a counterexample
  show as escapes, such as `\u202e`, never as themselves, so a value can't hide or reorder what's
  around it.

Escapes make planted text plain to see; they can't make an agent treat it as data. Review what an
agent does in a project you don't trust, as you would its tests. See
[Coding agents](https://docs.proptastic.io/agents/).

## What proptastic runs

proptastic runs inside your tests, as your tests: treat running its properties on a project as you
would running that project's tests. It draws inputs to find the one that breaks your code, so a
property may call your code with values it was never written for, and that code does whatever it
does with them.

- **It starts no process.** The library runs your check in the test's own process.
- **It makes no network requests.** The library opens no connection; what your own code does is
  its own.
- **It writes only its own folders:** `bin/proptastic` in the test project, or `PROPTASTIC_DIR`,
  and `.proptastic/` beside the test project's `.csproj`, or `PROPTASTIC_CORPUS`.
