---
name: maintain-pantheon-ecosystem
description: User's guide for maintaining the Pantheon ecosystem libraries in this repository. Use whenever creating, modifying, testing, or releasing Pantheon packages, their READMEs, or their library-ref skills.
---

# Maintaining the Pantheon Ecosystem

## Mandatory rule: library changes and library-ref skills stay in lockstep

**Any change to a Pantheon library shall also be reflected in its `library-ref-pantheon-*` skill counterpart in the same change.** A library change is not complete until the matching skill is updated (or created, for a new package). This applies to:

- Public API changes: types, members, signatures, generic constraints, defaults, fluent configuration methods.
- Behavioral changes: lifecycle ordering, validation rules, DI registrations and lifetimes, error codes and messages, configuration and dependency requirements.
- Package changes: `PackageId`, target framework, package dependencies, install commands, host requirements.

Also keep the corresponding package `README.md` (shipped inside the NuGet package) aligned with the same change, and the root `README.md` package index aligned when a package's purpose, name, or membership changes. If a skill's description drifts from `Library.cs`, fix the skill rather than treating it as authoritative source.

Skill naming (`library-ref-[library]` per `.github/copilot-instructions.md`): lowercase kebab-case derived from `PackageId`, splitting compound English words and keeping tech brands intact.

| Package | Skill |
| --- | --- |
| `Pantheon` | `library-ref-pantheon` |
| `Pantheon.Common` | `library-ref-pantheon-common` |
| `Pantheon.AspNet` | `library-ref-pantheon-aspnet` |
| `Pantheon.AspNet.Identity` | `library-ref-pantheon-aspnet-identity` |
| `Pantheon.AspNet.Blazor` | `library-ref-pantheon-aspnet-blazor` |
| `Pantheon.Discovery` | `library-ref-pantheon-discovery` |
| `Pantheon.Data` | `library-ref-pantheon-data` |
| `Pantheon.Data.Sqlite` | `library-ref-pantheon-data-sqlite` |
| `Pantheon.Data.PostgreSQL` | `library-ref-pantheon-data-postgresql` |
| `Pantheon.Data.Identity` | `library-ref-pantheon-data-identity` |
| `Pantheon.Caching` | `library-ref-pantheon-caching` |
| `Pantheon.Caching.InMemory` | `library-ref-pantheon-caching-in-memory` |
| `Pantheon.Caching.Redis` | `library-ref-pantheon-caching-redis` |
| `Pantheon.Caching.Hybrid` | `library-ref-pantheon-caching-hybrid` |
| `Pantheon.Logging` | `library-ref-pantheon-logging` |
| `Pantheon.Logging.Sentry` | `library-ref-pantheon-logging-sentry` |
| `Pantheon.ErrorReporting` | `library-ref-pantheon-error-reporting` |
| `Pantheon.ErrorReporting.Sentry` | `library-ref-pantheon-error-reporting-sentry` |
| `Pantheon.Mail` | `library-ref-pantheon-mail` |
| `Pantheon.Mail.Composite` | `library-ref-pantheon-mail-composite` |
| `Pantheon.Mail.Brevo` | `library-ref-pantheon-mail-brevo` |
| `Pantheon.Mail.Smtp` | `library-ref-pantheon-mail-smtp` |
| `Pantheon.Mail.Resend` | `library-ref-pantheon-mail-resend` |
| `Pantheon.AspNet.Identity.MailIntegration` | `library-ref-pantheon-aspnet-identity-mail-integration` |
| `Pantheon.Mail.DataQuotaStore` | `library-ref-pantheon-mail-data-quota-store` |
| `Pantheon.Storage` | `library-ref-pantheon-storage` |
| `Pantheon.Storage.Composite` | `library-ref-pantheon-storage-composite` |
| `Pantheon.Storage.Local` | `library-ref-pantheon-storage-local` |
| `Pantheon.Storage.S3` | `library-ref-pantheon-storage-s3` |
| `Pantheon.Storage.AzureBlob` | `library-ref-pantheon-storage-azure-blob` |

## Repository map

- `Pantheon.slnx` — solution containing package and test projects (target `net10.0`).
- `<Package>/Library.cs` — all implementation code for a package, using block-scoped namespace syntax (see `code-style-csharp`).
- `<Package>/<Package>.csproj` — `PackageId`, synchronized `Version`, `PackageReadmeFile`, symbol package metadata, and project/package references.
- `<Package>/README.md` — public-facing package guide, packed at the NuGet package root via `<None Include="README.md" Pack="true" PackagePath="\" />`.
- `<Package>.Tests/` — focused test projects covering package behavior and error codes.
- `pantheon.config.json` — authoritative list of publishable packages grouped in dependency order; read by `version-sync.mjs` and `publish.mjs`.
- `.github/skills/library-ref-pantheon-*/SKILL.md` — consumer guides for each package.
- Root `README.md` — package index plus the maintainer and release guide.
- `.github/workflows/publish.yml` — tag-triggered publish workflow.

## Package structure conventions

- One project per installable package; implementation lives in `Library.cs`, nullable reference types enabled, implicit usings enabled, `net10.0`.
- All package projects share one version (currently `1.0.8`). Do not bump a single package independently.
- Package metadata in every `.csproj`: `PackageId`, `Version`, `Authors`, `Description`, `PackageTags`, `PackageLicenseExpression` (MIT), `PackageReadmeFile`, `PackageProjectUrl`, `RepositoryUrl`, `RepositoryType`, `GenerateDocumentationFile`, `IncludeSymbols`, `SymbolPackageFormat` (`snupkg`), `PublishRepositoryUrl`, `EmbedUntrackedSources`.
- Keep dependencies acyclic and layered: `Pantheon.Common` → `Pantheon` → `Pantheon.AspNet` → ASP.NET integrations; `Pantheon.Data` → provider modules; `Pantheon.Caching` → provider modules; `Pantheon.Logging` / `Pantheon.ErrorReporting` → Sentry providers; `Pantheon.Mail` → mail provider modules and integrations. Modules that depend on other modules declare exact concrete types in `Dependencies` and must be registered explicitly.
- Composition errors use `Pantheon.Common.PantheonPackageException` with stable `PANTHEONMOD*` codes: `000001`–`000025` for `Pantheon` (`000015`/`000016` belong to `Pantheon.AspNet`), `000101`–`000120` for `Pantheon.Discovery`. Never reuse or renumber an existing code; allocate the next unused code in the relevant range, preserve user exceptions as `InnerException`, and document new codes in the matching `library-ref` skill's error table.

## Development cycle

From the repository root (requires .NET 10 SDK and Node.js 20 for release scripts):

```shell
dotnet restore Pantheon.slnx
dotnet build Pantheon.slnx --no-restore
dotnet test Pantheon.slnx --no-build
```

For any behavior change: add or update focused tests, update `Library.cs`, update the package `README.md` examples, and update the matching `library-ref-pantheon-*` skill. Verify the skill's signatures and error codes against `Library.cs` after the final code edit. Follow the `git-lockdown` skill for git commands and `summarize-code-changes` for the final summary.

## Adding or removing a package

Checklist for a new publishable package:

1. Create `<Package>/<Package>.csproj`, `Library.cs`, and `README.md` following the conventions above.
2. Add both the package and its test project to `Pantheon.slnx`.
3. Add `<Package>` to the appropriate group in `pantheon.config.json`.
4. Add the package row and purpose to the index in root `README.md`.
5. Create `.github/skills/library-ref-<kebab-name>/SKILL.md` with matching frontmatter `name`.
6. Run restore/build/test and validate the release dry-run.

For removal, reverse every step, including deleting the library-ref skill.

## Release flow

All packages are released at one version. Publishing a NuGet version is irreversible.

```shell
node version-sync.mjs 1.2.3
node publish.mjs 1.2.3 --dry-run
```

- `version-sync.mjs` updates each configured project's `<Version>` (`--dry-run` reports changes without writing).
- `publish.mjs` checks that all configured projects have the requested version, then packs and pushes them (`--dry-run` validates only).
- Pushing a `v*` tag runs `.github/workflows/publish.yml`, which strips `v`, runs `version-sync.mjs` in the runner, obtains a short-lived NuGet API key via NuGet Trusted Publishing (`id-token: write`, `release` environment), then runs `publish.mjs`. The tag does not need pre-synchronized versions.
- For a local release, pass a real key only via the environment: `NUGET_API_KEY=<key> node publish.mjs 1.2.3`. Never commit the key or put it in command history.
- Human contributors own direction, product decisions, and final acceptance; review the diff, run validation, and leave release decisions to the maintainer.
