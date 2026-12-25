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

A second hook checks the commit message (see below). CI repeats the identity, commit message and forbidden pattern checks, so skipping
the hooks does not skip those. The branch and file size rules are kept by the hook and by review.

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
bash tools/tests/package.test.sh      # the package checker, the smoke test and the release notes; needs zip and unzip
bash tools/tests/workflows.test.sh
```

Changes come with tests.

The golden files of the tests are written anew by running the tests with `TUGRA_UPDATE_GOLDEN=1`; review what changed before you commit
it. This works on your machine only and never on CI, where the files are compared.

To try the codes with phone cameras, `dotnet run --project samples/SampleSheet -- <folder>` writes a page of sample codes to a folder.

The C# blocks of `README.md` and of `src/Toykhan.Tugra/PACKAGE-README.md` are the regions of `DocumentationSamplesTests`, byte for byte:
change the two together.

## Packages and releases

```bash
dotnet pack src/Toykhan.Tugra -c Release -o artifacts/packages    # a package and a symbols package
bash tools/check-package.sh artifacts/packages                    # what is in it, its license, that it has no dependency
bash tools/smoke-test-package.sh artifacts/packages               # installs it in a project of its own, for net8.0 and net10.0
```

The check of the package needs a clone whose `origin` is this repository on GitHub: the symbols have to link to it. It also needs the list
of forbidden patterns, as the hook does (`git config tugra.forbiddenFile`, or the variables that the head of `tools/check-package.sh` names);
without a list it stops with exit status 2.

The version comes from `version.json`; a build of a tag `vX.Y.Z` has exactly that version, and any other build has a suffix with the commit.
To release, a maintainer moves the notes of `CHANGELOG.md` under a heading `## [X.Y.Z]`, merges that, and pushes the tag on a commit of
`main`. `.github/workflows/release.yml` then builds, tests, packs, checks and tries the package, and publishes it to nuget.org only after a
maintainer has approved the job.

## Sources and dependencies

- The encoders are written from public descriptions of the symbologies. Do not copy or adapt code from another
  QR code or barcode library.
- The library has no runtime dependency, and none is added.

## Test data

Sample texts and test data are invented. Do not add real documents, logos, names or data that belong to a company or a person. The theme of
the examples and the tests is an invented bookshop with its books, orders and shelves.

## License of contributions

By contributing you agree that your contribution is licensed under the [MIT License](LICENSE).

## Conduct

This project follows the [Contributor Covenant](CODE_OF_CONDUCT.md).
