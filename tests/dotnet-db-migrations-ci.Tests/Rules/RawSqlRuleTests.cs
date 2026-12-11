using DotnetDbMigrationsCi;
using DotnetDbMigrationsCi.Rules;

namespace DotnetDbMigrationsCi.Tests.Rules;

public class RawSqlRuleTests
{
    private sealed class SqlOperation
    {
        public string? Sql { get; set; }
    }

    private sealed class AddColumnOperation
    {
        public string? Schema { get; set; }
        public string? Table { get; set; }
        public string? Name { get; set; }
    }

    [Theory]
    [InlineData("DROP TABLE Orders", MigrationRiskLevel.Dangerous)]
    [InlineData("drop table [dbo].[Orders]", MigrationRiskLevel.Dangerous)]
    [InlineData("ALTER TABLE Orders DROP COLUMN Legacy", MigrationRiskLevel.Dangerous)]
    [InlineData("TRUNCATE TABLE Logs", MigrationRiskLevel.Dangerous)]
    [InlineData("DELETE FROM Orders", MigrationRiskLevel.Dangerous)]
    [InlineData("DELETE FROM Orders WHERE Status = 9", MigrationRiskLevel.Warning)]
    [InlineData("UPDATE Orders SET Status = 1", MigrationRiskLevel.Dangerous)]
    [InlineData("UPDATE Orders SET Status = 1 WHERE Id = 5", MigrationRiskLevel.Warning)]
    [InlineData("UPDATE A SET X=1 WHERE Id=1;\nDELETE FROM B", MigrationRiskLevel.Dangerous)]
    [InlineData("-- DROP TABLE Orders\nSELECT 1", MigrationRiskLevel.Warning)]
    [InlineData("/* DELETE FROM Orders */ SELECT 1", MigrationRiskLevel.Warning)]
    [InlineData("CREATE INDEX IX ON Orders(Id)", MigrationRiskLevel.Warning)]
    [InlineData("UPDATE Orders SET Status = 1\nGO\nSELECT 1", MigrationRiskLevel.Dangerous)]
    [InlineData("UPDATE T SET Note = 'a;b' WHERE Id = 1", MigrationRiskLevel.Warning)]
    [InlineData("UPDATE T SET Note = '--x' WHERE Id = 1", MigrationRiskLevel.Warning)]
    [InlineData("INSERT INTO Log VALUES ('DROP TABLE x')", MigrationRiskLevel.Warning)]
    [InlineData("UPDATE Orders SET Total = (SELECT SUM(x) FROM Lines WHERE Lines.OrderId = Orders.Id)", MigrationRiskLevel.Dangerous)]
    [InlineData("DELETE FROM T WHERE Id IN (SELECT Id FROM U)", MigrationRiskLevel.Warning)]
    [InlineData("SELECT 'it''s'; DROP TABLE x", MigrationRiskLevel.Dangerous)]
    [InlineData("", MigrationRiskLevel.Safe)]
    [InlineData("   ", MigrationRiskLevel.Safe)]
    [InlineData(null, MigrationRiskLevel.Safe)]
    public void Evaluate_SqlText_ReturnsExpectedLevelWithSingleFinding(string? sql, MigrationRiskLevel expected)
    {
        var rule = new RawSqlRule();

        var finding = Assert.Single(rule.Evaluate("20261024_Matrix", new SqlOperation { Sql = sql }));

        Assert.Equal("RawSql", finding.RuleId);
        Assert.Equal(expected, finding.Level);
        Assert.Equal("20261024_Matrix", finding.Migration);
    }

    [Theory]
    [InlineData("DROP TABLE Orders", "DROP TABLE")]
    [InlineData("drop table [dbo].[Orders]", "DROP TABLE")]
    [InlineData("ALTER TABLE Orders DROP COLUMN Legacy", "DROP COLUMN")]
    [InlineData("TRUNCATE TABLE Logs", "TRUNCATE TABLE")]
    [InlineData("DELETE FROM Orders", "DELETE FROM")]
    [InlineData("UPDATE Orders SET Status = 1", "UPDATE ... SET")]
    [InlineData("UPDATE A SET X=1 WHERE Id=1;\nDELETE FROM B", "DELETE FROM")]
    [InlineData("UPDATE Orders SET Total = (SELECT SUM(x) FROM Lines WHERE Lines.OrderId = Orders.Id)", "UPDATE ... SET")]
    public void Evaluate_DangerousSql_MessageNamesMatchedKeyword(string sql, string keyword)
    {
        var rule = new RawSqlRule();

        var finding = Assert.Single(rule.Evaluate("20261024_Keyword", new SqlOperation { Sql = sql }));

        Assert.Equal(MigrationRiskLevel.Dangerous, finding.Level);
        Assert.Contains(keyword, finding.Message);
    }

    [Fact]
    public void Evaluate_LongStatement500Chars_OperationIsBoundedAndStartsWithSql()
    {
        var rule = new RawSqlRule();
        string sql = "SELECT " + new string('x', 493);
        Assert.Equal(500, sql.Length);

        var finding = Assert.Single(rule.Evaluate("20261024_VeryLong", new SqlOperation { Sql = sql }));

        Assert.StartsWith("Sql ", finding.Operation);
        Assert.True(finding.Operation.Length <= 70, $"Operation was {finding.Operation.Length} chars.");
    }

    [Fact]
    public void Evaluate_NonSqlOperation_ReturnsNoFindings()
    {
        var rule = new RawSqlRule();

        var findings = rule.Evaluate("20261024_AddNote", new AddColumnOperation { Table = "Orders", Name = "Note" });

        Assert.Empty(findings);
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
