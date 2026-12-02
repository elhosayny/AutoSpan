# Contributing to AutoSpan

Contributions of bug reports, ideas, documentation, tests, and code are welcome.

## Before you start

- Search existing issues and pull requests before opening a new one.
- Use the bug report or feature request template to describe your proposal.
- For a larger change or a new feature, open an issue first so the approach and scope can be discussed before you invest time in an implementation.

## Build and test

Install the .NET SDK specified in [global.json](global.json). From the repository root, run:

```sh
dotnet --version
dotnet build AutoSpan.slnx -c Release
dotnet test AutoSpan.slnx -c Release
```

The solution includes the generator, tests, and samples. To try the Web API sample and dashboard, install the Aspire CLI and run `aspire run`; see the [README](README.md#run-the-aspire-sample). For changes to packaging, see [local package verification](docs/releasing.md#verify-a-package-locally).

## Code style

Enable the repository's pre-commit hook once per clone:

```sh
git config core.hooksPath .githooks
```

The hook checks the library project in the working tree with `dotnet format` and blocks a commit if formatting or style changes are needed. It does not check the samples or test project, or modify or stage files. It checks the current working tree, including unstaged changes; review and stage your changes before committing. To apply formatting and remove unused imports in the library, run:

```sh
dotnet format src/AutoSpan/AutoSpan.csproj
```

The test project links generator source files with different implicit imports. Checking those files in the test project can incorrectly remove imports needed by the generator. Review the resulting changes before staging them. The .NET SDK and any packages needed to restore the library must be available when committing.

## Working on the generator

- The generator is in `src/AutoSpan/`; its xUnit tests are in `tests/AutoSpan.Tests/`.
- The generator targets `netstandard2.0`; its generated code must compile with C# 8. Do not change the generator target or Roslyn version to fix a consumer compatibility issue.
- Keep the incremental pipeline in `TracingGenerator`, symbol analysis in `InterfaceAnalyzer`, value-equal data in models, and rendering in emitters using `SourceWriter`. Keep each declared type in its own file.
- Incremental models must have value equality, including collections, and must not retain Roslyn symbols, syntax nodes, compilations, or locations.
- Preserve the privacy contract: export parameters only when marked with `[SpanTag]` and do not export exception messages.
- Add or update tests for behavior changes, including diagnostics and generated-code compatibility when applicable. Document user-facing changes and limitations.

## Submit a pull request

1. Fork the repository, create a branch, and make a focused change.
2. Run the build and tests above. If you cannot run a relevant check, explain why in the pull request.
3. Open a pull request describing the problem, your changes, and how you tested them. Link the related issue when available.
4. Respond to review feedback and update the pull request as needed.

Thank you for helping improve AutoSpan!
