# Contributing

Thank you for looking into Tugra. The project is young and its API is still moving, so please open an issue
before you start on anything larger than a small fix.

## Set up

You need the .NET SDK named in `global.json` and git with bash (Git Bash on Windows).

```bash
bash tools/setup-hooks.sh
```

This enables the hooks in `.githooks`. They run before every commit and check four things:

1. **Identity.** Commits must use a GitHub noreply address
   (`<id>+<login>@users.noreply.github.com`), so that no private address enters the public history.
2. **Branch.** There are no direct commits on `main`.
3. **File size.** New files above 1 MiB are rejected outside the test asset and golden folders.
4. **Forbidden patterns.** A scan for text that must never be committed (names, domains, local paths, keys).
   The pattern list is deliberately kept outside the repository; `setup-hooks.sh` tells you how to point the
   hook at your own list.
   A line of the list is an extended regular expression, or `tree [!path ...] => expression`, which is looked for only in the
   files as they are now. The head of `tools/check-forbidden.sh` describes the format.

A second hook checks the commit message (see below). CI runs the same checks, so skipping the hooks does not skip the rules.

## Branches and pull requests

- Work on a branch and open a pull request against `main`.
- `main` is protected: changes land only through a pull request with green checks.
- History is not rewritten: no amend, rebase or force-push on a branch that has been pushed.

## Commit messages

```
type(scope): subject
```

- `type` is one of `feat`, `fix`, `perf`, `refactor`, `docs`, `test`, `build`, `ci`, `chore`.
- `scope` is optional, lower case.
- The header is ASCII, at most 72 characters.
- Everything in the repository is written in English: code, comments, documents and commit messages.
- Tool attribution lines (`Co-Authored-By`, `Generated with` and the like) are not used.

## Tests

```bash
dotnet build -c Release
dotnet test -c Release --no-build      # net8.0 and net10.0; the runtimes of both are needed
bash tools/check-licenses.sh           # after a restore
bash tools/tests/hooks.test.sh
bash tools/tests/workflows.test.sh
```

Changes come with tests.

## Sources and dependencies

- The encoders are written from public descriptions of the symbologies. Do not copy or adapt code from another
  QR code or barcode library.
- The library has no runtime dependency, and none is added.
