using DotnetDbMigrationsCi;
using DotnetDbMigrationsCi.Rules;

namespace DotnetDbMigrationsCi.Tests.Rules;

public class DropIndexRuleTests
{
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

    private sealed class DropUniqueConstraintOperation
    {
        public string? Schema { get; set; }
        public string? Table { get; set; }
        public string Name { get; set; } = "";
    }

    private sealed class AddColumnOperation
    {
        public string? Schema { get; set; }
        public string? Table { get; set; }
        public string? Name { get; set; }
    }

    [Fact]
    public void Id_IsDropIndex()
    {
        Assert.Equal("DropIndex", new DropIndexRule().Id);
    }

    [Fact]
    public void Evaluate_DropIndex_ReturnsOneWarningFinding()
    {
        var rule = new DropIndexRule();

        var findings = rule.Evaluate("20261024_DropOrdersIndex", new DropIndexOperation { Schema = "dbo", Table = "Orders", Name = "IX_Orders_Status" }).ToList();

        var finding = Assert.Single(findings);
        Assert.Equal("DropIndex", finding.RuleId);
        Assert.Equal(MigrationRiskLevel.Warning, finding.Level);
        Assert.Equal("20261024_DropOrdersIndex", finding.Migration);
        Assert.Equal("DropIndex dbo.Orders.IX_Orders_Status", finding.Operation);
        Assert.Contains("query", finding.Message);
    }

    [Fact]
    public void Evaluate_CreateIndex_ReturnsOneSafeFindingMentioningOnline()
    {
        var rule = new DropIndexRule();

        var findings = rule.Evaluate("20261024_AddOrdersIndex", new CreateIndexOperation { Schema = "dbo", Table = "Orders", Name = "IX_Orders_Status" }).ToList();

        var finding = Assert.Single(findings);
        Assert.Equal("DropIndex", finding.RuleId);
        Assert.Equal(MigrationRiskLevel.Safe, finding.Level);
        Assert.Equal("CreateIndex dbo.Orders.IX_Orders_Status", finding.Operation);
        Assert.Contains("ONLINE = ON", finding.Message);
    }

    [Fact]
    public void Evaluate_DropPrimaryKey_ReturnsOneWarningFindingAboutDuplicates()
    {
        var rule = new DropIndexRule();

        var findings = rule.Evaluate("20261024_DropOrdersPk", new DropPrimaryKeyOperation { Schema = "dbo", Table = "Orders", Name = "PK_Orders" }).ToList();

        var finding = Assert.Single(findings);
        Assert.Equal("DropIndex", finding.RuleId);
        Assert.Equal(MigrationRiskLevel.Warning, finding.Level);
        Assert.Equal("DropPrimaryKey dbo.Orders.PK_Orders", finding.Operation);
        Assert.Contains("duplicate", finding.Message);
    }

    [Fact]
    public void Evaluate_DropUniqueConstraint_ReturnsOneWarningFindingAboutDuplicates()
    {
        var rule = new DropIndexRule();

        var findings = rule.Evaluate("20261024_DropOrdersUq", new DropUniqueConstraintOperation { Schema = "dbo", Table = "Orders", Name = "UQ_Orders_Code" }).ToList();

        var finding = Assert.Single(findings);
        Assert.Equal(MigrationRiskLevel.Warning, finding.Level);
        Assert.Contains("duplicate", finding.Message);
    }

    [Fact]
    public void Evaluate_UnrelatedOperation_ReturnsNoFindings()
    {
        var rule = new DropIndexRule();

        var findings = rule.Evaluate("20261024_AddNote", new AddColumnOperation { Table = "Orders", Name = "Note" });

        Assert.Empty(findings);
    }
}
