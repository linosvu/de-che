using System;
using System.Collections.Generic;
using DeChe.Core.Models;
using Godot;
using GDict = Godot.Collections.Dictionary;

namespace DeChe.Nodes;

// One managed-to-managed transfer per tick; no per-unit GDScript/native calls.
#pragma warning disable IDE1006
public partial class UnitRenderRegistry : RefCounted
{
    private readonly record struct Slot(UnitRenderBuffer Buffer, int Index, Vector3 Scale);
    private readonly Dictionary<int, Slot> _slots = new();
    private readonly Dictionary<int, UnitState> _units = new();
    private readonly Dictionary<int, GDict> _info = new();
    private readonly Dictionary<int, List<Vector2>> _minimapLines = new();
    private readonly Dictionary<int, HashSet<Vector2I>> _minimapPixels = new();
    private readonly Dictionary<int, float> _chopStarts = new();
    private readonly Dictionary<int, float> _attackStarts = new();
    private readonly Dictionary<int, float> _carryStarts = new();
    private readonly Dictionary<int, float> _berryStarts = new();
    private readonly Dictionary<int, float> _mineStarts = new();
    private readonly Dictionary<int, float> _farmStarts = new();
    private readonly Dictionary<int, (int Target, float Start)> _buildStarts = new();
    private readonly Dictionary<int, SimVec3> _workPositions = new();
    private float _visualTime;
    public int[] rebatch_ids { get; private set; } = Array.Empty<int>();

    public void clear()
    {
        _slots.Clear(); _units.Clear(); _info.Clear(); _minimapLines.Clear(); _minimapPixels.Clear();
        _chopStarts.Clear(); _visualTime = 0;
        _attackStarts.Clear();
        _carryStarts.Clear();
        _berryStarts.Clear();
        _mineStarts.Clear();
        _farmStarts.Clear();
        _buildStarts.Clear();
        _workPositions.Clear();
        rebatch_ids = Array.Empty<int>();
    }

    public void register_slot(int id, UnitRenderBuffer buffer, int index, Vector3 scale)
    {
        _slots[id] = new Slot(buffer, index, scale);
        if (_units.TryGetValue(id, out var state)) SetVisual(state);
    }
    public void move_slot(int id, int index)
    {
        if (_slots.TryGetValue(id, out var slot)) _slots[id] = slot with { Index = index };
    }
    public void remove_slot(int id) => _slots.Remove(id);
    public void forget_unit(int id) { _slots.Remove(id); _units.Remove(id); _info.Remove(id); _chopStarts.Remove(id); _attackStarts.Remove(id); _carryStarts.Remove(id); _berryStarts.Remove(id); _mineStarts.Remove(id); _farmStarts.Remove(id); _buildStarts.Remove(id); }

    public GDict unit_info(int id)
    {
        if (!_info.TryGetValue(id, out var result))
        {
            if (!_units.TryGetValue(id, out var state)) return new GDict();
            result = SimulationDiffProxy.UnitToDict(state);
            _info[id] = result;
        }
        // Motion-only diffs do not replace metadata. Materialize the latest
        // authoritative pose on demand without allocating a UnitState per motion.
        if (_slots.TryGetValue(id, out var slot))
        {
            result["position"] = slot.Buffer.sample_position(slot.Index, 1f);
            result["facing_y"] = slot.Buffer.sample_facing(slot.Index);
        }
        return result;
    }

    public void apply_diff(SimulationDiffProxy proxy, float visualTime = 0f)
    {
        _visualTime = visualTime;
        var source = proxy.SourceDiff;
        if (source is null) return;
        foreach(var resource in source.UpdatedResources)
            if(resource.Type is ResourceType.Food or ResourceType.Gold or ResourceType.Stone) _workPositions[resource.ResourceId]=resource.Position;
        foreach(int id in source.RemovedResourceIds) _workPositions.Remove(id);
        foreach(var building in source.UpdatedBuildings)
            _workPositions[building.BuildingId]=building.Position;
        foreach(int id in source.RemovedBuildingIds)_workPositions.Remove(id);
        List<int>? rebatch = null;
        foreach (var state in source.UpdatedUnits)
        {
            if (_units.TryGetValue(state.UnitId, out var old)
                && (old.UnitType != state.UnitType || old.PlayerId != state.PlayerId))
                (rebatch ??= new List<int>()).Add(state.UnitId);
            _units[state.UnitId] = state;
            _info.Remove(state.UnitId);
            SetVisual(state);
            Stage(state.UnitId, state.Position, state.FacingY);
        }
        foreach (var motion in source.MovedUnits) Stage(motion.UnitId, motion.Position, motion.FacingY);
        rebatch_ids = rebatch?.ToArray() ?? Array.Empty<int>();
    }

    private void Stage(int id, SimVec3 position, float facing)
    {
        // A villager may already be in range on receiving the order, without a move.
        // Face the resource for the work pose, independent of the previous travel heading.
        if (_units.TryGetValue(id,out var state) && state.UnitType=="villager"
            && state.Behavior==UnitBehavior.Gathering
            && (state.GatheringBuildingId ?? state.GatheringResourceId) is int resourceId && _workPositions.TryGetValue(resourceId,out var berry))
        {
            var delta=berry-position;
            if(delta.LengthXZ()>.01f) facing=MathF.Atan2(delta.X,delta.Z);
        }
        if(state is not null && state.UnitType=="villager" && state.Behavior==UnitBehavior.Building
            && state.ConstructionBuildingId is int target && _workPositions.TryGetValue(target,out var building))
        {
            var delta=building-position;
            if(delta.LengthXZ()>.01f)facing=MathF.Atan2(delta.X,delta.Z);
        }
        if (_slots.TryGetValue(id, out var slot))
            slot.Buffer.set_target(slot.Index, SimulationDiffProxy.ToVector3(position), facing, slot.Scale, false);
    }

    private void SetVisual(UnitState state)
    {
        bool chopping = state.Behavior == UnitBehavior.Gathering && state.GatherType == ResourceType.Wood;
        if (chopping) _chopStarts.TryAdd(state.UnitId, _visualTime);
        else _chopStarts.Remove(state.UnitId);
        bool militiaAttack = state.UnitType == "militiaman" && state.Behavior == UnitBehavior.Attacking;
        if (militiaAttack) _attackStarts.TryAdd(state.UnitId, _visualTime);
        else _attackStarts.Remove(state.UnitId);
        bool berryPicking = state.UnitType == "villager" && state.Behavior == UnitBehavior.Gathering
            && state.GatherType == ResourceType.Food && state.GatheringResourceId is not null
            && state.GatheringBuildingId is null;
        if (berryPicking) _berryStarts.TryAdd(state.UnitId, _visualTime);
        else _berryStarts.Remove(state.UnitId);
        bool mining = state.UnitType == "villager" && state.Behavior == UnitBehavior.Gathering
            && state.GatherType is ResourceType.Gold or ResourceType.Stone && state.GatheringResourceId is not null;
        if (mining) _mineStarts.TryAdd(state.UnitId, _visualTime);
        else _mineStarts.Remove(state.UnitId);
        bool farming = state.UnitType == "villager" && state.Behavior == UnitBehavior.Gathering
            && state.GatherType == ResourceType.Food && state.GatheringBuildingId is not null;
        if(farming)_farmStarts.TryAdd(state.UnitId,_visualTime);
        else _farmStarts.Remove(state.UnitId);
        bool building = state.UnitType=="villager" && state.Behavior==UnitBehavior.Building
            && state.CurrentHp>0 && state.ConstructionBuildingId is not null;
        if(building)
        {
            int target=state.ConstructionBuildingId!.Value;
            if(!_buildStarts.TryGetValue(state.UnitId,out var oldBuild) || oldBuild.Target!=target)
                _buildStarts[state.UnitId]=(target,_visualTime);
        }
        else _buildStarts.Remove(state.UnitId);
        bool carryingWood = state.UnitType == "villager" && state.CarriedAmount > 0
            && state.CarriedResourceType == ResourceType.Wood && state.CurrentHp > 0
            && state.ConstructionBuildingId is null
            && state.Behavior is not (UnitBehavior.Dead or UnitBehavior.Gathering or UnitBehavior.Building or UnitBehavior.Attacking);
        bool carryingBerries = state.UnitType == "villager" && state.CarriedAmount > 0
            && state.CarriedResourceType == ResourceType.Food && state.CurrentHp > 0
            && state.ConstructionBuildingId is null && state.GatheringBuildingId is null && !state.CarriedFromFarm
            && state.Behavior is not (UnitBehavior.Dead or UnitBehavior.Gathering or UnitBehavior.Building or UnitBehavior.Attacking);
        bool carryingOre = state.UnitType == "villager" && state.CarriedAmount > 0 && state.CurrentHp > 0
            && state.CarriedResourceType is ResourceType.Gold or ResourceType.Stone
            && state.ConstructionBuildingId is null
            && state.Behavior is not (UnitBehavior.Dead or UnitBehavior.Gathering or UnitBehavior.Building or UnitBehavior.Attacking);
        bool carryingFarm = state.UnitType == "villager" && state.CarriedAmount > 0 && state.CurrentHp > 0
            && state.CarriedResourceType == ResourceType.Food && (state.CarriedFromFarm || state.GatheringBuildingId is not null)
            && state.ConstructionBuildingId is null
            && state.Behavior is not (UnitBehavior.Dead or UnitBehavior.Gathering or UnitBehavior.Building or UnitBehavior.Attacking);
        if (carryingWood || carryingBerries || carryingOre || carryingFarm) _carryStarts.TryAdd(state.UnitId, _visualTime);
        else _carryStarts.Remove(state.UnitId);
        if (!_slots.TryGetValue(state.UnitId, out var slot)) return;
        int activity = state.Behavior switch
        {
            UnitBehavior.Gathering => 1,
            UnitBehavior.Building => 2,
            UnitBehavior.Attacking => 3,
            _ => 0
        };
        int tool = state.Behavior == UnitBehavior.Gathering ? state.GatherType switch
        {
            ResourceType.Food => 1,
            ResourceType.Wood => 2,
            _ => 0
        } : 0;
        if (carryingWood) { activity = 4; tool = 3; }
        if (carryingBerries) { activity = 4; tool = 5; }
        if (berryPicking) { activity = 1; tool = state.CarriedAmount > 0 ? 6 : 4; }
        if (mining) { activity = 1; tool = 7; }
        if (carryingOre) { activity = 4; tool = state.CarriedResourceType == ResourceType.Gold ? 8 : 9; }
        if(farming){activity=1;tool=10;}
        if(carryingFarm){activity=4;tool=11;}
        if(building){activity=2;tool=12;}
        slot.Buffer.set_visual_timed(slot.Index, state.UnitId, activity, tool,
            chopping ? _chopStarts[state.UnitId] : militiaAttack ? _attackStarts[state.UnitId] : berryPicking ? _berryStarts[state.UnitId] : mining ? _mineStarts[state.UnitId] : farming ? _farmStarts[state.UnitId] : building ? _buildStarts[state.UnitId].Start : carryingWood || carryingBerries || carryingOre || carryingFarm ? _carryStarts[state.UnitId] : -1f);
        bool militiaRun = state.UnitType == "militiaman"
            && (state.Behavior == UnitBehavior.AttackMoving || state.AttackOrdered
                || state.Combat?.Order == UnitOrder.Attack);
        slot.Buffer.set_running(slot.Index,
            (state.UnitType == "villager" && state.CarriedAmount == 0) || militiaRun);
    }

    public GDict minimap_units(float fraction)
    {
        var positions = new Vector3[_slots.Count];
        var players = new int[_slots.Count];
        int i = 0;
        foreach (var (id, slot) in _slots)
        {
            positions[i] = slot.Buffer.sample_position(slot.Index, fraction);
            players[i] = _units.TryGetValue(id, out var unit) ? unit.PlayerId : 0;
            i++;
        }
        return new GDict { ["positions"] = positions, ["players"] = players };
    }

    // Project and batch in managed code: a smooth minimap must not create a
    // GDScript marker Dictionary for every unit on every rendered frame.
    public GDict minimap_lines(float fraction, Transform2D projection, float half, float radius)
    {
        foreach (var lines in _minimapLines.Values) lines.Clear();
        foreach (var pixels in _minimapPixels.Values) pixels.Clear();
        var offset = new Vector2(radius, 0);
        foreach (var (id, slot) in _slots)
        {
            if (_units.TryGetValue(id, out var state) && (state.Behavior == UnitBehavior.Dead || state.CurrentHp <= 0)) continue;
            var position = slot.Buffer.sample_position(slot.Index, fraction);
            if (!position.IsFinite() || Mathf.Abs(position.X) > half || Mathf.Abs(position.Z) > half) continue;
            int player = _units.TryGetValue(id, out var unit) ? unit.PlayerId : 0;
            if (!_minimapLines.TryGetValue(player, out var lines))
                _minimapLines[player] = lines = new List<Vector2>();
            var point = projection * new Vector2(position.X, position.Z);
            // Same-pixel allies share a primitive. Ownership stays in the key:
            // an enemy can never disappear into the allied density bucket.
            if (!_minimapPixels.TryGetValue(player, out var pixels))
                _minimapPixels[player] = pixels = new HashSet<Vector2I>();
            if (!pixels.Add(new Vector2I(Mathf.FloorToInt(point.X), Mathf.FloorToInt(point.Y)))) continue;
            lines.Add(point - offset);
            lines.Add(point + offset);
        }
        var result = new GDict();
        foreach (var (player, lines) in _minimapLines)
            if (lines.Count > 0) result[player] = lines.ToArray();
        return result;
    }
}

