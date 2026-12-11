# dotnet-db-migrations-ci

EF Core migrations dry-run in CI - generate the SQL diff for pending migrations and block dangerous changes before they reach production.

## Why

`dotnet ef database update` in a pipeline is a black box: you learn about a `DROP COLUMN` when the data is already gone. This library turns migrations into a reviewable artifact (SQL script) and a gate (rule-based safety analysis) that fails the build on destructive operations.

## Features

- Generate the SQL script for a migration range (`from` -> `to`) with no database connection, once an `IMigrationScriptGenerator` is supplied (see [Wiring the operation source](#wiring-the-operation-source))
- Rule engine over EF Core `MigrationOperation`s: drop table, drop column, type narrowing, rename without copy, non-nullable column without default
- Three severity levels (`Safe`, `Warning`, `Dangerous`) with a configurable fail threshold
- Per-rule suppression for reviewed exceptions
- Pluggable report writers: console, JSON, GitHub Actions annotations
- Idempotent script mode for environments applying scripts by hand

## Built-in rules

`DefaultRules.All()` returns one instance of each rule below. Each rule inspects one EF Core `MigrationOperation` at a time. The `Triggers on` column lists the operation kinds (the type name without the `Operation` suffix) that a rule reacts to; every other operation is ignored.

| Rule Id | Class | Triggers on | Level | Mitigation |
|---|---|---|---|---|
| `DropTable` | `DropTableRule` | `DropTable` | Dangerous | Rename or archive the table first, deploy, and drop it in a later release once the old table is confirmed unused. |
| `DropColumn` | `DropColumnRule` | `DropColumn` | Dangerous | Deploy a release that no longer reads or writes the column, take a backup, then drop it in a later migration. |
| `AddNonNullableColumn` | `AddNonNullableColumnRule` | `AddColumn` with `IsNullable = false` | Warning (with default) / Dangerous (no default) | No default: add a default value, or add the column as nullable, backfill it, and make it non-nullable later. With a default: run off-peak, or add it as nullable, backfill in batches, then make it non-nullable. Computed columns (`ComputedColumnSql`) and identity columns (`SqlServer:Identity`, `Npgsql:ValueGenerationStrategy`) produce no finding. |
| `Rename` | `RenameRule` | `RenameColumn`, `RenameTable` / `RenameIndex`, `RenameSequence` | Dangerous (columns, tables) / Safe (indexes, sequences) | Use expand/contract: add the new object, copy the data, switch the application to it, and drop the old one in a later migration. |
| `NarrowColumn` | `AlterColumnNarrowingRule` | `AlterColumn` that narrows the store type (shorter string or binary length, smaller integer type, fewer integer digits or lower scale) or changes a nullable column to `NOT NULL` | Dangerous | Widen the type, or copy the data into a new column of the target type. Backfill NULLs before making the column `NOT NULL`. |
| `DropIndex` | `DropIndexRule` | `DropIndex`, `DropPrimaryKey`, `DropUniqueConstraint` / `CreateIndex` | Warning (drops) / Safe (`CreateIndex`, informational) | Confirm that no query depends on the index, or add an equivalent one first. Re-add a dropped key or unique constraint in the same deployment and check the existing data. Build indexes with `ONLINE = ON` where the edition supports it, or run off-peak. |
| `RawSql` | `RawSqlRule` | `Sql` operations containing `DROP TABLE`, `DROP COLUMN`, `TRUNCATE TABLE`, or a `DELETE FROM` / `UPDATE ... SET` statement without `WHERE` | Dangerous (destructive statement) / Warning (other SQL, cannot be analysed) / Safe (empty SQL) | Review the statement, add a `WHERE` clause where it applies, and keep raw SQL in a separate, reviewed migration. |

Rule ids are stable: they are part of the public contract, so they are never renamed. Use them in `MigrationSafetyOptions.SuppressedRules` to skip a rule entirely. Matching is case-insensitive, so `"dropindex"` works too. Ids also appear in every finding's `RuleId` and in the console, JSON, and GitHub annotation output.

Exclude rules, or add your own by implementing `IMigrationSafetyRule` (`Id` and `Evaluate(string migrationId, object operation)`). `MigrationOperationInfo.From(operation)` gives a version-agnostic view of the operation, with `Kind`, `Schema`, `Table`, `Name`, and more:

```csharp
var rules = DefaultRules.Except("DropIndex", "RawSql");
```

```csharp
using DotnetDbMigrationsCi;

public sealed class TempTableRule : IMigrationSafetyRule
{
    public string Id => "TempTable";

    public IEnumerable<MigrationFinding> Evaluate(string migrationId, object operation)
    {
        MigrationOperationInfo info = MigrationOperationInfo.From(operation);
        if (info.Kind != "CreateTable" || info.Name is null || !info.Name.StartsWith("tmp_", StringComparison.OrdinalIgnoreCase))
        {
            yield break;
        }

        yield return new MigrationFinding(
            Id,
            MigrationRiskLevel.Warning,
            migrationId,
            info.Describe(),
            "Migrations should not create temporary tables. Keep scratch tables out of the schema.");
    }
}
```

Pass the built-in rules (minus the ones you exclude) plus the custom rule to the runner:

```csharp
var rules = DefaultRules.Except("DropIndex", "RawSql").Append(new TempTableRule()).ToList();
```

### Severity model

`MigrationRiskLevel` has three values, ordered from least to most severe: `Safe < Warning < Dangerous`.

- `Safe`: additive or harmless. Reported for information only.
- `Warning`: slow, locking, or integrity-relevant, but not data-destructive.
- `Dangerous`: destroys data, or fails on existing data.

`MigrationSafetyOptions.FailOn` sets the threshold and defaults to `Dangerous`. `MigrationDryRunResult.Blocked` is `true` when at least one finding has a `Level` greater than or equal to `FailOn`. Findings below the threshold are still listed in the result and the report, but they do not block. Suppressed rules produce no findings at all.

| `FailOn` | Findings | `Blocked` |
|---|---|---|
| `Dangerous` (default) | `Warning` (`AddNonNullableColumn` with a default) | `false` |
| `Warning` | `Warning` (`AddNonNullableColumn` with a default) | `true` |
| `Dangerous` | `Dangerous` (`DropColumn`) | `true` |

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

The options are captured when the runner is created: the runner copies them, so changes made to `options` afterwards have no effect on it. Create a new runner to apply new settings.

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

### Dependency injection

With `Microsoft.Extensions.DependencyInjection`, `AddMigrationSafety` registers `MigrationSafetyOptions`, every built-in rule, and a scoped `IMigrationDryRunner`:

```csharp
using DotnetDbMigrationsCi.DependencyInjection;

services.AddMigrationSafety(options =>
{
    options.FailOn = MigrationRiskLevel.Warning;
    options.SuppressedRules.Add("DropIndex");
});

// Your app must also register these two. InMemoryMigrationOperationSource implements both.
var source = new InMemoryMigrationOperationSource(migrations);
services.AddSingleton<IMigrationOperationSource>(source);
services.AddSingleton<IMigrationScriptGenerator>(source);

// Optional: custom rules and report writers.
services.AddMigrationSafetyRule<TempTableRule>();
services.AddMigrationReportWriter<GitHubAnnotationsReportWriter>();
```

Calling `AddMigrationSafety` more than once does not duplicate rules. Resolve `IMigrationDryRunner` from a scope, because it is registered as scoped.

## Reports and CI integration

`MigrationDryRunner.RunAsync()` returns one `MigrationDryRunResult` (the SQL, the findings, and `Blocked`). Three writers in `DotnetDbMigrationsCi.Reporting` format that same result for different sinks. Each one implements `IMigrationReportWriter`, writes only to the `TextWriter` you pass in, and does not touch the file system.

### Report writers

- `ConsoleReportWriter(bool includeSql = false)`: a human-readable log. It prints one block per finding (level, rule id, migration, operation, message), a count per level, and `Result: BLOCKED` or `Result: OK`. With `includeSql: true`, the script follows a `--- SQL ---` line.
- `JsonReportWriter(bool includeSql = true)`: the machine-readable report. The shape is shown in [JSON report shape](#json-report-shape). With `includeSql: false`, the `sql` property is omitted.
- `GitHubAnnotationsReportWriter(bool includeSql = false, MigrationRiskLevel failOn = MigrationRiskLevel.Dangerous)`: one GitHub Actions workflow command per finding. `Dangerous` becomes `::error`, `Warning` becomes `::warning`, and `Safe` becomes `::notice`. When `result.Blocked` is `true`, a final `::error::` line is added. With `includeSql: true`, the script is written inside a `Generated SQL` log group, wrapped in `::stop-commands::<token>` and `::<token>::` lines with a fresh random token per write, so workflow-command-like text in the SQL (for example from a PR-authored migration) is not executed by the runner. `failOn` only changes the count in that final line, so pass the same value as `MigrationSafetyOptions.FailOn`.

`WriteAsync(result, output, cancellationToken)` takes a `TextWriter`, so `Console.Out` and a `File.CreateText` stream both work:

```csharp
using DotnetDbMigrationsCi;
using DotnetDbMigrationsCi.Reporting;

MigrationDryRunResult result = await runner.RunAsync();

// Console: human-readable log, with the SQL appended.
await new ConsoleReportWriter(includeSql: true).WriteAsync(result, Console.Out);

// JSON file: the directory must exist before File.CreateText is called.
Directory.CreateDirectory("artifacts");
using var file = File.CreateText("artifacts/migration-report.json");
await new JsonReportWriter().WriteAsync(result, file);

// GitHub Actions annotations: workflow commands written to stdout.
await new GitHubAnnotationsReportWriter().WriteAsync(result, Console.Out);
```

### JSON report shape

`JsonReportWriter` emits this shape (indented, with the `sql` property present because `includeSql` defaults to `true`). The values are illustrative:

```json
{
  "blocked": true,
  "summary": {
    "total": 2,
    "dangerous": 1,
    "warning": 1,
    "safe": 0
  },
  "findings": [
    {
      "ruleId": "DropColumn",
      "level": "Dangerous",
      "migration": "20260102000000_DropLegacyStatus",
      "operation": "DropColumn Orders.LegacyStatus",
      "message": "Dropping a column destroys data. Deploy a release that no longer reads it first."
    },
    {
      "ruleId": "AddNonNullableColumn",
      "level": "Warning",
      "migration": "20260102000000_DropLegacyStatus",
      "operation": "AddColumn Orders.Note",
      "message": "Adding a non-nullable column with a default locks the table. Run it off-peak."
    }
  ],
  "sql": "ALTER TABLE [Orders] DROP COLUMN [LegacyStatus];"
}
```

- Property names are camelCase. `level` is the enum name as a string (`"Dangerous"`, `"Warning"`, `"Safe"`), not a number.
- `summary.total` counts every finding. The other three counters count findings per level.
- `findings` keeps the order of `result.Findings` (descending severity).
- `sql` is the whole script, with newlines escaped as `\n`. It is absent when `includeSql` is `false`.

`MigrationDryRunner` also writes `OutputReportPath` by itself, but that file has a different shape: it serializes the result object directly. It has no `summary`, always contains `sql`, and lists `blocked` last. Use `JsonReportWriter`, as the example workflow below does, when you need the shape above.

### GitHub Actions workflow

The workflow below runs `tools/MigrationCheck`. That is a small console app you add to your own solution. It is not part of this repository. It builds the runner as in the Quick start, sets `OutputScriptPath` to `artifacts/migration.sql`, writes the JSON report with `JsonReportWriter`, prints the annotations with `GitHubAnnotationsReportWriter` to stdout, and returns `result.Blocked ? 1 : 0`.

```yaml
name: migration-check

on:
  pull_request:

permissions:
  contents: read

jobs:
  migration-check:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4

      - uses: actions/setup-dotnet@v4
        with:
          dotnet-version: "8.0.x"

      - name: Dry-run pending migrations
        run: dotnet run --project tools/MigrationCheck -c Release -- --fail-on Dangerous

      - name: Upload migration artifacts
        if: always()
        uses: actions/upload-artifact@v4
        with:
          name: migration-check
          path: |
            artifacts/migration.sql
            artifacts/migration-report.json
          if-no-files-found: error
```

- The step fails with exit code 1 when `result.Blocked` is `true`. `--fail-on Dangerous` sets `MigrationSafetyOptions.FailOn`.
- `if: always()` keeps the upload running after a blocked check. The SQL and the report are most useful exactly when the check fails.
- The `::error` and `::warning` lines written to stdout show up as annotations on the job, which GitHub surfaces on the pull request's checks. They carry no file or line, so they are not attached to a diff line. The migration id and the operation are in each message instead.

### Wiring the operation source

The core never references EF Core. Migration operations travel as `object`, and the rules read them through `MigrationOperationInfo`, so the same package works with any EF Core version. Two collaborators supply the data:

- `IMigrationOperationSource.GetPendingAsync(from, to, cancellationToken)` returns the migrations in the range as `PendingMigration(Id, Operations)` records, in application order. `from` is exclusive, `to` is inclusive, and `null` means the first or the latest migration.
- `IMigrationScriptGenerator.GenerateAsync(from, to, idempotent, cancellationToken)` returns the SQL for the same range.

Pass both to the 4-argument constructor:

```csharp
var runner = new MigrationDryRunner(options, DefaultRules.All(), operationSource, scriptGenerator);
```

The 2-argument constructor from the Quick start has neither collaborator, which is why `RunAsync` throws there.

One object can implement both interfaces. `InMemoryMigrationOperationSource` does, so tests and callers that already hold their operations need no EF Core at all:

```csharp
using DotnetDbMigrationsCi;
using Microsoft.EntityFrameworkCore.Migrations.Operations;

var source = new InMemoryMigrationOperationSource(new[]
{
    new PendingMigration("20260101000000_AddUsers", new object[]
    {
        new CreateTableOperation { Name = "Users" },
    }),
    new PendingMigration("20260102000000_DropLegacyStatus", new object[]
    {
        new DropColumnOperation { Schema = "dbo", Table = "Orders", Name = "LegacyStatus" },
    }),
});

var runner = new MigrationDryRunner(options, DefaultRules.All(), source, source);
MigrationDryRunResult result = await runner.RunAsync();
```

`InMemoryMigrationOperationSource` renders SQL with a comment-only default. To make `Sql` meaningful in a test, pass a `sqlRenderer` function as the second constructor argument.

For a real project, the adapter belongs in the project that owns the `DbContext`. The sketch below is not compiled here. It lists migrations with `IMigrationsAssembly.Migrations`, reads each migration's `UpOperations`, and renders the script with `IMigrator.GenerateScript` and `MigrationsSqlGenerationOptions.Idempotent`:

```csharp
// using DotnetDbMigrationsCi;
// using Microsoft.EntityFrameworkCore;
// using Microsoft.EntityFrameworkCore.Migrations;
//
// public sealed class EfCoreMigrationAdapter(
//     IMigrationsAssembly migrationsAssembly,   // from DI, or the DbContext's service provider
//     IMigrator migrator,                       // from DI, or the DbContext's service provider
//     string activeProvider)                    // e.g. context.Database.ProviderName
//     : IMigrationOperationSource, IMigrationScriptGenerator
// {
//     public Task<IReadOnlyList<PendingMigration>> GetPendingAsync(
//         string? fromMigration, string? toMigration, CancellationToken cancellationToken = default)
//     {
//         // Ids in application order; `from` is exclusive, `to` is inclusive.
//         List<string> ids = migrationsAssembly.Migrations.Keys.OrderBy(id => id, StringComparer.Ordinal).ToList();
//         int start = fromMigration is null ? 0 : ids.IndexOf(fromMigration) + 1;
//         int end = toMigration is null ? ids.Count : ids.IndexOf(toMigration) + 1;
//         // Also throw when IndexOf returns -1 (unknown id) instead of silently using 0.
//
//         IReadOnlyList<PendingMigration> result = ids
//             .Skip(start)
//             .Take(Math.Max(0, end - start))
//             .Select(id =>
//             {
//                 Migration migration = migrationsAssembly.CreateMigration(migrationsAssembly.Migrations[id], activeProvider);
//                 // UpOperations is a public property of Migration in EF Core 8.
//                 return new PendingMigration(id, migration.UpOperations.Cast<object>().ToList());
//             })
//             .ToList();
//
//         return Task.FromResult(result);
//     }
//
//     public Task<string> GenerateAsync(
//         string? fromMigration, string? toMigration, bool idempotent, CancellationToken cancellationToken = default)
//     {
//         MigrationsSqlGenerationOptions options = idempotent
//             ? MigrationsSqlGenerationOptions.Idempotent
//             : MigrationsSqlGenerationOptions.Default;
//
//         return Task.FromResult(migrator.GenerateScript(fromMigration, toMigration, options));
//     }
// }
```

### Exit codes

The example tool returns the same codes as the Quick start (`return result.Blocked ? 1 : 0;`):

- `0`: not blocked. No finding reaches `FailOn`. Findings below the threshold are still printed and annotated.
- `1`: blocked. At least one finding is at or above `FailOn`, and the CI step fails.

The library never sets the process exit code. The calling program decides it.

## Status

Implemented: the `MigrationDryRunner` pipeline (script generation, rule evaluation, `Blocked` calculation, script and JSON report output), all built-in rules listed above, console, JSON, and GitHub annotation report writers, and `InMemoryMigrationOperationSource`.

Not yet implemented: an EF Core-backed `IMigrationOperationSource` and `IMigrationScriptGenerator`. Until one is supplied, create the runner with the 4-argument constructor and an operation source such as `InMemoryMigrationOperationSource`. The 2-argument constructor used in the quick start has neither, so `RunAsync` throws `InvalidOperationException`.

## License

MIT - see [LICENSE](LICENSE).
