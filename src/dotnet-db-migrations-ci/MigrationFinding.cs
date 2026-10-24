namespace DotnetDbMigrationsCi;

/// <summary>
/// A single safety finding produced by an <see cref="IMigrationSafetyRule"/>.
/// </summary>
/// <remarks>
/// Every property is validated both by the constructor and by <c>with</c> copies: the text fields must not be null,
/// empty or whitespace, and <see cref="Level"/> must be a defined <see cref="MigrationRiskLevel"/>.
/// </remarks>
public sealed record MigrationFinding
{
    private string _ruleId = null!;
    private MigrationRiskLevel _level;
    private string _migration = null!;
    private string _operation = null!;
    private string _message = null!;

    /// <summary>
    /// Creates a new <see cref="MigrationFinding"/>.
    /// </summary>
    /// <param name="RuleId">Stable identifier of the rule that produced the finding, e.g. <c>"DropColumn"</c>.</param>
    /// <param name="Level">Assessed severity.</param>
    /// <param name="Migration">Migration id the offending operation belongs to.</param>
    /// <param name="Operation">Short description of the operation, e.g. <c>"DropColumn Orders.LegacyStatus"</c>.</param>
    /// <param name="Message">Human-readable explanation and suggested mitigation.</param>
    /// <exception cref="ArgumentException">A text parameter is null, empty or whitespace.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="Level"/> is not a defined <see cref="MigrationRiskLevel"/>.</exception>
    public MigrationFinding(string RuleId, MigrationRiskLevel Level, string Migration, string Operation, string Message)
    {
        this.RuleId = RuleId;
        this.Level = Level;
        this.Migration = Migration;
        this.Operation = Operation;
        this.Message = Message;
    }

    /// <summary>Stable identifier of the rule that produced the finding, e.g. <c>"DropColumn"</c>.</summary>
    /// <exception cref="ArgumentException">The value is null, empty or whitespace.</exception>
    public string RuleId
    {
        get => _ruleId;
        init => _ruleId = RequireText(value, nameof(RuleId));
    }

    /// <summary>Assessed severity.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a defined <see cref="MigrationRiskLevel"/>.</exception>
    public MigrationRiskLevel Level
    {
        get => _level;
        init
        {
            if (!Enum.IsDefined(value))
            {
                throw new ArgumentOutOfRangeException(nameof(Level), value, "Unknown risk level.");
            }

            _level = value;
        }
    }

    /// <summary>Migration id the offending operation belongs to.</summary>
    /// <exception cref="ArgumentException">The value is null, empty or whitespace.</exception>
    public string Migration
    {
        get => _migration;
        init => _migration = RequireText(value, nameof(Migration));
    }

    /// <summary>Short description of the operation, e.g. <c>"DropColumn Orders.LegacyStatus"</c>.</summary>
    /// <exception cref="ArgumentException">The value is null, empty or whitespace.</exception>
    public string Operation
    {
        get => _operation;
        init => _operation = RequireText(value, nameof(Operation));
    }

    /// <summary>Human-readable explanation and suggested mitigation.</summary>
    /// <exception cref="ArgumentException">The value is null, empty or whitespace.</exception>
    public string Message
    {
        get => _message;
        init => _message = RequireText(value, nameof(Message));
    }

    private static string RequireText(string? value, string paramName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, paramName);
        return value;
    }
}

/// <summary>
/// Result of a full dry-run: the generated SQL plus all findings.
/// </summary>
/// <remarks>
/// <see cref="Sql"/> may be empty but not null; <see cref="Findings"/> must not be null. Both are validated by the
/// constructor and by <c>with</c> copies.
/// </remarks>
public sealed record MigrationDryRunResult
{
    private string _sql = null!;
    private IReadOnlyList<MigrationFinding> _findings = null!;

    /// <summary>
    /// Creates a new <see cref="MigrationDryRunResult"/>.
    /// </summary>
    /// <param name="Sql">Generated SQL script for the migration range.</param>
    /// <param name="Findings">Findings ordered by descending severity.</param>
    /// <param name="Blocked">Whether the run should fail according to <see cref="MigrationSafetyOptions.FailOn"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="Sql"/> or <paramref name="Findings"/> is null.</exception>
    public MigrationDryRunResult(string Sql, IReadOnlyList<MigrationFinding> Findings, bool Blocked)
    {
        this.Sql = Sql;
        this.Findings = Findings;
        this.Blocked = Blocked;
    }

    /// <summary>Generated SQL script for the migration range. May be empty.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public string Sql
    {
        get => _sql;
        init
        {
            ArgumentNullException.ThrowIfNull(value, nameof(Sql));
            _sql = value;
        }
    }

    /// <summary>Findings ordered by descending severity.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public IReadOnlyList<MigrationFinding> Findings
    {
        get => _findings;
        init
        {
            ArgumentNullException.ThrowIfNull(value, nameof(Findings));
            _findings = value;
        }
    }

    /// <summary>Whether the run should fail according to <see cref="MigrationSafetyOptions.FailOn"/>.</summary>
    public bool Blocked { get; init; }
}
