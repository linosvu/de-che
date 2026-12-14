using DeChe.Core.Models;

namespace DeChe.Core.Systems;

// Membership is assigned once, before harvesting. Removing a connecting tree
// never splits a site. Generated maps supply positive IDs; old maps use negative
// IDs inferred from adjacent footprints (not the old 24/48-unit search radius).
public sealed class ResourceWorksites
{
    private readonly Dictionary<int, List<int>> _members = new();
    public bool Dirty { get; set; } = true;

    public void Ensure(IDictionary<int, ResourceNodeState> resources)
    {
        if (!Dirty) return;
        var grid = new SpatialHashGrid(8);
        float maxHalf = 0;
        foreach (var n in resources.Values)
        {
            grid.Insert(n.ResourceId, n.Position);
            maxHalf = Math.Max(maxHalf, Math.Max(n.FootprintX, n.FootprintZ) * 0.5f);
        }
        var neighbors = new List<int>();
        var pending = new Queue<int>();
        foreach (int id in resources.Keys.Order().ToArray())
        {
            var seed = resources[id];
            if (seed.WorksiteId != 0) continue;
            int site = -id;
            resources[id] = seed with { WorksiteId = site };
            pending.Enqueue(id);
            while (pending.TryDequeue(out int next))
            {
                var n = resources[next];
                grid.QueryRadius(n.Position, (Math.Max(n.FootprintX, n.FootprintZ) * 0.5f + maxHalf + 1.8f) * 1.414214f, neighbors);
                foreach (int other in neighbors)
                {
                    var b = resources[other];
                    if (b.WorksiteId != 0 || b.Type != seed.Type || seed.Type == ResourceType.Relic) continue;
                    // Old maps lack food subtypes. Do not infer one patch across
                    // their distinct initial berry/sheep/boar/deer quantities.
                    if (seed.Type == ResourceType.Food && b.Amount != seed.Amount) continue;
                    float dx = Math.Max(0, Math.Abs(n.Position.X - b.Position.X) - (n.FootprintX + b.FootprintX) * 0.5f);
                    float dz = Math.Max(0, Math.Abs(n.Position.Z - b.Position.Z) - (n.FootprintZ + b.FootprintZ) * 0.5f);
                    if (dx * dx + dz * dz > 1.8f * 1.8f) continue;
                    resources[other] = b with { WorksiteId = site };
                    pending.Enqueue(other);
                }
            }
        }
        _members.Clear();
        foreach (var n in resources.Values.OrderBy(n => n.ResourceId))
        {
            if (!_members.TryGetValue(n.WorksiteId, out var ids)) _members[n.WorksiteId] = ids = new();
            ids.Add(n.ResourceId);
        }
        Dirty = false;
    }

    public IEnumerable<ResourceNodeState> Live(IDictionary<int, ResourceNodeState> resources, int site, ResourceType type)
    {
        if (!_members.TryGetValue(site, out var ids)) yield break;
        foreach (int id in ids)
            if (resources.TryGetValue(id, out var n) && n.Amount != 0 && n.Type == type) yield return n;
    }
}
