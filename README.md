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

## Built-in rules

`DefaultRules.All()` returns one instance of each rule below. Each rule inspects one EF Core `MigrationOperation` at a time. The `Triggers on` column lists the operation kinds (the type name without the `Operation` suffix) that a rule reacts to; every other operation is ignored.

| Rule Id | Class | Triggers on | Level | Mitigation |
|---|---|---|---|---|
| `DropTable` | `DropTableRule` | `DropTable` | Dangerous | Rename or archive the table first, deploy, and drop it in a later release once the old table is confirmed unused. |
| `DropColumn` | `DropColumnRule` | `DropColumn` | Dangerous | Deploy a release that no longer reads or writes the column, take a backup, then drop it in a later migration. |
| `AddNonNullableColumn` | `AddNonNullableColumnRule` | `AddColumn` with `IsNullable = false` | Warning (with default) / Dangerous (no default) | No default: add a default value, or add the column as nullable, backfill it, and make it non-nullable later. With a default: run off-peak, or add it as nullable, backfill in batches, then make it non-nullable. |
| `Rename` | `RenameRule` | `RenameColumn`, `RenameTable` / `RenameIndex`, `RenameSequence` | Dangerous (columns, tables) / Safe (indexes, sequences) | Use expand/contract: add the new object, copy the data, switch the application to it, and drop the old one in a later migration. |
| `NarrowColumn` | `AlterColumnNarrowingRule` | `AlterColumn` that narrows the store type (shorter string or binary length, smaller integer type, lower decimal precision or scale) or changes a nullable column to `NOT NULL` | Dangerous | Widen the type, or copy the data into a new column of the target type. Backfill NULLs before making the column `NOT NULL`. |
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

Implemented: the `MigrationDryRunner` pipeline (script generation, rule evaluation, `Blocked` calculation, script and JSON report output), all built-in rules listed above, console, JSON, and GitHub annotation report writers, and `InMemoryMigrationOperationSource`.

Not yet implemented: an EF Core-backed `IMigrationOperationSource` and `IMigrationScriptGenerator`. Until one is supplied, create the runner with the 4-argument constructor and an operation source such as `InMemoryMigrationOperationSource`. The 2-argument constructor used in the quick start has neither, so `RunAsync` throws `InvalidOperationException`.

## License

MIT - see [LICENSE](LICENSE).
