# Building and releasing AutoSpan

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

## Configure publishing

1. Create a GitHub repository and push the project when you are ready. The release workflow adds its repository URL to the package metadata from the GitHub Actions context.
2. On NuGet.org, configure a trusted publishing policy for the package owner and GitHub repository. Set the workflow filename to `publish.yml` and the environment to `nuget-publish`. Restrict the policy scope to the `AutoSpan` package ID. Confirm that the ID can be published by the intended NuGet account. Update any existing policy that refers to `release` before publishing with the renamed environment.
3. In GitHub, configure a `nuget-publish` environment. Recreate any required reviewers, protections, or environment-scoped secrets previously configured for `release`. Set `NUGET_USER` as a GitHub Actions secret to the NuGet.org account's profile name (not its email address).
4. When ready to release, create and push a version tag such as `v0.1.0` or `v0.1.0-beta.1`. Accepted prerelease labels are `alpha`, `beta`, and `rc`, optionally followed by a numeric identifier without leading zeroes. From GitHub Actions, manually run **Publish NuGet package** and select that tag as the workflow ref. The workflow does not publish on a tag push alone.

The release workflow builds the solution, runs the tests, packages the selected version, and runs the package smoke consumer before requesting a short-lived NuGet credential and publishing. A released package version cannot be replaced: publish a new version for corrections.

The CI workflow runs the build, tests, package creation, and package smoke check on pull requests and pushes to `main` or `master`. GitHub Actions workflows and trusted publishing require the corresponding GitHub and NuGet.org setup; local verification does not exercise the remote credential exchange or publish step.

