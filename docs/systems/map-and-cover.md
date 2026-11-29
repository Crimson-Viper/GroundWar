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

**How:** cover points are placed every 2 m along both faces of every wall and hedgerow, around every crater, and at
every tree. (They are made chunk by chunk as the battle looks at each part of the map; see "Cover is made where it is
needed" below.) Each has:
- a **kind**: low wall, high wall, crater or foxhole;
- a **facing**: which way it protects (towards the wall). Craters and foxholes protect all round;
- a **strength**: how much it protects;
- **can fire**: false for the middle of a high wall (safe, but you can't see out). The ends of a high wall are
  "corners" you can lean out of and shoot from;
- **claimed by**: one man per spot, so a squad spreads out along a wall instead of piling up.

Press **C** in the game to see them: green low wall, yellow crater, cyan corner of a ruin, blue hiding spot,
brown foxhole, orange claimed.

### Cover is made where it is needed (huge maps)
**Why:** on a 20 km map the trees and hedgerows alone would make tens of millions of cover points when the map
loads, most of them kilometres from any soldier.

**How** (`BattleMap.EnsureCoverChunk`):
- The map is cut into **80 m chunks** (8 x 8 of the 10 m lookup squares, lined up with the 80 m tree chunks). A
  chunk's cover points are made the first time anything looks there: `CoverNear` (soldiers looking for cover), a
  foxhole being dug, or `CoverPoints` (every point, for the C overlay and tests; it makes every chunk, so the sim
  doesn't use it).
- When the map loads, each wall and crater is only filed under the chunks its cover could reach. Making a chunk
  gathers the candidate spots from those walls and craters and from the trees there, in one fixed order (walls by
  number, then craters, then trees in `Terrain.Trees` order), and drops any spot within 1.2 m of an earlier kept
  one, which is exactly the rule the old load-time pass used.
- **Same points whichever chunk is made first.** A chunk looks 8 m past its own edges (`CoverWindowMargin`) when
  thinning, so a spot near the edge is judged against the same neighbours as if the whole map had been done at
  once, and it only keeps the spots inside itself. Nothing depends on the order chunks are made in, so the game
  (which may press C and make everything), the headless runner and a replay always get the same cover. On every
  existing map the cover points are identical to the old load-time ones (checked point by point), and battles give
  identical results.
- A foxhole makes its chunk's map cover first, then adds itself, so it never changes what the map's own points are.
- Cover point `Id`s are only for telling points apart; nothing should rely on their values.

**The lookup squares are sparse too** (`Map/SparseBuckets.cs`). The 10 m squares that file walls, hedgerows, craters
and high walls for sight lines and protection only allocate where something is filed (in blocks of 16 x 16
squares). As plain lists they were 4 million lists per grid at 20 km.

Measured (`HugeMapTests`): the generated 20 km test map (33,600 walls and hedges, 1,280 woods and fields) builds as a
`BattleMap` in about 2 s holding about 160 MB, most of it the terrain's height and ground grids. No trees or cover are
made up front. Asking for cover and protection over a 1 km square makes about 200 cover chunks and 256 tree chunks in
about 150 ms.

**Tuning:** `CoverWindowMargin` (8 m). Bigger is closer to a whole-map pass but costs more per chunk; 8 m already
matches it exactly on every existing map.

## How much cover protects
`BattleMap.ProtectionAt(position, from)` answers "how protected is a man here from fire coming from there?",
from 0 (open) to 1 (completely hidden):

| Situation | Protection | Tuning (`rules.json` → `combat`) |
|---|---|---|
| A high wall is between them | 1.0 (can't be seen or hit) | |
| Behind a low wall within 1.8 m, and the line of fire crosses it | 0.7 | `lowWallProtection`, `coverCheckDistance` |
| Inside a crater, shooter outside it | 0.6 | `craterProtection` |
| Inside a foxhole, shooter outside it | 0.75 (a fresh scrape) to 0.9 (dug deep) | `foxholeProtection`, `deepFoxholeProtection` |

Against bullets, cover is worth less when the shooter is close: full worth from 20 m out, only 30% of it at 3 m or
less (foxholes a bit more). Blasts and grenades don't fade. See [Close quarters](close-quarters.md).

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

Once in his hole he keeps working on it while things stay quiet, and it deepens and protects more; a hole left
empty loses its depth and in the end caves in. See [Positions](positions.md).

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

### Worked out where it is read (huge maps)
**Why:** at 20 km the grid is 16 million squares. The first version filled four whole-map arrays (256 MB) and cast
16 sight lines from every square when the battle started, about 10 billion steps, so a 20 km battle could not start.

**How** (`Map/BattleGrid.cs`):
- Squares are grouped in **chunks of 16 x 16** (80 m, lined up with the cover chunks). Nothing is worked out when
  the grid is made.
- **Cover and height** for a chunk are worked out the first time anything reads a square there (in practice,
  company commanders and squad leaders scoring ground). Cover comes from the map's own cover points in the chunk
  (`BattleMap.MapCoverIn`), plus woods and crops, exactly as before. Foxholes dug during the battle are left out (as
  they always were, since the grid used to be built before anyone dug), so the answer never depends on when a chunk
  was worked out.
- **Visibility** is worked out per chunk the first time it is read (only the G overlay and tests read it today). The
  sight lines ignore smoke (`BattleMap.StaticSightBlocked`) for the same reason: the grid used to be built before
  any smoke existed.
- **Control** is only kept for chunks with soldiers near them. A refresh clears last time's chunks, adds each man's
  influence, and drops chunks nobody is near any more, so its cost follows the soldiers, not the map.
- The layers are still read like arrays (`grid.Cover[grid.IndexOf(p)]`), so the AI code didn't change.

On every existing map every square's cover, visibility, height and control are identical to the old grid (checked
square by square), and battles give identical results.

Measured (`HugeMapTests`): a 20 km grid is made instantly and holds about 2 MB. Reading cover over a 1 km square
works out about 170 chunks in about 65 ms. Visibility costs about 10 ms a chunk. Control for two battalions
(2,000 men) uses about 240 chunks and takes about 9 ms a refresh.

**The nearby-soldiers lookup** (`Units/SoldierHash.cs`, 20 m squares, rebuilt every tick) works the same way: a
square only gets a list once a soldier stands in it, and a rebuild only clears the squares used last tick. Before,
a 20 km map meant 2 million lists, all cleared every tick.

**Not covered:** the G overlay in the game still draws one tile per square of the whole grid. That's fine on
battle-sized maps but not at 20 km; huge-map drawing is separate work.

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
`HugeMapTests.cs` (the fine-level world at 20 km: nav grid, cover chunks made in any order give the same points),
`FairnessTests.cs` (the meeting maps are the same from both ends), `SquadTests.cs → DiggingTests`
(defenders dig, attackers don't, a foxhole protects from every side).
