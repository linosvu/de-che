using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Map;
using DeChe.Core.Models;
using DeChe.Core.Movement;
using DeChe.Core.Systems;

namespace DeChe.Core.Simulation;

public class WorldSimulation
{
    public const float TickSeconds = 0.05f;

    private IMovementAlgorithm _movement;
    private Func<int, SimVec3, bool>? _restingPlacement;
    private readonly SortedSet<int> _dirtyUnits = new();
    private readonly SortedSet<int> _movedUnits = new();
    // Những field của UnitState mà lớp trình bày thực sự đọc (interface-contract mục 5). Unit "bẩn" chỉ vì
    // cooldown/target nội bộ đổi thì gửi dạng MovedUnits (packed) thay vì Dictionary đầy đủ: trong combat
    // 3000 unit, đây là phần lớn chi phí emit.
    private readonly record struct PublishedUnit(int PlayerId, string UnitType, SimVec3 TargetPosition, int CurrentHp, int MaxHp,
        UnitBehavior Behavior, int Damage, int Armor, float AttackRange, float Speed, float Cooldown, int CarriedAmount,
        ResourceType? CarriedResourceType, CombatStance Stance, bool CarriedFromFarm)
    {
        public static PublishedUnit Of(UnitState u) => new(u.PlayerId, u.UnitType, u.TargetPosition, u.CurrentHp, u.MaxHp,
            u.Behavior, u.Damage, u.Armor, u.AttackRange, u.Speed, u.Cooldown, u.CarriedAmount, u.CarriedResourceType, CombatIntent.StanceOf(u),u.CarriedFromFarm);
    }
    private readonly Dictionary<int, PublishedUnit> _published = new();
    private readonly HashSet<int> _spawnedResources = new();
    private readonly HashSet<int> _spawnedBuildings = new();
    private readonly HashSet<int> _replacedBuildings = new();
    private readonly HashSet<int> _paidStockpiles = new();
    private readonly List<AlertEvent> _pendingAlerts = new();
    private readonly List<(int PlayerId, AIController Controller)> _opponents = new();
    private readonly List<int> _spatialScratch = new();
    private int _nextEntityId = 1;

    public int CurrentTick { get; private set; }
    public int PathRequests { get; private set; }
    public SortedDictionary<int, UnitState> Units { get; } = new();
    public SortedDictionary<int, BuildingState> Buildings { get; } = new();
    public SortedDictionary<int, ResourceNodeState> Resources { get; } = new();
    public GatheringPlanner Gathering { get; } = new();
    private readonly ConstructionApproachPlanner _constructionApproaches = new();
    public SortedDictionary<int, Stockpile> Stockpiles { get; } = new();
    public SortedDictionary<int, TechTreeState> TechTrees { get; } = new();
    public List<FogOfWarState> FogStates { get; } = new();
    /// <summary>Buffer fog theo phe — tái sử dụng giữa các tick, không static (an toàn khi test song song).</summary>
    internal Dictionary<int, byte[]> FogBufferPool { get; } = new();
    internal int FogBufferWidth { get; set; }
    internal int FogBufferDepth { get; set; }
    /// <summary>Lưới băm unit sống, dựng lại đầu mỗi tick. Combat/gather/AI dùng chung.</summary>
    public SpatialHashGrid UnitGrid { get; } = new(2f);
    /// <summary>Lưới băm unit sống tách theo phe (sắp theo PlayerId) — tìm địch không phải lọc qua quân nhà.</summary>
    private readonly SortedDictionary<int, SpatialHashGrid> _unitGridsByPlayer = new();
    private readonly List<(int Owner, SpatialHashGrid Grid)> _unitGridList = new();
    /// <summary>Lưới băm building Complete. Tower/drop-off/placement dùng chung.</summary>
    private readonly SpatialHashGrid _buildingGrid = new(8f);
    private bool _buildingGridDirty = true;
    public SpatialHashGrid BuildingGrid
    {
        get
        {
            if (_buildingGridDirty)
            {
                _buildingGrid.Clear();
                foreach (var b in Buildings.Values)
                    if (b.Status == BuildingStatus.Complete && b.CurrentHp > 0)
                        _buildingGrid.Insert(b.BuildingId, b.Position);
                _buildingGridDirty = false;
            }
            return _buildingGrid;
        }
    }
    /// <summary>Lưới băm resource node còn amount &gt; 0.</summary>
    private readonly SpatialHashGrid _resourceGrid = new(8f);
    private bool _resourceGridDirty = true;
    public SpatialHashGrid ResourceGrid
    {
        get
        {
            if (_resourceGridDirty)
            {
                _resourceGrid.Clear();
                foreach (var r in Resources.Values)
                    if (r.Amount > 0) _resourceGrid.Insert(r.ResourceId, r.Position);
                _resourceGridDirty = false;
            }
            return _resourceGrid;
        }
    }
    public WalkabilityGrid? WalkGrid { get; set; }
    public MapTerrain? Terrain { get; set; }
    public WinConditionConfig WinConfig { get; private set; }
    public bool IsFinished { get; private set; }
    public SortedSet<int> MatchPlayers { get; } = new();
    public SortedDictionary<int, int> HeldRelics { get; } = new();
    public SortedDictionary<int, float> WonderHoldSeconds { get; } = new();
    public SortedDictionary<int, float> RelicHoldSeconds { get; } = new();
    public DataRegistry Data { get; set; } = new();
    public IPathService Paths { get; set; } = new StraightLinePathService();

    /// <summary>Bật để ProcessTick cộng dồn thời gian (ms) từng giai đoạn vào <see cref="StageMs"/>.</summary>
    public bool ProfileStages { get; set; }
    public static readonly string[] StageNames =
        ["index", "tech+queue", "ai+commands", "gather+build", "combat", "movement", "fog+win", "diff"];
    public double[] StageMs { get; } = new double[8];
    public IReadOnlyList<double> MovementStageMs => _movement is DefaultMovementAlgorithm movement
        ? movement.StageMs : Array.Empty<double>();
    public void ResetStageMs()
    {
        Array.Clear(StageMs);
        if (_movement is DefaultMovementAlgorithm movement) Array.Clear(movement.StageMs);
    }

    /// <summary>Thay thuật toán di chuyển (vd. sau khi gắn WalkGrid lên path service).</summary>
    public void ReplaceMovement(IMovementAlgorithm movement) =>
        _movement = movement ?? throw new ArgumentNullException(nameof(movement));

    public WorldSimulation(IMovementAlgorithm movement, WinConditionConfig? winConfig = null)
    {
        _movement = movement;
        WinConfig = winConfig ?? new WinConditionConfig();
    }

    public WorldSimulation(IPathService paths, WinConditionConfig? winConfig = null)
        : this(new DefaultMovementAlgorithm(paths), winConfig)
    {
        Paths = paths;
    }

    public int SpawnUnit(UnitState template)
    {
        int id = _nextEntityId++;
        var prepared = TechTreeSystem.PrepareSpawn(this, _movement.PrepareSpawn(template) with
        {
            UnitId = id,
            Waypoints = Array.Empty<SimVec3>(),
            WaypointIndex = 0,
            StuckTicks = 0,
            ProgressMark = float.MaxValue,
        });
        // MapSpawner installs terrain before spawning units, while the engine
        // binds grid-backed navigation afterwards. Use that terrain immediately;
        // the previous navmesh can be raised by baking/voxel clearance.
        if (WalkGrid is { } terrain)
        {
            prepared = prepared with
            {
                Position = prepared.Position with { Y = terrain.SampleHeight(prepared.Position) },
                TargetPosition = prepared.TargetPosition with { Y = terrain.SampleHeight(prepared.TargetPosition) },
            };
        }
        Units[id] = prepared;
        _dirtyUnits.Add(id);
        if (prepared.UnitType == "villager" && prepared.PlayerId > 0)
            MatchPlayers.Add(prepared.PlayerId);
        return id;
    }

    public int SpawnBuilding(BuildingState template)
    {
        int id = _nextEntityId++;
        var placed = InitializeFood(template with { BuildingId = id });
        Buildings[id] = placed;
        _buildingGridDirty = true;
        BlockBuilding(placed);
        _spawnedBuildings.Add(id);
        if (placed.BuildingType == "town_center" && placed.PlayerId > 0)
            MatchPlayers.Add(placed.PlayerId);
        return id;
    }

    private BuildingState InitializeFood(BuildingState building)
    {
        if (!Data.TryGetBuilding(building.BuildingType, out var def) || def.FoodPerTick <= 0)
            return building;
        int capacity = building.FoodCapacity > 0 ? building.FoodCapacity : Math.Max(1, def.FoodCapacity);
        return building with { FoodCapacity = capacity, FoodRemaining = Math.Clamp(building.FoodRemaining ?? capacity, 0, capacity) };
    }

    public int SpawnResource(ResourceNodeState template)
    {
        int id = _nextEntityId++;
        Resources[id] = template with { ResourceId = id };
        Gathering.Worksites.Dirty = true;
        _resourceGridDirty = true;
        BlockResource(Resources[id]);
        _spawnedResources.Add(id);
        return id;
    }

    private void BlockBuilding(BuildingState building)
    {
        if (building.BlocksMovement
            && Data.TryGetBuilding(building.BuildingType, out var def))
            WalkGrid?.SetEntityBlocked(building.BuildingId, building.Position,
                def.FootprintX * 0.5f - (building.BuildingType == "stone_wall" ? .001f : 0), def.FootprintZ * 0.5f - (building.BuildingType == "stone_wall" ? .001f : 0));
    }

    private void BlockResource(ResourceNodeState resource)
    {
        if (resource.Amount > 0)
            WalkGrid?.SetEntityBlocked(resource.ResourceId, resource.Position,
                WalkabilityGrid.ResourceHalf(resource.FootprintX), WalkabilityGrid.ResourceHalf(resource.FootprintZ));
    }

    public void ReportAlert(AlertEvent alert) => _pendingAlerts.Add(alert);

    // Gộp UnitUnderAttack theo (player, entity) mỗi tick — tránh hàng trăm alert khi đánh lớn.
    private static List<AlertEvent> AggregateAlerts(List<AlertEvent> raw)
    {
        if (raw.Count <= 1)
            return new List<AlertEvent>(raw);
        var result = new List<AlertEvent>(raw.Count);
        var seenHit = new HashSet<(int Player, int Entity)>();
        foreach (var alert in raw)
        {
            if (alert.Type == AlertEventType.UnitUnderAttack)
            {
                var key = (alert.PlayerId, alert.EntityId);
                if (!seenHit.Add(key))
                    continue;
            }
            result.Add(alert);
        }
        return result;
    }

    public void AddOpponent(int playerId, AIController controller) => _opponents.Add((playerId, controller));

    public void AddOpponent(int playerId, AiDifficulty difficulty) => AddOpponent(playerId, new AIController(difficulty));

    public AiDifficulty? DifficultyOf(int playerId)
    {
        foreach (var pair in _opponents)
            if (pair.PlayerId == playerId)
                return pair.Controller.Difficulty;
        return null;
    }

    public void RebuildSpatialIndexes()
    {
        UnitGrid.Clear();
        foreach (var grid in _unitGridsByPlayer.Values)
            grid.Clear();
        foreach (var unit in Units.Values)
        {
            if (unit.CurrentHp <= 0 || unit.Behavior == UnitBehavior.Dead)
                continue;
            UnitGrid.Insert(unit.UnitId, unit.Position);
            if (!_unitGridsByPlayer.TryGetValue(unit.PlayerId, out var own))
            {
                own = new SpatialHashGrid(UnitGrid.CellSize);
                _unitGridsByPlayer[unit.PlayerId] = own;
                // Danh sách phẳng (theo PlayerId) cho TryNearestEnemy: foreach trên SortedDictionary cấp phát
                // enumerator mỗi lần gọi, mà mỗi tick có hàng nghìn lần gọi.
                _unitGridList.Clear();
                foreach (var pair in _unitGridsByPlayer)
                    _unitGridList.Add((pair.Key, pair.Value));
            }
            own.Insert(unit.UnitId, unit.Position);
        }
        // These indexes have no consumers in the current hot loop. Build a
        // current snapshot on first access instead of reinserting 12,000 static nodes.
        _buildingGridDirty = _resourceGridDirty = true;
    }

    public List<int> SpatialScratch => _spatialScratch;

    // Unit địch (khác playerId) gần nhất theo XZ trong bán kính; hòa → id nhỏ hơn. Duyệt lưới theo PlayerId tăng dần.
    public bool TryNearestEnemy(int playerId, SimVec3 center, float radius, out int unitId, out float dist2, Func<int, bool>? accept = null)
    {
        unitId = 0;
        dist2 = float.MaxValue;
        bool found = false;
        for (int i = 0; i < _unitGridList.Count; i++)
        {
            var (owner, grid) = _unitGridList[i];
            if (owner == playerId || grid.Count == 0)
                continue;
            if (!grid.TryNearest(center, radius, out int id, out float d2, accept))
                continue;
            if (!found || d2 < dist2 || (d2 == dist2 && id < unitId))
            {
                unitId = id;
                dist2 = d2;
                found = true;
            }
        }
        return found;
    }

    private bool CanRestAt(int unitId, SimVec3 position)
    {
        if (!Units.TryGetValue(unitId,out var unit)) return false;
        // Autonomous controllers own their tactical/work reservations. Soft
        // player-side rest spacing must not silently rewrite an AI's orders.
        foreach (var controlled in _opponents)
            if (controlled.PlayerId==unit.PlayerId) return false;
        int? buildingId=null;
        if (unit.Behavior==UnitBehavior.Building) buildingId=unit.ConstructionBuildingId;
        else if (unit.Behavior==UnitBehavior.Gathering)
        {
            if (unit.GatheringResourceId is int resourceId && Resources.TryGetValue(resourceId,out var resource))
                return ResourceSystem.DistanceToFootprint(position,resource.Position,resource.FootprintX,resource.FootprintZ)
                    <= ResourceSystem.InteractionRadius;
            buildingId=unit.GatheringBuildingId;
        }
        if (buildingId is int id && Buildings.TryGetValue(id,out var building)
            && Data.TryGetBuilding(building.BuildingType,out var definition))
        {
            float range=definition.InteractionRadius>0 ? definition.InteractionRadius : ResourceSystem.InteractionRadius;
            return ResourceSystem.DistanceToFootprint(position,building.Position,definition.FootprintX,definition.FootprintZ)<=range;
        }
        return true;
    }

    public SimulationDiff ProcessTick(IReadOnlyList<IGameCommand> commands, float gameSpeedMultiplier)
    {
        CurrentTick++;
        _paidStockpiles.Clear();
        long stamp = ProfileStages ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        void Stage(int index)
        {
            if (!ProfileStages)
                return;
            long now = System.Diagnostics.Stopwatch.GetTimestamp();
            StageMs[index] += (now - stamp) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            stamp = now;
        }
        RebuildSpatialIndexes();
        Gathering.Worksites.Ensure(Resources);
        Gathering.BeginTick(CurrentTick, Units.Values);
        Stage(0);
        TechTreeSystem.Advance(this, _pendingAlerts, _spawnedBuildings, _dirtyUnits);
        ProductionQueueSystem.Advance(this, _pendingAlerts, _spawnedBuildings);
        Stage(1);
        var directives = new List<MovementDirective>();
        foreach (var command in OpponentCommands().Concat(commands))
            AddDirective(command, directives);
        Stage(2);

        var removedResources = new HashSet<int>();
        var removedBuildings = new HashSet<int>(_replacedBuildings);
        _replacedBuildings.Clear();
        var changedResources = new HashSet<int>();
        var changedBuildings = new HashSet<int>();
        var changedStockpiles = new HashSet<int>();
        var changedUnits = new HashSet<int>();
        WorkerJobRecovery.Advance(this, changedUnits);
        ResourceSystem.Advance(Units, Resources, Buildings, Stockpiles, Data, directives,
            removedResources, changedResources, changedStockpiles, changedUnits, TechTrees, HeldRelics, WalkGrid, Gathering, changedBuildings);
        ConstructionSystem.Advance(Units, Buildings, Stockpiles, Data, directives,
            removedBuildings, changedBuildings, changedStockpiles, changedUnits, WalkGrid,_constructionApproaches,CurrentTick, Resources, ResourceGrid);
        FarmWorkSystem.Advance(Units, Buildings, Data, directives, changedUnits, WalkGrid);
        Stage(3);
        var removedUnits = new HashSet<int>();
        CombatSystem.Advance(this, directives, removedUnits, changedUnits, changedBuildings, removedBuildings, _pendingAlerts);
        Stage(4);
        PatrolSystem.Resume(this, directives);
        PopulationSystem.Sync(Units, Buildings, Stockpiles, Data, changedStockpiles);
        changedStockpiles.UnionWith(_paidStockpiles);
        foreach (int id in changedUnits)
            _dirtyUnits.Add(id);
        foreach (int id in _spawnedResources)
            changedResources.Add(id);
        foreach (int id in _spawnedBuildings)
            changedBuildings.Add(id);
        _spawnedResources.Clear();
        _spawnedBuildings.Clear();
        changedResources.ExceptWith(removedResources);
        changedBuildings.ExceptWith(removedBuildings);

        if (_movement is DefaultMovementAlgorithm profiledMovement) profiledMovement.Profile = ProfileStages;
        var result = _movement.Advance(new MovementTickInput(Units.Values.ToList(), directives,_restingPlacement ??= CanRestAt));
        PathRequests += result.PathRequests;
        foreach (var update in result.Updates)
        {
            Units[update.State.UnitId] = update.State;
            if (update.Kind == MovementUpdateKind.FullState)
                _dirtyUnits.Add(update.State.UnitId);
            else
                _movedUnits.Add(update.State.UnitId);
        }
        _pendingAlerts.AddRange(result.Alerts);
        Stage(5);

        FogOfWarSystem.Compute(this);

        if (!IsFinished)
            WinConditionSystem.AdvanceTimers(this);
        GameResult? outcome = IsFinished ? null : WinConditionSystem.Judge(this);
        if (outcome is not null)
            IsFinished = true;
        Stage(6);

        var alerts = AggregateAlerts(_pendingAlerts);
        var updatedUnits = new List<UnitState>();
        var movedUnits = new List<UnitMotion>();
        foreach (int id in _dirtyUnits)
        {
            if (!Units.TryGetValue(id, out var unit))
                continue;
            var key = PublishedUnit.Of(unit);
            if (_published.TryGetValue(id, out var seen) && seen == key)
                movedUnits.Add(new UnitMotion(id, unit.Position, unit.FacingY));
            else
            {
                _published[id] = key;
                updatedUnits.Add(unit);
            }
        }
        foreach (int id in _movedUnits)
            if (!_dirtyUnits.Contains(id) && Units.TryGetValue(id, out var unit))
                movedUnits.Add(new UnitMotion(id, unit.Position, unit.FacingY));
        movedUnits.Sort(static (a, b) => a.UnitId.CompareTo(b.UnitId));
        foreach (int id in removedUnits)
            _published.Remove(id);
        var diff = new SimulationDiff
        {
            Tick = CurrentTick,
            GameSpeedMultiplier = gameSpeedMultiplier,
            GameResult = outcome,
            UpdatedUnits = updatedUnits,
            MovedUnits = movedUnits,
            Alerts = alerts,
            UpdatedBuildings = changedBuildings.Where(Buildings.ContainsKey).Select(id => Buildings[id]).ToList(),
            UpdatedResources = changedResources.Where(Resources.ContainsKey).Select(id => Resources[id]).ToList(),
            RemovedResourceIds = removedResources.Order().ToList(),
            RemovedBuildingIds = removedBuildings.Order().ToList(),
            RemovedUnitIds = removedUnits.Order().ToList(),
            UpdatedStockpiles = changedStockpiles.Where(Stockpiles.ContainsKey).Select(id => Stockpiles[id]).ToList(),
            UpdatedFogStates = FogOfWarSystem.ShouldPublish(CurrentTick) ? FogStates.ToList() : new List<FogOfWarState>(),
            PlayerAgeUpdates = TechTreeSystem.Publish(this),
            VictoryHoldUpdates = WinConditionSystem.Publish(this),
        };
        _dirtyUnits.Clear();
        _movedUnits.Clear();
        _pendingAlerts.Clear();
        Stage(7);
        return diff;
    }

    private IEnumerable<IGameCommand> OpponentCommands()
    {
        foreach (var (player, ai) in _opponents)
        {
            foreach (var command in ai.DecideActions(this, player, CurrentTick))
                if (command.PlayerId == player)
                    yield return command;
        }
    }

    private void AddDirective(IGameCommand command, List<MovementDirective> directives)
    {
        switch (command)
        {
            case AttackCommand attack:
                AssignAttack(attack, directives);
                break;
            case MoveCommand move:
                CancelJobs(move.PlayerId, move.UnitIds);
                AddOwned(move.PlayerId, move.UnitIds, ids =>
                {
                    foreach (int id in ids)
                        Units[id] = Units[id] with { Combat = CombatIntent.Reset(Units[id]) with { Order = UnitOrder.Move, Goal = move.Destination } };
                    directives.Add(new MoveUnits(ids, move.Destination, Priority: 1));
                });
                break;
            case AttackMoveCommand attackMove:
                CancelJobs(attackMove.PlayerId, attackMove.UnitIds);
                AddOwned(attackMove.PlayerId, attackMove.UnitIds, ids =>
                {
                    foreach (int id in ids)
                    {
                        if (!Units.TryGetValue(id, out var unit))
                            continue;
                        Units[id] = unit with
                        {
                            Behavior = UnitBehavior.AttackMoving,
                            Combat = CombatIntent.Reset(unit) with { Order = UnitOrder.AttackMove, Goal = attackMove.Destination },
                            AttackOrdered = false,
                            AttackTargetId = null,
                            TargetPosition = attackMove.Destination,
                        };
                        _dirtyUnits.Add(id);
                    }
                    directives.Add(new MoveUnits(ids, attackMove.Destination, KeepGoal: true, AttackMove: true, Priority: 1));
                });
                break;
            case SetFormationCommand formation:
                ApplyFormation(formation);
                break;
            case StopCommand stop:
                CancelJobs(stop.PlayerId, stop.UnitIds);
                AddOwned(stop.PlayerId, stop.UnitIds, ids => directives.Add(new StopUnits(ids, UnitBehavior.Idle)));
                break;
            case HoldPositionCommand hold:
                CancelJobs(hold.PlayerId, hold.UnitIds);
                AddOwned(hold.PlayerId, hold.UnitIds, ids =>
                {
                    foreach (int id in ids)
                        Units[id] = Units[id] with { Combat = CombatIntent.Reset(Units[id]) with { Stance = CombatStance.StandGround } };
                    directives.Add(new StopUnits(ids, UnitBehavior.HoldPosition));
                });
                break;
            case SetCombatStanceCommand stance:
                if (!Enum.IsDefined(stance.Stance)) break;
                AddOwned(stance.PlayerId, stance.UnitIds, ids =>
                {
                    foreach (int id in ids)
                    {
                        var unit = Units[id];
                        Units[id] = unit with { Combat = CombatIntent.Of(unit) with { Stance = stance.Stance, Anchor = unit.Position },
                            Behavior = unit.Behavior == UnitBehavior.HoldPosition ? UnitBehavior.Idle : unit.Behavior };
                        _dirtyUnits.Add(id);
                    }
                });
                break;
            case PatrolCommand patrol:
                AssignPatrol(patrol, directives);
                break;
            case GatherCommand gather:
                AssignGather(gather);
                break;
            case BuildCommand build:
                PlaceBuilding(build);
                break;
            case BuildWallLineCommand wall:
                bool appendWall=wall.Append;
                int placedWalls=0;
                int wallLineId=_nextEntityId;
                var wallPoints=WallLine.Points(wall.From,wall.To);
                foreach(var point in wallPoints)
                {
                    if(Buildings.Values.Any(b=>b.PlayerId==wall.PlayerId && b.BuildingType=="stone_wall"
                        && b.Status!=BuildingStatus.Destroyed && SimVec3.DistanceXZ(b.Position,point)<.1f))continue;
                    int before=_nextEntityId;
                    PlaceBuilding(new BuildCommand(wall.PlayerId,wall.UnitIds,"stone_wall",point,appendWall),wallLineId);
                    if(_nextEntityId==before)
                    {
                        ReportAlert(new AlertEvent{Type=AlertEventType.Error,Message=$"Tuyến tường dừng: đã đặt {placedWalls} đoạn; ô tiếp theo bị vướng, thiếu đá hoặc hàng xây đầy",PlayerId=wall.PlayerId,WorldPosition=point});
                        break;
                    }
                    placedWalls++;
                    appendWall=true;
                }
                break;
            case RepairCommand repair:
                AssignRepair(repair);
                break;
            case DeleteBuildingCommand delete:
                if (Buildings.TryGetValue(delete.BuildingId, out var deleted) && deleted.PlayerId == delete.PlayerId && deleted.IsInteractable)
                {
                    Buildings.Remove(delete.BuildingId);
                    WalkGrid?.ClearEntity(delete.BuildingId);
                    _spawnedBuildings.Remove(delete.BuildingId);
                    _replacedBuildings.Add(delete.BuildingId);
                    _buildingGridDirty = true;
                }
                break;
            case ProduceUnitCommand produce:
                EnqueueProduction(produce);
                break;
            case AdvanceAgeCommand age:
                BeginAge(age);
                break;
            case ResearchCommand research:
                BeginResearch(research);
                break;
            case TradeCommand trade:
                BeginTrade(trade);
                break;
            case CancelProductionCommand cancel:
                CancelProduction(cancel);
                break;
        }
    }

    // Lệnh đi, dừng, giữ vị trí hoặc thu thập hủy việc đang làm. Hàng đang mang giữ nguyên.
    private void CancelJobs(int playerId, int[] ids)
    {
        foreach (int id in ids.Distinct())
            if (Units.TryGetValue(id, out var unit) && unit.PlayerId == playerId)
                Units[id] = unit with
                {
                    GatheringResourceId = null, GatheringBuildingId = null, GatherType = null, GatherWorksiteId = 0, GatherDropOffId = null, GatherRetryTick = 0, GatherNeedsSearch = false, GatherOrder = null, PreviousWork = null, ConstructionBuildingId = null, IsRepairing = false,
                    BuildOrder = Array.Empty<int>(), FarmWorkOrder = null,
                    Combat = CombatIntent.Reset(unit),
                    AttackTargetId = null, AttackOrdered = false, AttackMarching = false, AttackPauseTicks = 0,
                    DeployCredit = 0f,
                    PatrolPoints = Array.Empty<SimVec3>(), PatrolIndex = 0,
                };

    }

    private void PlaceBuilding(BuildCommand build,int wallLineId=0)
    {
        if (!Data.TryGetBuilding(build.BuildingType, out var def))
        {
            ReportAlert(new AlertEvent { Type = AlertEventType.Error, Message = "Không có loại công trình này" });
            return;
        }
        if (def.Age > TechTreeSystem.Current(this, build.PlayerId))
        {
            ReportAlert(new AlertEvent { Type = AlertEventType.Error, Message = "Chưa tới thời đại này" });
            return;
        }
        if (!PlacementSystem.IsValid(this, build.Position, build.BuildingType, build.PlayerId))
        {
            ReportAlert(new AlertEvent { Type = AlertEventType.Error, Message = "Không thể đặt công trình ở đây" });
            return;
        }
        var builders = EligibleBuilders(build).ToList();
        if (build.Append && builders.Count > 0 && builders.All(unit => Working(unit) && unit.BuildOrder.Length >= ConstructionSystem.MaxBuildQueue))
        {
            ReportAlert(new AlertEvent { Type = AlertEventType.Error, Message = "Hàng xây đã đầy" });
            return;
        }
        Stockpiles.TryGetValue(build.PlayerId, out var pile);
        pile ??= new Stockpile { PlayerId = build.PlayerId };
        if (!ResourceSystem.TrySpend(pile, def.Cost, out var paid, out var reason))
        {
            ReportAlert(new AlertEvent { Type = AlertEventType.Error, Message = reason ?? "Không đủ tài nguyên" });
            return;
        }
        Stockpiles[build.PlayerId] = paid;
        _paidStockpiles.Add(build.PlayerId);

        // Empty fields retain their dirt stamp until a successful placement replaces them.
        foreach (var old in Buildings.Values.Where(b => b.IsDepletedFarm
            && Data.TryGetBuilding(b.BuildingType, out var oldDef)
            && PlacementSystem.HitsBox(build.Position, def.FootprintX, def.FootprintZ,
                b.Position, oldDef.FootprintX, oldDef.FootprintZ)).ToList())
        {
            Buildings.Remove(old.BuildingId);
            WalkGrid?.ClearEntity(old.BuildingId);
            _spawnedBuildings.Remove(old.BuildingId);
            _replacedBuildings.Add(old.BuildingId);
            _buildingGridDirty = true;
        }

        int id = SpawnBuilding(new BuildingState
        {
            PlayerId = build.PlayerId,
            BuildingType = def.BuildingType,
            WallLineId = wallLineId,
            Position = build.Position with { Y = WalkGrid?.SampleHeight(build.Position) ?? build.Position.Y },
            RotationY = build.RotationY,
            MaxHp = TechTreeSystem.BuildingMaxHp(this, build.PlayerId, def),
            CurrentHp = 1,
            Armor = def.Armor,
            LineOfSight = def.LineOfSight,
            Status = BuildingStatus.UnderConstruction,
            ExitOffset = def.ExitOffset,
            PaidCost = def.Cost,
        });
        foreach (var unit in builders)
        {
            if (build.Append && Working(unit))
            {
                if (unit.BuildOrder.Contains(id) || unit.BuildOrder.Length >= ConstructionSystem.MaxBuildQueue)
                    continue;
                Units[unit.UnitId] = unit with { BuildOrder = unit.BuildOrder.Append(id).ToArray(),
                    FarmWorkOrder = FarmOrder(unit, build.Append, def.BuildingType == "farm", id) };
                _dirtyUnits.Add(unit.UnitId);
                continue;
            }
            Units[unit.UnitId] = unit with
            {
                ConstructionBuildingId = id,
                PreviousWork = WorkerJobRecovery.Remember(unit).PreviousWork,
                Combat = CombatIntent.Reset(unit),
                BuildOrder = build.Append ? PendingSites(unit, id) : Array.Empty<int>(),
                FarmWorkOrder = FarmOrder(unit, build.Append, def.BuildingType == "farm", id),
                IsRepairing = false,
                GatheringResourceId = null,
                GatheringBuildingId = null,
                GatherType = null, GatherWorksiteId = 0, GatherDropOffId = null, GatherRetryTick = 0, GatherNeedsSearch = false, GatherOrder = null,
                AttackTargetId = null,
                AttackOrdered = false,
                PatrolPoints = Array.Empty<SimVec3>(),
                PatrolIndex = 0,
            };
            _dirtyUnits.Add(unit.UnitId);
        }
    }

    private IEnumerable<UnitState> EligibleBuilders(BuildCommand build)
    {
        foreach (int unitId in (build.UnitIds ?? Array.Empty<int>()).Distinct().Order())
        {
            if (!Units.TryGetValue(unitId, out var unit) || unit.PlayerId != build.PlayerId || unit.Behavior == UnitBehavior.Dead)
                continue;
            if (!Data.TryGetUnit(unit.UnitType, out var unitDef) || !unitDef.IsGatherer)
                continue;
            yield return unit;
        }
    }

    private static int[]? FarmOrder(UnitState unit, bool append, bool farm, int id)
    {
        var order = append ? unit.FarmWorkOrder ?? [] : [];
        if (farm) return order.Append(id).Distinct().ToArray();
        return order.Length > 0 ? order : null;
    }

    private bool Working(UnitState unit)
    {
        if (unit.ConstructionBuildingId is not int id || !Buildings.TryGetValue(id, out var building) || building.CurrentHp <= 0)
            return false;
        if (unit.IsRepairing)
            return building.Status == BuildingStatus.Complete && building.CurrentHp < building.MaxHp;
        return building.Status == BuildingStatus.UnderConstruction && building.CurrentHp < building.MaxHp;
    }

    private int[] PendingSites(UnitState unit, int except)
    {
        return unit.BuildOrder.Where(site => site != except && Buildings.TryGetValue(site, out var building)
            && building.Status == BuildingStatus.UnderConstruction && building.CurrentHp > 0 && building.CurrentHp < building.MaxHp).ToArray();
    }

    private void AssignRepair(RepairCommand repair)
    {
        if (!Buildings.TryGetValue(repair.BuildingId, out var building) || building.PlayerId != repair.PlayerId || !building.IsInteractable)
        {
            ReportAlert(new AlertEvent { Type = AlertEventType.Error, Message = "Không thể sửa công trình này" });
            return;
        }
        bool resume = building.Status == BuildingStatus.UnderConstruction
            && building.CurrentHp > 0 && building.CurrentHp < building.MaxHp;
        bool heal = building.Status == BuildingStatus.Complete && building.CurrentHp < building.MaxHp;
        if (!resume && !heal)
        {
            ReportAlert(new AlertEvent { Type = AlertEventType.Error, Message = "Công trình không cần sửa" });
            return;
        }
        var remainingSites=resume ? WallConstructionPlan.Remaining(Buildings,building) : Array.Empty<int>();
        foreach (int unitId in (repair.UnitIds ?? Array.Empty<int>()).Distinct().Order())
        {
            if (!Units.TryGetValue(unitId, out var unit) || unit.PlayerId != repair.PlayerId || unit.Behavior == UnitBehavior.Dead)
                continue;
            if (!Data.TryGetUnit(unit.UnitType, out var unitDef) || !unitDef.IsGatherer)
                continue;
            Units[unitId] = unit with
            {
                ConstructionBuildingId = repair.BuildingId,
                PreviousWork = WorkerJobRecovery.Remember(unit).PreviousWork,
                Combat = CombatIntent.Reset(unit),
                BuildOrder = remainingSites,
                FarmWorkOrder = resume && building.BuildingType == "farm" ? [building.BuildingId] : null,
                IsRepairing = heal,
                GatheringResourceId = null,
                GatheringBuildingId = null,
                GatherType = null, GatherWorksiteId = 0, GatherDropOffId = null, GatherRetryTick = 0, GatherNeedsSearch = false, GatherOrder = null,
                AttackTargetId = null,
                AttackOrdered = false,
                PatrolPoints = Array.Empty<SimVec3>(),
                PatrolIndex = 0,
            };
            _dirtyUnits.Add(unitId);
        }
    }

    private void BeginResearch(ResearchCommand research)
    {
        if (!TechTreeSystem.TryBegin(this, research, _spawnedBuildings, _paidStockpiles, out var error))
            ReportAlert(new AlertEvent { Type = AlertEventType.Error, Message = error ?? "Không thể nghiên cứu" });
    }

    private void BeginTrade(TradeCommand trade)
    {
        if (!TradeSystem.TryTrade(this, trade, _paidStockpiles, out var error))
            ReportAlert(new AlertEvent { Type = AlertEventType.Error, Message = error ?? "Không thể giao dịch" });
    }

    private void BeginAge(AdvanceAgeCommand age)
    {
        if (!TechTreeSystem.TryBegin(this, age.PlayerId, out var error))
        {
            ReportAlert(new AlertEvent { Type = AlertEventType.Error, Message = error ?? "Không thể lên đời" });
            return;
        }
        _paidStockpiles.Add(age.PlayerId);
    }

    private void EnqueueProduction(ProduceUnitCommand produce)
    {
        if (!ProductionQueueSystem.TryEnqueue(this, produce, _spawnedBuildings, _paidStockpiles, out var error))
            ReportAlert(new AlertEvent { Type = AlertEventType.Error, Message = error ?? "Không thể đào tạo" });
    }

    private void CancelProduction(CancelProductionCommand cancel)
    {
        if (cancel.QueueIndex < 0)
        {
            if (!TechTreeSystem.TryCancel(this, cancel.PlayerId, cancel.BuildingId, _spawnedBuildings, _paidStockpiles, out var researchError))
                ReportAlert(new AlertEvent { Type = AlertEventType.Error, Message = researchError ?? "Không thể hủy" });
            return;
        }
        if (!ProductionQueueSystem.TryCancel(this, cancel, _spawnedBuildings, _paidStockpiles, out var error))
            ReportAlert(new AlertEvent { Type = AlertEventType.Error, Message = error ?? "Không thể hủy" });
    }

    private void ApplyFormation(SetFormationCommand formation)
    {
        int groupId = CurrentTick;
        int width = formation.RankWidth;
        if (formation.Formation == FormationType.Custom && width <= 0)
            width = Math.Max(1, (int)MathF.Ceiling(MathF.Sqrt(formation.UnitIds.Length)));
        foreach (int id in formation.UnitIds.Distinct().Order())
        {
            if (!Units.TryGetValue(id, out var unit) || unit.PlayerId != formation.PlayerId)
                continue;
            Units[id] = unit with
            {
                CurrentFormation = formation.Formation,
                FormationGroupId = groupId,
                RankWidth = width,
            };
            _dirtyUnits.Add(id);
        }
    }

    public bool TrySetBuildingHp(int buildingId, int currentHp)
    {
        if (!Buildings.TryGetValue(buildingId, out var building))
            return false;
        Buildings[buildingId] = building with { CurrentHp = Math.Clamp(currentHp, 0, building.MaxHp), RepairCredit = 0f };
        _spawnedBuildings.Add(buildingId);
        return true;
    }

    private void AssignPatrol(PatrolCommand patrol, List<MovementDirective> directives)
    {
        if (patrol.Waypoints is not { Length: >= 2 })
        {
            ReportAlert(new AlertEvent { Type = AlertEventType.Error, Message = "Cần ít nhất 2 điểm tuần tra" });
            return;
        }
        var points = patrol.Waypoints.ToArray();
        foreach (int id in patrol.UnitIds.Distinct().Order())
        {
            if (!Units.TryGetValue(id, out var unit) || unit.PlayerId != patrol.PlayerId || unit.Behavior == UnitBehavior.Dead)
                continue;
            int index = SimVec3.DistanceXZ(unit.Position, points[0]) <= PatrolSystem.ArriveRadius ? 1 : 0;
            Units[id] = unit with
            {
                PatrolPoints = points,
                PreviousWork = null,
                FarmWorkOrder = null,
                Combat = CombatIntent.Reset(unit) with { Order = UnitOrder.Patrol },
                PatrolIndex = index,
                Behavior = UnitBehavior.Patrolling,
                GatheringResourceId = null,
                GatheringBuildingId = null,
                GatherType = null, GatherWorksiteId = 0, GatherDropOffId = null, GatherRetryTick = 0, GatherNeedsSearch = false, GatherOrder = null,
                ConstructionBuildingId = null,
                BuildOrder = Array.Empty<int>(),
                IsRepairing = false,
                AttackTargetId = null,
                AttackOrdered = false,
                AttackPauseTicks = 0,
            };
            _dirtyUnits.Add(id);
            directives.Add(new MoveUnits(new[] { id }, points[index]));
        }
    }

    private void AssignAttack(AttackCommand attack, List<MovementDirective> directives)
    {
        bool unitTarget = Units.TryGetValue(attack.TargetId, out var target) && target.CurrentHp > 0 && target.PlayerId != attack.PlayerId;
        bool buildingTarget = !unitTarget && Buildings.TryGetValue(attack.TargetId, out var site)
            && site.IsInteractable && site.PlayerId != attack.PlayerId;
        if (!unitTarget && !buildingTarget)
        {
            ReportAlert(new AlertEvent { Type = AlertEventType.Error, Message = "Không có mục tiêu" });
            return;
        }
        foreach (int unitId in attack.UnitIds.Distinct().Order())
        {
            if (!Units.TryGetValue(unitId, out var unit) || unit.PlayerId != attack.PlayerId || unit.Behavior == UnitBehavior.Dead)
                continue;
            if (!Data.TryGetUnit(unit.UnitType, out var def) || !def.CanAttack)
                continue;
            Units[unitId] = unit with
            {
                AttackTargetId = attack.TargetId,
                PreviousWork = null,
                FarmWorkOrder = null,
                Combat = CombatIntent.Reset(unit) with { Order = UnitOrder.Attack, CommandTargetId = attack.TargetId,
                    ProgressTick = CurrentTick, EngagementTick = CurrentTick, ProgressPosition = unit.Position },
                AttackOrdered = true,
                AttackMarching = false,
                AttackPauseTicks = 0,
                GatheringResourceId = null,
                GatheringBuildingId = null,
                GatherType = null, GatherWorksiteId = 0, GatherDropOffId = null, GatherRetryTick = 0, GatherNeedsSearch = false, GatherOrder = null,
                ConstructionBuildingId = null,
                BuildOrder = Array.Empty<int>(),
                IsRepairing = false,
                PatrolPoints = Array.Empty<SimVec3>(),
                PatrolIndex = 0,
            };
            _dirtyUnits.Add(unitId);
        }
        // Grid-backed armies share a march route. Individual engagement begins
        // when each soldier reaches weapon range or finishes its march leg.
        if (buildingTarget && Paths is GridBackedPathService)
        {
            var soldiers = attack.UnitIds.Distinct().Order()
                .Where(id => Units.TryGetValue(id, out var u) && u.PlayerId == attack.PlayerId
                    && u.AttackTargetId == attack.TargetId && u.CurrentHp > 0).Select(id => Units[id]).ToArray();
            if (soldiers.Length > 1)
            {
                var building = Buildings[attack.TargetId];
                float fx = 4, fz = 4;
                if (Data.TryGetBuilding(building.BuildingType, out var definition))
                { fx = definition.FootprintX; fz = definition.FootprintZ; }
                var marchers = soldiers.Where(u => ResourceSystem.DistanceToFootprint(u.Position,
                    building.Position, fx, fz) > u.AttackRange).ToArray();
                if (marchers.Length > 0)
                {
                    var center = new SimVec3(marchers.Average(u => u.Position.X), 0, marchers.Average(u => u.Position.Z));
                    var destination = ResourceSystem.StandPoint(marchers[0] with { Position = center }, building.Position, fx, fz);
                    destination = Paths.FindNearestReachable(destination);
                    foreach (var u in marchers)
                        Units[u.UnitId] = u with { AttackMarching = true, Behavior = UnitBehavior.Moving,
                            TargetPosition = destination, Waypoints = Array.Empty<SimVec3>() };
                    directives.Add(new MoveUnits(marchers.Select(u => u.UnitId).ToArray(), destination,
                        Priority: _opponents.Any(p => p.PlayerId == attack.PlayerId) ? 0 : 1));
                }
            }
        }
    }

    private void AssignFarm(GatherCommand gather)
    {
        if (!Buildings.TryGetValue(gather.BuildingId, out var building) || building.PlayerId != gather.PlayerId || building.Status != BuildingStatus.Complete)
        {
            ReportAlert(new AlertEvent { Type = AlertEventType.Error, Message = "Không thể thu thập tại công trình này" });
            return;
        }
        if (!Data.TryGetBuilding(building.BuildingType, out var site) || site.FoodPerTick <= 0 || building.FoodRemaining == 0)
        {
            ReportAlert(new AlertEvent { Type = AlertEventType.Error, Message = "Công trình này không có lương thực" });
            return;
        }
        const float nearbyFarmRadius = 24f;
        var occupied = gather.Distribute
            ? Units.Values.Where(u => u.CurrentHp > 0 && u.Behavior != UnitBehavior.Dead && u.GatheringBuildingId is not null)
                .Select(u => u.GatheringBuildingId!.Value).ToHashSet()
            : new HashSet<int>();
        var available = gather.Distribute
            ? Buildings.Values.Where(b => b.PlayerId == gather.PlayerId && b.BuildingType == building.BuildingType
                && b.Status == BuildingStatus.Complete && b.CurrentHp > 0 && b.CurrentHp >= b.MaxHp
                && b.FoodRemaining != 0 && SimVec3.DistanceXZ(b.Position, building.Position) <= nearbyFarmRadius
                && !occupied.Contains(b.BuildingId)).ToList()
            : new List<BuildingState>();
        foreach (int id in gather.UnitIds.Distinct()
            .OrderBy(id => Units.TryGetValue(id, out var u) ? SimVec3.DistanceXZ(u.Position, building.Position) : float.MaxValue)
            .ThenBy(id => id))
        {
            if (!Units.TryGetValue(id, out var unit) || unit.PlayerId != gather.PlayerId || unit.CurrentHp <= 0 || unit.Behavior == UnitBehavior.Dead)
                continue;
            if (!Data.TryGetUnit(unit.UnitType, out var def) || !def.IsGatherer)
                continue;
            var target = building;
            if (gather.Distribute)
            {
                // Keep farmers already working this cluster and reserve every active
                // assignment, including workers walking to a field or depositing food.
                if (unit.GatheringBuildingId is int current && Buildings.TryGetValue(current, out var farm)
                    && farm.PlayerId == gather.PlayerId && farm.BuildingType == building.BuildingType
                    && farm.Status == BuildingStatus.Complete && farm.FoodRemaining != 0
                    && SimVec3.DistanceXZ(farm.Position, building.Position) <= nearbyFarmRadius)
                    continue;
                var free = available.OrderBy(b => b.BuildingId == building.BuildingId ? 0 : 1)
                    .ThenBy(b => SimVec3.DistanceXZ(unit.Position, b.Position)).ThenBy(b => b.BuildingId).FirstOrDefault();
                if (free is null) continue; // Extra workers retain their previous jobs.
                target = free;
                available.Remove(free);
            }
            Units[id] = unit with
            {
                GatheringBuildingId = target.BuildingId,
                FarmWorkOrder = null,
                PreviousWork = new WorkerJobMemory(ResourceType.Food, target.Position, FarmId: target.BuildingId),
                Combat = CombatIntent.Reset(unit),
                GatheringResourceId = null,
                GatherType = ResourceType.Food,
                GatherAnchor = target.Position,
                GatherWorksiteId = 0, GatherDropOffId = null, GatherRetryTick = 0, GatherNeedsSearch = false, GatherOrder = null,
                ConstructionBuildingId = null,
                BuildOrder = Array.Empty<int>(),
                IsRepairing = false,
                AttackTargetId = null,
                AttackOrdered = false,
                PatrolPoints = Array.Empty<SimVec3>(),
                PatrolIndex = 0,
            };
            _dirtyUnits.Add(id);
        }
    }

    private void AssignGather(GatherCommand gather)
    {
        Gathering.PrioritizeOrder();
        if (gather.BuildingId > 0)
        {
            AssignFarm(gather);
            return;
        }
        if (!Resources.ContainsKey(gather.ResourceId))
            return;
        foreach (int id in gather.UnitIds.Distinct().Order())
        {
            if (!Units.TryGetValue(id, out var unit) || unit.PlayerId != gather.PlayerId || unit.Behavior == UnitBehavior.Dead)
                continue;
            if (!Data.TryGetUnit(unit.UnitType, out var def))
                continue;
            var node = Resources[gather.ResourceId];
            if (!ResourceSystem.CanGatherNode(def, unit.UnitType, node.Type))
                continue;
            Units[id] = unit with
            {
                GatheringResourceId = node.ResourceId, GatheringBuildingId = null, GatherType = node.Type, GatherAnchor = node.Position,
                FarmWorkOrder = null,
                PreviousWork = node.Type == ResourceType.Relic ? null : new WorkerJobMemory(node.Type, node.Position, node.ResourceId, node.WorksiteId),
                GatherWorksiteId = node.WorksiteId, GatherDropOffId = null, GatherRetryTick = 0,
                GatherNeedsSearch = node.Type != ResourceType.Relic,
                GatherOrder = node.Type == ResourceType.Relic ? null : new GatherOrderState(node.Position),
                GatherMilli = 0,
                Behavior = UnitBehavior.Idle, Waypoints = Array.Empty<SimVec3>(), WaypointIndex = 0,
                StuckTicks = 0, ProgressMark = float.MaxValue,
                Combat = CombatIntent.Reset(unit),
                ConstructionBuildingId = null, BuildOrder = Array.Empty<int>(), IsRepairing = false, AttackTargetId = null, AttackOrdered = false,
                PatrolPoints = Array.Empty<SimVec3>(), PatrolIndex = 0,
            };
            _dirtyUnits.Add(id);
        }
    }

    private void AddOwned(int playerId, int[] ids, Action<int[]> add)
    {
        var owned = ids.Distinct().Order().Where(id =>
            Units.TryGetValue(id, out var unit) && unit.PlayerId == playerId && unit.Behavior != UnitBehavior.Dead).ToArray();
        if (owned.Length > 0)
            add(owned);
    }

    private static UnitState CopyUnit(UnitState unit) => unit with
    {
        Waypoints = unit.Waypoints.ToArray(), PatrolPoints = unit.PatrolPoints.ToArray(),
        BuildOrder = unit.BuildOrder.ToArray(), DamageBonus = new(unit.DamageBonus),
        FarmWorkOrder = unit.FarmWorkOrder?.ToArray(),
        DamageBonusVsUnitType = new(unit.DamageBonusVsUnitType),
    };
    private static BuildingState CopyBuilding(BuildingState building) => building with
    {
        AssignedVillagerIds = building.AssignedVillagerIds.ToList(),
        ConstructionQueue = building.ConstructionQueue.ToList(),
    };
    private static TechTreeState CopyTechTree(TechTreeState tree) => tree with
    { CompletedResearch = new(tree.CompletedResearch, tree.CompletedResearch.Comparer) };

    public WorldSnapshot Capture(float gameSpeed) => new()
    {
        TickNumber = CurrentTick,
        Terrain = Terrain,
        GameSpeedMultiplier = gameSpeed,
        NextEntityId = _nextEntityId,
        IsFinished = IsFinished,
        MatchPlayers = MatchPlayers.OrderBy(id => id).ToList(),
        Opponents = _opponents.Select(pair => new AiSnapshot(pair.PlayerId, pair.Controller.Difficulty, pair.Controller.LastAttackTick)
            { KnownBuildings = pair.Controller.KnownBuildings.Count > 0 ? pair.Controller.KnownBuildings.ToList() : null,
                ExplorationIndex = pair.Controller.ExplorationIndex }).ToList(),
        Units = Units.Values.Select(CopyUnit).ToList(),
        Buildings = Buildings.Values.Select(CopyBuilding).ToList(),
        Resources = Resources.Values.ToList(),
        Stockpiles = Stockpiles.Values.ToList(),
        TechTrees = TechTrees.Values.Select(CopyTechTree).ToList(),
        FogStates = FogStates.Select(f => f with { PixelData = f.PixelData.ToArray() }).ToList(),
        WinConfig = WinConfig,
        VictoryHolds = MatchPlayers.OrderBy(id => id).Select(id => new PlayerVictoryHold(
            id,
            HeldRelics.TryGetValue(id, out var relics) ? relics : 0,
            WonderHoldSeconds.TryGetValue(id, out var wonder) ? wonder : 0f,
            RelicHoldSeconds.TryGetValue(id, out var relicHold) ? relicHold : 0f)).ToList(),
    };

    public void Restore(WorldSnapshot snapshot)
    {
        _constructionApproaches.Clear();
        _movement.Reset();
        Gathering.Worksites.Dirty = true;
        _buildingGridDirty = _resourceGridDirty = true;
        Gathering.Recovery.Clear();
        Gathering.Workspace.Clear();
        WalkGrid?.ClearEntities();
        if (snapshot.Terrain is not null || Terrain is not null)
        {
            Terrain = snapshot.Terrain;
            float half = Terrain is null ? Math.Max(WalkGrid?.Width ?? 128, WalkGrid?.Depth ?? 128) * (WalkGrid?.CellSize ?? 0.5f) * 0.5f
                : Math.Max(Terrain.SizeX, Terrain.SizeZ) * 0.5f;
            WalkGrid = WalkabilityGrid.OpenFlat(half, MapSpawner.WalkCellSize);
            Terrain?.Apply(WalkGrid);
            Paths = new GridBackedPathService(Paths is GridBackedPathService wrapped ? wrapped.Inner : Paths, WalkGrid);
            ReplaceMovement(new DefaultMovementAlgorithm(Paths));
        }
        Units.Clear();
        Buildings.Clear();
        _replacedBuildings.Clear();
        Resources.Clear();
        Stockpiles.Clear();
        TechTrees.Clear();
        FogStates.Clear();
        FogBufferPool.Clear();
        FogBufferWidth = 0;
        FogBufferDepth = 0;
        MatchPlayers.Clear();
        HeldRelics.Clear();
        WonderHoldSeconds.Clear();
        RelicHoldSeconds.Clear();
        _opponents.Clear();
        _dirtyUnits.Clear();
        _movedUnits.Clear();
        _published.Clear();
        _pendingAlerts.Clear();
        foreach (var unit in snapshot.Units)
        {
            var restored = CopyUnit(unit);
            if (Terrain is not null && WalkGrid is { } ground)
                restored = restored with { Position = restored.Position with { Y = ground.SampleHeight(restored.Position) } };
            Units[unit.UnitId] = restored;
        }
        foreach (var building in snapshot.Buildings)
        {
            Buildings[building.BuildingId] = InitializeFood(CopyBuilding(building));
            BlockBuilding(Buildings[building.BuildingId]);
        }
        foreach (var resource in snapshot.Resources)
        {
            Resources[resource.ResourceId] = resource;
            BlockResource(resource);
        }
        foreach (var pile in snapshot.Stockpiles)
            Stockpiles[pile.PlayerId] = pile;
        foreach (var tech in snapshot.TechTrees)
            TechTrees[tech.PlayerId] = CopyTechTree(tech);
        FogStates.AddRange(snapshot.FogStates.Select(f => f with { PixelData = f.PixelData.ToArray() }));
        foreach (int player in snapshot.MatchPlayers)
            MatchPlayers.Add(player);
        foreach (var hold in snapshot.VictoryHolds)
        {
            if (hold.HeldRelics > 0)
                HeldRelics[hold.PlayerId] = hold.HeldRelics;
            if (hold.WonderHoldSeconds > 0f)
                WonderHoldSeconds[hold.PlayerId] = hold.WonderHoldSeconds;
            if (hold.RelicHoldSeconds > 0f)
                RelicHoldSeconds[hold.PlayerId] = hold.RelicHoldSeconds;
        }
        foreach (var ai in snapshot.Opponents)
        {
            var controller = new AIController(ai.Difficulty);
            controller.RestoreWave(ai.LastAttackTick);
            controller.RestoreKnowledge(ai.KnownBuildings, ai.ExplorationIndex);
            _opponents.Add((ai.PlayerId, controller));
        }
        WinConfig = snapshot.WinConfig;
        CurrentTick = snapshot.TickNumber;
        IsFinished = snapshot.IsFinished;
        int highest = 0;
        if (Units.Count > 0)
            highest = Math.Max(highest, Units.Keys.Max());
        if (Buildings.Count > 0)
            highest = Math.Max(highest, Buildings.Keys.Max());
        if (Resources.Count > 0)
            highest = Math.Max(highest, Resources.Keys.Max());
        _nextEntityId = Math.Max(snapshot.NextEntityId, highest + 1);
    }

    public SimulationDiff PresentState(float gameSpeed)
    {
        _published.Clear();
        foreach (var (id, unit) in Units)
            _published[id] = PublishedUnit.Of(unit);
        return new SimulationDiff
        {
            Tick = CurrentTick,
            GameSpeedMultiplier = gameSpeed,
            UpdatedUnits = Units.Values.ToList(),
            UpdatedBuildings = Buildings.Values.ToList(),
            UpdatedResources = Resources.Values.ToList(),
            UpdatedStockpiles = Stockpiles.Values.ToList(),
            UpdatedFogStates = FogStates.ToList(),
            PlayerAgeUpdates = TechTreeSystem.Publish(this),
            VictoryHoldUpdates = WinConditionSystem.Publish(this),
        };
    }

    public ulong ComputeStateHash()
    {
        ulong hash = 14695981039346656037UL;
        void Mix(int value) { unchecked { for (int i = 0; i < 4; i++) { hash ^= (byte)(value >> (i * 8)); hash *= 1099511628211UL; } } }
        void MixFloat(float value) => Mix(BitConverter.SingleToInt32Bits(value));
        Mix(CurrentTick);
        foreach (var u in Units.Values)
        {
            Mix(u.UnitId); Mix(u.PlayerId); MixFloat(u.Position.X); MixFloat(u.Position.Y); MixFloat(u.Position.Z);
            MixFloat(u.FacingY); Mix(u.WaypointIndex); Mix(u.Waypoints.Length); Mix(u.StuckTicks); Mix((int)u.Behavior); Mix(u.CurrentHp);
            Mix(u.CarriedAmount); Mix(u.GatheringResourceId ?? -1); Mix(u.GatheringBuildingId ?? -1); Mix(u.ConstructionBuildingId ?? -1); Mix(u.IsRepairing ? 1 : 0);
            if(u.CarriedFromFarm)Mix(949);
            Mix(u.BuildOrder.Length); foreach (int site in u.BuildOrder) Mix(site);
            if (u.FarmWorkOrder is { } farms) { Mix(950); Mix(farms.Length); foreach (int farm in farms) Mix(farm); }
            Mix(u.AttackTargetId ?? -1); Mix(u.AttackOrdered ? 1 : 0); Mix(u.AttackMarching ? 1 : 0); MixFloat(u.CooldownRemaining);
            Mix(u.Combat is null ? 0 : 1);
            if (u.Combat is { } combat)
            {
                Mix((int)combat.Order); Mix((int)combat.Stance); Mix(combat.CommandTargetId ?? -1);
                MixFloat(combat.Anchor.X); MixFloat(combat.Anchor.Z); Mix(combat.EngagementTick);
                Mix(combat.RejectedTargetId ?? -1); Mix(combat.RetryAfterTick); Mix(combat.ProgressTick);
                MixFloat(combat.ProgressPosition.X); MixFloat(combat.ProgressPosition.Z);
                Mix(combat.Goal is null ? 0 : 1); Mix(combat.LastSeenTarget is null ? 0 : 1);
                MixFloat(combat.Goal?.X ?? 0); MixFloat(combat.Goal?.Z ?? 0);
                MixFloat(combat.LastSeenTarget?.X ?? 0); MixFloat(combat.LastSeenTarget?.Z ?? 0);
                if(combat.ChaseGoal is SimVec3 chase){Mix(1);MixFloat(chase.X);MixFloat(chase.Y);MixFloat(chase.Z);Mix(combat.ChasePlanTick);}
            }
            Mix(u.PatrolIndex); Mix(u.PatrolPoints.Length);
            Mix((int)(u.CarriedResourceType ?? (ResourceType)(-1)));
            Mix((int)(u.GatherType ?? (ResourceType)(-1))); MixFloat(u.GatherAnchor.X); MixFloat(u.GatherAnchor.Z);
            Mix(u.GatherWorksiteId); Mix(u.GatherDropOffId ?? -1); Mix(u.GatherRetryTick); Mix(u.GatherNeedsSearch ? 1 : 0);
            if (u.GatherOrder is { } gatherOrder)
            {
                Mix(1); MixFloat(gatherOrder.Position.X); MixFloat(gatherOrder.Position.Y); MixFloat(gatherOrder.Position.Z);
                Mix(gatherOrder.Arriving ? 1 : 0);
            }
            if (u.PreviousWork is { } work)
            {
                Mix(947); Mix((int)work.Type); MixFloat(work.Anchor.X); MixFloat(work.Anchor.Y); MixFloat(work.Anchor.Z);
                Mix(work.ResourceId ?? -1); Mix(work.WorksiteId); Mix(work.FarmId ?? -1); Mix(work.Worked ? 1 : 0); Mix(work.RetryTick);
            }
        }
        foreach (var r in Resources.Values) { Mix(r.ResourceId); Mix(r.WorksiteId); Mix(r.Amount); }
        foreach (var b in Buildings.Values)
        {
            Mix(b.BuildingId); Mix(b.AttackTargetId ?? -1); Mix(b.AttackPauseTicks); MixFloat(b.CooldownRemaining);
            if (b.FoodRemaining is int remaining) { Mix(949); Mix(remaining); Mix(b.FoodCapacity); }
            if(b.WallLineId!=0){Mix(948);Mix(b.WallLineId);}
        }
        foreach (var (playerId, controller) in _opponents.OrderBy(p => p.PlayerId))
        {
            Mix(playerId); Mix(controller.LastAttackTick); Mix(controller.ExplorationIndex);
            foreach (var known in controller.KnownBuildings)
            {
                Mix(known.BuildingId);
                foreach (char letter in known.BuildingType) Mix(letter);
                MixFloat(known.Position.X); MixFloat(known.Position.Z);
            }
        }
        return hash;
    }
}
