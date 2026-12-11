using DotnetDbMigrationsCi;

namespace DotnetDbMigrationsCi.Tests;

public class MigrationOperationInfoTests
{
    private sealed class DropColumnOperation
    {
        public string? Schema { get; set; }
        public string? Table { get; set; }
        public string? Name { get; set; }
    }

    private sealed class AddColumnOperation
    {
        public string? Schema { get; set; }
        public string? Table { get; set; }
        public string? Name { get; set; }
        public string? ColumnType { get; set; }
        public bool IsNullable { get; set; }
        public object? DefaultValue { get; set; }
        public string? DefaultValueSql { get; set; }
    }

    private sealed class AlterColumnOperation
    {
        public string? Table { get; set; }
        public string? Name { get; set; }
        public string? ColumnType { get; set; }
        public bool IsNullable { get; set; }
        public AddColumnOperation? OldColumn { get; set; }
    }

    private sealed class RenameTableOperation
    {
        public string? Name { get; set; }
        public string? NewName { get; set; }
    }

    private sealed class DropTableOperation
    {
        public string? Schema { get; set; }
        public string? Table { get; set; }
        public string? Name { get; set; }
    }

    private sealed class SqlOperation
    {
        public string? Sql { get; set; }
    }

    // Not an EF Core operation: the type name has no "Operation" suffix, so Kind must keep it unchanged.
    private sealed class CustomStep
    {
        public string? Name { get; set; }
    }

    // Declares "table" in lowercase; reflection matches property names case-sensitively, so Table must stay null.
    private sealed class LowercaseTableOperation
    {
        public string? table { get; set; }
        public string? Name { get; set; }
    }

    [Fact]
    public void From_NullOperation_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => MigrationOperationInfo.From(null!));
    }

    [Fact]
    public void From_DropColumn_ReadsKindAndTarget()
    {
        var info = MigrationOperationInfo.From(new DropColumnOperation { Table = "Orders", Name = "LegacyStatus" });

        Assert.Equal("DropColumn", info.Kind);
        Assert.Equal("Orders", info.Table);
        Assert.Equal("LegacyStatus", info.Name);
        Assert.Null(info.Schema);
        Assert.Null(info.ColumnType);
        Assert.Null(info.IsNullable);
        Assert.False(info.HasDefault);
        Assert.Null(info.OldColumn);
    }

    [Fact]
    public void Kind_StripsOperationSuffix()
    {
        var info = MigrationOperationInfo.From(new DropTableOperation { Name = "Customers" });

        Assert.Equal("DropTable", info.Kind);
    }

    [Fact]
    public void Kind_TypeWithoutOperationSuffix_IsKeptAsIs()
    {
        var info = MigrationOperationInfo.From(new CustomStep { Name = "Step" });

        Assert.Equal("CustomStep", info.Kind);
    }

    [Fact]
    public void From_MissingProperties_AreNull()
    {
        var info = MigrationOperationInfo.From(new SqlOperation { Sql = "SELECT 1" });

        Assert.Null(info.Schema);
        Assert.Null(info.Table);
        Assert.Null(info.Name);
        Assert.Null(info.NewName);
        Assert.Null(info.ColumnType);
        Assert.Null(info.IsNullable);
        Assert.Null(info.OldColumn);
    }

    [Fact]
    public void From_PropertyNameIsCaseSensitive_LowercaseTableIsIgnored()
    {
        var info = MigrationOperationInfo.From(new LowercaseTableOperation { table = "Orders", Name = "Code" });

        Assert.Null(info.Table);
        Assert.Equal("Code", info.Name);
    }

    [Fact]
    public void From_AddColumnWithDefaultValue_SetsHasDefault()
    {
        var info = MigrationOperationInfo.From(new AddColumnOperation
        {
            Schema = "dbo",
            Table = "Orders",
            Name = "Priority",
            ColumnType = "int",
            IsNullable = false,
            DefaultValue = 0,
        });

        Assert.Equal("dbo", info.Schema);
        Assert.Equal("int", info.ColumnType);
        Assert.False(info.IsNullable);
        Assert.True(info.HasDefault);
    }

    [Fact]
    public void From_AddColumnWithDefaultValueSql_SetsHasDefault()
    {
        var info = MigrationOperationInfo.From(new AddColumnOperation
        {
            Table = "Orders",
            Name = "CreatedAt",
            DefaultValueSql = "GETUTCDATE()",
        });

        Assert.True(info.HasDefault);
        Assert.False(info.IsNullable);
    }

    [Fact]
    public void From_AddColumnWithoutAnyDefault_HasDefaultIsFalse()
    {
        var info = MigrationOperationInfo.From(new AddColumnOperation { Table = "Orders", Name = "Note" });

        Assert.False(info.HasDefault);
    }

    [Fact]
    public void From_AlterColumn_BuildsOldColumn()
    {
        var operation = new AlterColumnOperation
        {
            Table = "Orders",
            Name = "Code",
            ColumnType = "nvarchar(50)",
            OldColumn = new AddColumnOperation { Table = "Orders", Name = "Code", ColumnType = "nvarchar(100)" },
        };

        var info = MigrationOperationInfo.From(operation);

        Assert.Equal("AlterColumn", info.Kind);
        Assert.NotNull(info.OldColumn);
        Assert.Equal("nvarchar(100)", info.OldColumn!.ColumnType);
        Assert.Equal("AddColumn", info.OldColumn.Kind);
    }

    [Fact]
    public void From_NonAlterOperation_OldColumnIsNull()
    {
        var info = MigrationOperationInfo.From(new AddColumnOperation { Table = "Orders", Name = "Note" });

        Assert.Null(info.OldColumn);
    }

    private sealed class FacetColumnOperation
    {
        public string? Table { get; set; }
        public string? Name { get; set; }
        public int? MaxLength { get; set; }
        public int? Precision { get; set; }
        public int? Scale { get; set; }
    }

    [Fact]
    public void From_ReadsMaxLengthPrecisionScale()
    {
        var info = MigrationOperationInfo.From(new FacetColumnOperation { Table = "Orders", Name = "Code", MaxLength = 50, Precision = 18, Scale = 2 });

        Assert.Equal(50, info.MaxLength);
        Assert.Equal(18, info.Precision);
        Assert.Equal(2, info.Scale);
    }

    [Fact]
    public void From_RawSql_ReadsSql()
    {
        var info = MigrationOperationInfo.From(new SqlOperation { Sql = "EXEC sp_rename 'a', 'b'" });

        Assert.Equal("Sql", info.Kind);
        Assert.Equal("EXEC sp_rename 'a', 'b'", info.Sql);
    }

    [Fact]
    public void From_RenameTable_ReadsNewName()
    {
        var info = MigrationOperationInfo.From(new RenameTableOperation { Name = "Old", NewName = "New" });

        Assert.Equal("Old", info.Name);
        Assert.Equal("New", info.NewName);
    }

    [Fact]
    public void Describe_DropColumnWithSchema_JoinsSchemaTableAndName()
    {
        var info = MigrationOperationInfo.From(new DropColumnOperation { Schema = "dbo", Table = "Orders", Name = "LegacyStatus" });

        Assert.Equal("DropColumn dbo.Orders.LegacyStatus", info.Describe());
    }

    [Fact]
    public void Describe_Column_JoinsSchemaTableAndName()
    {
        var info = MigrationOperationInfo.From(new AddColumnOperation { Schema = "sales", Table = "Orders", Name = "Note" });

        Assert.Equal("AddColumn sales.Orders.Note", info.Describe());
    }

    [Fact]
    public void Describe_Column_OmitsMissingSchema()
    {
        var info = MigrationOperationInfo.From(new DropColumnOperation { Table = "Orders", Name = "LegacyStatus" });

        Assert.Equal("DropColumn Orders.LegacyStatus", info.Describe());
    }

    [Fact]
    public void Describe_TableKind_UsesNameWhenTableMissing()
    {
        var info = MigrationOperationInfo.From(new DropTableOperation { Schema = "dbo", Name = "Audit" });

        Assert.Equal("DropTable dbo.Audit", info.Describe());
    }

    [Fact]
    public void Describe_TableKind_NoSchema_ReturnsKindAndName()
    {
        var info = MigrationOperationInfo.From(new DropTableOperation { Name = "Customers" });

        Assert.Equal("DropTable Customers", info.Describe());
    }

    [Fact]
    public void Describe_TableKind_PrefersTableWhenPresent()
    {
        var info = MigrationOperationInfo.From(new DropTableOperation { Table = "Orders", Name = "Orders_Backup" });

        Assert.Equal("DropTable Orders", info.Describe());
    }

    [Fact]
    public void Describe_NoTarget_ReturnsKindOnly()
    {
        var info = MigrationOperationInfo.From(new SqlOperation { Sql = "SELECT 1" });

        Assert.Equal("Sql", info.Describe());
    }
}
