using DeChe.Core.Models;

namespace DeChe.Core.Systems;

// Synchronized in the existing claims traversal, without another army snapshot.
// Due tick then unit ID gives deterministic FIFO service to old requests.
public sealed class WorkerRecoveryQueue
{
    private readonly PriorityQueue<(int Id, int Due), (int Due, int Id)> _queue = new();
    private readonly Dictionary<int, int> _scheduled = new();
    public int Dispatched { get; private set; }
    public static bool Eligible(UnitState u) => u.PreviousWork is not null
        && (u.CurrentHp <= 0 || u.Behavior == UnitBehavior.Dead || (u.Behavior == UnitBehavior.Idle
        && u.GatheringResourceId is null && u.GatheringBuildingId is null && u.ConstructionBuildingId is null
        && u.BuildOrder.Length == 0 && u.FarmWorkOrder is not { Length: > 0 }
        && u.AttackTargetId is null && !u.AttackOrdered && u.PatrolPoints.Length == 0
        && u.Combat is not { Order: not UnitOrder.None }));
    public void Observe(UnitState unit, int tick)
    {
        if (!Eligible(unit)) { _scheduled.Remove(unit.UnitId); return; }
        int due = unit.PreviousWork!.RetryTick;
        if (_scheduled.TryGetValue(unit.UnitId, out int existing) && existing == due) return;
        _scheduled[unit.UnitId] = due;
        _queue.Enqueue((unit.UnitId, due), (due, unit.UnitId));
    }
    public IEnumerable<int> Due(int tick)
    {
        Dispatched = 0;
        int inspected = 0;
        while (Dispatched < GatheringPlanner.MaxSearchesPerTick && inspected < 256
            && _queue.TryPeek(out _, out var priority) && priority.Due <= tick)
        {
            var entry = _queue.Dequeue(); inspected++;
            if (!_scheduled.TryGetValue(entry.Id, out int due) || due != entry.Due) continue;
            _scheduled.Remove(entry.Id); Dispatched++; yield return entry.Id;
        }
    }
    public void Remove(int id) => _scheduled.Remove(id);
    public void Clear() { _scheduled.Clear(); _queue.Clear(); Dispatched = 0; }
}
