namespace DotnetDbMigrationsCi;

/// <summary>
/// A rule that inspects a single migration operation and reports findings.
/// Implementations must be stateless and thread-safe.
/// </summary>
public interface IMigrationSafetyRule
{
    /// <summary>
    /// Stable identifier used in reports and in <see cref="MigrationSafetyOptions.SuppressedRules"/>.
    /// </summary>
    string Id { get; }

    /// <summary>
    /// Evaluates one migration operation.
    /// </summary>
    /// <param name="migrationId">Id of the migration that contains the operation.</param>
    /// <param name="operation">
    /// The EF Core <c>MigrationOperation</c>, passed as <see cref="object"/> to avoid a hard
    /// dependency on a specific EF Core version in the core abstraction.
    /// </param>
    /// <returns>Zero or more findings. Arguments are validated when this method is called, not when the result is enumerated.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="migrationId"/> or <paramref name="operation"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="migrationId"/> is empty or consists only of white-space characters.</exception>
    IEnumerable<MigrationFinding> Evaluate(string migrationId, object operation);
}
