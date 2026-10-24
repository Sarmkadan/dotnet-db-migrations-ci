using DotnetDbMigrationsCi;
using DotnetDbMigrationsCi.Rules;

namespace DotnetDbMigrationsCi.Tests.Rules;

public class DropColumnRuleTests
{
    private sealed class DropColumnOperation
    {
        public string? Schema { get; set; }
        public string Table { get; set; } = "";
        public string Name { get; set; } = "";
    }

    private sealed class CreateIndexOperation
    {
        public string? Schema { get; set; }
        public string Table { get; set; } = "";
        public string Name { get; set; } = "";
    }

    [Fact]
    public void Evaluate_DropColumn_ReturnsOneDangerousFinding()
    {
        var rule = new DropColumnRule();

        var findings = rule.Evaluate("20261024_DropLegacyStatus", new DropColumnOperation { Table = "Orders", Name = "LegacyStatus" }).ToList();

        var finding = Assert.Single(findings);
        Assert.Equal("DropColumn", finding.RuleId);
        Assert.Equal(MigrationRiskLevel.Dangerous, finding.Level);
        Assert.Equal("20261024_DropLegacyStatus", finding.Migration);
        Assert.Contains("Orders", finding.Operation);
        Assert.Contains("LegacyStatus", finding.Operation);
        Assert.Contains("backup", finding.Message);
    }

    [Fact]
    public void Evaluate_UnrelatedOperation_ReturnsNoFindings()
    {
        var rule = new DropColumnRule();

        var findings = rule.Evaluate("20261024_AddIndex", new CreateIndexOperation { Table = "Orders", Name = "IX_Orders_Status" });

        Assert.Empty(findings);
    }
}
