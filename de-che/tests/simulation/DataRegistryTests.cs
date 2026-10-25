using DeChe.Core.Data;
using DeChe.Core.Models;
using Xunit;

namespace DeChe.Core.Tests;

public class DataRegistryTests
{
    private static readonly string DataDir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../data"));

    private static DataRegistry LoadProjectData()
    {
        var registry = new DataRegistry();
        foreach (var file in Directory.GetFiles(Path.Combine(DataDir, "units"), "*.json"))
            registry.LoadUnit(file, File.ReadAllText(file));
        foreach (var file in Directory.GetFiles(Path.Combine(DataDir, "buildings"), "*.json"))
            registry.LoadBuilding(file, File.ReadAllText(file));
        return registry;
    }

    [Fact]
    public void ProjectDataLoadsWithoutErrors()
    {
        var registry = LoadProjectData();
        Assert.Empty(registry.Errors);
        Assert.Equal(new[] { "archer", "militiaman", "spearman", "villager" }, registry.Units.Keys.Order());
        Assert.Equal(new[] { "barracks", "house", "town_center" }, registry.Buildings.Keys.Order());
    }

    [Fact]
    public void ContractValuesMatch()
    {
        var registry = LoadProjectData();
        Assert.Equal(12, registry.Units["spearman"].DamageBonus[ArmorClass.Cavalry]);
        Assert.Equal(10, registry.Units["villager"].CarryCapacity);
        Assert.All(registry.Units.Values, u => Assert.Equal(ArmorClass.Infantry, u.ArmorClass));
        Assert.Equal(10, registry.Buildings["town_center"].PopulationCap);
        Assert.Equal(5, registry.Buildings["house"].PopulationCap);
        Assert.Equal(0, registry.Buildings["barracks"].PopulationCap);
    }

    [Fact]
    public void MissingFieldIsReportedNotThrown()
    {
        var registry = new DataRegistry();
        registry.LoadUnit("broken.json", """{ "unit_type": "broken" }""");
        Assert.Empty(registry.Units);
        Assert.Single(registry.Errors);
        Assert.Contains("max_hp", registry.Errors[0]);
    }

    [Fact]
    public void InvalidEnumIsReported()
    {
        var registry = LoadProjectData();
        var json = File.ReadAllText(Path.Combine(DataDir, "units", "villager.json")).Replace("\"infantry\"", "\"wizard\"");
        registry.LoadUnit("bad_enum.json", json);
        Assert.Contains(registry.Errors, e => e.Contains("wizard"));
    }

    [Fact]
    public void CreateUnitStateCopiesStats()
    {
        var registry = LoadProjectData();
        var unit = registry.CreateUnitState("archer", 2, new SimVec3(1f, 0f, 2f));
        Assert.Equal(30, unit.CurrentHp);
        Assert.Equal(6.0f, unit.AttackRange);
        Assert.Equal(2, unit.PlayerId);
    }
}
