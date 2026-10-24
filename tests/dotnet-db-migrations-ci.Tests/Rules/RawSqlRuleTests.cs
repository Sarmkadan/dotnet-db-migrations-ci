using DotnetDbMigrationsCi;
using DotnetDbMigrationsCi.Rules;

namespace DotnetDbMigrationsCi.Tests.Rules;

public class RawSqlRuleTests
{
    private sealed class SqlOperation
    {
        public string? Sql { get; set; }
    }

    [Fact]
    public void Evaluate_DeleteWithoutWhere_ReturnsDangerous()
    {
        var rule = new RawSqlRule();

        var finding = Assert.Single(rule.Evaluate("20261024_Cleanup", new SqlOperation { Sql = "DELETE FROM Orders" }));

        Assert.Equal("RawSql", finding.RuleId);
        Assert.Equal(MigrationRiskLevel.Dangerous, finding.Level);
        Assert.Equal("20261024_Cleanup", finding.Migration);
        Assert.Equal("Sql DELETE FROM Orders", finding.Operation);
        Assert.Contains("DELETE FROM", finding.Message);
    }

    [Fact]
    public void Evaluate_DeleteWithWhere_ReturnsWarning()
    {
        var rule = new RawSqlRule();

        var finding = Assert.Single(rule.Evaluate("20261024_Cleanup", new SqlOperation { Sql = "DELETE FROM Orders WHERE Id = 1" }));

        Assert.Equal(MigrationRiskLevel.Warning, finding.Level);
    }

    [Fact]
    public void Evaluate_UpdateSetWithoutWhere_ReturnsDangerous()
    {
        var rule = new RawSqlRule();

        var finding = Assert.Single(rule.Evaluate("20261024_Backfill", new SqlOperation { Sql = "UPDATE Orders SET X=1" }));

        Assert.Equal(MigrationRiskLevel.Dangerous, finding.Level);
        Assert.Contains("UPDATE ... SET", finding.Message);
    }

    [Fact]
    public void Evaluate_DropTableInLineComment_IgnoresCommentAndReturnsWarning()
    {
        var rule = new RawSqlRule();

        var finding = Assert.Single(rule.Evaluate("20261024_Note", new SqlOperation { Sql = "-- DROP TABLE in a comment\nSELECT 1" }));

        Assert.Equal(MigrationRiskLevel.Warning, finding.Level);
        Assert.Equal("Sql SELECT 1", finding.Operation);
    }

    [Fact]
    public void Evaluate_TruncateTable_ReturnsDangerous()
    {
        var rule = new RawSqlRule();

        var finding = Assert.Single(rule.Evaluate("20261024_Purge", new SqlOperation { Sql = "TRUNCATE TABLE Logs" }));

        Assert.Equal(MigrationRiskLevel.Dangerous, finding.Level);
        Assert.Contains("TRUNCATE TABLE", finding.Message);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   \n\t")]
    public void Evaluate_EmptySql_ReturnsSafe(string? sql)
    {
        var rule = new RawSqlRule();

        var finding = Assert.Single(rule.Evaluate("20261024_Empty", new SqlOperation { Sql = sql }));

        Assert.Equal(MigrationRiskLevel.Safe, finding.Level);
        Assert.Equal("Sql", finding.Operation);
        Assert.Contains("empty SQL operation", finding.Message);
    }

    [Fact]
    public void Evaluate_DropColumn_ReturnsDangerous()
    {
        var rule = new RawSqlRule();

        var finding = Assert.Single(rule.Evaluate("20261024_Drop", new SqlOperation { Sql = "ALTER TABLE Orders DROP COLUMN Legacy;" }));

        Assert.Equal(MigrationRiskLevel.Dangerous, finding.Level);
        Assert.Contains("DROP COLUMN", finding.Message);
    }

    [Fact]
    public void Evaluate_DestructiveStatementAfterGoSeparator_ReturnsDangerous()
    {
        var rule = new RawSqlRule();
        const string sql = "UPDATE Orders SET X = 1 WHERE Id = 1\nGO\nDELETE FROM Orders";

        var finding = Assert.Single(rule.Evaluate("20261024_Mixed", new SqlOperation { Sql = sql }));

        Assert.Equal(MigrationRiskLevel.Dangerous, finding.Level);
        Assert.Contains("DELETE FROM", finding.Message);
    }

    [Fact]
    public void Evaluate_LongStatement_TruncatesOperationWithEllipsis()
    {
        var rule = new RawSqlRule();
        string sql = "SELECT " + new string('x', 100);

        var finding = Assert.Single(rule.Evaluate("20261024_Long", new SqlOperation { Sql = sql }));

        Assert.Equal("Sql " + sql[..60] + "...", finding.Operation);
    }

    [Fact]
    public void Evaluate_OnUpdateCascadeWithoutSet_DoesNotReturnDangerous()
    {
        var rule = new RawSqlRule();
        const string sql = "ALTER TABLE Orders ADD CONSTRAINT FK_Orders_Customer FOREIGN KEY (CustomerId) REFERENCES Customers (Id) ON DELETE SET NULL ON UPDATE CASCADE";

        var finding = Assert.Single(rule.Evaluate("20261024_Fk", new SqlOperation { Sql = sql }));

        Assert.Equal(MigrationRiskLevel.Warning, finding.Level);
    }

    [Fact]
    public void Evaluate_UnrelatedOperation_ReturnsNoFindings()
    {
        var rule = new RawSqlRule();

        var findings = rule.Evaluate("20261024_Other", new { Table = "Orders", Name = "Note" });

        Assert.Empty(findings);
    }
}
