using DotnetDbMigrationsCi;
using DotnetDbMigrationsCi.Rules;

namespace DotnetDbMigrationsCi.Tests.Rules;

public class AlterColumnNarrowingRuleTests
{
    private sealed class AlterColumnOperation
    {
        public string Table { get; set; } = "";
        public string Name { get; set; } = "";
        public string? ColumnType { get; set; }
        public bool IsNullable { get; set; }
        public OldColumn? OldColumn { get; set; }
    }

    private sealed class OldColumn
    {
        public string? ColumnType { get; set; }
        public bool IsNullable { get; set; }
    }

    private sealed class DropColumnOperation
    {
        public string Table { get; set; } = "";
        public string Name { get; set; } = "";
    }

    private static AlterColumnOperation CreateAlter(string oldType, string newType, bool oldNullable = false, bool newNullable = false)
    {
        return new AlterColumnOperation
        {
            Table = "Orders",
            Name = "Code",
            ColumnType = newType,
            IsNullable = newNullable,
            OldColumn = new OldColumn { ColumnType = oldType, IsNullable = oldNullable },
        };
    }

    [Fact]
    public void Id_IsNarrowColumn()
    {
        Assert.Equal("NarrowColumn", new AlterColumnNarrowingRule().Id);
    }

    [Theory]
    [InlineData("nvarchar(100)", "nvarchar(50)")]
    [InlineData("NVARCHAR(100)", "nvarchar(50)")]
    [InlineData("nvarchar(max)", "nvarchar(50)")]
    [InlineData("bigint", "int")]
    [InlineData("int", "smallint")]
    [InlineData("decimal(18,4)", "decimal(18,2)")]
    [InlineData("decimal(18,4)", "decimal(10,4)")]
    [InlineData("decimal(18,2)", "decimal(18,4)")]
    public void Evaluate_NarrowingTypeChange_IsDangerous(string oldType, string newType)
    {
        var rule = new AlterColumnNarrowingRule();

        var finding = Assert.Single(rule.Evaluate("20261024_ShrinkCode", CreateAlter(oldType, newType)));

        Assert.Equal("NarrowColumn", finding.RuleId);
        Assert.Equal(MigrationRiskLevel.Dangerous, finding.Level);
        Assert.Equal("20261024_ShrinkCode", finding.Migration);
        Assert.Equal("AlterColumn Orders.Code", finding.Operation);
        Assert.Contains(oldType, finding.Message);
        Assert.Contains(newType, finding.Message);
    }

    [Theory]
    [InlineData("nvarchar(50)", "nvarchar(max)")]
    [InlineData("int", "bigint")]
    [InlineData("decimal(18,2)", "decimal(20,4)")]
    [InlineData("geography", "geometry")]
    [InlineData("varchar(100)", "nvarchar(10)")]
    public void Evaluate_WideningOrUnjudgedTypeChange_ReturnsNoFindings(string oldType, string newType)
    {
        var rule = new AlterColumnNarrowingRule();

        Assert.Empty(rule.Evaluate("20261024_WidenCode", CreateAlter(oldType, newType)));
    }

    [Fact]
    public void Evaluate_NullableToNotNullWithSameType_IsDangerous()
    {
        var rule = new AlterColumnNarrowingRule();

        var finding = Assert.Single(rule.Evaluate("20261024_RequireCode", CreateAlter("nvarchar(50)", "nvarchar(50)", oldNullable: true, newNullable: false)));

        Assert.Equal(MigrationRiskLevel.Dangerous, finding.Level);
        Assert.Contains("NULL", finding.Message);
        Assert.Contains("nvarchar(50)", finding.Message);
    }

    [Fact]
    public void Evaluate_NarrowingAndNullableToNotNull_ReturnsOneCombinedFinding()
    {
        var rule = new AlterColumnNarrowingRule();

        var finding = Assert.Single(rule.Evaluate("20261024_ShrinkRequireCode", CreateAlter("nvarchar(100)", "nvarchar(50)", oldNullable: true, newNullable: false)));

        Assert.Equal(MigrationRiskLevel.Dangerous, finding.Level);
        Assert.Contains("Narrowing", finding.Message);
        Assert.Contains("NOT NULL", finding.Message);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void Evaluate_NullabilityNotBecomingNotNull_ReturnsNoFindings(bool oldNullable, bool newNullable)
    {
        var rule = new AlterColumnNarrowingRule();

        Assert.Empty(rule.Evaluate("20261024_RelaxCode", CreateAlter("nvarchar(50)", "nvarchar(50)", oldNullable, newNullable)));
    }

    [Fact]
    public void Evaluate_WideningAndStillNullable_ReturnsNoFindings()
    {
        var rule = new AlterColumnNarrowingRule();

        Assert.Empty(rule.Evaluate("20261024_WidenRelaxCode", CreateAlter("nvarchar(50)", "nvarchar(100)", oldNullable: true, newNullable: true)));
    }

    [Theory]
    [InlineData("nvarchar(100)", "nvarchar(50)", true)]
    [InlineData("nvarchar(50)", "nvarchar(100)", false)]
    [InlineData("NVARCHAR(MAX)", "nvarchar(4000)", true)]
    [InlineData("nvarchar(10)", "nvarchar(max)", false)]
    [InlineData("varchar(10)", "nvarchar(10)", false)]
    [InlineData("bigint", "int", true)]
    [InlineData("int", "smallint", true)]
    [InlineData("tinyint", "bigint", false)]
    [InlineData("INT", "int", false)]
    [InlineData("decimal(18,4)", "decimal(18,2)", true)]
    [InlineData("decimal(10,2)", "decimal(18,2)", false)]
    [InlineData("numeric(18,2)", "decimal(18,2)", false)]
    [InlineData("decimal(10,2)", "decimal(10,4)", true)]
    [InlineData("decimal(10,2)", "decimal(12,4)", false)]
    [InlineData("decimal(18)", "decimal(10)", true)]
    [InlineData("decimal", "decimal(10,2)", true)]
    [InlineData("decimal(10,2)", "decimal", true)]
    [InlineData("numeric(5,2)", "decimal(6,2)", false)]
    [InlineData("decimal(5,6)", "decimal(4,2)", false /* invalid old type, unjudged */)]
    [InlineData(null, "int", false)]
    [InlineData("int", null, false)]
    [InlineData("geography", "int", false)]
    [InlineData("nvarchar( 100 )", "nvarchar(50)", true)]
    public void SqlTypeWidth_IsNarrowing_JudgesOnlyKnownFamilies(string? oldType, string? newType, bool expected)
    {
        Assert.Equal(expected, SqlTypeWidth.IsNarrowing(oldType, newType));
    }

    [Fact]
    public void Evaluate_AlterWithoutOldColumn_ReturnsNoFindings()
    {
        var rule = new AlterColumnNarrowingRule();
        var operation = new AlterColumnOperation { Table = "Orders", Name = "Code", ColumnType = "int" };

        Assert.Empty(rule.Evaluate("20261024_AlterCode", operation));
    }

    [Fact]
    public void Evaluate_UnrelatedOperation_ReturnsNoFindings()
    {
        var rule = new AlterColumnNarrowingRule();

        Assert.Empty(rule.Evaluate("20261024_DropCode", new DropColumnOperation { Table = "Orders", Name = "Code" }));
    }

    // Nested so the type is still named AlterColumnOperation: the rule derives the operation kind from the type name.
    private static class Facets
    {
        public sealed class AlterColumnOperation
        {
            public string Table { get; set; } = "";
            public string Name { get; set; } = "";
            public string? ColumnType { get; set; }
            public bool IsNullable { get; set; }
            public int? MaxLength { get; set; }
            public int? Precision { get; set; }
            public int? Scale { get; set; }
            public OldFacets? OldColumn { get; set; }
        }

        public sealed class OldFacets
        {
            public string? ColumnType { get; set; }
            public bool IsNullable { get; set; }
            public int? MaxLength { get; set; }
            public int? Precision { get; set; }
            public int? Scale { get; set; }
        }
    }

    private static Facets.AlterColumnOperation CreateFacetAlter(
        int? oldMaxLength = null, int? newMaxLength = null,
        (int Precision, int Scale)? oldDecimal = null, (int Precision, int Scale)? newDecimal = null)
    {
        return new Facets.AlterColumnOperation
        {
            Table = "Orders",
            Name = "Code",
            MaxLength = newMaxLength,
            Precision = newDecimal?.Precision,
            Scale = newDecimal?.Scale,
            OldColumn = new Facets.OldFacets
            {
                MaxLength = oldMaxLength,
                Precision = oldDecimal?.Precision,
                Scale = oldDecimal?.Scale,
            },
        };
    }

    [Fact]
    public void Evaluate_MaxLengthShrinks_IsDangerous()
    {
        var rule = new AlterColumnNarrowingRule();

        var finding = Assert.Single(rule.Evaluate("20261024_ShrinkMaxLength", CreateFacetAlter(oldMaxLength: 200, newMaxLength: 50)));

        Assert.Equal("NarrowColumn", finding.RuleId);
        Assert.Equal(MigrationRiskLevel.Dangerous, finding.Level);
        Assert.Equal("AlterColumn Orders.Code", finding.Operation);
        Assert.Contains("from maxLength 200 to maxLength 50", finding.Message);
    }

    [Fact]
    public void Evaluate_MaxLengthGrows_NoFindings()
    {
        var rule = new AlterColumnNarrowingRule();

        Assert.Empty(rule.Evaluate("20261024_GrowMaxLength", CreateFacetAlter(oldMaxLength: 50, newMaxLength: 200)));
    }

    [Fact]
    public void Evaluate_MaxLengthFromUnboundedToBounded_IsDangerous()
    {
        var rule = new AlterColumnNarrowingRule();

        var finding = Assert.Single(rule.Evaluate("20261024_BoundMaxLength", CreateFacetAlter(oldMaxLength: null, newMaxLength: 50)));

        Assert.Equal(MigrationRiskLevel.Dangerous, finding.Level);
        Assert.Contains("from maxLength max to maxLength 50", finding.Message);
    }

    [Fact]
    public void Evaluate_PrecisionShrinks_IsDangerous()
    {
        var rule = new AlterColumnNarrowingRule();

        var finding = Assert.Single(rule.Evaluate("20261024_ShrinkPrecision", CreateFacetAlter(oldDecimal: (18, 2), newDecimal: (10, 2))));

        Assert.Equal(MigrationRiskLevel.Dangerous, finding.Level);
        Assert.Contains("from precision 18, scale 2 to precision 10, scale 2", finding.Message);
    }
}
