# Contributing

Before you change anything, read the [rules](rules/README.md): they are short and they are what review checks.

- Required for every change: XML docs on every member (private members and tests too), braces on every block, and tests in the same change.
- Layers, naming, testing and the signing process are in [rules/plugin.md](rules/plugin.md), [rules/naming.md](rules/naming.md) and [rules/testing.md](rules/testing.md).
- Build and test with the .NET 9 SDK: `dotnet test`, or `scripts/test.sh` in a container. Warnings are errors.
- Keep a change small and focused, with a line in `CHANGELOG.md` when behaviour changes.
- Dependencies, the SDK pin included, are updated by hand in `Directory.Packages.props`, together with the code that needs the new version. No bot opens dependency pull requests in this repository.
- Never put keys, real customer data or signing keys in an issue, a pull request or a fixture.

This repository is private and proprietary (see `LICENSE`); a contribution is made on the understanding that Innovayse owns the result.
