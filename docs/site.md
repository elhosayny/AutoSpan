# Documentation site

The GitHub Pages site is built with DocFX from the Markdown articles in `site/`. Install the SDK specified in `global.json`, then run from the repository root:

```sh
dotnet tool restore
dotnet docfx site/docfx.json --warningsAsErrors
dotnet docfx serve site/_site
```

Open the address printed by DocFX to preview the site. Generated output in `site/_site` is not committed. Check examples and claims against the implementation and tests when changing the consumer API. The consumer-facing attributes, decorators, and DI extension are generated into consumer projects rather than exposed as a conventional library API, so the site documents them in articles rather than extracting the generator's internal implementation. The proposed wiki in issue #16 is intended as the detailed API reference; coordinate links and shared claims when it is created.

To enable deployment, configure **Settings → Pages → Build and deployment → Source** as **GitHub Actions**. The `Documentation site` workflow restores the pinned DocFX tool and publishes its output when site files, the tool manifest, or the workflow change on `main`; it can also be run manually from Actions. If the `github-pages` environment has protection rules, satisfy them for the deployment. The published URL is shown in the workflow deployment and should be `https://elhosayny.github.io/AutoSpan/` for the current repository. A successful deployment and repository Pages settings are required before the link works.
