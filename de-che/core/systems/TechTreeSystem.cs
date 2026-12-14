using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Models;
using DeChe.Core.Simulation;

namespace DeChe.Core.Systems;

// Lên đời tốn tài nguyên lúc bắt đầu và chạy đúng số tick. Đơn vị và nhà của thời sau bị khóa cho tới khi xong.
public static class TechTreeSystem
{
    public const float AdvanceSeconds = 60f;
    public const float HardTimeScale = 0.8f;

    public static Age Current(WorldSimulation world, int playerId) =>
        world.TechTrees.TryGetValue(playerId, out var tree) ? tree.CurrentAge : Age.Bronze;

    public static ResourceCost Cost(Age current) => current switch
    {
        Age.Bronze => new(Food: 500),
        Age.Feudal => new(Food: 800, Gold: 200),
        Age.Castle => new(Food: 1000, Gold: 800),
        _ => new(),
    };

    public static int AdvanceTicks(WorldSimulation world, int playerId)
    {
        float seconds = world.DifficultyOf(playerId) == AiDifficulty.Hard
            ? AdvanceSeconds * HardTimeScale
            : AdvanceSeconds;
        return (int)MathF.Round(seconds / WorldSimulation.TickSeconds);
    }

    public static bool CanAdvanceAge(
        Age current, Stockpile stockpile, IEnumerable<BuildingState> buildings, DataRegistry data, int playerId, out string? reason)
    {
        string block = BlockCode(current, stockpile, buildings, data, playerId);
        if (block == "")
        {
            reason = null;
            return true;
        }
        if (block is "food" or "wood" or "gold" or "stone")
        {
            ResourceSystem.TrySpend(stockpile, Cost(current), out _, out reason);
            return false;
        }
        reason = block switch
        {
            "feudal_buildings" => "Cần 2 công trình Phong Kiến đã xây xong: trường bắn, chuồng ngựa, lò rèn, tháp canh",

            "castle_buildings" => "Cần 3 công trình Lâu Đài đã xây xong: xưởng công thành, lâu đài, tu viện, đại học",
            "final" => "Đã ở thời đại cuối",
            _ => "Cần nhà chính đã xây xong",
        };
        return false;
    }

    public static bool TryBegin(WorldSimulation world, int playerId, out string? error)
    {
        var tree = Ensure(world, playerId);
        if (tree.IsAdvancingAge)
        {
            error = "Đang lên đời";
            return false;
        }
        var pile = Stock(world, playerId);
        if (!CanAdvanceAge(tree.CurrentAge, pile, world.Buildings.Values, world.Data, playerId, out error))
            return false;
        if (!ResourceSystem.TrySpend(pile, Cost(tree.CurrentAge), out var paid, out error))
            return false;
        world.Stockpiles[playerId] = paid;
        world.TechTrees[playerId] = tree with { IsAdvancingAge = true, AgeAdvanceProgress = 0f };
        return true;
    }

    // Chỉ tiến những người đã bắt đầu ở tick trước. Lệnh bắt đầu trong tick này đứng ở mốc 0.
    public static void Advance(WorldSimulation world, List<AlertEvent> alerts, ISet<int> changedBuildings, ISet<int> changedUnits)
    {
        AdvanceResearch(world, alerts, changedBuildings, changedUnits);
        foreach (int playerId in Players(world))
        {
            var tree = Ensure(world, playerId);
            if (!tree.IsAdvancingAge || tree.CurrentAge == Age.Imperial)
                continue;
            int needed = Math.Max(1, AdvanceTicks(world, playerId));
            int done = Math.Clamp((int)MathF.Round(tree.AgeAdvanceProgress * needed), 0, needed) + 1;
            if (done >= needed)
            {
                var next = tree.CurrentAge + 1;
                world.TechTrees[playerId] = tree with { CurrentAge = next, IsAdvancingAge = false, AgeAdvanceProgress = 0f };
                alerts.Add(new AlertEvent { Type = AlertEventType.AgeAdvanceComplete, Message = "Đã lên " + Name(next) });
                continue;
            }
            world.TechTrees[playerId] = tree with { AgeAdvanceProgress = done / (float)needed };
        }
    }

    public static List<PlayerAgeUpdate> Publish(WorldSimulation world)
    {
        var updates = new List<PlayerAgeUpdate>();
        foreach (int playerId in Players(world))
            updates.Add(Describe(world, playerId, Ensure(world, playerId)));
        return updates;
    }

    public static bool CanResearch(WorldSimulation world, int playerId, int buildingId, string researchId, out string? reason)
    {
        reason = null;
        if (!world.Buildings.TryGetValue(buildingId, out var building) || building.PlayerId != playerId)
        {
            reason = "Không thể nghiên cứu tại công trình này";
            return false;
        }
        if (building.Status != BuildingStatus.Complete)
        {
            reason = "Công trình chưa hoàn thành";
            return false;
        }
        if (!world.Data.TryGetResearch(researchId, out var def) || def.Building != building.BuildingType)
        {
            reason = world.Data.TryGetResearch(researchId, out _)
                ? "Công trình không nghiên cứu mục này"
                : "Không có nghiên cứu này";
            return false;
        }
        var tree = world.TechTrees.TryGetValue(playerId, out var found) ? found : new TechTreeState { PlayerId = playerId };
        if (def.Age > tree.CurrentAge)
        {
            reason = "Chưa tới thời đại này";
            return false;
        }
        if (tree.CompletedResearch.Contains(researchId)
            || world.Buildings.Values.Any(b => b.PlayerId == playerId && b.ActiveResearchId == researchId))
        {
            reason = tree.CompletedResearch.Contains(researchId) ? "Đã nghiên cứu rồi" : "Đang nghiên cứu";
            return false;
        }
        if (building.ActiveResearchId != "")
        {
            reason = "Đang nghiên cứu";
            return false;
        }
        var missing = def.Prerequisites
            .Where(id => !tree.CompletedResearch.Contains(id))
            .Select(id => world.Data.TryGetResearch(id, out var prior) ? prior.DisplayName : id)
            .ToArray();
        var pile = Stock(world, playerId);
        bool paid = ResourceSystem.TrySpend(pile, def.Cost, out _, out var shortage);
        if (missing.Length > 0 || !paid)
        {
            reason = missing.Length == 0
                ? shortage
                : paid
                    ? "Cần hoàn thành: " + string.Join(", ", missing)
                    : "Cần hoàn thành: " + string.Join(", ", missing) + ". " + shortage;
            return false;
        }
        reason = null;
        return true;
    }

    public static bool TryBegin(WorldSimulation world, ResearchCommand command, ISet<int> changedBuildings, ISet<int> changedStockpiles, out string? error)
    {
        if (!CanResearch(world, command.PlayerId, command.BuildingId, command.ResearchId, out error))
            return false;
        var def = world.Data.Researches[command.ResearchId];
        var pile = Stock(world, command.PlayerId);
        if (!ResourceSystem.TrySpend(pile, def.Cost, out var paid, out error))
            return false;
        int total = Math.Max(1, (int)MathF.Round(def.Time / WorldSimulation.TickSeconds));
        var building = world.Buildings[command.BuildingId];
        world.Stockpiles[command.PlayerId] = paid;
        world.Buildings[command.BuildingId] = building with
        {
            ActiveResearchId = def.Id,
            ResearchTicksLeft = total,
            ResearchTicksTotal = total,
            ResearchPaid = def.Cost,
        };
        changedBuildings.Add(command.BuildingId);
        changedStockpiles.Add(command.PlayerId);
        return true;
    }

    public static bool TryCancel(WorldSimulation world, int playerId, int buildingId, ISet<int> changedBuildings, ISet<int> changedStockpiles, out string? error)
    {
        error = null;
        if (!world.Buildings.TryGetValue(buildingId, out var building) || building.PlayerId != playerId)
        {
            error = "Không thể hủy tại công trình này";
            return false;
        }
        if (building.ActiveResearchId == "")
        {
            error = "Không có nghiên cứu để hủy";
            return false;
        }
        world.Stockpiles[playerId] = Refund(Stock(world, playerId), building.ResearchPaid);
        world.Buildings[buildingId] = building with
        {
            ActiveResearchId = "",
            ResearchTicksLeft = 0,
            ResearchTicksTotal = 0,
            ResearchPaid = new ResourceCost(),
        };
        changedBuildings.Add(buildingId);
        changedStockpiles.Add(playerId);
        return true;
    }

    public static IEnumerable<ResearchDefinition> Offers(WorldSimulation world, int playerId, string buildingType)
    {
        var tree = world.TechTrees.TryGetValue(playerId, out var found) ? found : null;
        var age = tree?.CurrentAge ?? Age.Bronze;
        foreach (var def in world.Data.Researches.Values)
        {
            if (def.Building != buildingType || def.Age > age)
                continue;
            if (tree is not null && (tree.CompletedResearch.Contains(def.Id) || def.Prerequisites.Any(id => !tree.CompletedResearch.Contains(id))))
                continue;
            if (tree is null && def.Prerequisites.Length > 0)
                continue;
            yield return def;
        }
    }

    public static float CarryScale(DataRegistry data, TechTreeState tree, string unitType) =>
        Product(data, tree, effect => effect.Op == "unit_stat" && effect.UnitType == unitType ? effect.CarryMultiplier : 1f);

    public static float GatherScale(DataRegistry data, TechTreeState tree, ResourceType type) =>
        Product(data, tree, effect => effect.Op == "gather" && string.Equals(effect.Resource, type.ToString(), StringComparison.OrdinalIgnoreCase)
            ? effect.Multiplier : 1f);

    // Chỉ ruộng (`resource: farm`), không áp vào hươu/berry.
    public static float FarmGatherScale(DataRegistry data, TechTreeState tree) =>
        Product(data, tree, effect => effect.Op == "gather" && string.Equals(effect.Resource, "farm", StringComparison.OrdinalIgnoreCase)
            ? effect.Multiplier : 1f);


    public static float SpeedScale(DataRegistry data, TechTreeState tree, string unitType) =>
        Product(data, tree, effect => effect.Op == "unit_stat" && effect.UnitType == unitType ? effect.SpeedMultiplier : 1f);

    public static float DamageScale(DataRegistry data, TechTreeState tree, string unitType) =>
        Product(data, tree, effect => effect.Op == "unit_stat" && effect.UnitType == unitType ? effect.DamageMultiplier : 1f);

    public static float SpeedBonus(DataRegistry data, TechTreeState tree, string unitType)
    {
        float add = 0f;
        foreach (var def in Completed(data, tree))
            foreach (var effect in def.Effects)
                if (effect.Op == "unit_stat" && effect.UnitType == unitType)
                    add += effect.SpeedAdd;
        return add;
    }

    public static string ResolveUnit(DataRegistry data, TechTreeState? tree, string unitType)
    {
        if (tree is null)
            return unitType;
        string current = unitType;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        while (seen.Add(current))
        {
        string? next = null;
        foreach (var def in Completed(data, tree))
        {
            foreach (var effect in def.Effects)
                if (effect.Op == "replace_unit" && effect.UnitType == current && effect.ReplaceWith != "")
                    next = effect.ReplaceWith;
        }
            if (next is null || next == current)
                break;
            current = next;
        }
        return current;
    }

    public static UnitState PrepareSpawn(WorldSimulation world, UnitState unit)
    {
        if (!world.TechTrees.TryGetValue(unit.PlayerId, out var tree))
            return unit;
        string resolved = ResolveUnit(world.Data, tree, unit.UnitType);
        if (resolved != unit.UnitType && world.Data.TryGetUnit(resolved, out var def))
            unit = CopyCombat(unit, def, fresh: true);
        return BoostFromTree(world.Data, tree, unit);
    }

    public static string Name(Age age) => age switch
    {
        Age.Feudal => "Phong Kiến",
        Age.Castle => "Lâu Đài",
        Age.Imperial => "Đế Chế",
        _ => "Thời Đồng",
    };

    private static PlayerAgeUpdate Describe(WorldSimulation world, int playerId, TechTreeState tree)
    {
        var pile = Stock(world, playerId);
        var cost = tree.CurrentAge == Age.Imperial ? new ResourceCost() : Cost(tree.CurrentAge);
        string block = tree.IsAdvancingAge
            ? ""
            : BlockCode(tree.CurrentAge, pile, world.Buildings.Values, world.Data, playerId);
        return new PlayerAgeUpdate
        {
            PlayerId = playerId,
            CurrentAge = tree.CurrentAge,
            NextAge = tree.CurrentAge == Age.Imperial ? -1 : (int)tree.CurrentAge + 1,
            AdvanceAvailable = block == "" && !tree.IsAdvancingAge,
            AdvanceInProgress = tree.IsAdvancingAge,
            AdvanceProgress = tree.AgeAdvanceProgress,
            FoodCost = cost.Food,
            GoldCost = cost.Gold,
            SecondsTotal = Seconds(world, playerId),
            Block = block,
        };
    }

    private static float Seconds(WorldSimulation world, int playerId) =>
        world.DifficultyOf(playerId) == AiDifficulty.Hard ? AdvanceSeconds * HardTimeScale : AdvanceSeconds;

    private static string BlockCode(
        Age current, Stockpile stockpile, IEnumerable<BuildingState> buildings, DataRegistry data, int playerId)
    {
        if (current == Age.Imperial)
            return "final";
        if (!HasBuildings(current, buildings, data, playerId))
            return current switch
            {
                Age.Bronze => "town_center",
                Age.Feudal => "feudal_buildings",
                _ => "castle_buildings",
            };
        var cost = Cost(current);
        if (stockpile.Food < cost.Food)
            return "food";
        if (stockpile.Wood < cost.Wood)
            return "wood";
        if (stockpile.Gold < cost.Gold)
            return "gold";
        if (stockpile.Stone < cost.Stone)
            return "stone";
        return "";
    }

    private static bool HasBuildings(Age current, IEnumerable<BuildingState> buildings, DataRegistry data, int playerId)
    {
        var own = buildings.Where(b => b.PlayerId == playerId && b.Status == BuildingStatus.Complete && b.CurrentHp > 0);
        return current switch
        {
            Age.Bronze => own.Any(b => b.BuildingType == "town_center"),
            Age.Feudal => own.Count(b => data.TryGetBuilding(b.BuildingType, out var def) && def.Age == Age.Feudal) >= 2,
            Age.Castle => own.Count(b => data.TryGetBuilding(b.BuildingType, out var def) && def.Age == Age.Castle) >= 3,
            _ => false,
        };
    }

    private static void AdvanceResearch(WorldSimulation world, List<AlertEvent> alerts, ISet<int> changedBuildings, ISet<int> changedUnits)
    {
        foreach (var building in world.Buildings.Values.OrderBy(b => b.BuildingId).ToList())
        {
            if (building.ActiveResearchId == "" || building.ResearchTicksLeft <= 0)
                continue;
            int left = building.ResearchTicksLeft - 1;
            if (left > 0)
            {
                world.Buildings[building.BuildingId] = building with { ResearchTicksLeft = left };
                changedBuildings.Add(building.BuildingId);
                continue;
            }
            if (!world.Data.TryGetResearch(building.ActiveResearchId, out var def))
            {
                world.Buildings[building.BuildingId] = ClearResearch(building);
                changedBuildings.Add(building.BuildingId);
                continue;
            }
            var tree = Ensure(world, building.PlayerId);
            tree.CompletedResearch.Add(def.Id);
            world.TechTrees[building.PlayerId] = tree;
            world.Buildings[building.BuildingId] = ClearResearch(building);
            changedBuildings.Add(building.BuildingId);
            Apply(world, building.PlayerId, def, changedUnits, changedBuildings);
            alerts.Add(new AlertEvent { Type = AlertEventType.ResearchComplete, Message = "Đã nghiên cứu " + def.DisplayName });
        }
    }

    public static int BuildingMaxHp(WorldSimulation world, int playerId, BuildingDefinition def)
    {
        float scale = 1f;
        if (world.TechTrees.TryGetValue(playerId, out var tree))
            scale = BuildingHpScale(world.Data, tree, def.BuildingType);
        return Math.Max(1, (int)MathF.Round(def.MaxHp * scale));
    }

    public static float BuildingHpScale(DataRegistry data, TechTreeState tree, string buildingType) =>
        Product(data, tree, effect => effect.Op == "building_stat" && effect.BuildingType == buildingType ? effect.HpMultiplier : 1f);

    private static void Apply(WorldSimulation world, int playerId, ResearchDefinition def, ISet<int> changedUnits, ISet<int> changedBuildings)
    {
        var tree = Ensure(world, playerId);
        foreach (var effect in def.Effects)
        {
            if (effect.Op == "unit_stat")
            {
                foreach (var unit in world.Units.Values.Where(u => u.PlayerId == playerId && u.UnitType == effect.UnitType && u.Behavior != UnitBehavior.Dead && u.CurrentHp > 0).ToList())
                {
                    var next = ApplyStat(unit, effect);
                    if (next != unit)
                    {
                        world.Units[next.UnitId] = next;
                        changedUnits.Add(next.UnitId);
                    }
                }
            }
            if (effect.Op == "building_stat" && effect.BuildingType != "" && effect.HpMultiplier != 1f)
            {
                foreach (var building in world.Buildings.Values.Where(b => b.PlayerId == playerId && b.BuildingType == effect.BuildingType && b.CurrentHp > 0).ToList())
                {
                    int max = Math.Max(1, (int)MathF.Round(building.MaxHp * effect.HpMultiplier));
                    int hp = Math.Max(1, (int)MathF.Round(building.CurrentHp * effect.HpMultiplier));
                    world.Buildings[building.BuildingId] = building with { MaxHp = max, CurrentHp = Math.Min(max, hp) };
                    changedBuildings.Add(building.BuildingId);
                }
            }
            if (effect.Op != "replace_unit" || effect.ReplaceWith == "" || !world.Data.TryGetUnit(effect.ReplaceWith, out var upgraded))
                continue;
            foreach (var unit in world.Units.Values.Where(u => u.PlayerId == playerId && u.UnitType == effect.UnitType && u.Behavior != UnitBehavior.Dead && u.CurrentHp > 0).ToList())
            {
                var next = BoostFromTree(world.Data, tree, CopyCombat(unit, upgraded, fresh: false));
                world.Units[unit.UnitId] = next;
                changedUnits.Add(unit.UnitId);
            }
        }
    }

    private static UnitState BoostFromTree(DataRegistry data, TechTreeState tree, UnitState unit)
    {
        int damageAdd = 0;
        int armorAdd = 0;
        int armorVsRangedAdd = 0;
        int hpAdd = 0;
        float rangeAdd = 0f;
        foreach (var def in Completed(data, tree))
            foreach (var effect in def.Effects)
            {
                if (effect.Op != "unit_stat" || effect.UnitType != unit.UnitType)
                    continue;
                damageAdd += effect.DamageAdd;
                armorAdd += effect.ArmorAdd;
                armorVsRangedAdd += effect.ArmorVsRangedAdd;
                hpAdd += effect.HpAdd;
                rangeAdd += effect.RangeAdd;
            }
        if (damageAdd != 0)
            unit = unit with { Damage = unit.Damage + damageAdd };
        if (armorAdd != 0)
            unit = unit with { Armor = unit.Armor + armorAdd };
        if (armorVsRangedAdd != 0)
            unit = unit with { ArmorVsRanged = unit.ArmorVsRanged + armorVsRangedAdd };
        if (hpAdd != 0)
        {
            int max = unit.MaxHp + hpAdd;
            unit = unit with { MaxHp = max, CurrentHp = Math.Min(max, unit.CurrentHp + hpAdd) };
        }
        if (rangeAdd != 0f)
            unit = unit with { AttackRange = unit.AttackRange + rangeAdd };
        float speed = SpeedScale(data, tree, unit.UnitType);
        float add = SpeedBonus(data, tree, unit.UnitType);
        float damage = DamageScale(data, tree, unit.UnitType);
        if (speed != 1f)
            unit = unit with { Speed = unit.Speed * speed };
        if (add != 0f)
            unit = unit with { Speed = unit.Speed + add };
        if (damage != 1f)
            unit = ScaleDamage(unit, damage);
        return unit;
    }

    private static UnitState ApplyStat(UnitState unit, ResearchEffect effect)
    {
        var next = unit;
        if (effect.DamageAdd != 0)
            next = next with { Damage = next.Damage + effect.DamageAdd };
        if (effect.ArmorAdd != 0)
            next = next with { Armor = next.Armor + effect.ArmorAdd };
        if (effect.ArmorVsRangedAdd != 0)
            next = next with { ArmorVsRanged = next.ArmorVsRanged + effect.ArmorVsRangedAdd };
        if (effect.HpAdd != 0)
        {
            int max = next.MaxHp + effect.HpAdd;
            next = next with { MaxHp = max, CurrentHp = Math.Min(max, next.CurrentHp + effect.HpAdd) };
        }
        if (effect.RangeAdd != 0f)
            next = next with { AttackRange = next.AttackRange + effect.RangeAdd };
        if (effect.SpeedMultiplier != 1f)
            next = next with { Speed = next.Speed * effect.SpeedMultiplier };
        if (effect.SpeedAdd != 0f)
            next = next with { Speed = next.Speed + effect.SpeedAdd };
        if (effect.DamageMultiplier != 1f)
            next = ScaleDamage(next, effect.DamageMultiplier);
        return next;
    }


    private static UnitState ScaleDamage(UnitState unit, float multiplier)
    {
        if (multiplier == 1f)
            return unit;
        int Scale(int value) => Math.Max(0, (int)MathF.Round(value * multiplier));
        return unit with
        {
            Damage = Scale(unit.Damage),
            DamageBonus = unit.DamageBonus.ToDictionary(pair => pair.Key, pair => Scale(pair.Value)),
            DamageBonusVsUnitType = unit.DamageBonusVsUnitType.ToDictionary(pair => pair.Key, pair => Scale(pair.Value)),
        };
    }

    private static UnitState CopyCombat(UnitState unit, UnitDefinition def, bool fresh)
    {
        int gained = Math.Max(0, def.MaxHp - unit.MaxHp);
        return unit with
        {
            UnitType = def.UnitType,
            MaxHp = def.MaxHp,
            CurrentHp = fresh ? def.MaxHp : Math.Min(def.MaxHp, unit.CurrentHp + gained),
            Damage = def.Damage,
            Armor = def.Armor,
            ArmorVsRanged = 0,
            AttackRange = def.AttackRange,
            Speed = def.Speed,
            Cooldown = def.Cooldown,
            LineOfSight = def.LineOfSight,
            DeployTime = def.DeployTime,
            AgentRadius = def.CollisionRadius,
            ArmorClass = def.ArmorClass,
            DamageBonus = new Dictionary<ArmorClass, int>(def.DamageBonus),
            DamageBonusVsUnitType = new Dictionary<string, int>(def.DamageBonusVsUnitType),
        };
    }


    private static BuildingState ClearResearch(BuildingState building) => building with
    {
        ActiveResearchId = "",
        ResearchTicksLeft = 0,
        ResearchTicksTotal = 0,
        ResearchPaid = new ResourceCost(),
    };

    private static Stockpile Refund(Stockpile pile, ResourceCost cost) => pile with
    {
        Food = ResourceSystem.AddToStockpile(pile.Food, cost.Food / 2),
        Wood = ResourceSystem.AddToStockpile(pile.Wood, cost.Wood / 2),
        Gold = ResourceSystem.AddToStockpile(pile.Gold, cost.Gold / 2),
        Stone = ResourceSystem.AddToStockpile(pile.Stone, cost.Stone / 2),
    };

    private static float Product(DataRegistry data, TechTreeState tree, Func<ResearchEffect, float> pick)
    {
        float scale = 1f;
        foreach (var def in Completed(data, tree))
        {
            foreach (var effect in def.Effects)
            {
                float value = pick(effect);
                if (value > 0f)
                    scale *= value;
            }
        }
        return scale;
    }

    private static IEnumerable<ResearchDefinition> Completed(DataRegistry data, TechTreeState tree)
    {
        foreach (string id in tree.CompletedResearch.OrderBy(item => item, StringComparer.Ordinal))
            if (data.TryGetResearch(id, out var def))
                yield return def;
    }

    private static TechTreeState Ensure(WorldSimulation world, int playerId)
    {
        if (!world.TechTrees.TryGetValue(playerId, out var tree))
        {
            tree = new TechTreeState { PlayerId = playerId };
            world.TechTrees[playerId] = tree;
        }
        return tree;
    }

    private static Stockpile Stock(WorldSimulation world, int playerId)
    {
        world.Stockpiles.TryGetValue(playerId, out var pile);
        return pile ?? new Stockpile { PlayerId = playerId };
    }

    private static IEnumerable<int> Players(WorldSimulation world) =>
        world.MatchPlayers.Concat(world.TechTrees.Keys).Distinct().OrderBy(id => id);
}
