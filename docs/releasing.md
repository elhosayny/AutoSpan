# Building and releasing AutoSpan

## Verify generator symbols

Release builds embed a portable PDB in the analyzer DLL. The SDK generates Source Link from Git metadata and maps the checkout to `/_/` so the symbols do not record the local checkout path. Publish the same `.nupkg` as before: there is no separate symbol package, symbol server upload or additional release credential.

To check a public revision, use a clean checkout of `elhosayny/AutoSpan` with Git metadata and LF line endings for generator sources. After packing as below, run from the repository root in PowerShell:

```powershell
dotnet run --file scripts/verify-source-link.cs -- "artifacts/AutoSpan.$version.nupkg" (git rev-parse HEAD)
```

This optional online check reads the packaged DLL, compares the NuGet and Source Link revisions to HEAD, then downloads `TracingGenerator.cs` from that revision and compares its SHA-256 checksum with the PDB. Run it after pushing the commit, not against unpublished local changes. If an existing Windows checkout still uses CRLF, use a fresh checkout before building. The regular package smoke test does not require access to GitHub source files.

## Verify a package locally

The generator is packaged as an analyzer under `analyzers/dotnet/cs`. The package smoke project uses a `PackageReference`, so it verifies the package rather than the generator project reference.

From the repository root, using PowerShell:

```powershell
$version = '0.1.0-local'
dotnet pack src/AutoSpan/AutoSpan.csproj -c Release -p:Version=$version -o artifacts
dotnet restore tests/AutoSpan.PackageSmoke/AutoSpan.PackageSmoke.csproj `
  --source (Join-Path (Get-Location) 'artifacts') `
  --packages (Join-Path (Get-Location) 'tests/AutoSpan.PackageSmoke/obj/package-cache') `
  --no-cache -p:AutoSpanPackageVersion=$version
dotnet run --project tests/AutoSpan.PackageSmoke -c Release --no-restore `
  -p:AutoSpanPackageVersion=$version
```

Use a fresh package cache or a new version when repeating the check after changing the generator: NuGet can reuse an already extracted package with the same ID and version.

## Test the publish workflow offline

CI runs these checks on pull requests and pushes to `main` and `master`. To run them locally, use Python 3 and Bash from the repository root:

```sh
python -B scripts/test_publish.py
```

The tests simulate NuGet.org responses without contacting the feed, using credentials or publishing a package. A failure blocks CI. Check the failing test for a regression in tag validation, duplicate detection, index error handling or step order.

## Configure publishing

1. Create a GitHub repository and push the project when you are ready. The release workflow adds its repository URL to the package metadata from the GitHub Actions context.
2. On NuGet.org, configure a trusted publishing policy for the package owner and GitHub repository. Set the workflow filename to `publish.yml` and the environment to `nuget-publish`. Restrict the policy scope to the `AutoSpan` package ID. Confirm that the ID can be published by the intended NuGet account. Update any existing policy that refers to `release` before publishing with the renamed environment.
3. In GitHub, configure a `nuget-publish` environment. Recreate any required reviewers, protections, or environment-scoped secrets previously configured for `release`. Set `NUGET_USER` as a GitHub Actions secret to the NuGet.org account's profile name (not its email address).
4. When ready to release, create and push a version tag such as `v0.1.0` or `v0.1.0-beta.1`. Accepted prerelease labels are `alpha`, `beta`, and `rc`, optionally followed by a numeric identifier without leading zeroes. From GitHub Actions, manually run **Publish NuGet package** and select that tag as the workflow ref. The workflow does not publish on a tag push alone.

For future tags that include this workflow change, the workflow checks the [public AutoSpan version index](https://api.nuget.org/v3-flatcontainer/autospan/index.json) after validating the tag and before checkout. Older tags still run their original workflow.

- **Version already published:** Check the selected tag. Start a **new** manual run under **Publish NuGet package → Run workflow → Tags** and select the intended unpublished tag. **Re-run jobs** uses the same ref. A released version cannot be replaced; use a new version for corrections.
- **Cannot verify the index:** The workflow stops without publishing. Retry when NuGet.org returns a valid index.

If the version is absent, the workflow builds the solution, runs the tests, packages the selected version, and runs the package smoke consumer before requesting a short-lived NuGet credential and publishing. The push still fails on a conflict if another run publishes the version in the meantime.

The CI workflow runs the build, tests, package creation, and package smoke check on pull requests and pushes to `main` or `master`. GitHub Actions workflows and trusted publishing require the corresponding GitHub and NuGet.org setup; local verification does not exercise the remote credential exchange or publish step.

