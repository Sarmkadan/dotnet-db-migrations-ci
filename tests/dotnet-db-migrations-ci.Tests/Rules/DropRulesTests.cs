using DotnetDbMigrationsCi;
using DotnetDbMigrationsCi.Rules;

namespace DotnetDbMigrationsCi.Tests.Rules;

public class DropRulesTests
{
    private const string MigrationId = "20261024_Drops";
    private const string OperationSuffix = "Operation";

    private static readonly DropTableRule TableRule = new();
    private static readonly DropColumnRule ColumnRule = new();
    private static readonly DropIndexRule IndexRule = new();

    private sealed class DropTableOperation
    {
        public string? Schema { get; set; }
        public string Name { get; set; } = "";
    }

    private sealed class DropColumnOperation
    {
        public string? Schema { get; set; }
        public string Table { get; set; } = "";
        public string Name { get; set; } = "";
    }

    private sealed class DropIndexOperation
    {
        public string? Schema { get; set; }
        public string? Table { get; set; }
        public string Name { get; set; } = "";
    }

    private sealed class CreateIndexOperation
    {
        public string? Schema { get; set; }
        public string? Table { get; set; }
        public string Name { get; set; } = "";
    }

    private sealed class DropPrimaryKeyOperation
    {
        public string? Schema { get; set; }
        public string? Table { get; set; }
        public string Name { get; set; } = "";
    }

    private sealed class AddColumnOperation
    {
        public string? Schema { get; set; }
        public string Table { get; set; } = "";
        public string Name { get; set; } = "";
        public string? ColumnType { get; set; }
        public bool? IsNullable { get; set; }
    }

    /// <summary>
    /// Each rule with the operation types it is responsible for. Every other operation type must produce no findings from that rule.
    /// </summary>
    private static readonly (IMigrationSafetyRule Rule, Type[] Owned)[] Ownership =
    [
        (TableRule, [typeof(DropTableOperation)]),
        (ColumnRule, [typeof(DropColumnOperation)]),
        (IndexRule, [typeof(DropIndexOperation), typeof(CreateIndexOperation), typeof(DropPrimaryKeyOperation)]),
    ];

    public static IEnumerable<object?[]> FindingCases()
    {
        yield return new object?[] { TableRule, new DropTableOperation { Name = "Customers" }, MigrationRiskLevel.Dangerous };
        yield return new object?[] { ColumnRule, new DropColumnOperation { Table = "Orders", Name = "Legacy" }, MigrationRiskLevel.Dangerous };
        yield return new object?[] { IndexRule, new DropIndexOperation { Table = "Orders", Name = "IX_Orders_Status" }, MigrationRiskLevel.Warning };
        yield return new object?[] { IndexRule, new CreateIndexOperation { Table = "Orders", Name = "IX_Orders_Status" }, MigrationRiskLevel.Safe };
        yield return new object?[] { IndexRule, new DropPrimaryKeyOperation { Table = "Orders", Name = "PK_Orders" }, MigrationRiskLevel.Warning };
        yield return new object?[] { TableRule, new AddColumnOperation { Table = "Orders", Name = "Note" }, null };
        yield return new object?[] { ColumnRule, new AddColumnOperation { Table = "Orders", Name = "Note" }, null };
        yield return new object?[] { IndexRule, new AddColumnOperation { Table = "Orders", Name = "Note" }, null };
    }

    public static IEnumerable<object?[]> StatelessCases()
    {
        return FindingCases().Select(row => new object?[] { row[0], row[1] });
    }

    public static IEnumerable<object?[]> NotOwnedCases()
    {
        foreach ((IMigrationSafetyRule rule, Type[] owned) in Ownership)
        {
            foreach (object operation in AllOperations())
            {
                if (!owned.Contains(operation.GetType()))
                {
                    yield return new object?[] { rule, operation };
                }
            }
        }
    }

    public static IEnumerable<object?[]> RuleIds()
    {
        yield return new object?[] { TableRule, "DropTable" };
        yield return new object?[] { ColumnRule, "DropColumn" };
        yield return new object?[] { IndexRule, "DropIndex" };
    }

    [Theory]
    [MemberData(nameof(FindingCases))]
    public void Evaluate_ReturnsExpectedFinding(IMigrationSafetyRule rule, object operation, MigrationRiskLevel? expectedLevel)
    {
        List<MigrationFinding> findings = rule.Evaluate(MigrationId, operation).ToList();

        if (expectedLevel is null)
        {
            Assert.Empty(findings);
            return;
        }

        MigrationFinding finding = Assert.Single(findings);
        Assert.Equal(rule.Id, finding.RuleId);
        Assert.Equal(expectedLevel.Value, finding.Level);
        Assert.Equal(MigrationId, finding.Migration);
        Assert.StartsWith(KindOf(operation), finding.Operation);
        Assert.DoesNotContain(OperationSuffix, finding.Operation);
        Assert.False(string.IsNullOrWhiteSpace(finding.Message));
    }

    [Fact]
    public void Evaluate_DropColumn_OperationNamesTableAndColumn()
    {
        var findings = ColumnRule.Evaluate(MigrationId, new DropColumnOperation { Table = "Orders", Name = "Legacy" }).ToList();

        Assert.Contains("Orders.Legacy", Assert.Single(findings).Operation);
    }

    [Theory]
    [MemberData(nameof(StatelessCases))]
    public void Evaluate_IsStateless(IMigrationSafetyRule rule, object operation)
    {
        List<MigrationFinding> first = rule.Evaluate(MigrationId, operation).ToList();
        List<MigrationFinding> second = rule.Evaluate(MigrationId, operation).ToList();

        Assert.Equal(first, second);
    }

    [Theory]
    [MemberData(nameof(NotOwnedCases))]
    public void Evaluate_OtherOperationTypes_ReturnNoFindings(IMigrationSafetyRule rule, object operation)
    {
        Assert.Empty(rule.Evaluate(MigrationId, operation));
    }

    [Theory]
    [MemberData(nameof(RuleIds))]
    public void Id_IsStablePublicContract(IMigrationSafetyRule rule, string expectedId)
    {
        Assert.Equal(expectedId, rule.Id);
    }

    private static IEnumerable<object> AllOperations()
    {
        yield return new DropTableOperation { Name = "Customers" };
        yield return new DropColumnOperation { Table = "Orders", Name = "Legacy" };
        yield return new DropIndexOperation { Table = "Orders", Name = "IX_Orders_Status" };
        yield return new CreateIndexOperation { Table = "Orders", Name = "IX_Orders_Status" };
        yield return new DropPrimaryKeyOperation { Table = "Orders", Name = "PK_Orders" };
        yield return new AddColumnOperation { Table = "Orders", Name = "Note" };
    }

    private static string KindOf(object operation)
    {
        string name = operation.GetType().Name;
        return name.EndsWith(OperationSuffix, StringComparison.Ordinal) ? name[..^OperationSuffix.Length] : name;
    }
}
