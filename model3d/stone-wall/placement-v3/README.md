# Wall Placement V3 — 2026-11-01

## Behavior

- Select villagers, choose Stone Wall (Feudal Age), press on the first cell, drag and release to place a line of up to 20 segments.
- Every segment has a preview: green = new affordable foundation, blue = existing owned wall, red = first invalid/unaffordable cell, gray = remaining cells skipped after that cell. Total new sections and stone cost are displayed.
- The core stops at the first invalid cell; it does not silently make gaps. An alert reports how many sections were placed.
- Shift or Ctrl keeps placement active and appends building orders; right click or Escape cancels. Active drags receive release before GUI controls consume it.
- When a villager switches jobs, the active build queue is intentionally cleared. Right-clicking an unfinished wall now restores the clicked section followed by unfinished sections from its original drag, nearest section first with ID tie-breaking. Completed/destroyed sections, enemy walls and separate new lines are excluded. Foundations have already been paid for; resuming costs nothing.
- WallLineId is stored on foundations, preserved through save/load, and included in the simulation state hash. Zero is omitted from JSON to preserve legacy save checksums.
- For older foundations without line IDs, resume recovers touching unfinished owned legacy stone-wall cells, bounded by the build queue. Old saves cannot distinguish two separate touching legacy lines; those may be resumed together. Detached legacy sections require another click.
- Automatic continuation applies to construction, not repair of completed damaged walls.

## Version storage

- `../placement-v2-backup/`: files before V3 placement changes.
- `../placement-v3-before-resume/`: files before the resume fix.
- This directory contains copies of V3 runtime sources and tests; runtime files remain in the Godot project. Blender meshes are unchanged.

## Validation

- .NET build: no warnings or errors.
- WallLineTests: 12 passed, including interruption after the first completed segment, save/load, resuming the whole line without duplicate payment, separate touching lines and legacy recovery.
- Godot WallPlacementV3Checks: 8 passed with viewport mouse events and GUI covering release location; five foundations, 25 stone, preview and cleanup verified.
- Gameplay regression excluding long soak/scale tests: 864/864 passed, TRX at `docs/test-results/wall-placement-v3/wall-placement-v3.trx`. StoneWallV2Checks: 19/19 passed.
- An additional unfiltered run finished 867 passed / 1 failed: `MatchSoakTests.SampleMapEndsByAnnihilation` exceeded its 160,000-tick annihilation expectation (one remaining player-1 villager). This AI endgame issue remains unresolved; the full suite is not all green.
- Import and GPU run logs: `docs/wall-placement-v3-final-import.log`, `docs/wall-placement-v3-check.log`, `docs/wall-placement-v3-check.err`.

## Reference

The original Age of Empires II manual describes click-and-drag wall placement and Shift for repeated buildings: https://manualzz.com/doc/54880697/games-pc-age-of-empires-ii-the-age-of-kings-owner-manual . This project uses its own bounded Bresenham grid line and wall-construction grouping; it does not claim to reproduce AoE source algorithms.
