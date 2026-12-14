using DeChe.Core.Data;
using DeChe.Core.Models;

namespace DeChe.Core.Systems;

// Trần dân lấy từ nhà đã hoàn thành. Vượt trần chỉ chặn sản xuất mới, không xóa unit đang có.
public static class PopulationSystem
{
    public const int MaxCap = 200;

    public static int ComputePopCap(IEnumerable<BuildingState> buildings, DataRegistry data, int playerId)
    {
        int sum = 0;
        foreach (var building in buildings)
        {
            if (building.PlayerId != playerId || building.Status != BuildingStatus.Complete)
                continue;
            if (data.TryGetBuilding(building.BuildingType, out var def))
                sum += def.PopulationCap;
        }
        return Math.Min(MaxCap, sum);
    }

    public static int ComputeCurrentPop(IEnumerable<UnitState> units, int playerId)
    {
        int count = 0;
        foreach (var unit in units)
            if (unit.PlayerId == playerId && unit.Behavior != UnitBehavior.Dead && unit.CurrentHp > 0)
                count++;
        return count;
    }

    public static bool CanProduceUnit(
        Stockpile stockpile, IEnumerable<BuildingState> buildings, DataRegistry data, int playerId, string unitType, out string reason)
    {
        if (string.IsNullOrEmpty(unitType))
        {
            reason = "Không có loại đơn vị";
            return false;
        }
        int cap = ComputePopCap(buildings, data, playerId);
        int pop = stockpile.CurrentPopulation;
        if (pop >= cap)
        {
            reason = $"Dân số đã đạt giới hạn ({pop}/{cap})";
            return false;
        }
        reason = "";
        return true;
    }

    public static void Sync(
        IDictionary<int, UnitState> units, IDictionary<int, BuildingState> buildings, IDictionary<int, Stockpile> stockpiles,
        DataRegistry data, ISet<int> changedStockpiles)
    {
        var counts = new SortedDictionary<int, (int Population, int Capacity)>();
        // Owners with no remaining units/buildings still need their HUD reset.
        foreach (int player in stockpiles.Keys) counts[player] = (0,0);
        foreach (var unit in units.Values)
        {
            counts.TryGetValue(unit.PlayerId, out var c);
            if (unit.Behavior != UnitBehavior.Dead && unit.CurrentHp > 0) c.Population++;
            counts[unit.PlayerId] = c;
        }
        foreach (var building in buildings.Values)
        {
            counts.TryGetValue(building.PlayerId, out var c);
            if (building.Status == BuildingStatus.Complete && data.TryGetBuilding(building.BuildingType, out var def))
                c.Capacity += def.PopulationCap;
            counts[building.PlayerId] = c;
        }
        foreach (var (player, count) in counts)
        {
            int pop = count.Population;
            int cap = Math.Min(MaxCap, count.Capacity);
            stockpiles.TryGetValue(player, out var pile);
            bool existed = pile is not null;
            pile ??= new Stockpile { PlayerId = player };
            if (existed && pile.CurrentPopulation == pop && pile.PopulationCap == cap)
                continue;
            stockpiles[player] = pile with { CurrentPopulation = pop, PopulationCap = cap };
            changedStockpiles.Add(player);
        }
    }
}
