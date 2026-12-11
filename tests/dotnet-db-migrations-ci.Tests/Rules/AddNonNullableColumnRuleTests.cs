using DotnetDbMigrationsCi;
using DotnetDbMigrationsCi.Rules;

namespace DotnetDbMigrationsCi.Tests.Rules;

public class AddNonNullableColumnRuleTests
{
    private sealed class AddColumnOperation
    {
        public string? Schema { get; set; }
        public string Table { get; set; } = "";
        public string Name { get; set; } = "";
        public bool IsNullable { get; set; }
        public object? DefaultValue { get; set; }
        public string? DefaultValueSql { get; set; }
        public string? ColumnType { get; set; }
        public string? ComputedColumnSql { get; set; }
        public bool HasIdentity { get; set; }

        public Annotation? FindAnnotation(string annotationName) =>
            HasIdentity && annotationName == "SqlServer:Identity" ? new Annotation("1, 1") : null;
    }

    private sealed class Annotation(object value)
    {
        public object Value { get; } = value;
    }

    private sealed class AlterColumnOperation
    {
        public string? Schema { get; set; }
        public string Table { get; set; } = "";
        public string Name { get; set; } = "";
        public bool IsNullable { get; set; }
    }

    private sealed class AddColumnWithoutNullabilityOperation
    {
        public string Table { get; set; } = "";
        public string Name { get; set; } = "";
    }

    private sealed class DropColumnOperation
    {
        public string Table { get; set; } = "";
        public string Name { get; set; } = "";
    }


    [Theory]
    [InlineData(null, null)]
    [InlineData(0, null)]
    [InlineData(null, "GETUTCDATE()")]
    public void Evaluate_NonNullableAddColumn_ReturnsOneFinding(object? defaultValue, string? defaultValueSql)
    {
        var rule = new AddNonNullableColumnRule();
        var operation = new AddColumnOperation
        {
            Table = "Orders",
            Name = "Priority",
            IsNullable = false,
            DefaultValue = defaultValue,
            DefaultValueSql = defaultValueSql,
        };

        var findings = rule.Evaluate("20261024_AddPriority", operation).ToList();

        var finding = Assert.Single(findings);
        Assert.Equal("AddNonNullableColumn", finding.RuleId);
        Assert.Equal("20261024_AddPriority", finding.Migration);
        Assert.Equal("AddColumn Orders.Priority", finding.Operation);
    }

    [Fact]
    public void Evaluate_NonNullableAddColumnWithoutDefault_IsDangerous()
    {
        var rule = new AddNonNullableColumnRule();

        var finding = Assert.Single(rule.Evaluate("20261024_AddPriority", new AddColumnOperation { Table = "Orders", Name = "Priority" }));

        Assert.Equal(MigrationRiskLevel.Dangerous, finding.Level);
        Assert.Contains("default", finding.Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData("pending")]
    [InlineData("")]
    public void Evaluate_NonNullableAddColumnWithDefaultValue_IsWarning(object defaultValue)
    {
        var rule = new AddNonNullableColumnRule();

        var finding = Assert.Single(rule.Evaluate("20261024_AddPriority", new AddColumnOperation
        {
            Table = "Orders",
            Name = "Priority",
            IsNullable = false,
            DefaultValue = defaultValue,
        }));

        Assert.Equal(MigrationRiskLevel.Warning, finding.Level);
        Assert.Contains("off-peak", finding.Message);
    }

    [Fact]
    public void Evaluate_NonNullableAddColumnWithDefaultSql_IsWarning()
    {
        var rule = new AddNonNullableColumnRule();

        var finding = Assert.Single(rule.Evaluate("20261024_AddCreatedAt", new AddColumnOperation
        {
            Table = "Orders",
            Name = "CreatedAt",
            IsNullable = false,
            DefaultValueSql = "GETUTCDATE()",
        }));

        Assert.Equal(MigrationRiskLevel.Warning, finding.Level);
    }

    [Fact]
    public void Evaluate_NonNullableComputedColumn_ReturnsNoFindings()
    {
        var rule = new AddNonNullableColumnRule();

        var findings = rule.Evaluate("20261024_AddTotal", new AddColumnOperation
        {
            Table = "Orders",
            Name = "Total",
            IsNullable = false,
            ComputedColumnSql = "[A]+1",
        });

        Assert.Empty(findings);
    }

    [Fact]
    public void Evaluate_NonNullableEmptyComputedSql_StillDangerous()
    {
        var rule = new AddNonNullableColumnRule();

        var finding = Assert.Single(rule.Evaluate("20261024_AddTotal", new AddColumnOperation
        {
            Table = "Orders",
            Name = "Total",
            IsNullable = false,
            ComputedColumnSql = "",
        }));

        Assert.Equal(MigrationRiskLevel.Dangerous, finding.Level);
    }

    [Fact]
    public void Evaluate_NonNullableIdentityColumn_ReturnsNoFindings()
    {
        var rule = new AddNonNullableColumnRule();

        var findings = rule.Evaluate("20261024_AddId", new AddColumnOperation
        {
            Table = "Orders",
            Name = "Seq",
            IsNullable = false,
            HasIdentity = true,
        });

        Assert.Empty(findings);
    }

    [Fact]
    public void Evaluate_NullableAddColumn_ReturnsNoFindings()
    {
        var rule = new AddNonNullableColumnRule();

        var findings = rule.Evaluate("20261024_AddNote", new AddColumnOperation { Table = "Orders", Name = "Note", IsNullable = true });

        Assert.Empty(findings);
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(null, "GETUTCDATE()")]
    public void Evaluate_NullableAddColumnWithDefault_ReturnsNoFindings(object? defaultValue, string? defaultValueSql)
    {
        var rule = new AddNonNullableColumnRule();

        var findings = rule.Evaluate("20261024_AddNote", new AddColumnOperation
        {
            Table = "Orders",
            Name = "Note",
            IsNullable = true,
            DefaultValue = defaultValue,
            DefaultValueSql = defaultValueSql,
        });

        Assert.Empty(findings);
    }

    [Theory]
    [InlineData(null, "AddColumn Orders.CreatedAt")]
    [InlineData("dbo", "AddColumn dbo.Orders.CreatedAt")]
    public void Evaluate_NonNullableAddColumn_OperationIncludesSchemaWhenPresent(string? schema, string expectedOperation)
    {
        var rule = new AddNonNullableColumnRule();

        var finding = Assert.Single(rule.Evaluate("20261024_AddCreatedAt", new AddColumnOperation
        {
            Schema = schema,
            Table = "Orders",
            Name = "CreatedAt",
            IsNullable = false,
            ColumnType = "datetime2",
        }));

        Assert.Equal(expectedOperation, finding.Operation);
    }

    [Fact]
    public void Evaluate_NonNullableAlterColumn_ReturnsNoFindings()
    {
        var rule = new AddNonNullableColumnRule();

        var findings = rule.Evaluate("20261024_AlterNote", new AlterColumnOperation { Table = "Orders", Name = "Note", IsNullable = false });

        Assert.Empty(findings);
    }

    [Fact]
    public void Evaluate_AddColumnWithoutNullabilityProperty_ReturnsNoFindings()
    {
        var rule = new AddNonNullableColumnRule();

        var findings = rule.Evaluate("20261024_AddNote", new AddColumnWithoutNullabilityOperation { Table = "Orders", Name = "Note" });

        Assert.Empty(findings);
    }

    [Fact]
    public void Evaluate_UnrelatedOperation_ReturnsNoFindings()
    {
        var rule = new AddNonNullableColumnRule();

        var findings = rule.Evaluate("20261024_DropLegacyStatus", new DropColumnOperation { Table = "Orders", Name = "LegacyStatus" });

        Assert.Empty(findings);
    }
}
