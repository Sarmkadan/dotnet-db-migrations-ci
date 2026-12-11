using System.Globalization;
using DotnetDbMigrationsCi.Rules;

namespace DotnetDbMigrationsCi.Tests.Rules;

/// <summary>
/// Grid-based properties for <see cref="SqlTypeWidth.IsNarrowing"/>. The grid is deterministic, so every failure message
/// names the exact pair of types that broke the property.
/// </summary>
public class SqlTypeWidthPropertyTests
{
    // Ordered from narrowest to widest; "max" is the widest length.
    private static readonly string[] LengthArguments = ["1", "2", "50", "4000", "8000", "max"];
    private static readonly string[] LengthFamilies = ["varchar", "nvarchar", "char", "nchar", "varbinary"];
    private static readonly string[] IntegerFamilies = ["tinyint", "smallint", "int", "bigint"];

    private static readonly string[] LengthTypes = LengthFamilies
        .SelectMany(family => LengthArguments.Select(length => $"{family}({length})"))
        .ToArray();

    [Fact]
    public void IsNarrowing_SameType_IsNeverNarrowing()
    {
        foreach (string type in LengthTypes.Concat(IntegerFamilies))
        {
            Assert.False(SqlTypeWidth.IsNarrowing(type, type), $"'{type}' narrows to itself.");
        }

        foreach ((int precision, int scale) in DecimalGrid())
        {
            string type = $"decimal({precision},{scale})";
            Assert.False(SqlTypeWidth.IsNarrowing(type, type), $"'{type}' narrows to itself.");
        }
    }

    [Fact]
    public void IsNarrowing_LengthAndIntegerFamilies_IsAntiSymmetric()
    {
        string[] types = LengthTypes.Concat(IntegerFamilies).ToArray();

        foreach (string a in types)
        {
            foreach (string b in types)
            {
                bool forward = SqlTypeWidth.IsNarrowing(a, b);
                bool backward = SqlTypeWidth.IsNarrowing(b, a);

                Assert.False(forward && backward, $"'{a}' -> '{b}' and '{b}' -> '{a}' both narrow.");
            }
        }
    }

    [Fact]
    public void IsNarrowing_Lengths_IsTransitive()
    {
        int narrowingTriples = 0;

        foreach (string family in LengthFamilies)
        {
            for (int i = 0; i < LengthArguments.Length; i++)
            {
                for (int j = 0; j < LengthArguments.Length; j++)
                {
                    for (int k = 0; k < LengthArguments.Length; k++)
                    {
                        string a = $"{family}({LengthArguments[i]})";
                        string b = $"{family}({LengthArguments[j]})";
                        string c = $"{family}({LengthArguments[k]})";

                        if (SqlTypeWidth.IsNarrowing(a, b) && SqlTypeWidth.IsNarrowing(b, c))
                        {
                            narrowingTriples++;
                            Assert.True(SqlTypeWidth.IsNarrowing(a, c), $"'{a}' -> '{b}' -> '{c}' narrows, but '{a}' -> '{c}' does not.");
                        }
                    }
                }
            }
        }

        Assert.True(narrowingTriples > 0, "No narrowing chain was generated; the property was not exercised.");
    }

    [Fact]
    public void IsNarrowing_Decimal_StrictlyNarrowerInBothFacetsIsNarrowing()
    {
        // Only pairs where precision and scale both shrink are asserted: the integer-digit rule for other
        // directions is out of scope here.
        var pairs = DecimalGrid().ToArray();
        int checkedPairs = 0;

        foreach ((int pa, int sa) in pairs)
        {
            foreach ((int pb, int sb) in pairs)
            {
                if (pb < pa && sb < sa)
                {
                    checkedPairs++;
                    string a = $"decimal({pa},{sa})";
                    string b = $"decimal({pb},{sb})";

                    Assert.True(SqlTypeWidth.IsNarrowing(a, b), $"'{a}' -> '{b}' shrinks precision and scale but is not narrowing.");
                }
            }
        }

        Assert.True(checkedPairs > 0, "No decimal pair was checked.");
    }

    [Theory]
    [InlineData("varchar(+50)", "varchar(10)", false)]
    [InlineData("varchar(50)", "varchar(-1)", false)]
    [InlineData("decimal(+10,2)", "decimal(5,2)", false)]
    [InlineData("VARCHAR ( 50 )", "varchar(10)", true)]
    [InlineData("varchar(2147483648)", "varchar(10)", false)]
    [InlineData("varchar(50)", "varchar(1e2)", false)]
    public void IsNarrowing_EdgeInputs_AreJudgedAsDocumented(string oldType, string newType, bool expected)
    {
        Assert.Equal(expected, SqlTypeWidth.IsNarrowing(oldType, newType));
    }

    [Fact]
    public void IsNarrowing_TurkishCulture_LowerCasesTypeNamesInvariantly()
    {
        CultureInfo original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("tr-TR");

            Assert.True(SqlTypeWidth.IsNarrowing("VARCHAR(50)", "VARCHAR(10)"));
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    private static IEnumerable<(int Precision, int Scale)> DecimalGrid()
    {
        for (int precision = 1; precision <= 38; precision++)
        {
            for (int scale = 0; scale <= precision; scale++)
            {
                yield return (precision, scale);
            }
        }
    }
}
