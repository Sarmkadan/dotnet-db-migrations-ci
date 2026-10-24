using DotnetDbMigrationsCi;

namespace DotnetDbMigrationsCi.Tests;

public class DefaultRulesTests
{
    [Fact]
    public void All_IsNotEmpty()
    {
        Assert.NotEmpty(DefaultRules.All());
    }

    [Fact]
    public void All_IdsAreUnique()
    {
        var ids = DefaultRules.All().Select(rule => rule.Id).ToList();

        Assert.Equal(ids.Count, ids.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void Except_RemovesOnlyMatchingRule()
    {
        IReadOnlyList<IMigrationSafetyRule> all = DefaultRules.All();
        Assert.Contains(all, rule => rule.Id == "DropIndex");

        IReadOnlyList<IMigrationSafetyRule> filtered = DefaultRules.Except("DropIndex");

        Assert.DoesNotContain(filtered, rule => rule.Id == "DropIndex");
        Assert.Equal(all.Count - 1, filtered.Count);
        Assert.Equal(
            all.Select(rule => rule.Id).Where(id => id != "DropIndex"),
            filtered.Select(rule => rule.Id));
    }

    [Fact]
    public void Except_MatchesIdsCaseInsensitively()
    {
        IReadOnlyList<IMigrationSafetyRule> filtered = DefaultRules.Except("dropindex");

        Assert.DoesNotContain(filtered, rule => string.Equals(rule.Id, "DropIndex", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Except_UnknownId_ReturnsAllRules()
    {
        Assert.Equal(DefaultRules.Ids(), DefaultRules.Except("NoSuchRule").Select(rule => rule.Id));
    }

    [Fact]
    public void Except_NoIds_ReturnsAllRules()
    {
        Assert.Equal(DefaultRules.Ids(), DefaultRules.Except().Select(rule => rule.Id));
    }

    [Fact]
    public void Ids_CountEqualsAllCount()
    {
        Assert.Equal(DefaultRules.All().Count, DefaultRules.Ids().Count);
    }

    [Fact]
    public void Ids_MatchAllRuleIdsInOrder()
    {
        Assert.Equal(DefaultRules.All().Select(rule => rule.Id), DefaultRules.Ids());
    }
}
