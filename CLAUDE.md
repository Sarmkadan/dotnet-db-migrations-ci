# dotnet-db-migrations-ci

EF Core migrations dry-run for CI: SQL diff generation + rule-based blocking of dangerous operations.

## Commands

```bash
dotnet build                                    # build everything (warnings are errors)
dotnet test                                     # run xunit tests
dotnet test --filter FullyQualifiedName~Runner  # single test class
dotnet pack src/dotnet-db-migrations-ci -c Release
```

## Layout

- `src/dotnet-db-migrations-ci/` - library `DotnetDbMigrationsCi` (net8.0, NuGet-packable)
- `src/dotnet-db-migrations-ci/DependencyInjection/` - `AddMigrationSafety`, `AddMigrationSafetyRule<T>`, `AddMigrationReportWriter<T>` extensions for `IServiceCollection`
- `tests/dotnet-db-migrations-ci.Tests/` - xunit tests
- `Directory.Build.props` - shared compiler settings (Nullable, latest LangVersion, TreatWarningsAsErrors)

## Architecture

- `IMigrationDryRunner` / `MigrationDryRunner` - orchestrates: script generation -> rule evaluation -> outputs
- `IMigrationOperationSource` - supplies `PendingMigration` records (id + operations) for a from/to range; from exclusive, to inclusive, null = open end
- `IMigrationScriptGenerator` - renders the SQL script for the same from/to range; `MigrationDryRunner` takes both via its 4-arg constructor
- `InMemoryMigrationOperationSource` - implements both over a fixed ordered list; used by tests and callers that already hold operations
- `IMigrationSafetyRule` - one rule per operation type; stateless; receives `MigrationOperation` as `object` so the core stays EF-version-agnostic
- `MigrationFinding`, `MigrationDryRunResult` - immutable records returned to the caller
- `MigrationRiskLevel` - `Safe < Warning < Dangerous`; `Blocked` = any finding >= `Options.FailOn`
- `IMigrationReportWriter` - output formatting (console/JSON/GH annotations), separate from analysis
- `MigrationSafetyOptions` - all knobs; no hidden defaults elsewhere
- `ServiceCollectionExtensions` (`DotnetDbMigrationsCi.DependencyInjection`) - `AddMigrationSafety` registers options, every `DefaultRules.All()` rule (by runtime type, idempotent), and a scoped `IMigrationDryRunner`; the caller still supplies `IMigrationOperationSource` and `IMigrationScriptGenerator`

## Conventions

- File-scoped namespaces, 4 spaces, braces always (enforced by `.editorconfig` + `EnforceCodeStyleInBuild`)
- Public API has XML docs (`GenerateDocumentationFile` is on; missing docs fail the build)
- Records for results, classes for options, interfaces for anything a consumer may replace
- No database connections anywhere in this library - dry-run only
- Rule IDs are stable strings and part of the public contract; do not rename
