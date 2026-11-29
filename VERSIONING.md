# Versioning

Routeables follows [Semantic Versioning 2.0.0](https://semver.org/). All the packages of the repository are released together with the same number, set in `Directory.Build.props` (`VersionPrefix`). Changes are listed in [CHANGELOG.md](CHANGELOG.md).

## What the number promises

| Change | Version part |
|--------|--------------|
| A public type or member is removed or renamed, its signature or its documented behaviour changes, a route that matched stops matching, a saved history or snapshot can no longer be read | **Major** |
| A public type or member, a package, a host, a diagnostic or a template is added; code that compiled keeps compiling and behaving the same | **Minor** |
| A bug is fixed, a document or a message is improved | **Patch** |

The public API is what is public in the `Routeables.*` packages, the code the generators write (`AddGeneratedRoutes`, `GoTo{Name}Async`, the `[Persist]` registration), the `ROUT` diagnostic ids and what they mean, and the format of the saved history and snapshots. What is `internal` is not (the repository's assemblies see each other through `InternalsVisibleTo`; a package must be updated with its siblings, which the dependencies already require).

## The packages go together

All the packages have the same version, and each one depends on exactly that version of the others (`[3.0.0]`): the hosts use internal members of the core. Update every Routeables package of an application at once.

## What else is part of the API

A change to one of these breaks an application with no compiler error, so it follows the same rules as a public member:

- the names of the properties of the controls and of the parameters of the components, which XAML and Razor files write;
- the static files an application links to: `_content/Routeables.Blazor/theme.css`, and the service worker `routeables-notifications-worker.js` at the root of the site;
- the routes of `RouteableMain` (`/` and `/{*path}`) and of `RouteableNotFoundPage` (`/not-found`);
- the names of the `ROUT` diagnostics, which a project may silence or promote.

## Diagnostics

A new `ROUT` rule appears as a warning or an info in a minor version and never as an error, except a rule for code that could not work anyway. A rule is promoted to an error only in a major version. The rules are listed in [Diagnostics](docs/guides/diagnostics.md) and in `AnalyzerReleases.Shipped.md`.

## Deprecation

An API is marked `[Obsolete]` with the version that replaces it, stays for at least one minor version, and is removed in the next major version. The CI build fails on use of an obsolete API inside the repository.

## Previews

A preview is built with `-p:VersionSuffix=preview.1` (`2.1.0-preview.1`): nothing to edit in the repository, and no promise on the API until the stable version.

## Releasing

1. Move the rules of `AnalyzerReleases.Unshipped.md` to `AnalyzerReleases.Shipped.md`, under `## Release x.y.z`.
2. Rename `Unreleased` in the changelog to `x.y.z - date`.
3. Set `VersionPrefix` and the `Routeables.*` versions in the `templates/*/content/*.csproj` files.
4. Pack and push the packages to nuget.org, then tag `vx.y.z` and push the tag: the workflow "Release" creates the GitHub release, with the section of the version in the changelog and a link to each package.
5. Set `ApiBaselineVersion` in `Directory.Build.props` to the version that was just published: the next versions are compared with it.

## Checking the public API

The CI packs `Routeables`, `Routeables.Abstraction`, `Routeables.Native`, `Routeables.Blazor`, `Routeables.AspNetCore` and `Routeables.Avalonia` on Linux, and `Routeables.Wpf`, `Routeables.WinUI3`, `Routeables.Maui` and `Routeables.Uno` on Windows, with `EnablePackageValidation` against `ApiBaselineVersion` (the job "API compatibility with the last release", which blocks). A removed or changed public type or member is reported in a minor or a patch version. Run the same check locally:

```
dotnet pack src/Routeables.Core/Routeables.Core.csproj -c Release -p:EnablePackageValidation=true -p:PackageValidationBaselineVersion=2.1.0
```

A major version is allowed to break: while `VersionPrefix` is a major above `ApiBaselineVersion`, the job compares nothing and says so. It compares again once the baseline is the version that was published (step 5 above).
