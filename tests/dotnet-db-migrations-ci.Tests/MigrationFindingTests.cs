using DotnetDbMigrationsCi;

namespace DotnetDbMigrationsCi.Tests;

/// <summary>
/// Validation performed by the <see cref="MigrationFinding"/> and <see cref="MigrationDryRunResult"/> records.
/// </summary>
public class MigrationFindingTests
{
    private const string ValidRuleId = "DropColumn";
    private const string ValidMigration = "20240301_RemoveLegacy";
    private const string ValidOperation = "DropColumn Orders.Legacy";
    private const string ValidMessage = "Dropping a column destroys data.";

    public static IEnumerable<object?[]> BlankText()
    {
        yield return new object?[] { null };
        yield return new object?[] { "" };
        yield return new object?[] { "   " };
    }

    private static MigrationFinding ValidFinding() =>
        new(ValidRuleId, MigrationRiskLevel.Dangerous, ValidMigration, ValidOperation, ValidMessage);

    [Theory]
    [MemberData(nameof(BlankText))]
    public void RuleId_BlankValue_Throws(string? value)
    {
        var ex = Assert.ThrowsAny<ArgumentException>(() =>
            new MigrationFinding(value!, MigrationRiskLevel.Safe, ValidMigration, ValidOperation, ValidMessage));

        Assert.Equal("RuleId", ex.ParamName);
    }

    [Theory]
    [MemberData(nameof(BlankText))]
    public void Migration_BlankValue_Throws(string? value)
    {
        var ex = Assert.ThrowsAny<ArgumentException>(() =>
            new MigrationFinding(ValidRuleId, MigrationRiskLevel.Safe, value!, ValidOperation, ValidMessage));

        Assert.Equal("Migration", ex.ParamName);
    }

    [Theory]
    [MemberData(nameof(BlankText))]
    public void Operation_BlankValue_Throws(string? value)
    {
        var ex = Assert.ThrowsAny<ArgumentException>(() =>
            new MigrationFinding(ValidRuleId, MigrationRiskLevel.Safe, ValidMigration, value!, ValidMessage));

        Assert.Equal("Operation", ex.ParamName);
    }

    [Theory]
    [MemberData(nameof(BlankText))]
    public void Message_BlankValue_Throws(string? value)
    {
        var ex = Assert.ThrowsAny<ArgumentException>(() =>
            new MigrationFinding(ValidRuleId, MigrationRiskLevel.Safe, ValidMigration, ValidOperation, value!));

        Assert.Equal("Message", ex.ParamName);
    }

    [Fact]
    public void Level_UndefinedValue_ThrowsArgumentOutOfRange()
    {
        var ex = Assert.ThrowsAny<ArgumentException>(() =>
            new MigrationFinding(ValidRuleId, (MigrationRiskLevel)42, ValidMigration, ValidOperation, ValidMessage));

        Assert.Equal("Level", ex.ParamName);
    }

    [Fact]
    public void Constructor_ValidValues_ExposesThemUnchanged()
    {
        var finding = ValidFinding();

        Assert.Equal(ValidRuleId, finding.RuleId);
        Assert.Equal(MigrationRiskLevel.Dangerous, finding.Level);
        Assert.Equal(ValidMigration, finding.Migration);
        Assert.Equal(ValidOperation, finding.Operation);
        Assert.Equal(ValidMessage, finding.Message);
    }

    [Fact]
    public void Equality_SameValues_AreEqual()
    {
        Assert.Equal(ValidFinding(), ValidFinding());
    }

    [Fact]
    public void With_InvalidValue_IsRejected()
    {
        var finding = ValidFinding();

        Assert.ThrowsAny<ArgumentException>(() => finding with { Message = " " });
        Assert.ThrowsAny<ArgumentException>(() => finding with { Level = (MigrationRiskLevel)42 });
    }

    [Fact]
    public void Result_NullSql_Throws()
    {
        var ex = Assert.Throws<ArgumentNullException>(() =>
            new MigrationDryRunResult(null!, Array.Empty<MigrationFinding>(), Blocked: false));

        Assert.Equal("Sql", ex.ParamName);
    }

    [Fact]
    public void Result_NullFindings_Throws()
    {
        var ex = Assert.Throws<ArgumentNullException>(() =>
            new MigrationDryRunResult("-- sql", null!, Blocked: false));

        Assert.Equal("Findings", ex.ParamName);
    }

    [Fact]
    public void Result_EmptySql_IsAllowed()
    {
        var result = new MigrationDryRunResult(string.Empty, Array.Empty<MigrationFinding>(), Blocked: false);

        Assert.Equal(string.Empty, result.Sql);
        Assert.Empty(result.Findings);
        Assert.False(result.Blocked);
    }

    [Fact]
    public void Result_ValidValues_ExposesThemUnchanged()
    {
        var findings = new[] { ValidFinding() };

        var result = new MigrationDryRunResult("-- sql", findings, Blocked: true);

        Assert.Equal("-- sql", result.Sql);
        Assert.Same(findings, result.Findings);
        Assert.True(result.Blocked);
    }
}
