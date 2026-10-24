using DotnetDbMigrationsCi;
using DotnetDbMigrationsCi.Rules;

namespace DotnetDbMigrationsCi.Tests.Rules;

public class DropTableRuleTests
{
    private sealed class DropTableOperation
    {
        public string? Schema { get; set; }
        public string Name { get; set; } = "";
    }

    private sealed class AddColumnOperation
    {
        public string? Schema { get; set; }
        public string? Table { get; set; }
        public string? Name { get; set; }
    }

    [Fact]
    public void Evaluate_DropTable_ReturnsOneDangerousFinding()
    {
        var rule = new DropTableRule();

        var findings = rule.Evaluate("20261024_DropAudit", new DropTableOperation { Schema = "dbo", Name = "Audit" }).ToList();

        var finding = Assert.Single(findings);
        Assert.Equal("DropTable", finding.RuleId);
        Assert.Equal(MigrationRiskLevel.Dangerous, finding.Level);
        Assert.Equal("20261024_DropAudit", finding.Migration);
        Assert.Equal("DropTable dbo.Audit", finding.Operation);
        Assert.Contains("data", finding.Message);
    }

    [Fact]
    public void Evaluate_UnrelatedOperation_ReturnsNoFindings()
    {
        var rule = new DropTableRule();

        var findings = rule.Evaluate("20261024_AddNote", new AddColumnOperation { Table = "Orders", Name = "Note" });

        Assert.Empty(findings);
    }
}
