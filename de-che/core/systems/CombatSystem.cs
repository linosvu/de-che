using DeChe.Core.Models;
using DeChe.Core.Movement;
using DeChe.Core.Simulation;

namespace DeChe.Core.Systems;

// Đánh cận chiến theo tầm XZ. Tầm xa đo khoảng cách 3D và cần đường nhìn trên navmesh.
public static class CombatSystem
{
    // Higher than automatic marching; these moves deliberately combine fire
    // with withdrawal and must survive attack-pose arbitration.
    private const int RetreatPriority = 2;
    public const float MeleeRangeLimit = 2f;

    public static int CalcDamage(int damage, int bonus, int armor) => Math.Max(1, damage + bonus - armor);

    public static float CalcHeightBonus(float deltaY) => deltaY > 10f ? 1.5f : deltaY > 5f ? 1.25f : 1f;

    public static int HitAmount(int damage, int bonus, int armor, float deltaY) =>
        Math.Max(1, (int)MathF.Floor(CalcDamage(damage, bonus, armor) * CalcHeightBonus(deltaY)));

    public static int HitAmount(UnitState attacker, UnitState target)
    {
        int bonus = attacker.DamageBonus.TryGetValue(target.ArmorClass, out var value) ? value : 0;
        if (attacker.DamageBonusVsUnitType != null && attacker.DamageBonusVsUnitType.TryGetValue(target.UnitType, out var typed))
            bonus += typed;
        int armor = target.Armor;
        if (attacker.AttackRange > MeleeRangeLimit)
            armor += target.ArmorVsRanged;
        return HitAmount(attacker.Damage, bonus, armor, attacker.Position.Y - target.Position.Y);
    }

    public static int HitAmount(UnitState attacker, BuildingState building)
    {
        int bonus = attacker.DamageBonus.TryGetValue(ArmorClass.Building, out var value) ? value : 0;
        return HitAmount(attacker.Damage, bonus, building.Armor, attacker.Position.Y - building.Position.Y);
    }

    public const int AcquireStride = 4;

    public static void Advance(WorldSimulation world, List<MovementDirective> directives, ISet<int> removedUnits, ISet<int> changedUnits, ISet<int> changedBuildings, ISet<int> removedBuildings, List<AlertEvent> alerts)
    {
        var doomed = new HashSet<int>();
        // SortedDictionary đã duyệt theo UnitId — chỉ ToList vì vòng lặp sửa Units.
        foreach (var seeded in world.Units.Values.ToList())
        {
            // Earlier attackers may already have damaged this unit in this tick.
            // Never publish intent/cooldown changes from the stale loop snapshot.
            var unit = world.Units[seeded.UnitId];
            if (unit.CurrentHp <= 0 || doomed.Contains(unit.UnitId))
                continue;
            if (unit.AttackPauseTicks > 0)
            {
                unit = unit with { AttackPauseTicks = unit.AttackPauseTicks - 1 };
                world.Units[unit.UnitId] = unit;
                changedUnits.Add(unit.UnitId);
                if (unit.AttackPauseTicks > 0)
                    continue;
            }
            if (!CanFight(world, unit))
                continue;
            if (!PrepareEngagement(world, ref unit, directives, changedUnits))
                continue;
            // Lệnh đi thường (không phải attack-move / A-click): ưu tiên đường đi của người chơi — không tự dừng đánh.
            if (ObeysPureMove(unit, directives))
                continue;
            if (unit.AttackTargetId is int locked
                && world.Buildings.TryGetValue(locked, out var site)
                && site.IsInteractable
                && site.PlayerId != unit.PlayerId)
            {
                FightBuilding(world, unit, site, directives, doomed, changedUnits, changedBuildings, removedBuildings, alerts);
                continue;
            }

            var current = world.Units[unit.UnitId];
            if (!TryChoose(world, current, out var target, out bool lost))
            {
                // Attack-move can finish at the edge of an occupied destination.
                // Once nearby units are gone, continue against visible buildings
                // rather than parking under their fire until the next AI wave.
                if (!lost && TryAcquireBuilding(world, current, changedUnits, out var acquiredBuilding))
                {
                    FightBuilding(world, world.Units[current.UnitId], acquiredBuilding, directives, doomed,
                        changedUnits, changedBuildings, removedBuildings, alerts);
                    continue;
                }
                if (lost && !TryResumeMove(world, changedUnits, directives, current))
                    Park(world, changedUnits, directives, current);
                continue;
            }

            if (current.AttackTargetId != target.UnitId)
            {
                var intent = CombatIntent.Of(current);
                current = current with { AttackOrdered = current.AttackOrdered && intent.CommandTargetId == target.UnitId,
                    Combat = intent with { Anchor = intent.Order == UnitOrder.None ? current.Position : intent.Anchor,
                        EngagementTick = world.CurrentTick, LastSeenTarget = target.Position,
                        ProgressPosition = current.Position, ProgressTick = world.CurrentTick } };
                world.Units[current.UnitId] = current;
                changedUnits.Add(current.UnitId);
            }

            if (!InRange(world, current, target))
            {
                if (current.DeployCredit > 0f)
                {
                    world.Units[current.UnitId] = current with { DeployCredit = 0f };
                    changedUnits.Add(current.UnitId);
                    current = world.Units[current.UnitId];
                }
                if (current.AttackOrdered || InSight(world, current, target))
                {
                    if (!current.AttackOrdered && current.AttackTargetId != target.UnitId)
                    {
                        world.Units[current.UnitId] = current with { AttackTargetId = target.UnitId };
                        changedUnits.Add(current.UnitId);
                        current = world.Units[current.UnitId];
                    }
                    Chase(world, directives, current, target, !current.AttackOrdered && HasPlayerGoal(directives, current));
                }
                else if (!TryResumeMove(world, changedUnits, directives, current))
                    Park(world, changedUnits, directives, current);
                continue;
            }

            float cooldown = current.CooldownRemaining - WorldSimulation.TickSeconds;
            bool acquired = current.AttackTargetId != target.UnitId;
            if (acquired || cooldown > 0f)
            {
                world.Units[current.UnitId] = Pose(current, target) with { CooldownRemaining = Math.Max(0f, cooldown) };
                changedUnits.Add(current.UnitId);
                continue;
            }

            if (TryDeploy(current, out var deploying))
            {
                world.Units[current.UnitId] = Pose(deploying, target);
                changedUnits.Add(current.UnitId);
                continue;
            }

            int hp = target.CurrentHp - HitAmount(current, target);
            if (hp <= 0)
            {
                world.Units[target.UnitId] = target with { CurrentHp = 0 };
                doomed.Add(target.UnitId);
                alerts.Add(new AlertEvent { Type = AlertEventType.UnitUnderAttack, EntityId = target.UnitId, PlayerId = target.PlayerId, WorldPosition = target.Position, Message = "Đơn vị bị tiêu diệt" });
            }
            else
            {
                world.Units[target.UnitId] = target with { CurrentHp = hp };
                changedUnits.Add(target.UnitId);
                alerts.Add(new AlertEvent
                {
                    Type = AlertEventType.UnitUnderAttack, EntityId = target.UnitId, PlayerId = target.PlayerId, WorldPosition = target.Position, Message = "Đơn vị bị tấn công",
                });
            }
            world.Units[current.UnitId] = Pose(current, target) with { CooldownRemaining = current.Cooldown };
            changedUnits.Add(current.UnitId);
        }

        // Combat runs after player/AI commands. An old march issued earlier in
        // this same tick must not overwrite a newly accepted attack pose.
        for(int i=directives.Count-1;i>=0;i--)
            if(directives[i] is MoveUnits move && move.Priority!=RetreatPriority)
            {
                var ids=move.UnitIds.Where(id=>!world.Units.TryGetValue(id,out var u)||u.Behavior!=UnitBehavior.Attacking
                    ||u.Combat?.Order==UnitOrder.Move).ToArray();
                if(ids.Length==0)directives.RemoveAt(i);
                else if(ids.Length!=move.UnitIds.Length)directives[i]=move with{UnitIds=ids};
            }

        ShootFromBuildings(world, doomed, changedUnits, changedBuildings, alerts);

        if (doomed.Count == 0)
            return;
        foreach (int id in doomed)
        {
            if (world.Units.TryGetValue(id, out var fallen)
                && fallen.CarriedResourceType == ResourceType.Relic
                && fallen.CarriedAmount > 0)
            {
                world.SpawnResource(new ResourceNodeState
                {
                    Type = ResourceType.Relic,
                    Position = fallen.Position,
                    Amount = fallen.CarriedAmount,
                    FootprintX = 1f,
                    FootprintZ = 1f,
                });
            }
            world.Units.Remove(id);
            removedUnits.Add(id);
        }
        foreach (var unit in world.Units.Values.Where(u => u.AttackTargetId is int id && doomed.Contains(id)).ToList())
        {
            if (!TryResumeMove(world, changedUnits, directives, unit))
                Park(world, changedUnits, directives, unit);
        }
        foreach (var building in world.Buildings.Values.Where(b => b.AttackTargetId is int id && doomed.Contains(id)).ToList())
            ParkBuilding(world, changedBuildings, building);
    }

    // Công trình Complete có khóa attack bắn kẻ địch gần nhất theo XZ. Không di chuyển.
    private static void ShootFromBuildings(WorldSimulation world, HashSet<int> doomed, ISet<int> changedUnits, ISet<int> changedBuildings, List<AlertEvent> alerts)
    {
        foreach (var seeded in world.Buildings.Values.ToList())
        {
            var building = world.Buildings[seeded.BuildingId];
            if (building.Status != BuildingStatus.Complete || building.CurrentHp <= 0)
                continue;
            if (!world.Data.TryGetBuilding(building.BuildingType, out var def) || def.Attack is not { } attack)
                continue;
            if (building.AttackPauseTicks > 0)
            {
                building = building with { AttackPauseTicks = building.AttackPauseTicks - 1 };
                world.Buildings[building.BuildingId] = building;
                changedBuildings.Add(building.BuildingId);
                if (building.AttackPauseTicks > 0)
                    continue;
            }

            var target = NearestBuildingTarget(world, building, attack.Range);
            if (target.UnitId == 0 || !world.Units.ContainsKey(target.UnitId))
            {
                if (building.AttackTargetId is not null)
                    ParkBuilding(world, changedBuildings, building);
                continue;
            }

            float cooldown = building.CooldownRemaining - WorldSimulation.TickSeconds;
            bool acquired = building.AttackTargetId != target.UnitId;
            if (acquired || cooldown > 0f)
            {
                world.Buildings[building.BuildingId] = building with
                {
                    AttackTargetId = target.UnitId,
                    CooldownRemaining = Math.Max(0f, cooldown),
                };
                changedBuildings.Add(building.BuildingId);
                continue;
            }

            int hp = target.CurrentHp - HitAmount(attack.Damage, 0, target.Armor, building.Position.Y - target.Position.Y);
            changedUnits.Add(target.UnitId);
            if (hp <= 0)
            {
                world.Units[target.UnitId] = target with { CurrentHp = 0 };
                doomed.Add(target.UnitId);
                alerts.Add(new AlertEvent { Type = AlertEventType.UnitUnderAttack, EntityId = target.UnitId, PlayerId = target.PlayerId, WorldPosition = target.Position, Message = "Đơn vị bị tiêu diệt" });
            }
            else
            {
                world.Units[target.UnitId] = target with { CurrentHp = hp };
                alerts.Add(new AlertEvent
                {
                    Type = AlertEventType.UnitUnderAttack, EntityId = target.UnitId, PlayerId = target.PlayerId, WorldPosition = target.Position, Message = "Đơn vị bị tấn công",
                });
            }
            world.Buildings[building.BuildingId] = building with
            {
                AttackTargetId = target.UnitId,
                CooldownRemaining = attack.Cooldown,
            };
            changedBuildings.Add(building.BuildingId);
        }
    }

    private static UnitState NearestBuildingTarget(WorldSimulation world, BuildingState building, float range)
    {
        if (world.TryNearestEnemy(building.PlayerId, building.Position, range, out int id, out _,
                candidate => world.Units.TryGetValue(candidate, out var live) && live.CurrentHp > 0
                    && Sees(world, building.Position, live.Position))
            && world.Units.TryGetValue(id, out var other) && other.CurrentHp > 0)
            return other;
        return new UnitState();
    }

    private static void ParkBuilding(WorldSimulation world, ISet<int> changed, BuildingState building)
    {
        var current = world.Buildings[building.BuildingId];
        world.Buildings[current.BuildingId] = current with { AttackTargetId = null, AttackPauseTicks = 1 };
        changed.Add(current.BuildingId);
    }

    // Đánh công trình theo khoảng cách tới cạnh footprint. Nhà đang xây về 0 máu thì để tick sau hoàn tiền.
    private static void FightBuilding(
        WorldSimulation world, UnitState unit, BuildingState building, List<MovementDirective> directives, HashSet<int> doomed,
        ISet<int> changedUnits, ISet<int> changedBuildings, ISet<int> removedBuildings, List<AlertEvent> alerts)
    {
        if (unit.AttackMarching && unit.Behavior is not (UnitBehavior.Moving or UnitBehavior.AttackMoving))
        {
            unit = unit with { AttackMarching = false };
            world.Units[unit.UnitId] = unit;
            changedUnits.Add(unit.UnitId);
        }
        float fx = 4f, fz = 4f;
        if (world.Data.TryGetBuilding(building.BuildingType, out var def))
        {
            fx = def.FootprintX;
            fz = def.FootprintZ;
        }
        if (unit.AttackRange > MeleeRangeLimit && Pressing(world, unit, out var enemy))
        {
            StepBack(world,directives, unit, enemy, building.Position, def?.Attack?.Range ?? 0f);
            HitUnit(world, world.Units[unit.UnitId], enemy, doomed, changedUnits, alerts);
            return;
        }
        if (!InBuildingRange(world, unit, building, fx, fz))
        {
            if (unit.DeployCredit > 0f)
            {
                world.Units[unit.UnitId] = unit with { DeployCredit = 0f };
                changedUnits.Add(unit.UnitId);
                unit = world.Units[unit.UnitId];
            }
            if (!unit.AttackOrdered && (!CanSeek(world, unit) || !WithinLeash(unit, building.Position)))
            {
                Park(world, changedUnits, directives, unit);
                return;
            }
            if (unit.Behavior == UnitBehavior.Moving && unit.Waypoints.Length > 0
                && world.Paths.IsWalkable(unit.Waypoints[^1])
                && ResourceSystem.DistanceToFootprint(unit.Waypoints[^1], building.Position, fx, fz) <= unit.AttackRange)
                return;
            if (unit.AttackMarching && unit.Behavior is UnitBehavior.Moving or UnitBehavior.AttackMoving)
                return;
            var dest = WalkSnap(world, SiegePoint(unit, building.Position, fx, fz), unit.AttackRange + 4f);
            if (ShouldPlanChase(world,unit,dest))
                directives.Add(new MoveUnits(new[] { unit.UnitId }, dest, PreciseArrival: true));
            return;
        }

        float cooldown = unit.CooldownRemaining - WorldSimulation.TickSeconds;
        if (cooldown > 0f)
        {
            world.Units[unit.UnitId] = PoseBuilding(unit, building) with { CooldownRemaining = Math.Max(0f, cooldown) };
            changedUnits.Add(unit.UnitId);
            return;
        }

        if (TryDeploy(unit, out var deploying))
        {
            world.Units[unit.UnitId] = PoseBuilding(deploying, building);
            changedUnits.Add(unit.UnitId);
            return;
        }

        int hp = building.CurrentHp - HitAmount(unit, building);
        if (hp <= 0 && building.Status == BuildingStatus.UnderConstruction)
        {
            world.Buildings[building.BuildingId] = building with { CurrentHp = 0 };
            // Release walking collision in the damage tick; cleanup/refund and
            // removal of the foundation still belong to ConstructionSystem.
            world.WalkGrid?.ClearEntity(building.BuildingId);
            changedBuildings.Add(building.BuildingId);
        }
        else if (hp <= 0)
        {
            world.Buildings.Remove(building.BuildingId);
            world.WalkGrid?.ClearEntity(building.BuildingId);
            removedBuildings.Add(building.BuildingId);
            alerts.Add(new AlertEvent { Type = AlertEventType.UnitUnderAttack, EntityId = building.BuildingId, PlayerId = building.PlayerId, WorldPosition = building.Position, Message = "Công trình bị phá" });
        }
        else
        {
            world.Buildings[building.BuildingId] = building with { CurrentHp = hp };
            changedBuildings.Add(building.BuildingId);
            alerts.Add(new AlertEvent
            {
                Type = AlertEventType.UnitUnderAttack, EntityId = building.BuildingId, PlayerId = building.PlayerId, WorldPosition = building.Position, Message = "Công trình bị tấn công",
            });
        }
        world.Units[unit.UnitId] = PoseBuilding(unit, building) with { CooldownRemaining = unit.Cooldown };
        changedUnits.Add(unit.UnitId);
    }

    // Địch trong tầm thì bắn và giữ khoảng cách, vẫn giữ lệnh đánh công trình.
    private static bool Pressing(WorldSimulation world, UnitState unit, out UnitState threat)
    {
        threat = unit;
        if (!world.TryNearestEnemy(unit.PlayerId, unit.Position, unit.AttackRange, out int id, out _)
            || !world.Units.TryGetValue(id, out var other) || other.CurrentHp <= 0)
            return false;
        threat = other;
        return true;
    }

    private static void StepBack(WorldSimulation world,List<MovementDirective> directives, UnitState unit, UnitState threat, SimVec3 buildingAt, float weaponRange)
    {
        float dx = unit.Position.X - threat.Position.X;
        float dz = unit.Position.Z - threat.Position.Z;
        float len = MathF.Sqrt(dx * dx + dz * dz);
        float gap = MathF.Max(0.5f, unit.AttackRange - 0.4f);
        if (len >= gap - 0.2f)
            return;
        if (len < 1e-3f)
        {
            dx = 1f;
            dz = 0f;
            len = 1f;
        }
        var away = new SimVec3(threat.Position.X + dx / len * gap, unit.Position.Y, threat.Position.Z + dz / len * gap);
        var side = new SimVec3(unit.Position.X - dz / len * gap, unit.Position.Y, unit.Position.Z + dx / len * gap);
        var back = Clears(away, buildingAt, weaponRange) ? away : side;
        if (!Clears(back, buildingAt, weaponRange))
            return;
        if ((unit.Behavior != UnitBehavior.Moving || SimVec3.DistanceXZ(unit.TargetPosition, back) > 0.5f)
            && ShouldPlanChase(world,unit,back))
            directives.Add(new MoveUnits(new[] { unit.UnitId }, back,Priority:RetreatPriority));
    }

    private static bool Clears(SimVec3 point, SimVec3 hold, float weaponRange) =>
        weaponRange <= 0f || SimVec3.DistanceXZ(point, hold) > weaponRange;

    // true = vẫn triển khai, chưa được bắn. move/stop (CancelJobs) đưa DeployCredit về 0.
    private static bool TryDeploy(UnitState unit, out UnitState next)
    {
        next = unit;
        if (unit.DeployTime <= 0f || unit.DeployCredit >= unit.DeployTime)
            return false;
        next = unit with
        {
            DeployCredit = Math.Min(unit.DeployTime, unit.DeployCredit + WorldSimulation.TickSeconds),
            Behavior = UnitBehavior.Attacking,
        };
        return true;
    }

    private static void HitUnit(WorldSimulation world, UnitState unit, UnitState target, HashSet<int> doomed, ISet<int> changedUnits, List<AlertEvent> alerts)
    {
        if (!world.Units.TryGetValue(target.UnitId, out var victim) || victim.CurrentHp <= 0 || doomed.Contains(victim.UnitId))
            return;
        float cooldown = unit.CooldownRemaining - WorldSimulation.TickSeconds;
        float facing = MathF.Atan2(victim.Position.X - unit.Position.X, victim.Position.Z - unit.Position.Z);
        if (cooldown > 0f || !InRange(world, unit, victim))
        {
            world.Units[unit.UnitId] = unit with { CooldownRemaining = Math.Max(0f, cooldown), FacingY = facing };
            changedUnits.Add(unit.UnitId);
            return;
        }
        if (TryDeploy(unit, out var deploying))
        {
            world.Units[unit.UnitId] = deploying with { FacingY = facing };
            changedUnits.Add(unit.UnitId);
            return;
        }
        int hp = victim.CurrentHp - HitAmount(unit, victim);
        if (hp <= 0)
        {
            world.Units[victim.UnitId] = victim with { CurrentHp = 0 };
            doomed.Add(victim.UnitId);
            alerts.Add(new AlertEvent { Type = AlertEventType.UnitUnderAttack, EntityId = victim.UnitId, PlayerId = victim.PlayerId, WorldPosition = victim.Position, Message = "Đơn vị bị tiêu diệt" });
        }
        else
        {
            world.Units[victim.UnitId] = victim with { CurrentHp = hp };
            changedUnits.Add(victim.UnitId);
            alerts.Add(new AlertEvent
            {
                Type = AlertEventType.UnitUnderAttack, EntityId = victim.UnitId, PlayerId = victim.PlayerId, WorldPosition = victim.Position, Message = "Đơn vị bị tấn công",
            });
        }
        world.Units[unit.UnitId] = unit with
        {
            Behavior = UnitBehavior.Attacking,
            CooldownRemaining = unit.Cooldown,
            FacingY = facing,
        };
        changedUnits.Add(unit.UnitId);
    }

    // Dừng ở tầm đánh, tính từ cạnh footprint. Cung thủ không áp vào tường nhà đang bắn.
    private static SimVec3 SiegePoint(UnitState unit, SimVec3 center, float sizeX, float sizeZ)
    {
        float hx = sizeX * 0.5f, hz = sizeZ * 0.5f;
        float cx = Math.Clamp(unit.Position.X, center.X - hx, center.X + hx);
        float cz = Math.Clamp(unit.Position.Z, center.Z - hz, center.Z + hz);
        float ox = unit.Position.X - cx;
        float oz = unit.Position.Z - cz;
        float len = MathF.Sqrt(ox * ox + oz * oz);
        if (len < 1e-3f)
        {
            ox = unit.Position.X - center.X;
            oz = unit.Position.Z - center.Z;
            len = MathF.Sqrt(ox * ox + oz * oz);
            if (len < 1e-3f)
            {
                ox = 1f;
                oz = 0f;
                len = 1f;
            }
            float dx = ox / len, dz = oz / len;
            float tx = MathF.Abs(dx) > 1e-4f ? hx / MathF.Abs(dx) : float.MaxValue;
            float tz = MathF.Abs(dz) > 1e-4f ? hz / MathF.Abs(dz) : float.MaxValue;
            float edge = MathF.Min(tx, tz);
            cx = center.X + dx * edge;
            cz = center.Z + dz * edge;
            ox = dx;
            oz = dz;
            len = 1f;
        }
        float stop = MathF.Max(0.2f, unit.AttackRange - 0.15f);
        return new SimVec3(cx + ox / len * stop, center.Y, cz + oz / len * stop);
    }

    private static UnitState PoseBuilding(UnitState unit, BuildingState building)
    {
        float dx = building.Position.X - unit.Position.X;
        float dz = building.Position.Z - unit.Position.Z;
        return unit with
        {
            Behavior = UnitBehavior.Attacking,
            AttackTargetId = building.BuildingId,
            AttackMarching = false,
            Waypoints = Array.Empty<SimVec3>(),
            WaypointIndex = 0,
            TargetPosition = unit.Position,
            FacingY = MathF.Atan2(dx, dz),
        };
    }

    public const int BlockedChaseTicks = 100;
    public const int AutomaticChaseTicks = 240;
    public const float DefensiveLeash = 6f;

    private static bool WithinLeash(UnitState unit, SimVec3 target)
    {
        if (unit.AttackOrdered) return true;
        var stance = CombatIntent.StanceOf(unit);
        if (stance is CombatStance.StandGround or CombatStance.NoAttack) return false;
        var anchor = unit.AttackTargetId is null ? unit.Position : unit.Combat?.Anchor ?? unit.Position;
        float leash = stance == CombatStance.Defensive ? DefensiveLeash : Math.Max(12f, unit.LineOfSight * 2f);
        return SimVec3.DistanceXZ(anchor, target) <= leash + unit.AttackRange;
    }

    private static bool PrepareEngagement(WorldSimulation world, ref UnitState unit,
        List<MovementDirective> directives, ISet<int> changed)
    {
        if (unit.Combat is null && unit.AttackTargetId is null) return true;
        var intent = CombatIntent.Of(unit);
        if (intent.Order == UnitOrder.Return)
        {
            if (unit.Behavior != UnitBehavior.Idle) return false;
            unit = unit with { Combat = CombatIntent.Reset(unit) };
            world.Units[unit.UnitId] = unit;
            changed.Add(unit.UnitId);
            return false;
        }
        if (unit.AttackTargetId is not int id)
        {
            if (unit.Behavior == UnitBehavior.Idle && intent.Order is UnitOrder.Move or UnitOrder.AttackMove)
            {
                unit = unit with { Combat = CombatIntent.Reset(unit) };
                world.Units[unit.UnitId] = unit;
                changed.Add(unit.UnitId);
            }
            return intent.Stance != CombatStance.NoAttack;
        }

        bool inRange = false, visible = true;
        SimVec3 targetPosition = unit.Position;
        if (world.Units.TryGetValue(id, out var target) && target.CurrentHp > 0)
        {
            int playerId = unit.PlayerId;
            targetPosition = target.Position;
            inRange = InRange(world, unit, target);
            visible = (unit.AttackRange <= MeleeRangeLimit && inRange) || InSight(world, unit, target)
                || (world.FogStates.Any(f => f.PlayerId == playerId) && FogOfWarSystem.IsVisible(world, playerId, target.Position));
        }
        else if (world.Buildings.TryGetValue(id, out var site) && site.IsInteractable)
        {
            targetPosition = site.Position;
            float fx = 4, fz = 4;
            if (world.Data.TryGetBuilding(site.BuildingType, out var def)) { fx = def.FootprintX; fz = def.FootprintZ; }
            inRange = InBuildingRange(world, unit, site, fx, fz);
        }
        else return true; // TryChoose handles death/loss and resumes the command.

        if (visible && intent.LastSeenTarget != targetPosition)
            intent = intent with { LastSeenTarget = targetPosition };
        if (unit.Combat is null || SimVec3.DistanceXZ(unit.Position, intent.ProgressPosition) >= 0.25f)
            intent = intent with { ProgressPosition = unit.Position, ProgressTick = world.CurrentTick };
        bool blocked = !inRange && world.CurrentTick - intent.ProgressTick >= BlockedChaseTicks;
        bool limited = !unit.AttackOrdered && (!WithinLeash(unit, targetPosition)
            || (!inRange && world.CurrentTick - intent.EngagementTick >= AutomaticChaseTicks));
        bool forbidden = intent.Stance == CombatStance.NoAttack && !unit.AttackOrdered;
        if (!visible || (!inRange && limited) || blocked || forbidden)
        {
            var lastSeen = intent.LastSeenTarget;
            intent = intent with { RejectedTargetId = id, RetryAfterTick = world.CurrentTick + 160 };
            bool wasOrdered = unit.AttackOrdered;
            unit = unit with { AttackTargetId = null, AttackOrdered = false, AttackMarching = false, Combat = intent };
            world.Units[unit.UnitId] = unit;
            changed.Add(unit.UnitId);
            directives.Add(new StopUnits(new[] { unit.UnitId }, intent.Stance == CombatStance.StandGround ? UnitBehavior.HoldPosition : UnitBehavior.Idle));
            if (intent.Order == UnitOrder.AttackMove && intent.Goal is SimVec3 goal)
            {
                unit = unit with { TargetPosition = goal, Behavior = UnitBehavior.AttackMoving };
                directives.Add(new MoveUnits(new[] { unit.UnitId }, goal, KeepGoal: true, AttackMove: true));
            }
            else if (!forbidden && !wasOrdered && intent.Stance == CombatStance.Defensive)
            {
                unit = unit with { Combat = intent with { Order = UnitOrder.Return }, TargetPosition = intent.Anchor, Behavior = UnitBehavior.Moving };
                directives.Add(new MoveUnits(new[] { unit.UnitId }, intent.Anchor));
            }
            else if (!visible && intent.Order == UnitOrder.Attack && lastSeen is SimVec3 last)
            {
                unit = unit with { Combat = intent with { Order = UnitOrder.Move, Goal = last, CommandTargetId = null }, Behavior = UnitBehavior.Moving, TargetPosition = last };
                directives.Add(new MoveUnits(new[] { unit.UnitId }, last));
            }
            else
                unit = unit with { Combat = intent with { Order = UnitOrder.None, CommandTargetId = null }, Behavior = intent.Stance == CombatStance.StandGround ? UnitBehavior.HoldPosition : UnitBehavior.Idle };
            world.Units[unit.UnitId] = unit;
            return false;
        }
        if (unit.Combat != intent)
        {
            unit = unit with { Combat = intent };
            world.Units[unit.UnitId] = unit;
            changed.Add(unit.UnitId);
        }
        return true;
    }

    private static bool CanFight(WorldSimulation world, UnitState unit)
    {
        if (unit.Behavior == UnitBehavior.Dead)
            return false;
        if (unit.GatheringResourceId is not null || unit.GatheringBuildingId is not null || unit.ConstructionBuildingId is not null)
            return false;
        return world.Data.TryGetUnit(unit.UnitType, out var def) && def.CanAttack;
    }

    private static bool TryChoose(WorldSimulation world, UnitState unit, out UnitState target, out bool lost)
    {
        lost = false;
        bool seek = CanSeek(world, unit);
        if (unit.AttackTargetId is int id)
        {
            if (world.Units.TryGetValue(id, out var current) && current.CurrentHp > 0 && current.PlayerId != unit.PlayerId
                && (unit.AttackOrdered || InRange(world, unit, current) || (seek && InSight(world, unit, current))))
            {
                target = current;
                return true;
            }
            lost = true;
            target = unit;
            return false;
        }
        target = Nearest(world, unit, seek);
        return target.UnitId != 0 && world.Units.ContainsKey(target.UnitId) && target.UnitId != unit.UnitId
            && (InRange(world, unit, target) || (seek && InSight(world, unit, target)));
    }

    private static bool CanSeek(WorldSimulation world, UnitState unit) =>
        CombatIntent.StanceOf(unit) is CombatStance.Aggressive or CombatStance.Defensive
        && world.Data.TryGetUnit(unit.UnitType, out var def) && def.CanAttack && !def.IsGatherer;

    private static bool TryAcquireBuilding(WorldSimulation world, UnitState unit, ISet<int> changed, out BuildingState building)
    {
        building = null!;
        if (!CanSeek(world, unit) || (world.CurrentTick > 1 && (world.CurrentTick + unit.UnitId) % AcquireStride != 0))
            return false;
        float sight = Math.Max(unit.AttackRange, unit.LineOfSight);
        bool Accept(int id)
        {
            if (!world.Buildings.TryGetValue(id, out var candidate) || candidate.PlayerId == unit.PlayerId
                || !candidate.IsInteractable || candidate.Status != BuildingStatus.Complete)
                return false;
            if (unit.Combat is { RejectedTargetId: int rejected } intent && rejected == id && world.CurrentTick < intent.RetryAfterTick)
                return false;
            return WithinLeash(unit, candidate.Position) && Sees(world, unit.Position, candidate.Position);
        }
        if (!world.BuildingGrid.TryNearest(unit.Position, sight, out int targetId, out _, Accept))
            return false;
        building = world.Buildings[targetId];
        var command = CombatIntent.Of(unit);
        world.Units[unit.UnitId] = unit with
        {
            AttackTargetId = targetId,
            AttackOrdered = false,
            AttackMarching = false,
            Combat = command with
            {
                Anchor = command.Order == UnitOrder.None ? unit.Position : command.Anchor,
                EngagementTick = world.CurrentTick,
                LastSeenTarget = building.Position,
                ProgressPosition = unit.Position,
                ProgressTick = world.CurrentTick,
            },
        };
        changed.Add(unit.UnitId);
        return true;
    }

    private static UnitState Nearest(WorldSimulation world, UnitState unit, bool seek)
    {
        // Stagger new automatic searches; explicit orders and retained targets
        // are handled before this method, so they never wait for this budget.
        if (world.CurrentTick > 1 && (world.CurrentTick + unit.UnitId) % AcquireStride != 0)
            return unit;

        // Tìm theo lưới địch (bỏ qua quân nhà): trước trong tầm đánh, không có mới mở ra tầm nhìn.
        float reach = unit.AttackRange;
        float sight = seek ? MathF.Max(reach, unit.LineOfSight) : reach;
        bool Accept(int candidateId) => world.Units.TryGetValue(candidateId, out var candidate)
            && candidate.CurrentHp > 0
            && !(unit.Combat is { RejectedTargetId: int rejected } c && rejected == candidateId && world.CurrentTick < c.RetryAfterTick)
            && (InRange(world, unit, candidate) || (seek && InSight(world, unit, candidate) && WithinLeash(unit, candidate.Position)));
        bool found = world.TryNearestEnemy(unit.PlayerId, unit.Position, reach, out int id, out _, Accept);
        if (!found && sight > reach)
            found = world.TryNearestEnemy(unit.PlayerId, unit.Position, sight, out id, out _, Accept);
        // Chỉ raycast ứng viên gần nhất (thay vì mọi ứng viên trong tầm).
        if (found && world.Units.TryGetValue(id, out var candidate) && candidate.CurrentHp > 0
            && (InRange(world, unit, candidate) || (seek && InSight(world, unit, candidate))))
            return candidate;
        return unit;
    }

    private static bool InRange(WorldSimulation world, UnitState unit, UnitState target)
    {
        float dx = target.Position.X - unit.Position.X;
        float dy = target.Position.Y - unit.Position.Y;
        float dz = target.Position.Z - unit.Position.Z;
        bool ranged = unit.AttackRange > MeleeRangeLimit;
        if (!ranged)
            return dx * dx + dz * dz <= unit.AttackRange * unit.AttackRange;
        if (dx * dx + dy * dy + dz * dz > unit.AttackRange * unit.AttackRange)
            return false;
        return Sees(world, unit.Position, target.Position);
    }

    private static bool InBuildingRange(WorldSimulation world, UnitState unit, BuildingState building, float fx, float fz)
    {
        if (ResourceSystem.DistanceToFootprint(unit.Position, building.Position, fx, fz) > unit.AttackRange) return false;
        var edge = new SimVec3(Math.Clamp(unit.Position.X, building.Position.X - fx * 0.5f, building.Position.X + fx * 0.5f),
            building.Position.Y, Math.Clamp(unit.Position.Z, building.Position.Z - fz * 0.5f, building.Position.Z + fz * 0.5f));
        return unit.AttackRange <= MeleeRangeLimit || Sees(world, unit.Position, edge);
    }

    // Sight/line of fire are independent of whether a unit can walk the segment.
    private static bool InSight(WorldSimulation world, UnitState unit, UnitState target)
    {
        float dx = target.Position.X - unit.Position.X;
        float dy = target.Position.Y - unit.Position.Y;
        float dz = target.Position.Z - unit.Position.Z;
        float sight = unit.LineOfSight;
        if (dx * dx + dy * dy + dz * dz > sight * sight)
            return false;
        return Sees(world, unit.Position, target.Position);
    }

    private static bool Sees(WorldSimulation world, SimVec3 from, SimVec3 to)
        => world.Paths.HasLineOfFire(from, to);

    private static bool HasPlayerGoal(List<MovementDirective> directives, UnitState unit)
    {
        if (unit.Combat?.Order == UnitOrder.AttackMove) return true;
        if (unit.Behavior == UnitBehavior.Moving && SimVec3.DistanceXZ(unit.TargetPosition, unit.Position) > 1f)
            return true;
        foreach (var directive in directives)
        {
            if (directive is not MoveUnits move || move.KeepGoal || Array.IndexOf(move.UnitIds, unit.UnitId) < 0)
                continue;
            if (SimVec3.DistanceXZ(move.Destination, unit.Position) > 1f)
                return true;
        }
        return false;
    }

    /// <summary>
    /// Đang thực hiện lệnh di chuyển thuần (click đi / MoveCommand) — không tự đánh/đuổi.
    /// Attack-move, A-click, tuần tra vẫn giao chiến bình thường.
    /// </summary>
    private static bool ObeysPureMove(UnitState unit, List<MovementDirective> directives)
    {
        if (unit.AttackOrdered || unit.Behavior == UnitBehavior.AttackMoving || unit.Combat?.Order == UnitOrder.AttackMove || unit.PatrolPoints.Length >= 2)
            return false;
        if (unit.Behavior == UnitBehavior.Moving && SimVec3.DistanceXZ(unit.TargetPosition, unit.Position) > 1f)
            return true;
        foreach (var directive in directives)
        {
            if (directive is not MoveUnits move || move.AttackMove || move.KeepGoal)
                continue;
            if (Array.IndexOf(move.UnitIds, unit.UnitId) < 0)
                continue;
            if (SimVec3.DistanceXZ(move.Destination, unit.Position) > 1f)
                return true;
        }
        return false;
    }

    private static void Chase(WorldSimulation world, List<MovementDirective> directives, UnitState unit, UnitState target, bool keepGoal = false)
    {
        var dest = WalkSnap(world, Approach(unit, target), Math.Max(8f, unit.AttackRange + 4f));
        if(!ShouldPlanChase(world,unit,dest))return;
        if (!keepGoal && unit.Behavior == UnitBehavior.Moving && SimVec3.DistanceXZ(unit.TargetPosition, dest) <= 0.5f)
            return;
        if (keepGoal && unit.Waypoints.Length > 0 && SimVec3.DistanceXZ(unit.Waypoints[^1], dest) <= 0.5f)
            return;
        directives.Add(new MoveUnits(new[] { unit.UnitId }, dest, keepGoal, PreciseArrival: true));
    }

    private static bool ShouldPlanChase(WorldSimulation world,UnitState unit,SimVec3 destination)
    {
        var intent=CombatIntent.Of(unit);
        if(intent.ChaseGoal is SimVec3 previous)
        {
            int age=world.CurrentTick-intent.ChasePlanTick;
            // Pending paths have no waypoints; failed paths may end short of
            // the requested point. Neither condition is a fresh chase order.
            if(age<20)return false;
            if(unit.Behavior==UnitBehavior.Idle && SimVec3.DistanceXZ(previous,destination)<=1f && age<60)return false;
            if(unit.Behavior is UnitBehavior.Moving or UnitBehavior.AttackMoving
                && SimVec3.DistanceXZ(previous,destination)<=1f)return false;
        }
        world.Units[unit.UnitId]=unit with{Combat=intent with{ChaseGoal=destination,ChasePlanTick=world.CurrentTick}};
        return true;
    }

    private static SimVec3 Approach(UnitState unit, UnitState target)
    {
        float dx = unit.Position.X - target.Position.X;
        float dz = unit.Position.Z - target.Position.Z;
        float len = MathF.Sqrt(dx * dx + dz * dz);
        float stop = Math.Max(0.2f, unit.AttackRange - 0.1f);
        if (len < 1e-3f)
            return new SimVec3(target.Position.X + stop, target.Position.Y, target.Position.Z);
        return new SimVec3(target.Position.X + dx / len * stop, target.Position.Y, target.Position.Z + dz / len * stop);
    }

    /// <summary>Đích đứng đánh không được nằm trong footprint cây/nhà — kéo ra ô đi được gần nhất.</summary>
    private static SimVec3 WalkSnap(WorldSimulation world, SimVec3 point, float searchRadius)
    {
        if (world.Paths.IsWalkable(point))
            return point;
        return world.Paths.FindNearestReachable(point, searchRadius);
    }

    private static UnitState Pose(UnitState unit, UnitState target)
    {
        float dx = target.Position.X - unit.Position.X;
        float dz = target.Position.Z - unit.Position.Z;
        bool keepGoal = KeepsMoveGoal(unit);
        return unit with
        {
            Behavior = UnitBehavior.Attacking,
            AttackTargetId = target.UnitId,
            Waypoints = keepGoal ? unit.Waypoints : Array.Empty<SimVec3>(),
            WaypointIndex = keepGoal ? unit.WaypointIndex : 0,
            TargetPosition = keepGoal ? unit.TargetPosition : unit.Position,
            FacingY = MathF.Atan2(dx, dz),
        };
    }

    // Quân đang đi đánh tại chỗ. Hết mục tiêu thì phát lại lệnh tới đích cũ, không xóa waypoint bằng Park.
    private static bool KeepsMoveGoal(UnitState unit) =>
        !unit.AttackOrdered && unit.PatrolPoints.Length < 2
        && (unit.Combat?.Order == UnitOrder.AttackMove ||
        unit.Behavior is UnitBehavior.Moving or UnitBehavior.Attacking or UnitBehavior.AttackMoving
        && (unit.Behavior is UnitBehavior.Moving or UnitBehavior.AttackMoving
            || SimVec3.DistanceXZ(unit.TargetPosition, unit.Position) > 1f));

    private static bool TryResumeMove(WorldSimulation world, ISet<int> changed, List<MovementDirective> directives, UnitState unit)
    {
        var goal = unit.Combat is { Order: UnitOrder.AttackMove, Goal: SimVec3 strategic } ? strategic : unit.TargetPosition;
        if (unit.AttackOrdered || unit.PatrolPoints.Length >= 2 || SimVec3.DistanceXZ(goal, unit.Position) <= 1f)
            return false;
        bool attackMove = unit.Behavior == UnitBehavior.AttackMoving || unit.Combat?.Order == UnitOrder.AttackMove;
        world.Units[unit.UnitId] = unit with
        {
            Behavior = attackMove ? UnitBehavior.AttackMoving : UnitBehavior.Moving,
            TargetPosition = goal,
            AttackTargetId = null,
            AttackPauseTicks = 1,
        };
        changed.Add(unit.UnitId);
        directives.Add(new MoveUnits(new[] { unit.UnitId }, goal, KeepGoal: attackMove, AttackMove: attackMove));
        return true;
    }

    private static void Park(WorldSimulation world, ISet<int> changed, List<MovementDirective> directives, UnitState unit)
    {
        var intent = CombatIntent.Of(unit);
        bool returning = !unit.AttackOrdered && intent.Order == UnitOrder.None
            && intent.Stance == CombatStance.Defensive && SimVec3.DistanceXZ(unit.Position, intent.Anchor) > 0.15f;
        var nextIntent = returning ? intent with { Order = UnitOrder.Return }
            : CombatIntent.Reset(unit) with { Order = unit.PatrolPoints.Length >= 2 ? UnitOrder.Patrol : UnitOrder.None,
                RejectedTargetId = intent.RejectedTargetId, RetryAfterTick = intent.RetryAfterTick };
        world.Units[unit.UnitId] = unit with
        {
            Behavior = returning ? UnitBehavior.Moving : intent.Stance == CombatStance.StandGround ? UnitBehavior.HoldPosition
                : unit.Behavior is UnitBehavior.Attacking or UnitBehavior.Moving ? UnitBehavior.Idle : unit.Behavior,
            Combat = nextIntent,
            TargetPosition = returning ? intent.Anchor : unit.Position,
            AttackTargetId = null,
            AttackOrdered = false,
            AttackMarching = false,
            AttackPauseTicks = 1,
            Waypoints = Array.Empty<SimVec3>(),
            WaypointIndex = 0,
        };
        if (returning) directives.Add(new MoveUnits(new[] { unit.UnitId }, intent.Anchor));
        changed.Add(unit.UnitId);
    }

    private static float Distance3(SimVec3 a, SimVec3 b)
    {
        float dx = a.X - b.X, dy = a.Y - b.Y, dz = a.Z - b.Z;
        return MathF.Sqrt(dx * dx + dy * dy + dz * dz);
    }
}
