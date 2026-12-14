using DeChe.Core.Models;
using DeChe.Core.Simulation;

namespace DeChe.Core.Systems;

// Tiêu diệt / Kỳ quan / Thánh tích. Đồng hồ chỉ chạy khi điều kiện giữ đúng.
public static class WinConditionSystem
{
    public static void AdvanceTimers(WorldSimulation world)
    {
        float step = WorldSimulation.TickSeconds;
        switch (world.WinConfig.Mode)
        {
            case WinMode.Wonder:
                AdvanceWonder(world, step);
                break;
            case WinMode.Relics:
                AdvanceRelics(world, step);
                break;
        }
    }

    public static GameResult? Judge(WorldSimulation world)
    {
        if (world.MatchPlayers.Count < 2)
            return null;
        return world.WinConfig.Mode switch
        {
            WinMode.Wonder => JudgeHold(world, world.WonderHoldSeconds, WinMode.Wonder),
            WinMode.Relics => JudgeHold(world, world.RelicHoldSeconds, WinMode.Relics),
            _ => JudgeAnnihilation(world),
        };
    }

    public static List<VictoryHoldUpdate> Publish(WorldSimulation world)
    {
        var mode = world.WinConfig.Mode;
        if (mode is not WinMode.Wonder and not WinMode.Relics)
            return new List<VictoryHoldUpdate>();
        float duration = Math.Max(WorldSimulation.TickSeconds, world.WinConfig.WonderDuration);
        int need = Math.Max(1, world.WinConfig.RelicCount);
        var list = new List<VictoryHoldUpdate>();
        foreach (int player in world.MatchPlayers.OrderBy(id => id))
        {
            world.HeldRelics.TryGetValue(player, out int held);
            float hold = mode == WinMode.Wonder
                ? (world.WonderHoldSeconds.TryGetValue(player, out var w) ? w : 0f)
                : (world.RelicHoldSeconds.TryGetValue(player, out var r) ? r : 0f);
            bool active = mode == WinMode.Wonder
                ? HasCompleteWonder(world, player)
                : held >= need;
            list.Add(new VictoryHoldUpdate
            {
                PlayerId = player,
                Mode = mode,
                Active = active,
                HoldSeconds = hold,
                DurationSeconds = duration,
                HeldRelics = held,
                RelicNeed = need,
            });
        }
        return list;
    }

    private static GameResult? JudgeAnnihilation(WorldSimulation world)
    {
        int winner = 0;
        int alive = 0;
        foreach (int player in world.MatchPlayers)
        {
            if (!StillStanding(world, player))
                continue;
            alive++;
            winner = player;
        }
        if (alive == 1)
            return new GameResult(winner, WinMode.Annihilation);
        if (alive == 0)
            return new GameResult(0, WinMode.Annihilation);
        return null;
    }

    private static GameResult? JudgeHold(WorldSimulation world, IDictionary<int, float> holds, WinMode mode)
    {
        float need = Math.Max(WorldSimulation.TickSeconds, world.WinConfig.WonderDuration);
        foreach (int player in world.MatchPlayers.OrderBy(id => id))
        {
            if (holds.TryGetValue(player, out float have) && have >= need)
                return new GameResult(player, mode);
        }
        return null;
    }

    private static void AdvanceWonder(WorldSimulation world, float step)
    {
        var keep = new HashSet<int>();
        foreach (int player in world.MatchPlayers)
        {
            if (!StillStanding(world, player))
            {
                CancelWonders(world, player);
                world.WonderHoldSeconds[player] = 0f;
                continue;
            }
            if (!HasCompleteWonder(world, player))
            {
                world.WonderHoldSeconds[player] = 0f;
                continue;
            }
            world.WonderHoldSeconds.TryGetValue(player, out float have);
            world.WonderHoldSeconds[player] = have + step;
            keep.Add(player);
        }
        foreach (int player in world.WonderHoldSeconds.Keys.Where(id => !keep.Contains(id) && !world.MatchPlayers.Contains(id)).ToList())
            world.WonderHoldSeconds.Remove(player);
    }

    private static void AdvanceRelics(WorldSimulation world, float step)
    {
        int need = Math.Max(1, world.WinConfig.RelicCount);
        foreach (int player in world.MatchPlayers)
        {
            world.HeldRelics.TryGetValue(player, out int held);
            if (held < need)
            {
                world.RelicHoldSeconds[player] = 0f;
                continue;
            }
            world.RelicHoldSeconds.TryGetValue(player, out float have);
            world.RelicHoldSeconds[player] = have + step;
        }
    }

    private static bool HasCompleteWonder(WorldSimulation world, int player)
    {
        foreach (var building in world.Buildings.Values)
        {
            if (building.PlayerId == player && building.BuildingType == "wonder"
                && building.Status == BuildingStatus.Complete && building.CurrentHp > 0)
                return true;
        }
        return false;
    }

    private static void CancelWonders(WorldSimulation world, int player)
    {
        foreach (var building in world.Buildings.Values.Where(b => b.PlayerId == player && b.BuildingType == "wonder").ToList())
            world.Buildings.Remove(building.BuildingId);
    }

    private static bool StillStanding(WorldSimulation world, int player)
    {
        foreach (var unit in world.Units.Values)
            if (unit.PlayerId == player && unit.UnitType == "villager" && unit.CurrentHp > 0)
                return true;
        foreach (var building in world.Buildings.Values)
            if (building.PlayerId == player && building.BuildingType == "town_center" && building.CurrentHp > 0
                && building.Status != BuildingStatus.Destroyed)
                return true;
        return false;
    }
}
