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

To measure tracing overhead separately from the tests, see the [performance benchmarks](docs/performance.md).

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

## Local agent test hooks

Codex and Claude Code share a read-only `Stop` hook. It compares your checked-out worktree, including branch commits and local edits, with the merge base of your local `origin/main`. When production C# under `src/` changes, it expects a new or behaviorally edited xUnit test or package smoke scenario. New or behaviorally edited scenarios should separate fixture setup, the operation under test, and assertions with `// Arrange`, `// Act`, and `// Assert` comments in that order. It does not impose formatting on untouched tests.

- Install Node.js 20+ and Git on the machine running the agent (Windows PowerShell works without WSL). Fetch `origin/main` before starting work.
- **Codex:** open the repository as a trusted project, then review and trust the hook in `/hooks`. The configuration is in `.codex/hooks.json`.
- **Claude Code:** use the project configuration in `.claude/settings.json` and review it in `/hooks`. Use a current Claude Code version with [exec-form command hooks](https://code.claude.com/docs/en/hooks#exec-form-and-shell-form). For an end-to-end check, open a disposable worktree with a production C# edit but no test change, then start a Claude Code session there and ask it to finish without modifying files. Verify it reports the missing-test prompt on its first stop.
- The first stop can ask the agent to add or structure a test and run `dotnet test`. A second stop reports the remaining issue instead of looping. The check is branch-level and recognizes the repository's ordinary xUnit `[Fact]`/`[Theory]` declarations and package smoke entry point; it cannot judge whether a test proves the intended behavior. Review and CI still do that.
- The package smoke test is one scenario: if you change the behavior of `Program.cs`'s explicit, static `Main`, add the three markers to that method. Supported return types are `void`, `int`, `Task`, and `Task<int>`; the hook does not count top-level statements.
- The delta check shares one time budget across all Git calls. If it cannot finish, it warns instead of blocking the agent.
- Run the hook's regression tests with `node --test scripts/check-agent-tests.test.mjs`. The [Agent hook tests workflow](.github/workflows/agent-hook-tests.yml) runs the same suite on pull requests and pushes to `main` that change the scripts, hook settings, or workflow. This check is separate from Claude's GitHub reviews and does not launch either coding agent.

## Automated Claude Code review

The Claude Code Review workflow posts advisory feedback on same-repository, non-bot pull requests targeting `main`, once they are ready for review. Drafts are skipped. The workflow posts one tracking comment and updates it when commits are pushed to a ready pull request. Fork and bot PRs do not send code to Claude through this workflow. The review does not run PR code, replace CI, or approve or merge changes. The workflow reads [REVIEW.md](REVIEW.md) from the pull request's base commit, so changes to the guide apply to future reviews after merge. If the guide is absent on the base, the built-in criteria still apply.

A maintainer must install the [Claude Code GitHub app](https://github.com/apps/claude) on the repository and configure one Actions secret in **Settings → Secrets and variables → Actions**: `ANTHROPIC_API_KEY` or `CLAUDE_CODE_OAUTH_TOKEN`. The app installation provides GitHub access, not model credentials. See [Anthropic's setup guide](https://github.com/anthropics/claude-code-action/blob/main/docs/setup.md) for credential options. Once configured, open or update a same-repository PR and verify that the Actions job and review comment appear.

## Submit a pull request

1. Fork the repository, create a branch, and make a focused change.
2. Run the build, tests, and code style check above. If you cannot run a relevant check, explain why in the pull request.
3. Open a pull request describing the problem, your changes, and how you tested them. Link the related issue when available.
4. Respond to review feedback and update the pull request as needed.

Thank you for helping improve AutoSpan!
