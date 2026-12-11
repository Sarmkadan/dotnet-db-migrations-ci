using System.Reflection;

namespace DotnetDbMigrationsCi;

/// <summary>
/// Version-agnostic, read-only view of an EF Core <c>MigrationOperation</c> passed to
/// <see cref="IMigrationSafetyRule.Evaluate"/> as <see cref="object"/>. Built reflectively, so the
/// core library does not reference EF Core. Use <see cref="From"/> to create one.
/// </summary>
/// <param name="Kind">Operation type name without the trailing <c>Operation</c> suffix, e.g. <c>"DropColumn"</c>.</param>
/// <param name="Schema">Schema of the target object, if the operation has one.</param>
/// <param name="Table">Table of the target column or index, if the operation has one.</param>
/// <param name="Name">Name of the target object (column, table, index, ...).</param>
/// <param name="NewName">New name for rename operations.</param>
/// <param name="ColumnType">Column type, e.g. <c>"nvarchar(50)"</c>.</param>
/// <param name="IsNullable">Nullability of the column, if the operation carries it.</param>
/// <param name="HasDefault">Whether the operation sets a default value or a default SQL expression.</param>
/// <param name="Sql">SQL text of a raw SQL operation.</param>
/// <param name="OldColumn">Previous column definition, present on alter operations.</param>
public sealed record MigrationOperationInfo(
    string Kind,
    string? Schema,
    string? Table,
    string? Name,
    string? NewName,
    string? ColumnType,
    bool? IsNullable,
    bool HasDefault,
    string? Sql,
    MigrationOperationInfo? OldColumn)
{
    private const string OperationSuffix = "Operation";
    private const string TableSuffix = "Table";

    /// <summary>
    /// Maximum length of a string column in characters. <c>null</c> means unbounded (<c>max</c>) or not set by the operation.
    /// </summary>
    public int? MaxLength { get; init; }

    /// <summary>
    /// Total number of digits of a decimal column. <c>null</c> when the operation does not set it.
    /// </summary>
    public int? Precision { get; init; }

    /// <summary>
    /// Number of digits to the right of the decimal point. <c>null</c> when the operation does not set it.
    /// </summary>
    public int? Scale { get; init; }

    /// <summary>
    /// Reads an operation by reflection. Properties that the operation type does not declare are treated as <c>null</c>.
    /// </summary>
    /// <param name="operation">The migration operation instance, e.g. an EF Core <c>DropColumnOperation</c>.</param>
    /// <returns>A snapshot of the operation's relevant properties.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="operation"/> is <c>null</c>.</exception>
    public static MigrationOperationInfo From(object operation)
    {
        ArgumentNullException.ThrowIfNull(operation);

        string kind = operation.GetType().Name;
        if (kind.Length > OperationSuffix.Length && kind.EndsWith(OperationSuffix, StringComparison.Ordinal))
        {
            kind = kind[..^OperationSuffix.Length];
        }

        object? oldColumn = ReadProperty(operation, "OldColumn");

        return new MigrationOperationInfo(
            Kind: kind,
            Schema: ReadProperty(operation, "Schema") as string,
            Table: ReadProperty(operation, "Table") as string,
            Name: ReadProperty(operation, "Name") as string,
            NewName: ReadProperty(operation, "NewName") as string,
            ColumnType: ReadProperty(operation, "ColumnType") as string,
            IsNullable: ReadProperty(operation, "IsNullable") as bool?,
            HasDefault: ReadProperty(operation, "DefaultValue") is not null
                || ReadProperty(operation, "DefaultValueSql") is not null,
            Sql: ReadProperty(operation, "Sql") as string,
            OldColumn: oldColumn is null ? null : From(oldColumn))
        {
            MaxLength = ReadProperty(operation, "MaxLength") as int?,
            Precision = ReadProperty(operation, "Precision") as int?,
            Scale = ReadProperty(operation, "Scale") as int?,
        };
    }

    /// <summary>
    /// Builds the short description used in <see cref="MigrationFinding.Operation"/>, e.g. <c>"DropColumn Orders.LegacyStatus"</c>.
    /// For table-level kinds (name ends in <c>Table</c>) the target is <see cref="Table"/> or, failing that, <see cref="Name"/>.
    /// Missing parts are omitted.
    /// </summary>
    /// <returns>The kind followed by the dot-joined, non-empty target parts; just the kind if there are none.</returns>
    public string Describe()
    {
        string?[] parts = Kind.EndsWith(TableSuffix, StringComparison.Ordinal)
            ? [Schema, Table ?? Name]
            : [Schema, Table, Name];

        string target = string.Join(".", parts.Where(part => !string.IsNullOrEmpty(part)));
        return target.Length == 0 ? Kind : $"{Kind} {target}";
    }

    private static object? ReadProperty(object operation, string name)
    {
        PropertyInfo? property = operation.GetType()
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .FirstOrDefault(p => p.Name == name && p.CanRead && p.GetIndexParameters().Length == 0);

        return property?.GetValue(operation);
    }
}
