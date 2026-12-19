# Contributing

How to build and test Function Injection, how the repository is organized, and how a version is released. For how to use the library, see the [README](README.md).

## Building

```powershell
dotnet build
dotnet test
dotnet run -c Release --project benchmarks/FunctionInjection.Benchmarks -- --filter *
```

## Layout

| Folder | Contents |
| --- | --- |
| `src/FunctionInjection` | The library, for .NET 10 and .NET 11: no package dependencies on .NET 11, only the dependency injection abstractions on .NET 10 |
| `src/FunctionInjection.Generators` | The source generator, shipped inside the library's package |
| `src/FunctionInjection.AI`, `src/FunctionInjection.Mcp` | The tools, built on the `Microsoft.Extensions.AI` packages and the MCP SDK |
| `tests/FunctionInjection.Tests` | The tests |
| `tests/FunctionInjection.Tests.Library` | A project whose functions the tests register from outside, through `[FunctionRegistrations]` |
| `benchmarks/FunctionInjection.Benchmarks` | The same operation as a service, as a function, through MediatR and through Mediator: [the results](benchmarks/README.md) |
| `site` | The website: plain HTML and CSS with its own fonts, structured data for search engines and an `llms.txt` for AI assistants. `.github/workflows/pages.yml` publishes it to GitHub Pages on every push to `main` that changes it. The version shown in its facts and structured data is maintained by hand and must be updated with each release |
| `tools/og-image` | The image social networks show when the site is shared, as HTML: `site/og-image.png` is a screenshot of it, and the command that takes it is in the file |

## Project settings

- **Shared settings.** Settings shared by all projects are in `Directory.Build.props`, package versions in `Directory.Packages.props`. The libraries are built with XML documentation and with the analyzers .NET recommends for code that others call.
- **Public API.** Each library's public surface is listed in its `PublicAPI.Unshipped.txt` (and in `PublicAPI.Shipped.txt` once a version has shipped): any change to it raises a warning until the list is updated, so every change is deliberate. The generator's diagnostics are tracked the same way in `AnalyzerReleases.*.md`.
- **Source Link.** Symbols point to the sources of the exact commit on GitHub, so a debugger can step into the code the library was built from; on GitHub Actions the build is also deterministic, with no local machine paths embedded.
- **CI.** `.github/workflows/ci.yml` builds, tests on both .NET versions and packs, on every push and pull request.

## Releasing

Packages are published to nuget.org from GitHub Actions using [trusted publishing](https://learn.microsoft.com/nuget/nuget-org/trusted-publishing): no API key is stored anywhere.

1. `Version` in `Directory.Build.props` sets the version of all three packages: `0.1.0`, then `0.1.1`, `0.2.0-preview.1` or `0.2.0`.
2. Pushing a tag with the same version, on a commit on `main`, publishes it: `git tag v0.1.0`, then `git push origin v0.1.0`.
3. `.github/workflows/publish.yml` checks that the tag matches the version and that the commit is on `main`, then builds, runs the tests, packs, and pushes the packages with their symbols.

A version on nuget.org cannot be deleted, only unlisted. After a release, move the entries of `PublicAPI.Unshipped.txt` into `PublicAPI.Shipped.txt` and those of `AnalyzerReleases.Unshipped.md` into `AnalyzerReleases.Shipped.md` under `## Release <version>`, and set `PackageValidationBaselineVersion` to the released version so that package validation compares the next one against it. The analyzers of Roslyn accept only numbers in that heading, such as `0.2.0`: after a preview, the rules stay in `AnalyzerReleases.Unshipped.md` until the version without a suffix.
