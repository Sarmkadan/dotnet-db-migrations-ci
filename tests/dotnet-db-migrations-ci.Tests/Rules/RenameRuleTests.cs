using DotnetDbMigrationsCi;
using DotnetDbMigrationsCi.Rules;

namespace DotnetDbMigrationsCi.Tests.Rules;

public class RenameRuleTests
{
    private sealed class RenameColumnOperation
    {
        public string Table { get; set; } = "";
        public string Name { get; set; } = "";
        public string NewName { get; set; } = "";
    }

    private sealed class RenameTableOperation
    {
        public string Name { get; set; } = "";
        public string NewName { get; set; } = "";
    }

    private sealed class AddColumnOperation
    {
        public string Table { get; set; } = "";
        public string Name { get; set; } = "";
    }

    private sealed class RenameIndexOperation
    {
        public string Table { get; set; } = "";
        public string Name { get; set; } = "";
        public string NewName { get; set; } = "";
    }

    [Fact]
    public void Id_IsRename()
    {
        Assert.Equal("Rename", new RenameRule().Id);
    }

    [Fact]
    public void Evaluate_RenameColumn_ReturnsOneDangerousFinding()
    {
        var rule = new RenameRule();

        var findings = rule.Evaluate("20261024_RenameStatus", new RenameColumnOperation { Table = "Orders", Name = "Status", NewName = "OrderStatus" }).ToList();

        var finding = Assert.Single(findings);
        Assert.Equal("Rename", finding.RuleId);
        Assert.Equal(MigrationRiskLevel.Dangerous, finding.Level);
        Assert.Equal("20261024_RenameStatus", finding.Migration);
        Assert.Equal("RenameColumn Orders.Status", finding.Operation);
        Assert.Contains("Status", finding.Message);
        Assert.Contains("OrderStatus", finding.Message);
    }

    [Fact]
    public void Evaluate_RenameTable_ReturnsOneDangerousFinding()
    {
        var rule = new RenameRule();

        var findings = rule.Evaluate("20261024_RenameAudit", new RenameTableOperation { Name = "Audit", NewName = "AuditLog" }).ToList();

        var finding = Assert.Single(findings);
        Assert.Equal("Rename", finding.RuleId);
        Assert.Equal(MigrationRiskLevel.Dangerous, finding.Level);
        Assert.Equal("RenameTable Audit", finding.Operation);
        Assert.Contains("Audit", finding.Message);
        Assert.Contains("AuditLog", finding.Message);
    }

    [Fact]
    public void Evaluate_RenameIndex_ReturnsOneSafeFinding()
    {
        var rule = new RenameRule();

        var findings = rule.Evaluate("20261024_RenameIndex", new RenameIndexOperation { Table = "Orders", Name = "IX_Old", NewName = "IX_New" }).ToList();

        var finding = Assert.Single(findings);
        Assert.Equal("Rename", finding.RuleId);
        Assert.Equal(MigrationRiskLevel.Safe, finding.Level);
        Assert.Contains("IX_Old", finding.Message);
        Assert.Contains("IX_New", finding.Message);
    }

    [Fact]
    public void Evaluate_UnrelatedOperation_ReturnsNoFindings()
    {
        var rule = new RenameRule();

        var findings = rule.Evaluate("20261024_AddNote", new AddColumnOperation { Table = "Orders", Name = "Note" });

        Assert.Empty(findings);
    }
}
