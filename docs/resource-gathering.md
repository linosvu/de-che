# Resource worksites — 2026-11-01

## Bounded planning and recovery scheduling

Three optimizations now share the existing gather planner:

- A recovered target's accepted approach is passed to `ResourceSystem` within the same tick. The handoff checks the resource state, grid identity and revision. It does not send a movement order that could conflict with depositing cargo. The 100/300/1000-worker burst checks reused exactly 100/300/1000 accepted approaches.
- `ResourceSearchWorkspace` caches static work-position geometry, not target amounts, crowd penalties or winning resources. Cold geometry generation is capped at **40,000 candidate cells per world tick**, including rejected cells. Partial generation continues on subsequent ticks. Grid occupancy/height revision, terrain identity, resource geometry, interaction radius and clearance invalidate the relevant cache context. The cache uses conservative whole-grid invalidation; localized invalidation remains a future optimization. Up to 4,096 geometry entries are retained, with completed-entry eviction.
- `WorkerRecoveryQueue` is synchronized during the planner's existing claims traversal. Recovery no longer creates a separate army snapshot every tick. It dispatches at most 12 due requests, with deterministic due-tick/ID ordering, cancellation checks and bounded stale-entry cleanup. Arriving explicit gather orders have priority when their retry is due. Restore clears transient queue/cache state and rebuilds from saved jobs.

The cold-build budget is an operation bound, not a millisecond guarantee. Merging cached goals, candidate filtering, crowd penalties, movement, fog and garbage collection still contribute to tick time. Search geometry remains conservatively invalidated when any grid obstacle changes; heavy simultaneous depletion can therefore rebuild more than the affected local area. Long-distance routing and traffic-aware drop-off allocation were not rewritten in this change.

Validation: **848/848 simulation regressions passed**, excluding the long scale/soak suites. Seven optimization cases cover geometry reuse/invalidation, partial builds over budget, fresh preference scoring, queue cancellation/order, and 100/300/1000 simultaneous recoveries. Results and per-tick timing are in `docs/test-results/gathering-optimization/regression.trx`. These are synthetic load measurements without a before/after FPS baseline; cold/JIT spikes remain and the change does not claim to eliminate all frame hitches.

Godot checks passed: `WorkerJobRecoveryChecks` (tick 284, all eight workers resumed, builder finished), `GatherRelocationChecks` (tick 457, all three workers arrived and deposited at B), and `MiningDropOffChecks` (tick 174, 24 deposits). The game project built without warnings/errors; the simulation test build retains the pre-existing nullable warning in `StockpileTests.cs:92`.

## Work retention and idle recovery — 2026-11-01

This supersedes the earlier exhaustion rule below. Finishing the clicked 12-unit area no longer permanently forgets a job. `UnitState.PreviousWork` persists the last resource type, source/work position, worksite, farm and retry tick. Recovery runs after explicit commands, only for idle living gatherers with no active work, construction queue, patrol or combat order.

- After actual work has begun, recovery searches the same resource type within **48 world units of the last work position**, including different sites. It favors the old source but searches reachable alternatives together, preventing an unreachable preferred source from consuming every query budget. Before a new destination has been reached, fallback stays within its original local site/area; a new click at B does not silently revert to A.
- Build/repair temporarily preserve prior work. Completion, cancellation/destruction of the construction target, or completion of the entire construction queue allows recovery. New resource/farm orders replace memory; explicit stop, move, hold, patrol and attack orders clear it. Invalid build requests preserve the current job.
- Existing harvesters keep their source while camps are built. Unfinished/dead/foreign/incompatible camps are excluded. A completed nearer camp is reconsidered by the staggered deposit planner, without changing resource type/site or losing cargo. No camp/path or deferred planning retains the assignment and retries.
- Remaining cargo is deposited even when a suspended job's old forest disappears. Farms return to their own valid farm; relics do not use autonomous cross-site recovery. Dead workers cannot resume or be revived by construction completion.
- Empty areas retain memory with staggered retries, rather than scanning every idle frame. Recovery uses the existing resource spatial index and shares the **12 searches / 80,000 expansions per tick** budget. Memory and retry state participate in saves and deterministic hashes; absent memory remains compatible with older saves.
- The selection panel labels idle workers with active harvesting assignments as **Chờ tiếp tục khai thác**, distinguishing path/planning waits from missing orders.

Validation: **841/841 simulation tests passed**, including **42 recovery cases**. Project build passed with zero warnings/errors. Godot `WorkerJobRecoveryChecks` passed at tick **284**: all eight wood/food/gold/stone workers resumed a nearby second site, the interrupted builder completed its camp, maximum **11 searches / 2,122 expanded cells** per tick. `GatherRelocationChecks` passed at tick 457, preserving explicit destination and cargo behavior. Tests cover new camp completion during deposits, interrupted build/repair/queues, lost active fields, depleted/blocked sites, cargo conservation, explicit cancellation, dead workers, farms, save/load and 40 simultaneous recoveries. Long soak/scale suites were not run.

An older already-idle worker whose saved state contains neither an active gathering assignment nor previous-work memory cannot have its former job inferred reliably. Give such workers a new gather order once after upgrading.

## Explicit relocation A → B — 2026-11-01

Fixed a new gather order selecting a tree near the worker at A instead of the clicked destination B. The previous policy restricted candidates to `WorksiteId`, then ranked them by travel distance from the worker. Authored large sites and inferred forests connected by adjacent trees can include both A and B, so site identity alone did not preserve the click's location. Before the fix, all seven initial relocation regression cases reproduced the problem.

A finite-resource gather command now creates a persisted `GatherOrderState` with the **clicked position** and an **arriving** phase:

- First try the clicked resource itself. When it is buried or disappears, find a reachable local front around B within the same worksite. During arrival, local fallback scoring also favors proximity to the clicked position. Never substitute a distant A merely because its path is shorter.
- Candidate replacements are restricted to footprints within **12 world units of the fixed click** (`ResourceSystem.OrderedWorkRadius`), intersected with the worksite and resource type. This local area remains fixed through deposits, depletion and save/load; it does not drift with the worker or each new tree. Exhausting the local area returns remaining cargo and idles even if distant trees remain in the larger site. Large forests can be worked in successive areas by issuing a new click.
- Arriving takes precedence over depositing a full or incompatible existing load. Workers keep that cargo, travel to B, then choose an eligible reachable drop-off from their position at B when a deposit is needed. A partial matching load can fill up at B. Old drop-off IDs, retries, movement state and fractional gather credit are reset by the replacement command.
- Reaching B ends the arriving phase. Subsequent gather/deposit cycles retain the local work area. A blocked B waits and retries; budget deferral also retains the order. A single blocked preferred candidate is not searched twice in one attempt.
- Relics keep explicit target behavior and farms keep building assignments. Saved assignments from older builds without `GatherOrder` retain their original whole-worksite behavior until given a new order. The optional record is omitted when null so existing save checksums remain compatible; position and phase participate in the state hash. Stop/move/build/combat/farm replacement orders clear it.

This intentionally supersedes the former rule that an explicit click always chose the worker-facing edge of the whole site. Generic `ResourceSearch` still supports that behavior when explicitly called without a click order; a reachable clicked tree now wins for player gather commands. The wide continuation regression remains for legacy assignments without a local order.

Validation:

- **799/799 simulation regressions passed**, excluding the long scale/soak suites; **18 new relocation cases**. Result: `docs/test-results/gather-relocation/gather-relocation-regression.trx`.
- New cases cover full/partial/empty loads, linked legacy forests, buried or depleted clicked trees, exhausted/blocked B, replacement of an active A deposit trip, budget deferral for 30 workers, save/load in transit, new orders/stop, and food/gold/stone as well as wood.
- Real Godot `GatherRelocationChecks`: **PASS**, mouse-ray right-clicks on B, all three workers carrying 0/7/10 wood arrived at B and deposited at B's camp. Tick 457, 30 wood deposited, max 3 searches / 975 expansions per tick. Log: `docs/gather-relocation-GatherRelocationChecks.log`.
- `ResourceWorksiteChecks`: **PASS**, all 8 workers retain their assigned areas and resume after deposit. `MiningDropOffChecks`: **PASS**, both gold/stone groups still use their nearby fractional-coordinate camps. Logs: `docs/gather-relocation-ResourceWorksiteChecks.log`, `docs/gather-relocation-MiningDropOffChecks.log`.

Restart the game process to load the updated core, then issue a new gather command at B. No map rewrite or model changes are required.

## Mining camp drop-off correction — 2026-11-01

Fixed workers skipping a nearby completed mining camp and carrying gold/stone to a distant camp. Reproduced before the fix using camp coordinates from the local match snapshot: `(-90.3048, -24.7023)` and `(-71.4069, -18.0835)` on XZ. Both camps accept both gold and stone; their nearby resource type was not the cause.

The camp has a 1-unit interaction radius. At fractional placement coordinates, conservative clearance around its blocked footprint can leave **no clear cell center within the 0.85-unit planning radius**. The old search discarded that camp as unreachable, although movement supports a short precise final approach.

Deposit searches now use a clear staging cell and a walkable final segment of at most two grid cells into the actual interaction radius. Search cost includes that final segment. The route keeps its original clearance, the final segment rejects blocked cells, and interaction checks still reject intervening walls. The gameplay radius and building footprints are unchanged. Resource targeting without a building-specific interaction radius retains its previous behavior.

Validation of the final build:

- **781/781 simulation tests passed**, excluding the long scale/soak suites. This includes **77 new mining cases**: reported coordinates, 36 fractional placements for each of gold/stone, repeated deposit cycles, and a sealed-wall case. Result: `docs/test-results/mining-dropoff/mining-dropoff-regression.trx`.
- `MiningDropOffChecks`: **PASS**, four workers, two camps, both gold and stone, every worker completed at least three local deposits; the shorter route completed additional cycles while the other workers finished. Maximum 4 searches / 802 expanded cells in one tick. Log: `docs/mining-dropoff-MiningDropOffChecks.log`.
- `ResourceWorksiteChecks`: **PASS**, eight workers retain their respective sites after deposit. Log: `docs/mining-dropoff-ResourceWorksiteChecks.log`.
- `RelicAssetChecks`: **44 checks PASS**, including pickup and monastery deposit. Log: `docs/mining-dropoff-RelicAssetChecks.log`.
- Game project build passed with zero warnings/errors. The final full regression rerun succeeded after an earlier automatic approval service usage-limit rejection; no checks remain pending from that rejection.

The existing match save was inspected read-only and was not rewritten. Restart the game process to load the updated simulation. Existing deposit trips are reconsidered by the current periodic planner; reissuing a gather order also resets the old destination.

## Player-visible behavior

Clicking a resource assigns its **worksite**, independently of the current source and deposit building. Two groups can share one camp while continuing to work on different forests. This applies to wood, food nodes, gold and stone.

- The first target is the clicked reachable source, with a local reachable-front fallback when needed; see the explicit relocation policy above.
- A living target survives the deposit/return cycle. On depletion, the next target must belong to the assigned site. Distance is measured from the worker along reachable routes, within that site.
- A depleted connecting tree does not split the site's membership. A nearby camp does not become the search origin for a different site.
- When the assigned click area is exhausted (or the whole site for legacy jobs), workers deposit remaining cargo and idle. They do not silently transfer to another site. A new gather order explicitly replaces the assignment.
- A blocked worksite or a deferred search retains the assignment and cargo, waits briefly, and retries. It is not treated as exhaustion.
- Farms keep their explicit building assignment; relics keep their explicit target. Generated berry patches, deer herds and individual sheep/boars use separate sites.

## Site identity and compatibility

`MapResource.WorksiteId` is written as optional `worksite_id` in map JSON and copied to `ResourceNodeState`. Generated maps assign a positive ID per original forest patch/food group/mine. Thus even neighboring or overlapping generated forest patches retain their identity. Map authors can give all members of an intended site the same positive ID; separate sites should use separate IDs.

Maps and saves without IDs use a one-time spatial adjacency flood fill, with a maximum **1.8 world-unit gap between footprints**. Inferred IDs are negative, separated from authored IDs. Membership is written onto the resource states and persisted. Depletion never recomputes it. A `ResourceWorksites` index caches member IDs; later searches inspect the assigned site's surviving members rather than every resource on the map.

Legacy inference cannot recover an author's intent when two forests are connected by an adjacent chain of stray trees. Use explicit IDs for such maps. Old food nodes have no subtype, so initial quantities also separate inferred food groups; identical quantities cannot reliably identify different animal/berry categories. Generated maps have explicit IDs and do not depend on this heuristic. A legacy save whose target disappeared before a site ID existed can recover only an adjacent source near its last gather anchor; otherwise it returns cargo and idles conservatively.

`GatherWorksiteId`, `GatherDropOffId`, retry tick and pending-search state are saved on `UnitState`, included in the simulation state hash, and reset by replacement orders. Default values are omitted from save JSON to preserve existing checksums. No format bump or destructive migration is needed.

## Reachability, crowding and CPU work

`ResourceSearch` uses multi-goal A* on clear work cells around resource/building footprints. The admissible heuristic measures distance to the goals' bounding rectangle. Diagonal corner cutting is forbidden, agent clearance matches movement, and interaction checks reject intervening walls. Stable ID/cell ordering breaks ties deterministically.

Eligible deposit buildings are cached once per player/resource combination per tick. They are selected through the same reachable multi-goal search with each building's interaction radius. An accepted deposit destination stays fixed during travel. Every 40 ticks (staggered by unit ID), or when invalid/blocked/stuck, it can be reconsidered. Switching pays a small cost of at least 2 world units or 15% of the old straight-line distance, reducing changes between nearly equivalent camps. Destroyed, unfinished, foreign and incompatible buildings are excluded.

Soft spatial reservations add a 2-unit cost per nearby worker at a candidate work position. They spread choices within the site without hard capacity limits or changing site membership. Existing movement separation still handles physical avoidance; this does not guarantee congestion-free traffic.

`GatheringPlanner` limits resource/deposit/return planning to **12 searches and 80,000 expanded cells per world tick**, with **40,000 cells per query**. Over-budget requests are retried; expensive searches back off so the same low-ID workers cannot monopolize every tick. Search results distinguish `Empty`, `Unreachable` and `Deferred`. These limits bound query count and expansions, not an exact millisecond cost: goal construction and site size also matter. Long routes that exceed the query limit remain pending and may need future hierarchical routing. No engine node or navigation obstacle is added per resource.

The old 24/48-unit radius helpers remain available for callers/tests of generic `ResourceSearch`; they no longer define autonomous worksite membership.

## Validation

- `dotnet build de-che/DeChe.csproj --no-restore --nologo`: passed, 0 warnings/errors.
- Simulation regression suite excluding `ScalePerfTests` and `MatchSoakTests`: **704/704 passed**, including **42 new worksite cases**. Results: `docs/test-results/resource-worksites/resource-worksite-regression.trx`. One existing nullable warning remains in `StockpileTests.cs:92` when rebuilding tests.
- Cases include all four resources with/without a walk grid, two groups sharing a camp, living/depleted targets after deposit, explicit clicks, exhaustion with partial cargo, blocked sites and resumed access, inaccessible/destroyed camps, removal of a bridging tree, deterministic resume from saved state, changed orders, dead gatherers, reservations, deferred planning and generated map roundtrip.
- Godot `ResourceWorksiteChecks`: **PASS** at tick 376, all 8 workers resumed their own sites. Deposited wood 20, food/gold/stone 40 each; observed maximum 8 searches and 120 expanded cells in one tick. Log: `docs/resource-worksite-game-check.log`.
- Godot `WorkerGameplayChecks`: **PASS**, wood/food deposits, completed house and zero selection UI rebuilds. Log: `docs/resource-worksite-WorkerGameplayChecks.log`.
- Godot `BerryAssetChecks`: **PASS**, all three LODs and 6 food deposited. Log: `docs/resource-worksite-BerryAssetChecks.log`.

The Godot checks used the real OpenGL renderer. They validate behavior and presentation in controlled scenes; they are not a large-match FPS benchmark. This change does not claim completion of the separate terrain/editor checks listed in older notes.

## AoE reference

The public [AoE II DE update 108769 / hotfix 109739 notes](https://www.ageofempires.com/news/age-of-empires-ii-definitive-edition-update-108769/) describe returning to the previous target for Drop Off / Back to Work. This supports keeping player intent across deposit trips. The persistent worksite IDs, fallback clustering, reservations and budgets here are this project's implementation, not a claim about AoE's unpublished internals.
