# dotnet-db-migrations-ci

EF Core migrations dry-run in CI - generate the SQL diff for pending migrations and block dangerous changes before they reach production.

## Why

`dotnet ef database update` in a pipeline is a black box: you learn about a `DROP COLUMN` when the data is already gone. This library turns migrations into a reviewable artifact (SQL script) and a gate (rule-based safety analysis) that fails the build on destructive operations.

## Features

- Generate the SQL script for a migration range (`from` -> `to`) with no database connection
- Rule engine over EF Core `MigrationOperation`s: drop table, drop column, type narrowing, rename without copy, non-nullable column without default
- Three severity levels (`Safe`, `Warning`, `Dangerous`) with a configurable fail threshold
- Per-rule suppression for reviewed exceptions
- Pluggable report writers: console, JSON, GitHub Actions annotations
- Idempotent script mode for environments applying scripts by hand

## Quick start

```csharp
using DotnetDbMigrationsCi;

var options = new MigrationSafetyOptions
{
    FromMigration = null,          // currently applied
    ToMigration = null,            // latest in assembly
    FailOn = MigrationRiskLevel.Dangerous,
    OutputScriptPath = "artifacts/migration.sql",
    OutputReportPath = "artifacts/migration-report.json",
};
options.SuppressedRules.Add("DropIndex");

IMigrationDryRunner runner = new MigrationDryRunner(options, rules: DefaultRules.All());

MigrationDryRunResult result = await runner.RunAsync();

foreach (var f in result.Findings)
{
    Console.WriteLine($"[{f.Level}] {f.RuleId}: {f.Operation} - {f.Message}");
}

return result.Blocked ? 1 : 0;
```

Typical CI step:

```yaml
- run: dotnet run --project tools/MigrationCheck -- --fail-on Dangerous
- uses: actions/upload-artifact@v4
  with:
    path: artifacts/migration.sql
```

## Installation

```bash
dotnet add package DotnetDbMigrationsCi
```

Requires .NET 8.0 or later.

## Status

Scaffold. Public API is defined; implementations throw `NotImplementedException`.

## License

MIT - see [LICENSE](LICENSE).
