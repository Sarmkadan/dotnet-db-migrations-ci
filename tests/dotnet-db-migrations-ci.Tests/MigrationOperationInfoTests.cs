using DotnetDbMigrationsCi;

namespace DotnetDbMigrationsCi.Tests;

public class MigrationOperationInfoTests
{
    private sealed class DropColumnOperation
    {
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
