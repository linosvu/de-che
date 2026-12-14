using System;
using System.Collections.Generic;
using System.Linq;
using DeChe.Core.Models;
using DeChe.Core.Simulation;
using Godot;
using GArray = Godot.Collections.Array;
using GDict = Godot.Collections.Dictionary;

namespace DeChe.Nodes;

// Tên property là snake_case vì GDScript đọc đúng tên C# (interface-contract mục 5).
#pragma warning disable IDE1006
public partial class SimulationDiffProxy : RefCounted
{
    public int tick { get; private set; }
    public float game_speed_multiplier { get; private set; }
    internal SimulationDiff? SourceDiff;
    private GArray? _updatedUnits;
    // Compatibility projection is materialized only for consumers that request it.
    public GArray updated_units
    {
        get
        {
            if (_updatedUnits is not null) return _updatedUnits;
            _updatedUnits = new GArray();
            if (SourceDiff is not null)
                foreach (var unit in SourceDiff.UpdatedUnits) _updatedUnits.Add(UnitToDict(unit));
            return _updatedUnits;
        }
    }
    public int[] updated_unit_ids { get; private set; } = Array.Empty<int>();
    public Vector3[] updated_positions { get; private set; } = Array.Empty<Vector3>();
    public float[] updated_facings { get; private set; } = Array.Empty<float>();
    public int[] moved_unit_ids { get; private set; } = Array.Empty<int>();
    public Vector3[] moved_positions { get; private set; } = Array.Empty<Vector3>();
    public float[] moved_facings { get; private set; } = Array.Empty<float>();
    public GArray removed_unit_ids { get; private set; } = new();
    public GArray updated_buildings { get; private set; } = new();
    public GArray removed_building_ids { get; private set; } = new();
    public GArray updated_resources { get; private set; } = new();
    public GArray removed_resource_ids { get; private set; } = new();
    public GDict updated_stockpiles { get; private set; } = new();
    public GDict updated_fog_states { get; private set; } = new();
    public GArray player_age_updates { get; private set; } = new();
    public GArray victory_hold_updates { get; private set; } = new();
    public Variant game_result { get; private set; }
    public GArray alerts { get; private set; } = new();

    public static SimulationDiffProxy FromDiff(SimulationDiff diff)
    {
        var proxy = new SimulationDiffProxy
        {
            SourceDiff = diff,
            tick = diff.Tick,
            game_speed_multiplier = diff.GameSpeedMultiplier,
            removed_unit_ids = IdArray(diff.RemovedUnitIds),
            removed_building_ids = IdArray(diff.RemovedBuildingIds),
            removed_resource_ids = IdArray(diff.RemovedResourceIds),
            game_result = diff.GameResult is { } result
                ? (Variant)new GDict { ["winner_id"] = result.WinnerPlayerId, ["duration_ticks"] = diff.Tick }
                : default(Variant),
        };

        int fullCount = diff.UpdatedUnits.Count;
        var fullIds = new int[fullCount];
        var fullPositions = new Vector3[fullCount];
        var fullFacings = new float[fullCount];
        for (int i = 0; i < fullCount; i++)
        {
            var unit = diff.UpdatedUnits[i];
            fullIds[i] = unit.UnitId;
            fullPositions[i] = ToVector3(unit.Position);
            fullFacings[i] = unit.FacingY;
        }
        proxy.updated_unit_ids = fullIds;
        proxy.updated_positions = fullPositions;
        proxy.updated_facings = fullFacings;

        int movedCount = diff.MovedUnits.Count;
        var movedIds = new int[movedCount];
        var movedPositions = new Vector3[movedCount];
        var movedFacings = new float[movedCount];
        for (int i = 0; i < movedCount; i++)
        {
            var m = diff.MovedUnits[i];
            movedIds[i] = m.UnitId;
            movedPositions[i] = ToVector3(m.Position);
            movedFacings[i] = m.FacingY;
        }
        proxy.moved_unit_ids = movedIds;
        proxy.moved_positions = movedPositions;
        proxy.moved_facings = movedFacings;
        foreach (var b in diff.UpdatedBuildings) proxy.updated_buildings.Add(BuildingToDict(b));
        foreach (var r in diff.UpdatedResources) proxy.updated_resources.Add(ResourceToDict(r));
        foreach (var s in diff.UpdatedStockpiles)
        {
            proxy.updated_stockpiles[s.PlayerId] = new GDict
            {
                ["food"] = s.Food, ["wood"] = s.Wood, ["gold"] = s.Gold, ["stone"] = s.Stone,
                ["current_population"] = s.CurrentPopulation, ["population_cap"] = s.PopulationCap,
            };
        }
        foreach (var f in diff.UpdatedFogStates) proxy.updated_fog_states[f.PlayerId] = f.PixelData;
        foreach (var a in diff.PlayerAgeUpdates)
        {
            proxy.player_age_updates.Add(new GDict
            {
                ["player_id"] = a.PlayerId, ["current_age"] = (int)a.CurrentAge, ["next_age"] = a.NextAge,
                ["advance_available"] = a.AdvanceAvailable, ["advance_in_progress"] = a.AdvanceInProgress,
                ["advance_progress"] = a.AdvanceProgress, ["food_cost"] = a.FoodCost, ["gold_cost"] = a.GoldCost,
                ["seconds_total"] = a.SecondsTotal, ["block"] = a.Block,
            });
        }
        foreach (var v in diff.VictoryHoldUpdates)
        {
            proxy.victory_hold_updates.Add(new GDict
            {
                ["player_id"] = v.PlayerId,
                ["mode"] = Snake(v.Mode),
                ["active"] = v.Active,
                ["hold_seconds"] = v.HoldSeconds,
                ["duration_seconds"] = v.DurationSeconds,
                ["held_relics"] = v.HeldRelics,
                ["relic_need"] = v.RelicNeed,
            });
        }
        foreach (var a in diff.Alerts)
        {
            proxy.alerts.Add(new GDict
            {
                ["type"] = Snake(a.Type), ["world_position"] = ToVector3(a.WorldPosition),
                ["resource_type"] = a.ResourceType is { } rt ? Snake(rt) : "",
                ["entity_id"] = a.EntityId, ["player_id"] = a.PlayerId, ["message"] = a.Message,
            });
        }
        return proxy;
    }

    public static Vector3 ToVector3(SimVec3 v) => new(v.X, v.Y, v.Z);

    internal static GDict UnitToDict(UnitState u) => new()
    {
        ["unit_id"] = u.UnitId,
        ["player_id"] = u.PlayerId,
        ["unit_type"] = u.UnitType,
        ["position"] = ToVector3(u.Position),
        ["target_position"] = ToVector3(u.TargetPosition),
        ["facing_y"] = u.FacingY,
        ["current_hp"] = u.CurrentHp,
        ["max_hp"] = u.MaxHp,
        ["behavior"] = Snake(u.Behavior),
        ["work_pending"] = u.Behavior == UnitBehavior.Idle && (u.GatheringResourceId is not null || u.GatheringBuildingId is not null),
        ["gathering_building_id"] = u.GatheringBuildingId ?? -1,
        ["combat_stance"] = Snake(CombatIntent.StanceOf(u)),
        ["damage"] = u.Damage,
        ["armor"] = u.Armor,
        ["attack_range"] = u.AttackRange,
        ["speed"] = u.Speed,
        ["cooldown"] = u.Cooldown,
        ["carried_amount"] = u.CarriedAmount,
        ["carried_from_farm"] = u.CarriedFromFarm,
        ["carried_resource_type"] = u.CarriedResourceType is { } rt ? Snake(rt) : "",
    };

    private static GDict BuildingToDict(BuildingState b)
    {
        var queue = new GArray();
        foreach (var item in b.ConstructionQueue) queue.Add(item.EntityType);
        return new GDict
        {
            ["building_id"] = b.BuildingId,
            ["player_id"] = b.PlayerId,
            ["building_type"] = b.BuildingType,
            ["position"] = ToVector3(b.Position),
            ["rotation_y"] = b.RotationY,
            ["current_hp"] = b.CurrentHp,
            ["max_hp"] = b.MaxHp,
            ["status"] = Snake(b.Status),
            ["blocks_movement"] = b.BlocksMovement,
            ["food_remaining"] = b.FoodRemaining ?? 0,
            ["food_capacity"] = b.FoodCapacity,
            ["construction_queue"] = queue,
            ["production_progress"] = b.ProductionProgress,
            ["production_population_blocked"] = b.ProductionPopulationBlocked,
            ["active_research"] = b.ActiveResearchId,
            ["research_progress"] = b.ResearchTicksTotal <= 0
                ? 0f
                : (b.ResearchTicksTotal - b.ResearchTicksLeft) / (float)b.ResearchTicksTotal,
            ["builder_count"] = b.AssignedVillagerIds.Count,
        };
    }

    private static GDict ResourceToDict(ResourceNodeState r) => new()
    {
        ["resource_id"] = r.ResourceId,
        ["type"] = Snake(r.Type),
        ["position"] = ToVector3(r.Position),
        ["amount"] = r.Amount,
        ["footprint_x"] = r.FootprintX,
        ["footprint_z"] = r.FootprintZ,
    };

    private static GArray IdArray(List<int> ids)
    {
        var array = new GArray();
        foreach (int id in ids) array.Add(id);
        return array;
    }

    // Cache theo (kiểu enum, giá trị): mỗi tick hàng nghìn dict unit, không chạy LINQ chuỗi lại.
    private static readonly Dictionary<Enum, string> SnakeCache = new();

    private static string Snake<TEnum>(TEnum value) where TEnum : struct, Enum
    {
        if (SnakeCache.TryGetValue(value, out var cached))
            return cached;
        string snake = string.Concat(value.ToString().Select((c, i) => i > 0 && char.IsUpper(c) ? "_" + char.ToLowerInvariant(c) : char.ToLowerInvariant(c).ToString()));
        SnakeCache[value] = snake;
        return snake;
    }
}
#pragma warning restore IDE1006
