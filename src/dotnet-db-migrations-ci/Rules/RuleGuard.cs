namespace DotnetDbMigrationsCi.Rules;

/// <summary>
/// Argument checks shared by every built-in <see cref="IMigrationSafetyRule"/>. Rules call this from their non-iterator
/// <c>Evaluate</c> before creating the lazy enumeration, so invalid input throws at the call site, not on first enumeration.
/// </summary>
internal static class RuleGuard
{
    /// <summary>
    /// Validates the arguments of <c>Evaluate</c>.
    /// </summary>
    /// <param name="migrationId">Id of the migration that contains the operation.</param>
    /// <param name="operation">The migration operation to evaluate.</param>
    /// <exception cref="ArgumentNullException"><paramref name="migrationId"/> or <paramref name="operation"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="migrationId"/> is empty or consists only of white-space characters.</exception>
    internal static void Validate(string migrationId, object operation)
    {
        ArgumentNullException.ThrowIfNull(migrationId);
        if (string.IsNullOrWhiteSpace(migrationId))
        {
            throw new ArgumentException("Migration id must not be empty.", nameof(migrationId));
        }

        ArgumentNullException.ThrowIfNull(operation);
    }
}
