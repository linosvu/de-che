using DeChe.Core.Commands;
using DeChe.Core.Models;
using DeChe.Core.Simulation;

namespace DeChe.Core.Systems;

// Đổi tài nguyên tại chợ đã xây xong. Mỗi lần một lô 100; không mua/bán vàng.
public static class TradeSystem
{
    public const int Batch = 100;

    public static int SellGold(ResourceType type) => type switch
    {
        ResourceType.Food => 20,
        ResourceType.Wood => 20,
        ResourceType.Stone => 25,
        _ => 0,
    };

    public static int BuyGold(ResourceType type) => type switch
    {
        ResourceType.Food => 80,
        ResourceType.Wood => 80,
        ResourceType.Stone => 100,
        _ => 0,
    };

    public static bool TryTrade(WorldSimulation world, TradeCommand command, ISet<int> paidStockpiles, out string? error)
    {
        error = null;
        if (command.Batches < 1)
        {
            error = "Số lô không hợp lệ";
            return false;
        }
        if (command.Resource == ResourceType.Gold)
        {
            error = "Không giao dịch vàng";
            return false;
        }
        if (!world.Buildings.TryGetValue(command.BuildingId, out var market)
            || market.PlayerId != command.PlayerId
            || market.BuildingType != "market"
            || market.Status != BuildingStatus.Complete
            || market.CurrentHp <= 0)
        {
            error = "Cần chợ đã xây xong";
            return false;
        }

        int sell = SellGold(command.Resource);
        int buy = BuyGold(command.Resource);
        if (sell <= 0 || buy <= 0)
        {
            error = "Không giao dịch loại này";
            return false;
        }

        world.Stockpiles.TryGetValue(command.PlayerId, out var pile);
        pile ??= new Stockpile { PlayerId = command.PlayerId };
        int amount = Batch * command.Batches;

        if (command.Sell)
        {
            var cost = Cost(command.Resource, amount);
            if (!ResourceSystem.TrySpend(pile, cost, out var paid, out error))
                return false;
            paid = AddGold(paid, sell * command.Batches);
            world.Stockpiles[command.PlayerId] = paid;
        }
        else
        {
            var cost = new ResourceCost { Gold = buy * command.Batches };
            if (!ResourceSystem.TrySpend(pile, cost, out var paid, out error))
                return false;
            world.Stockpiles[command.PlayerId] = Add(paid, command.Resource, amount);
        }
        paidStockpiles.Add(command.PlayerId);
        return true;
    }

    private static ResourceCost Cost(ResourceType type, int amount) => type switch
    {
        ResourceType.Food => new ResourceCost { Food = amount },
        ResourceType.Wood => new ResourceCost { Wood = amount },
        ResourceType.Stone => new ResourceCost { Stone = amount },
        _ => new ResourceCost(),
    };

    private static Stockpile AddGold(Stockpile pile, int gold) => pile with
    {
        Gold = ResourceSystem.AddToStockpile(pile.Gold, gold),
    };

    private static Stockpile Add(Stockpile pile, ResourceType type, int amount) => type switch
    {
        ResourceType.Food => pile with { Food = ResourceSystem.AddToStockpile(pile.Food, amount) },
        ResourceType.Wood => pile with { Wood = ResourceSystem.AddToStockpile(pile.Wood, amount) },
        ResourceType.Stone => pile with { Stone = ResourceSystem.AddToStockpile(pile.Stone, amount) },
        _ => pile,
    };
}
