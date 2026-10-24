namespace DotnetDbMigrationsCi;

/// <summary>
/// A migration that has not been applied yet, together with its operations.
/// </summary>
/// <param name="Id">Migration identifier, e.g. <c>"20260101000000_AddUsers"</c>.</param>
/// <param name="Operations">
/// The migration's operations, passed as <see cref="object"/> for the same reason as
/// <see cref="IMigrationSafetyRule.Evaluate"/> (the core stays EF-version-agnostic).
/// </param>
public sealed record PendingMigration(string Id, IReadOnlyList<object> Operations);

/// <summary>
/// Supplies the migrations between two points in the migration history, without touching a database.
/// </summary>
public interface IMigrationOperationSource
{
    /// <summary>
    /// Returns the migrations after <paramref name="fromMigration"/> up to and including <paramref name="toMigration"/>.
    /// </summary>
    /// <param name="fromMigration">Exclusive lower bound. <c>null</c> starts at the first migration.</param>
    /// <param name="toMigration">Inclusive upper bound. <c>null</c> runs to the latest migration.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Migrations in application order.</returns>
    Task<IReadOnlyList<PendingMigration>> GetPendingAsync(string? fromMigration, string? toMigration, CancellationToken cancellationToken = default);
}

/// <summary>
/// Generates the SQL script for a migration range. Null bounds follow the same semantics as
/// <see cref="MigrationSafetyOptions.FromMigration"/> and <see cref="MigrationSafetyOptions.ToMigration"/>.
/// </summary>
public interface IMigrationScriptGenerator
{
    /// <summary>
    /// Generates the script for the migrations after <paramref name="fromMigration"/> up to and including <paramref name="toMigration"/>.
    /// </summary>
    /// <param name="fromMigration">Exclusive lower bound. <c>null</c> starts at the first migration.</param>
    /// <param name="toMigration">Inclusive upper bound. <c>null</c> runs to the latest migration.</param>
    /// <param name="idempotent">Whether to generate an idempotent script.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The SQL script text.</returns>
    Task<string> GenerateAsync(string? fromMigration, string? toMigration, bool idempotent, CancellationToken cancellationToken = default);
}
