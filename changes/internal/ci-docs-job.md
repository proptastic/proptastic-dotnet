- **CI tests the docs in a job of their own.** Each system runs `check`, the format, the analyzers,
  the hooks and the library's tests (`just ci-library`), beside `docs`, the docs' tests (`just
  ci-docs`), as the docs' tests take as long as the rest together and one job running both came
  within two minutes of its timeout on Windows. `Proptastic.Library.slnf` and
  `Proptastic.Docs.slnf` split the solution, and `lint` checks each project is in one of them.
