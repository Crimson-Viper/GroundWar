# Map and cover

## What it is
The ground the battle is fought on: walls, craters, the cover spots soldiers use, how much a spot protects a
man from a given direction, foxholes dug during the battle, the battlefield grid, and path finding.

Hills, woods, hedgerows and crops have their own page: [The ground](terrain.md).

## Map files
`data/maps/*.json`. Positions are in metres; x runs east, y runs south (in Godot, sim y becomes the z axis).

- **Walls**: a line from `a` to `b` with a `thickness`. `high: false` is a low wall you can fire over
  (1 m tall). `high: true` is a ruin wall (2.6 m) that blocks sight and bullets completely.
- **Craters**: a `center` and `radius`. They give all-round cover and slow movement.

Maps in the game: `test_range` (the original test field), `meeting_field` and `meeting_field_b` to `_f`
(built so they look the same from both ends, for fair tests), `town` (dense streets, made by `tools/make_town_map.py`),
and `stress_field` (big, for 1,000 a side).

## Cover points
**Why:** soldiers need a list of "good places to be", not to work out geometry every time they think.

**How:** when the map loads (`BattleMap.GenerateCover`), cover points are placed every 2 m along both faces of every
wall, and around every crater. Each has:
- a **kind**: low wall, high wall, crater or foxhole;
- a **facing**: which way it protects (towards the wall). Craters and foxholes protect all round;
- a **strength**: how much it protects;
- **can fire**: false for the middle of a high wall (safe, but you can't see out). The ends of a high wall are
  "corners" you can lean out of and shoot from;
- **claimed by**: one man per spot, so a squad spreads out along a wall instead of piling up.

Press **C** in the game to see them: green low wall, yellow crater, cyan corner of a ruin, blue hiding spot,
brown foxhole, orange claimed.

## How much cover protects
`BattleMap.ProtectionAt(position, from)` answers "how protected is a man here from fire coming from there?",
from 0 (open) to 1 (completely hidden):

| Situation | Protection | Tuning (`rules.json` → `combat`) |
|---|---|---|
| A high wall is between them | 1.0 (can't be seen or hit) | |
| Behind a low wall within 1.8 m, and the line of fire crosses it | 0.7 | `lowWallProtection`, `coverCheckDistance` |
| Inside a crater, shooter outside it | 0.6 | `craterProtection` |
| Inside a foxhole, shooter outside it | 0.75 | `foxholeProtection` |

Protection cuts the chance to be hit and part of the fear from near misses (see
[Spotting and shooting](spotting-and-shooting.md)). A wall only protects if the shot actually crosses it, so a man
behind a wall can still be shot from the side: that's why flanking works.

## Foxholes (digging in)
**What:** soldiers of a squad told to **Hold** dig foxholes on their own when nothing is happening. This is the
"dig in on their own when told to hold" item from milestone 3 of the Build Plan.

**How:** in [Soldier AI](soldier-ai.md), "dig" is an option a man considers when all of these are true:
- his squad's order is Hold, and he is in his place;
- he has nothing to shoot at, nowhere better to go, and isn't pinned or broken;
- nobody has shot at him for 10 seconds (`ai.digQuietTime`).

While digging he crouches and his thought reads "Digging a foxhole (40%)". After 90 seconds of digging
(`ai.digTime`) a foxhole appears where he stands (`BattleMap.AddFoxhole`) and he is in it. If he's interrupted,
he keeps his progress as long as he comes back to the same spot. Attackers never dig.

**Why it matters:** a foxhole protects from every direction, better than a crater, so a defence that has had
time to dig in is much harder to crack. Adding it lowered Blue's win rate in "Squad attack" from about 88% to
about 63% and in "Town attack" from about 25% to about 13%.

![Red MG post dug in](../screenshots/foxholes.png)

**Drawing:** `game/MapView.cs` redraws foxholes (a dark hole with a ring of dug earth) whenever a new one appears.

## The battlefield grid
`Map/BattleGrid.cs`. The map is cut into 5 m squares, each scored for:
- **cover**: the best cover point in the square;
- **visibility**: how open the view is (16 sight lines, 150 m long, how many are not blocked);
- **height**: the ground height in metres (see [The ground](terrain.md));
- **control**: which side holds the square, from nearby fighting men; refreshed once a second.

Every AI layer can read it. Press **G** to cycle the overlay: cover → visibility → control → off.

## Path finding
`Map/NavGrid.cs`. A 1 m grid of walkable squares (walls block, with a small clearance) and A* path finding.
Craters are walkable but slow a man down (`soldier.craterSpeedFactor`). Tanks use a second grid,
`BattleMap.TankNav`, built the first time a tank needs it: walls get a 1.8 m clearance, hedgerows block, and every
square in woods is blocked.

What callers use (unchanged by the huge-map work): `FindPath(start, goal)`, `NearestWalkable(p, radius)`,
`IsWalkable(p)`, `StraightLineClear(a, b)`, `IsBlocked(x, y)`.

### How it is stored (huge maps)
**Why:** maps are to be R.U.S.E.-sized, about 20 x 20 km. At 1 m that is 400 million squares. The first version
kept four whole-map arrays (blocked, cost, parent, stamp), about 5 GB, so a 20 km map could not even be built.

**How:**
- **Blocked squares are kept in 64 x 64 m tiles**, one bit per square (512 bytes a tile). A tile with nothing
  blocked in it is never allocated, so open fields, woods paths and empty country cost nothing. Only the tile
  directory is whole-map: one slot per tile, 313 x 313 slots for 20 km (about 1.5 MB with its bookkeeping).
- **A\* scratch is paged.** The cost-so-far, parent and visit stamp for each square live in 64 x 64 pages (48 KB a
  page). A search is handed a page only for each tile it actually touches, and the next search reuses the same
  pages without clearing them (an old stamp just means "not visited in this search"). A search is capped by
  `MaxExpansions` (40,000 squares), so its scratch is bounded by that cap, not by the map: a short detour round a
  wall uses 1 or 2 pages, a 300 m detour along a wall about 45 (2 MB).
- **Tank woods** are blocked by walking the 4 m terrain squares and blocking the 4 x 4 nav squares in each woods
  square, instead of asking about each of the 400 million 1 m squares. The result is the same square for square
  (a test checks it).

Measured (test log of `HugeMapTests`): a 20 km grid with 80 farm walls builds in a few milliseconds and holds about 1.5 MB.
The squares, paths and results are exactly as before on every existing map (the headless battles give identical
results before and after).

**What it does not do:** plan routes across kilometres. A 1 m A* that has to go round a long obstacle floods
everything in front of it, which is why `MaxExpansions` stops it. Long routes are the job of the coarse route
planner (built in its own thread); the fine grid handles the last few hundred metres.

**Tuning:** `NavGrid.MaxExpansions` (per grid; default 40,000). `NavGrid.TileSize` is 64 and is not meant to be
changed (rows of a tile are single 64-bit words).

**Testing:** `HugeMapTests` builds a 20 km grid and checks memory, build time, a path round a wall in the far corner,
a long detour across several tiles (and that a second search reuses its pages), and tank woods square by square.

## Tests
`sim/GroundWar.Sim.Tests/MapTests.cs` (cover points on both sides of walls, protection, sight lines),
`HugeMapTests.cs` (the fine-level world at 20 km),
`FairnessTests.cs` (the meeting maps are the same from both ends), `SquadTests.cs → DiggingTests`
(defenders dig, attackers don't, a foxhole protects from every side).
