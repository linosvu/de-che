using DeChe.Core.Data;
using Xunit;

namespace DeChe.Core.Tests;

public class ContentRosterTests
{
    private static readonly string DataDir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../data"));

    private static DataRegistry LoadProjectData()
    {
        var registry = new DataRegistry();
        foreach (var file in Directory.GetFiles(Path.Combine(DataDir, "units"), "*.json"))
            registry.LoadUnit(file, File.ReadAllText(file));
        foreach (var file in Directory.GetFiles(Path.Combine(DataDir, "buildings"), "*.json"))
            registry.LoadBuilding(file, File.ReadAllText(file));
        registry.LoadTechTree(Path.Combine(DataDir, "tech_tree.json"), File.ReadAllText(Path.Combine(DataDir, "tech_tree.json")));
        return registry;
    }

    [Fact]
    public void RegistryHasPriorityContentGaps()
    {
        var registry = LoadProjectData();
        Assert.Empty(registry.Errors);
        Assert.True(registry.Units.ContainsKey("skirmisher"));
        Assert.True(registry.Units.ContainsKey("monk"));
        Assert.True(registry.Units.ContainsKey("mangonel"));
        Assert.True(registry.Buildings.ContainsKey("palisade_wall"));
    }
}
