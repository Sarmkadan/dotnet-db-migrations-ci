using DotnetDbMigrationsCi.Rules;

namespace DotnetDbMigrationsCi;

/// <summary>
/// Factory for the built-in safety rules shipped with the library.
/// Every call returns new rule instances, so callers may freely filter or extend the returned lists.
/// </summary>
public static class DefaultRules
{
    /// <summary>
    /// Returns a new instance of every built-in rule.
    /// </summary>
    /// <returns>All built-in rules, in a stable order.</returns>
    public static IReadOnlyList<IMigrationSafetyRule> All()
    {
        return new List<IMigrationSafetyRule>
        {
            new DropTableRule(),
            new DropColumnRule(),
            new AddNonNullableColumnRule(),
            new RenameRule(),
            new AlterColumnNarrowingRule(),
            new DropIndexRule(),
            new RawSqlRule(),
        };
    }

    /// <summary>
    /// Returns the identifiers of all built-in rules, in the same order as <see cref="All"/>.
    /// </summary>
    /// <returns>Rule identifiers, such as <c>"DropColumn"</c>.</returns>
    public static IReadOnlyList<string> Ids()
    {
        return All().Select(rule => rule.Id).ToList();
    }

    /// <summary>
    /// Returns the built-in rules except those whose <see cref="IMigrationSafetyRule.Id"/> matches one of the given identifiers.
    /// Matching is case-insensitive, the same as <see cref="MigrationSafetyOptions.SuppressedRules"/>.
    /// Unknown identifiers are ignored.
    /// </summary>
    /// <param name="ruleIds">Identifiers of the rules to exclude.</param>
    /// <returns>The remaining built-in rules, in the same order as <see cref="All"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="ruleIds"/> is <c>null</c>.</exception>
    public static IReadOnlyList<IMigrationSafetyRule> Except(params string[] ruleIds)
    {
        ArgumentNullException.ThrowIfNull(ruleIds);

        var excluded = new HashSet<string>(ruleIds, StringComparer.OrdinalIgnoreCase);
        return All().Where(rule => !excluded.Contains(rule.Id)).ToList();
    }
}
