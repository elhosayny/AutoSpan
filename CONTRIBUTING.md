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

Before opening a pull request, check the library project's formatting and style:

```sh
dotnet format src/AutoSpan/AutoSpan.csproj --verify-no-changes --severity warn
```

To apply formatting and remove unused imports in the library, run:

```sh
dotnet format src/AutoSpan/AutoSpan.csproj
```

The test project links generator source files with different implicit imports. Checking those files in the test project can incorrectly remove imports needed by the generator. Review the resulting changes before staging them.

## Working on the generator

- The generator is in `src/AutoSpan/`; its xUnit tests are in `tests/AutoSpan.Tests/`.
- The generator targets `netstandard2.0`; its generated code must compile with C# 8. Do not change the generator target or Roslyn version to fix a consumer compatibility issue.
- Keep the incremental pipeline in `TracingGenerator`, symbol analysis in `InterfaceAnalyzer`, value-equal data in models, and rendering in emitters using `SourceWriter`. Keep each declared type in its own file.
- Incremental models must have value equality, including collections, and must not retain Roslyn symbols, syntax nodes, compilations, or locations.
- Preserve the privacy contract: export parameters only when marked with `[SpanTag]` and do not export exception messages.
- Add or update tests for behavior changes, including diagnostics and generated-code compatibility when applicable. Document user-facing changes and limitations.

## Automated Claude Code review

The Claude Code Review workflow posts advisory feedback on same-repository, non-bot pull requests targeting `main`, once they are ready for review. Drafts are skipped. The workflow posts one tracking comment and updates it when commits are pushed to a ready pull request. Fork and bot PRs do not send code to Claude through this workflow. The review does not run PR code, replace CI, or approve or merge changes. The workflow reads [REVIEW.md](REVIEW.md) from the pull request's base commit, so changes to the guide apply to future reviews after merge. If the guide is absent on the base, the built-in criteria still apply.

A maintainer must install the [Claude Code GitHub app](https://github.com/apps/claude) on the repository and configure one Actions secret in **Settings → Secrets and variables → Actions**: `ANTHROPIC_API_KEY` or `CLAUDE_CODE_OAUTH_TOKEN`. The app installation provides GitHub access, not model credentials. See [Anthropic's setup guide](https://github.com/anthropics/claude-code-action/blob/main/docs/setup.md) for credential options. Once configured, open or update a same-repository PR and verify that the Actions job and review comment appear.

## Submit a pull request

1. Fork the repository, create a branch, and make a focused change.
2. Run the build, tests, and code style check above. If you cannot run a relevant check, explain why in the pull request.
3. Open a pull request describing the problem, your changes, and how you tested them. Link the related issue when available.
4. Respond to review feedback and update the pull request as needed.

Thank you for helping improve AutoSpan!
