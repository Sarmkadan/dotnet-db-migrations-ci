namespace DotnetDbMigrationsCi;

/// <summary>
/// Thrown by <see cref="IMigrationDryRunner.AnalyzeAsync"/> when a safety rule throws while evaluating an operation.
/// The original exception is available as <see cref="Exception.InnerException"/>.
/// </summary>
public class MigrationRuleException : Exception
{
    /// <summary>
    /// Creates an exception that identifies the rule, migration and operation that failed.
    /// </summary>
    /// <param name="ruleId">Id of the rule that threw.</param>
    /// <param name="migrationId">Id of the migration that contained the operation.</param>
    /// <param name="operationKind">Runtime type name of the operation, such as <c>AddColumnOperation</c>.</param>
    /// <param name="innerException">The exception thrown by the rule.</param>
    public MigrationRuleException(string ruleId, string migrationId, string operationKind, Exception innerException)
        : base(
            $"Rule '{ruleId}' failed on migration '{migrationId}', operation '{operationKind}': {innerException.Message}",
            innerException)
    {
        RuleId = ruleId;
        MigrationId = migrationId;
        OperationKind = operationKind;
    }

    /// <summary>
    /// Id of the rule that threw.
    /// </summary>
    public string RuleId { get; }

    /// <summary>
    /// Id of the migration that contained the operation being evaluated.
    /// </summary>
    public string MigrationId { get; }

    /// <summary>
    /// Runtime type name of the operation being evaluated, taken from <c>operation.GetType().Name</c>.
    /// </summary>
    public string OperationKind { get; }
}
