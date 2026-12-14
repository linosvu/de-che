using System;
using DeChe.Core.Models;
using DeChe.Core.Simulation;
using DeChe.Nodes;
using Godot;
using GDict = Godot.Collections.Dictionary;
using GArray = Godot.Collections.Array;

// Real managed marker projection, fed with a fixed crowded-base snapshot.
public partial class MinimapDensityFixture : Node
{
    private readonly UnitRenderRegistry _registry = new();
    private readonly UnitRenderBuffer _buffer = new();
    public int samples { get; private set; }
    public int resource_bakes { get; private set; }
    public int building_samples { get; private set; }
    private int _revision = 1;
    private int _buildingRevision = 1;
    private GArray _buildings = new();

    public void populate(int allies = 2000)
    {
        _registry.clear();
        var diff = new SimulationDiff();
        for (int i = 0; i < allies + 5; i++)
        {
            int id = i + 1;
            bool ally = i < allies;
            int player = ally ? 1 : i == allies + 2 ? 3 : 2;
            var position = ally ? Vector3.Zero : i == allies ? Vector3.Zero
                : i == allies + 1 ? new Vector3(16, 0, 8)
                : i == allies + 2 ? new Vector3(-18, 0, 12)
                : i == allies + 3 ? new Vector3(400, 0, 0) : new Vector3(0, 0, -20);
            _buffer.set_target(i, position, 0, Vector3.One, true);
            _registry.register_slot(id, _buffer, i, Vector3.One);
            diff.UpdatedUnits.Add(new UnitState { UnitId = id, PlayerId = player, CurrentHp = i == allies + 4 ? 0 : 25,
                MaxHp = 25, Behavior = i == allies + 4 ? UnitBehavior.Dead : UnitBehavior.Idle,
                Position = new(position.X, 0, position.Z) });
        }
        _registry.apply_diff(SimulationDiffProxy.FromDiff(diff));
        _buildings.Clear();
        for (int i = 0; i < 400; i++)
            _buildings.Add(new GDict { ["id"] = i, ["player_id"] = 1, ["pos"] = Vector3.Zero, ["color"] = new Color(0.2f, 0.45f, 0.95f) });
        _buildings.Add(new GDict { ["id"] = 401, ["player_id"] = 3, ["pos"] = new Vector3(-18, 0, 12), ["color"] = new Color(0.25f, 0.7f, 0.3f) });
        _revision++;
        _buildingRevision++;
    }

    public GDict team_colors() => new() { [1] = new Color(0.2f, 0.45f, 0.95f), [2] = new Color(0.9f, 0.25f, 0.2f), [3] = new Color(0.25f, 0.7f, 0.3f) };
    public Vector2I minimap_motion_stamp() => new(_revision, 0);
    public GDict minimap_lines(Transform2D projection, float half, float radius)
    {
        samples++;
        return _registry.minimap_lines(1, projection, half, radius);
    }
    public int building_marker_version() => _buildingRevision;
    public GArray building_markers() { building_samples++; return _buildings; }
    public int resource_marker_version() => 1;
    public GArray resource_markers()
    {
        resource_bakes++;
        return new GArray { new GDict { ["pos"] = new Vector3(25, 0, 25), ["type"] = "wood", ["color"] = Colors.DarkGreen } };
    }
    public void remove_buildings() { _buildings.Clear(); _buildingRevision++; }
    public void reverse_buildings() { _buildings.Reverse(); _buildingRevision++; }

    public SimulationDiffProxy building_proxy(int stage)
    {
        var diff = new SimulationDiff();
        if (stage == 0)
            for (int player = 1; player <= 8; player++)
                diff.UpdatedBuildings.Add(new BuildingState { BuildingId = 200 + player, PlayerId = player,
                    BuildingType = "house", Status = BuildingStatus.Complete, CurrentHp = 100, MaxHp = 100,
                    Position = new(player * 5, 0, 0) });
        else if (stage == 4) diff.RemovedBuildingIds.Add(201);
        else
            diff.UpdatedBuildings.Add(new BuildingState { BuildingId = 201, PlayerId = stage >= 2 ? 3 : 1,
                BuildingType = "house", Status = stage == 3 ? BuildingStatus.Destroyed : BuildingStatus.Complete,
                CurrentHp = stage == 3 ? 0 : 90, MaxHp = 100, Position = new(5, 0, 0) });
        return SimulationDiffProxy.FromDiff(diff);
    }
}
