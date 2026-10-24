using DotnetDbMigrationsCi;

namespace DotnetDbMigrationsCi.Tests.Rules;

public class RuleGuardTests
{
    private static readonly string[] BlankMigrationIds = ["", "  "];

    public static IEnumerable<object[]> AllRules()
    {
        return DefaultRules.All().Select(rule => new object[] { rule });
    }

    public static IEnumerable<object[]> AllRulesWithBlankMigrationIds()
    {
        return from rule in DefaultRules.All()
               from migrationId in BlankMigrationIds
               select new object[] { rule, migrationId };
    }

    // The check must run at the call itself. If Evaluate were an iterator, these calls would not throw until enumerated.
    [Theory]
    [MemberData(nameof(AllRules))]
    public void Evaluate_NullMigrationId_ThrowsArgumentNullExceptionWithoutEnumerating(IMigrationSafetyRule rule)
    {
        var ex = Assert.Throws<ArgumentNullException>(() => rule.Evaluate(null!, new object()));

        Assert.Equal("migrationId", ex.ParamName);
    }

    [Theory]
    [MemberData(nameof(AllRulesWithBlankMigrationIds))]
    public void Evaluate_BlankMigrationId_ThrowsArgumentExceptionWithoutEnumerating(IMigrationSafetyRule rule, string migrationId)
    {
        var ex = Assert.Throws<ArgumentException>(() => rule.Evaluate(migrationId, new object()));

        Assert.Equal("Migration id must not be empty. (Parameter 'migrationId')", ex.Message);
    }

    [Theory]
    [MemberData(nameof(AllRules))]
    public void Evaluate_NullOperation_ThrowsArgumentNullExceptionWithoutEnumerating(IMigrationSafetyRule rule)
    {
        var ex = Assert.Throws<ArgumentNullException>(() => rule.Evaluate("M1", null!));

        Assert.Equal("operation", ex.ParamName);
    }
}
