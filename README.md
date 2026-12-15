# Pantheon package index

| Package | Purpose |
| --- | --- |
| [Pantheon](Pantheon/Pantheon/README.md) | Core application and module abstractions, lifecycle orchestration, and configurable modules. |
| [Pantheon.Common](Pantheon/Pantheon.Common/README.md) | Shared package exception type with stable error codes. |
| [Pantheon.AspNet](Pantheon/Pantheon.AspNet/README.md) | ASP.NET Core `WebApplication` and builder adapters for Pantheon. |
| [Pantheon.AspNet.Identity](Pantheon/Pantheon.AspNet.Identity/README.md) | ASP.NET Core Identity services with configurable authentication and authorization. |
| [Pantheon.AspNet.Blazor](Pantheon/Pantheon.AspNet.Blazor/README.md) | Razor Components endpoint and render-mode integration for ASP.NET Core. |
| [Pantheon.Discovery](Pantheon/Pantheon.Discovery/README.md) | Assembly-based module discovery, dependency ordering, and registration. |
| [Pantheon.Data](Pantheon/Pantheon.Data/README.md) | Shared configuration contracts for EF Core database modules. |
| [Pantheon.Data.Sqlite](Pantheon/Pantheon.Data.Sqlite/README.md) | EF Core SQLite `DbContext` registration module. |
| [Pantheon.Data.PostgreSQL](Pantheon/Pantheon.Data.PostgreSQL/README.md) | EF Core PostgreSQL `DbContext` registration module. |
| [Pantheon.Data.Identity](Pantheon/Pantheon.Data.Identity/README.md) | Entity Framework Core stores for ASP.NET Core Identity. |
| [Pantheon.Caching](Pantheon/Pantheon.Caching/README.md) | Cache-provider contracts based on `IDistributedCache`. |
| [Pantheon.Caching.InMemory](Pantheon/Pantheon.Caching.InMemory/README.md) | Process-local `IDistributedCache` provider module. |
| [Pantheon.Caching.Redis](Pantheon/Pantheon.Caching.Redis/README.md) | Redis-backed `IDistributedCache` provider module. |
| [Pantheon.Caching.Hybrid](Pantheon/Pantheon.Caching.Hybrid/README.md) | L1 local and L2 external cache composition with TTL-aware backfill. |
| [Pantheon.Logging](Pantheon/Pantheon.Logging/README.md) | `Microsoft.Extensions.Logging` configuration module. |
| [Pantheon.Logging.Sentry](Pantheon/Pantheon.Logging.Sentry/README.md) | Sentry logging and ASP.NET Core SDK integration. |
| [Pantheon.ErrorReporting](Pantheon/Pantheon.ErrorReporting/README.md) | Provider-neutral error reporting contracts and no-op implementation. |
| [Pantheon.ErrorReporting.Sentry](Pantheon/Pantheon.ErrorReporting.Sentry/README.md) | Sentry error reporting provider and ASP.NET Core integration. |

# Maintainer guide

Pantheon is a collection of independently installable .NET packages. The
package guides above are written for application developers; this file is the
repository map and operating guide for maintainers.

## Repository layout

- `Pantheon/` contains the solution, package projects, package guides, and test
  projects. The projects target .NET 10.
- `pantheon.config.json` is the authoritative list of packages included in
  version synchronization and publishing. Update it when adding or removing a
  package.
- `version-sync.mjs` updates each configured package project's `<Version>`
  element.
- `publish.mjs` validates package versions, packs each configured project, and
  pushes its NuGet package.
- `.github/workflows/publish.yml` runs the release flow when a `v*` tag is
  pushed.

## Development

Install the .NET 10 SDK and Node.js 20. Restore, build, and test the solution
from the repository root:

```shell
dotnet restore Pantheon/Pantheon.slnx
dotnet build Pantheon/Pantheon.slnx --no-restore
dotnet test Pantheon/Pantheon.slnx --no-build
```

Keep package README examples aligned with the package APIs and add focused
tests for behavior changes. Each package README is included in its NuGet
package as its public-facing package guide.

## Versioning and publishing

All package projects are released at one version. Before a release, update the
versions locally and inspect the planned package set:

```shell
node version-sync.mjs 1.2.3
node publish.mjs 1.2.3 --dry-run
```

`version-sync.mjs` reads the package list from `pantheon.config.json`, finds
each project's `<Version>` XML element, and writes the requested version. Its
`--dry-run` option reports which project files would change without writing
them.

`publish.mjs` reads the same package list and obtains each project's
`PackageId`, `Version`, and `TargetFramework` from MSBuild. It fails unless all
configured projects have the requested version. In a real run it packs each
project in Release configuration, verifies the expected `.nupkg` exists, and
pushes it to NuGet.org using `NUGET_API_KEY`. Its `--dry-run` option validates
the project versions and prints the planned pack/push operations; it does not
pack or publish.

The GitHub Actions workflow runs only for pushed tags matching `v*`. It removes
the leading `v`, runs `version-sync.mjs` in the workflow checkout, obtains a
short-lived NuGet API key through NuGet Trusted Publishing, then runs
`publish.mjs`. The `release` GitHub environment and the NuGet trusted-publishing
policy must authorize this repository and workflow. The workflow needs
`id-token: write` for that exchange; maintainers do not store a long-lived
NuGet API key in the repository. Because synchronization occurs in the runner,
the tag itself does not need to contain already-synchronized project versions.

For a local release, use a real NuGet API key only in the environment:

```shell
NUGET_API_KEY=<key> node publish.mjs 1.2.3
```

Do not commit the key or put it in command history. Publishing is irreversible
for an already-used NuGet package version; verify the version and dry-run
output before pushing a release tag.

## Agent-assisted contributions

Human contributors remain in the loop and own the direction of the project.
Creative ideas, product decisions, and final acceptance belong to a human.
An agent may implement a change only when the human can visualize how it will
be implemented and can understand, review, and take responsibility for the
resulting code. Use agents to accelerate implementation, not to delegate
judgment or ownership. Review the diff, run relevant validation, and make the
release decision as the responsible maintainer.

## Contributor

- [itzmerobby](https://github.com/itzmerobby)

## License

The packages are licensed under the MIT license.
