# Huge maps: the map bake and route planning

## What it is
Maps are going to be R.U.S.E.-sized, around 20 x 20 km (Jimmy's decision, 15 Nov 2026). Everything we had was
built for maps a few hundred metres across: soldiers find their way on a grid of 1 m squares, and on a 20 km map
that grid alone would be 400 million squares. The [Core AI spec](../design/core-ai-spec.md) (Route planning) says
routes are planned at three levels instead:

| Level | Who | Plans on | Status |
|---|---|---|---|
| 1 | Commanders | A road and region graph (kilometres) | Coming (its own pull request) |
| 2 | Squad leaders | A coarse grid of 64 m sectors, split into walkable pockets | The graph is baked (this page); the route search is coming |
| 3 | Soldiers | The 1 m grid, only in a small window around them | Being made to fit big maps in a separate piece of work |

and that each map goes through a **bake step** when it is made: everything the coarse levels need is worked out
once and saved beside the map, so a battle never has to work it out while it runs. This page describes the bake.
The route searches on top of it will be added to this page as they land.

## Why it was built this way
- **Only what the coarse levels need, at their own scale.** A squad leader choosing a way across 3 km doesn't care
  about every doorway; he cares which stretches of ground are slow, covered, high or overlooked, and where the
  walls and barriers let him through. So the bake keeps a handful of numbers per 64 m sector (about 98,000 sectors
  on a 20 km map) plus a graph of where you can cross from one sector to the next.
- **It never builds the whole 1 m grid.** It works one sector at a time, on a 64 x 64 scrap of 1 m grid that is
  thrown away afterwards. That is why a 20 km map bakes in about 5 seconds with a few tens of megabytes.
- **Exactly the soldiers' idea of walkable.** Walls are fattened by half a man's width (0.3 m) and hedgerows don't
  block, the same rules as the soldiers' own grid. Sectors are split into pockets by 4-way flood fill, which is
  exactly which squares a soldier can walk between (his paths never cut a corner). So if the bake says two places
  are joined, a soldier can walk it, and the other way round.
- **A stale bake can't be used.** Each bake carries a fingerprint of the map file, the terrain rules, the bake
  settings and the bake code's version. Change any of them and the old bake is refused and rebuilt.
- **Same map, same bake, byte for byte.** The sectors are worked out in parallel, but each one only writes its own
  slots, so the result doesn't depend on the order. A test checks two bakes give identical files.
- **Plain C# in the simulation.** No Godot code, like the rest of the sim (see [Architecture](architecture.md)).

## How it works
Code: `sim/GroundWar.Sim/Map/Bake/MapBake.cs` (building, queries, saving), `BakeCache.cs` (files on disk),
`TestMapGenerator.cs` (made-up big maps for tests and timing).

1. **Terrain.** The map's [ground](terrain.md) is built (heights and woods/crops, but not the millions of single trees,
   which the bake doesn't need: `new Terrain(def, rules, spawnTrees: false)`).
2. **Walls into sectors.** Each wall is listed against every sector it touches. Wall and hedgerow metres are counted
   per sector for the cover score.
3. **Each sector** (in parallel):
   - Its 64 x 64 m of 1 m squares are marked blocked where a fattened wall covers them, or past the map's edge.
   - The open squares are flood-filled into **pockets**. A sector cut by a long wall has two; a village sector may
     have one for the street and one for each closed courtyard. Pockets smaller than 4 m² are dropped. Each pocket
     gets a **point**: the open square nearest its middle.
   - The **ground numbers**, sampled on the terrain's 4 m squares:

| Number | Meaning | How |
|---|---|---|
| `Walkable` | Share of the sector a man can stand on (0..255) | Open squares / all squares |
| `MoveCost` | Time to cross, compared with open level grass (1) | Average of 1 / speed for woods (0.8) and crops (0.9), times 1 + half the uphill slowdown for the steepest slope (a route goes up as often as down, and only uphill is slow) |
| `Cover` | 0..1 | Woods 0.45, crops 0.15 (as the battlefield grid), plus 0.3 per 100 m of wall or hedge, capped at 1 |
| `Woods` | Share of woodland | |
| `MeanHeight` | Average ground height, m | |
| `Openness` | How overlooked/overlooking it is, 0..1 | 16 sight rays of 400 m from the middle at eye height; share that run their full length (crests and woods stop them) |
| `HedgeMetres` | Metres of hedgerow | Hedges hide men moving along them |

4. **Crossings.** For each pair of neighbouring sectors, the bake walks their shared 64 m edge and finds the stretches
   where an open square faces an open square. Each pair of pockets that face each other becomes an **edge** of the
   route graph, with a **portal** (the middle of the widest stretch), its **width** (open metres in all) and a
   **cost**: distance from one pocket's point to the portal times that sector's `MoveCost`, plus the same on the
   other side.
5. **Islands.** Pockets joined by any chain of edges share an island number, so "can I get there at all?" is one
   comparison (`MapBake.Connected(a, b)`).

### Asking it things
| Call | Answers |
|---|---|
| `SectorIndex(p)`, `SectorCenter(s)` | Which sector a spot is in, and its middle |
| `NodeAt(p)` | Which pocket a man standing at p is in (snaps up to 4 m out of a wall), or -1 |
| `EdgesOf(node)` | The crossings out of a pocket |
| `Connected(a, b)` | Whether any route joins two spots |

Only sectors split into more than one pocket keep their square-by-square pocket numbers (to answer `NodeAt`), so
the bake stays small: about 26 MB in memory and 3.7 MB on disk for 20 km.

### Files
`BakeCache.LoadOrBuild(def, path, out rebuilt)` loads `data/maps/NAME.bake` if its fingerprint matches, otherwise
bakes and saves it. Bake files are gzip-compressed binary, not committed to git (`*.bake` in `.gitignore`), and
rebuilt on demand, so they can never drift from the map. (Hooking the bake into loading a battle, and into the
Godot game, comes with the route search that uses it.)

## Timing
`dotnet run -c Release --project sim/GroundWar.Runner -- --bake-generated 20000` on the 4-core cloud machine
(29 Nov 2026):

| Map | Sectors | Pockets | Crossings | Bake time | Bake in memory | File |
|---|---|---|---|---|---|---|
| Generated 5 km | 79 x 79 | 6,346 | 12,426 | 0.6 s | 2 MB | 0.2 MB |
| Generated 20 km | 313 x 313 | 98,862 | 196,176 | 4.6 s | 26 MB | 3.7 MB |
| Every map in `data/maps` | | | | under 0.1 s each | | |

The generated 20 km map has 600 hills, 120 ridges, 1,280 woods and fields, 48 villages (33,775 wall and hedge
pieces in all) and two long barriers crossable only at gaps.

## The test map generator
`TestMapGenerator.Generate(size, seed)` makes a square map of any size: hills, ridges, woods, crop fields, hedgerow
lines, villages of walled houses with doorways, and long walls (a railway embankment, a canal) that can only be
crossed at a few gaps. Feature counts grow with the area. Same size and seed, same map. It is a test bed for the
huge-map code, not a battlefield.

## Tuning
`BakeSettings` (in `MapBake.cs`): sector size (64 m; whole metres), the man's half-width (0.3 m), the smallest pocket
kept (4 m²), the number and length of openness rays (16 x 400 m), the cover scores. Terrain speed factors come from
`data/rules.json` → `terrain`. Any change makes every saved bake out of date, and they rebuild themselves.

## Tests
`sim/GroundWar.Sim.Tests/MapBakeTests.cs`: an open map is one pocket per sector, all joined; the edge of a map that
isn't a whole number of sectors is blocked; a wall right across the map makes two islands and a gap joins them; a
hedge doesn't cut a route but counts as cover; a sector split by a wall has two pockets and knows which side you're
on; a closed room is its own island; woods and slopes cost more and woods are cover; saving and loading give the
same bake; two bakes are byte-identical; a changed map or changed rules refuse the old bake; the cache rebuilds only
when needed; every repo map bakes; the generator is repeatable; a 5 km map bakes quickly and its barriers can be
crossed; terrain heights are unchanged by the faster terrain build.

## Other changes in this step
- `Terrain` now adds each hill and ridge only to the corners it reaches, instead of checking every hill at every
  corner. Same heights (a test compares them to the plain sum), but a 20 km map with hundreds of hills builds in
  seconds instead of minutes.
- `Terrain` can skip placing woodland trees (`spawnTrees: false`), for the bake.
- The runner has `--bake` (bake every map in `data/maps`) and `--bake-generated SIZE` (time a made-up map).

## Known gaps
- No roads yet: the commander level will add them to map files and bake a road graph.
- `Openness` is measured from the middle of each sector only, and is "how far you can see", not "who can see you"
  from where; watched-ground costs for squad routes will use the commander's picture of the enemy, not the bake.
- Pockets are joined only straight across sector edges, not diagonally at corners (a soldier can't cut a corner
  either, so this loses nothing).
- The battle doesn't load or use the bake yet.
