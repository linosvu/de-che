using DeChe.Core.Models;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;

namespace DeChe.Core.Map;

// Spawn dân, nhà và mỏ từ bản đồ đã tải. Không đọc file.
// Đồng thời dựng WalkabilityGrid: carve footprint cây/mỏ/nhà một lần — không cần NavObstacle mỗi cây.
public static class MapSpawner
{
    public const float WalkCellSize = 0.5f;

    public static void Apply(WorldSimulation world, MapDocument map)
    {
        float half = Math.Max(map.SizeX, map.SizeZ) * 0.5f;
        var grid = WalkabilityGrid.OpenFlat(Math.Max(32f, half), WalkCellSize);
        world.WalkGrid = grid;
        world.Terrain = map.Terrain;
        map.Terrain?.Apply(grid);

        foreach (var building in map.Buildings)
        {
            if (!world.Data.TryGetBuilding(building.Type, out var def))
                continue;
            world.SpawnBuilding(new BuildingState
            {
                PlayerId = building.Player,
                BuildingType = def.BuildingType,
                Position = building.Position with { Y = grid.SampleHeight(building.Position) },
                MaxHp = def.MaxHp,
                CurrentHp = def.MaxHp,
                Armor = def.Armor,
                LineOfSight = def.LineOfSight,
                Status = BuildingStatus.Complete,
                ExitOffset = def.ExitOffset,
            });
        }

        foreach (var resource in map.Resources)
        {
            if (!Enum.TryParse<ResourceType>(resource.Type, true, out var type))
                continue;
            world.SpawnResource(new ResourceNodeState
            {
                Type = type,
                Position = resource.Position with { Y = grid.SampleHeight(resource.Position) },
                Amount = resource.Amount,
                WorksiteId = resource.WorksiteId,
                FootprintX = resource.FootprintX,
                FootprintZ = resource.FootprintZ,
            });
        }

        foreach (var player in map.Players.OrderBy(p => p.Slot))
        {
            var home = map.Buildings.FirstOrDefault(b => b.Player == player.Slot && b.Type == "town_center");
            foreach (var spot in VillagerSpots(player, home))
                world.SpawnUnit(world.Data.CreateUnitState("villager", player.Slot, spot));
            world.Stockpiles[player.Slot] = new Stockpile
            {
                PlayerId = player.Slot,
                Food = player.Food,
                Wood = player.Wood,
                Gold = player.Gold,
                Stone = player.Stone,
            };
        }
    }

    // Dân đứng tại start, những người sau lùi thêm ra phía ngoài nhà chính.
    public static IEnumerable<SimVec3> VillagerSpots(MapPlayer player, MapBuilding? home)
    {
        float dx = 0f, dz = 1f;
        if (home is not null)
        {
            dx = player.Start.X - home.Position.X;
            dz = player.Start.Z - home.Position.Z;
        }
        float len = MathF.Sqrt(dx * dx + dz * dz);
        if (len < 0.01f)
        {
            dx = 0f;
            dz = 1f;
            len = 1f;
        }
        for (int i = 0; i < player.Villagers; i++)
        {
            float scale = i * 2f / len;
            yield return new SimVec3(player.Start.X + dx * scale, player.Start.Y, player.Start.Z + dz * scale);
        }
    }
}
