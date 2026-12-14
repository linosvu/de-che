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
        registry.LoadTechTree(Path.Combine(DataDir, "tech_tree.json"), File.ReadAllText(Path.Combine(DataDir, "tech_tree.json")));
        return registry;
    }

    [Fact]
    public void ProjectDataLoadsWithoutErrors()
    {
        var registry = LoadProjectData();
        Assert.Empty(registry.Errors);
        Assert.Equal(new[] { "archer", "battering_ram", "cavalier", "champion", "crossbowman", "heavy_cavalry_archer", "knight", "light_cavalry", "long_swordsman", "man_at_arms", "mangonel", "militiaman", "monk", "paladin", "pikeman", "scout_cavalry", "skirmisher", "spearman", "trebuchet", "villager" }, registry.Units.Keys.Order());

        Assert.Equal(new[] { "archery_range", "barracks", "blacksmith", "castle", "farm", "gate", "house", "lumber_camp", "market", "mill", "mining_camp", "monastery", "palisade_wall", "siege_workshop", "stable", "stone_wall", "town_center", "university", "watch_tower", "wonder" }, registry.Buildings.Keys.Order());
        Assert.Equal(Age.Imperial, registry.Buildings["wonder"].Age);
        Assert.Equal(8000, registry.Buildings["wonder"].Cost.Wood);
        Assert.Contains(ResourceType.Relic, registry.Buildings["monastery"].DropOff);



    }

    [Fact]
    public void ContractValuesMatch()
    {
        var registry = LoadProjectData();
        Assert.Equal(12, registry.Units["spearman"].DamageBonus[ArmorClass.Cavalry]);
        Assert.Equal(10, registry.Units["villager"].CarryCapacity);
        Assert.Equal(ArmorClass.Cavalry, registry.Units["scout_cavalry"].ArmorClass);
        Assert.Equal(2, registry.Units["scout_cavalry"].DamageBonusVsUnitType["villager"]);
        Assert.Equal(2.4f, registry.Units["scout_cavalry"].Speed); // AoE 1,2 ô/s × 2 wu
        Assert.Equal(80, registry.Units["scout_cavalry"].Cost.Food);
        Assert.Equal(10f, registry.Units["crossbowman"].AttackRange); // AoE 5 ô
        Assert.Equal(27f, registry.Units["crossbowman"].TrainTime);
        Assert.Equal(Age.Feudal, registry.Buildings["archery_range"].Age);
        Assert.Equal(Age.Feudal, registry.Buildings["stable"].Age);
        Assert.Equal(175, registry.Buildings["stable"].Cost.Wood);
        Assert.Equal(Age.Feudal, registry.Buildings["watch_tower"].Age);
        Assert.Equal(500, registry.Buildings["watch_tower"].MaxHp);
        Assert.Equal(3, registry.Buildings["watch_tower"].Armor);
        Assert.Equal(125, registry.Buildings["watch_tower"].Cost.Stone);
        Assert.Equal(new BuildingAttack(25, 16f, 2f), registry.Buildings["watch_tower"].Attack);

        Assert.Contains("scout_cavalry", registry.Buildings["stable"].Trains);
        Assert.Contains("knight", registry.Buildings["stable"].Trains);
        Assert.Equal(Age.Castle, registry.Units["knight"].Age);
        Assert.Equal(100, registry.Units["knight"].MaxHp);
        Assert.Equal(10, registry.Units["knight"].Damage);
        Assert.Equal(3, registry.Units["knight"].Armor);
        Assert.Equal(60, registry.Units["knight"].Cost.Food);
        Assert.Equal(75, registry.Units["knight"].Cost.Gold);
        Assert.Equal(Age.Castle, registry.Units["long_swordsman"].Age);
        Assert.Equal(9, registry.Units["long_swordsman"].Damage);
        Assert.Equal(Age.Castle, registry.Units["heavy_cavalry_archer"].Age);
        Assert.Equal(ArmorClass.Cavalry, registry.Units["heavy_cavalry_archer"].ArmorClass);
        Assert.Equal(8f, registry.Units["heavy_cavalry_archer"].AttackRange);
        Assert.Equal(70, registry.Units["heavy_cavalry_archer"].Cost.Food);
        Assert.Equal(80, registry.Units["heavy_cavalry_archer"].Cost.Gold);
        Assert.Equal(Age.Castle, registry.Units["battering_ram"].Age);
        Assert.Equal(ArmorClass.Siege, registry.Units["battering_ram"].ArmorClass);
        Assert.Equal(38, registry.Units["battering_ram"].DamageBonus[ArmorClass.Building]);
        Assert.Equal(160, registry.Units["battering_ram"].Cost.Wood);
        Assert.Equal(Age.Castle, registry.Buildings["siege_workshop"].Age);
        Assert.Equal(200, registry.Buildings["siege_workshop"].Cost.Wood);
        Assert.Contains("battering_ram", registry.Buildings["siege_workshop"].Trains);
        Assert.Contains("mangonel", registry.Buildings["siege_workshop"].Trains);
        Assert.Contains("trebuchet", registry.Buildings["castle"].Trains);
        Assert.Contains("monk", registry.Buildings["monastery"].Trains);
        Assert.Contains("skirmisher", registry.Buildings["archery_range"].Trains);
        Assert.Equal(Age.Imperial, registry.Units["champion"].Age);
        Assert.Equal(80, registry.Units["champion"].MaxHp);
        Assert.Equal(13, registry.Units["champion"].Damage);
        Assert.Equal(3, registry.Units["champion"].Armor);
        Assert.Equal(Age.Imperial, registry.Units["paladin"].Age);
        Assert.Equal(160, registry.Units["paladin"].MaxHp);
        Assert.Equal(14, registry.Units["paladin"].Damage);
        Assert.Equal(5, registry.Units["paladin"].Armor);
        Assert.Equal(2.7f, registry.Units["paladin"].Speed);
        Assert.Equal(95, registry.Units["paladin"].Cost.Gold);
        Assert.Equal(Age.Imperial, registry.Units["trebuchet"].Age);
        Assert.Equal(ArmorClass.Siege, registry.Units["trebuchet"].ArmorClass);
        Assert.Equal(32f, registry.Units["trebuchet"].AttackRange);
        Assert.Equal(5f, registry.Units["trebuchet"].DeployTime);
        Assert.Equal(198, registry.Units["trebuchet"].DamageBonus[ArmorClass.Building]);
        Assert.Equal(200, registry.Units["trebuchet"].Cost.Wood);
        Assert.Equal(200, registry.Units["trebuchet"].Cost.Gold);
        Assert.Contains("champion", registry.Buildings["barracks"].Trains);
        Assert.Contains("paladin", registry.Buildings["stable"].Trains);
        Assert.Equal(Age.Castle, registry.Buildings["castle"].Age);

        Assert.Equal(4800, registry.Buildings["castle"].MaxHp);
        Assert.Equal(6, registry.Buildings["castle"].Armor);
        Assert.Equal(650, registry.Buildings["castle"].Cost.Stone);
        Assert.Equal(20, registry.Buildings["castle"].PopulationCap);
        Assert.Equal(new BuildingAttack(11, 16f, 2f), registry.Buildings["castle"].Attack);
        Assert.Equal(8f, registry.Buildings["castle"].FootprintX); // AoE 4×4 ô
        Assert.Equal(Age.Castle, registry.Buildings["monastery"].Age);
        Assert.Equal(175, registry.Buildings["monastery"].Cost.Wood);
        Assert.Equal(900, registry.Buildings["monastery"].MaxHp);
        Assert.Equal(Age.Castle, registry.Buildings["university"].Age);
        Assert.Equal(200, registry.Buildings["university"].Cost.Wood);
        Assert.Equal(1200, registry.Buildings["university"].MaxHp);
        Assert.Contains("heavy_cavalry_archer", registry.Buildings["archery_range"].Trains);
        Assert.Equal(new[] { "cavalier", "heavy_cavalry_archer", "knight", "light_cavalry", "paladin", "scout_cavalry" },
            registry.Units.Values.Where(u => u.ArmorClass == ArmorClass.Cavalry).Select(u => u.UnitType).Order());
        Assert.Equal(new[] { "battering_ram", "mangonel", "trebuchet" },
            registry.Units.Values.Where(u => u.ArmorClass == ArmorClass.Siege).Select(u => u.UnitType).Order());

        Assert.All(registry.Units.Values.Where(u => u.ArmorClass != ArmorClass.Cavalry && u.ArmorClass != ArmorClass.Siege),
            u => Assert.Equal(ArmorClass.Infantry, u.ArmorClass));
        Assert.Equal(10, registry.Buildings["town_center"].PopulationCap);
        Assert.Equal(new BuildingAttack(5, 12f, 2f), registry.Buildings["town_center"].Attack);
        Assert.Null(registry.Buildings["house"].Attack);
        Assert.Null(registry.Buildings["barracks"].Attack);
        Assert.Equal(5, registry.Buildings["house"].PopulationCap);
        Assert.Equal(0, registry.Buildings["barracks"].PopulationCap);
        Assert.Equal(1, registry.Buildings["farm"].FoodPerTick);
        Assert.Equal(250, registry.Buildings["farm"].FoodCapacity);
        Assert.Equal(35, registry.Buildings["farm"].Cost.Wood);
        Assert.Equal(35f, registry.Buildings["lumber_camp"].BuildTime);
        Assert.Equal(4f, registry.Buildings["lumber_camp"].FootprintX);
        Assert.Equal(35f, registry.Buildings["mining_camp"].BuildTime);
        Assert.Equal(4f, registry.Buildings["mining_camp"].FootprintX);
        Assert.Equal(8f, registry.Units["villager"].LineOfSight);
        Assert.Equal(8f, registry.Units["militiaman"].LineOfSight);
        Assert.Equal(12f, registry.Units["archer"].LineOfSight);
        Assert.Equal(8f, registry.Units["knight"].LineOfSight);
        Assert.Equal(6f, registry.Buildings["farm"].FootprintX); // AoE 3×3 ô
        Assert.Equal(2f, registry.Buildings["palisade_wall"].FootprintX);
        Assert.Equal(8f, registry.Buildings["gate"].FootprintX);
        Assert.Equal(2f, registry.Buildings["gate"].FootprintZ);
        Assert.Empty(registry.Buildings["farm"].DropOff);
        Assert.Equal(0, registry.Buildings["town_center"].FoodPerTick);
        Assert.Equal(new[] { "bodkin_arrow", "chain_mail", "champion", "crop_rotation", "crossbow", "fletching", "fortified_wall", "gold_mining", "hand_cart", "heavy_plow", "knight_upgrade", "light_cavalry", "long_sword", "lumber_upgrade", "man_at_arms", "mining_upgrade", "paladin", "pikeman", "scale_mail", "siege_engineers", "tower_shield", "unique_tech", "wheelbarrow" }, registry.Researches.Keys.Order());
        Assert.Equal(1, registry.Researches["tower_shield"].Effects[0].ArmorVsRangedAdd);
        Assert.Contains("tower_shield", registry.Buildings["blacksmith"].Researches);
        Assert.Equal(Age.Bronze, registry.Buildings["mill"].Age);
        Assert.Equal(100, registry.Buildings["mill"].Cost.Wood);
        Assert.Contains(ResourceType.Food, registry.Buildings["mill"].DropOff);
        Assert.Contains("crop_rotation", registry.Buildings["mill"].Researches);
        Assert.Equal(1.1f, registry.Researches["crop_rotation"].Effects[0].Multiplier);
        Assert.Equal("farm", registry.Researches["crop_rotation"].Effects[0].Resource);
        Assert.Equal("crop_rotation", registry.Researches["heavy_plow"].Prerequisites[0]);
        Assert.Equal(1.15f, registry.Researches["heavy_plow"].Effects[0].Multiplier);

        Assert.Equal("replace_unit", registry.Researches["light_cavalry"].Effects[0].Op);
        Assert.Equal("scout_cavalry", registry.Researches["light_cavalry"].Effects[0].UnitType);
        Assert.Equal("light_cavalry", registry.Researches["light_cavalry"].Effects[0].ReplaceWith);
        Assert.Equal("replace_unit", registry.Researches["knight_upgrade"].Effects[0].Op);
        Assert.Equal("knight", registry.Researches["knight_upgrade"].Effects[0].UnitType);
        Assert.Equal("cavalier", registry.Researches["knight_upgrade"].Effects[0].ReplaceWith);
        Assert.Equal("cavalier", registry.Researches["paladin"].Effects[0].UnitType);
        Assert.Equal("knight_upgrade", registry.Researches["paladin"].Prerequisites[0]);
        Assert.Equal("spearman", registry.Researches["pikeman"].Effects[0].UnitType);
        Assert.Equal("pikeman", registry.Researches["pikeman"].Effects[0].ReplaceWith);
        Assert.Contains("unique_tech", registry.Buildings["castle"].Researches);
        Assert.Equal(Age.Imperial, registry.Researches["fortified_wall"].Age);
        Assert.Equal(2f, registry.Researches["fortified_wall"].Effects[0].HpMultiplier);
        Assert.Equal("watch_tower", registry.Researches["fortified_wall"].Effects[0].BuildingType);
        Assert.Contains("light_cavalry", registry.Buildings["stable"].Researches);
        Assert.Contains("fortified_wall", registry.Buildings["university"].Researches);

        Assert.Equal(Age.Feudal, registry.Buildings["market"].Age);
        Assert.Equal(150, registry.Buildings["market"].Cost.Wood);
        Assert.Equal(1200, registry.Buildings["market"].MaxHp);
        Assert.Equal(6f, registry.Buildings["market"].FootprintX);

        Assert.Equal(Age.Feudal, registry.Buildings["blacksmith"].Age);
        Assert.Equal(150, registry.Buildings["blacksmith"].Cost.Wood);
        Assert.Equal(1500, registry.Buildings["blacksmith"].MaxHp);
        Assert.Contains("fletching", registry.Buildings["blacksmith"].Researches);
        Assert.Equal(Age.Feudal, registry.Researches["fletching"].Age);
        Assert.Equal(1, registry.Researches["fletching"].Effects[0].DamageAdd);
        Assert.Equal(1f, registry.Researches["fletching"].Effects[0].RangeAdd);
        Assert.Equal(Age.Feudal, registry.Researches["scale_mail"].Age);
        Assert.Equal(1, registry.Researches["scale_mail"].Effects[0].ArmorAdd);
        Assert.Equal("fletching", registry.Researches["bodkin_arrow"].Prerequisites[0]);
        Assert.Equal("scale_mail", registry.Researches["chain_mail"].Prerequisites[0]);

        Assert.Equal(Age.Castle, registry.Researches["hand_cart"].Age);
        Assert.Equal("wheelbarrow", registry.Researches["hand_cart"].Prerequisites[0]);
        Assert.Equal(1.15f, registry.Researches["hand_cart"].Effects[0].SpeedMultiplier);
        Assert.Equal(1.5f, registry.Researches["hand_cart"].Effects[0].CarryMultiplier);
        Assert.Equal(300, registry.Researches["hand_cart"].Cost.Food);
        Assert.Equal(200, registry.Researches["hand_cart"].Cost.Wood);
        Assert.Equal(Age.Castle, registry.Researches["siege_engineers"].Age);
        Assert.Equal("university", registry.Researches["siege_engineers"].Building);
        Assert.Equal(1.2f, registry.Researches["siege_engineers"].Effects[0].DamageMultiplier);
        Assert.Equal(0.5f, registry.Researches["siege_engineers"].Effects[0].SpeedAdd); // +0,25 ô/s ở thang 2 wu/ô
        Assert.Contains("siege_engineers", registry.Buildings["university"].Researches);


        Assert.Equal(75f, registry.Researches["wheelbarrow"].Time);
        Assert.Equal(1.25f, registry.Researches["wheelbarrow"].Effects[0].CarryMultiplier);
        Assert.Equal("gold_mining", registry.Researches["mining_upgrade"].Prerequisites[0]);
        Assert.Equal("man_at_arms", registry.Researches["man_at_arms"].Effects[0].ReplaceWith);
        Assert.Equal("archer", registry.Researches["crossbow"].Effects[0].UnitType);
        Assert.Equal("crossbowman", registry.Researches["crossbow"].Effects[0].ReplaceWith);
        Assert.Equal(125, registry.Researches["crossbow"].Cost.Food);
        Assert.Equal(75, registry.Researches["crossbow"].Cost.Gold);
        Assert.Equal(Age.Castle, registry.Researches["long_sword"].Age);
        Assert.Equal("man_at_arms", registry.Researches["long_sword"].Prerequisites[0]);
        Assert.Equal("long_swordsman", registry.Researches["long_sword"].Effects[0].ReplaceWith);
        Assert.Equal(150, registry.Researches["long_sword"].Cost.Food);
        Assert.Equal(65, registry.Researches["long_sword"].Cost.Gold);
        Assert.Equal(Age.Imperial, registry.Researches["champion"].Age);
        Assert.Equal("long_sword", registry.Researches["champion"].Prerequisites[0]);
        Assert.Equal("champion", registry.Researches["champion"].Effects[0].ReplaceWith);
        Assert.Equal(200, registry.Researches["champion"].Cost.Food);
        Assert.Equal(100, registry.Researches["champion"].Cost.Gold);
        Assert.Equal(Age.Imperial, registry.Researches["paladin"].Age);
        Assert.Equal("stable", registry.Researches["paladin"].Building);
        Assert.Equal("paladin", registry.Researches["paladin"].Effects[0].ReplaceWith);
        Assert.Equal(250, registry.Researches["paladin"].Cost.Food);
        Assert.Equal(200, registry.Researches["paladin"].Cost.Gold);
    }


    [Fact]
    public void UnitSpeedDefaultsWhenOmittedAndKeepsJsonWhenPresent()
    {
        var registry = LoadProjectData();
        Assert.Equal(1.6f, registry.Units["villager"].Speed);
        Assert.Equal(2.4f, registry.Units["scout_cavalry"].Speed);
        Assert.Equal(2.7f, registry.Units["knight"].Speed);
        Assert.Equal(1.0f, registry.Units["battering_ram"].Speed);
        Assert.All(registry.Units.Values, u => Assert.True(u.Speed > 0f));

        registry.LoadUnit("walker.json", """
        {
          "unit_type": "walker", "display_name": "Walker", "age": "bronze", "armor_class": "infantry",
          "max_hp": 10, "damage": 1, "armor": 0, "attack_range": 1.0, "cooldown": 2.0,
          "damage_bonus": {}, "cost": {}, "train_time": 1, "population": 1, "carry_capacity": 0,
          "can_attack": true, "is_gatherer": false, "collision_radius": 0.4,
          "collision_height": 1.75, "icon": "i", "glb_paths": {}, "scene_path": "s", "animations": {}
        }
        """);
        Assert.DoesNotContain(registry.Errors, e => e.StartsWith("walker.json"));
        Assert.Equal(DataRegistry.DefaultSpeed, registry.Units["walker"].Speed);
        Assert.Equal(DataRegistry.DefaultSpeed, registry.CreateUnitState("walker", 1, SimVec3.Zero).Speed);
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
        Assert.Equal(8.0f, unit.AttackRange);
        Assert.Equal(2, unit.PlayerId);
    }
}
