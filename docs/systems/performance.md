# Performance: measuring speed and the speed-ups

## What it is
How fast the simulation runs, how to measure it, and every speed-up made to it, with before and after numbers.
The rule for every speed-up: **the battle must play out exactly the same.** A speed-up may only change how long the
computer takes, never what the men do. Each one is checked with the state fingerprint below (same numbers, tick for
tick) and with the realism suite at 100 battles (same table, line for line).

## Why
The rail battalion battle (1,000 men a side, 8 km map, 4 hours) took 1 to 2 hours of computer time per run, and the
Godot game has to run the same simulation live while drawing it. Faster runs mean more battles tested, and a
smoother game.

## Measuring: `--perf`
```
dotnet run -c Release --project sim/GroundWar.Runner -- --scenario scenarios/rail_battalion.json --seed 1 --perf 600 [--until 5400]
```
Plays one battle (no player, as with every runner option) and every 600 battle-seconds prints one line:

| Column | Means |
|---|---|
| time | Battle clock |
| x-real | Battle-seconds run per real second over that stretch (60x = a battle-hour a minute) |
| fit B/R | Men still fighting on each side |
| contact/alert/quiet% | Share of squad-ticks at each [activity level](activity-lod.md) |
| ms per battle-second by part | Where the time went: the parts of `Battle.Step` timed by `Core.Profile` (`squads`, `perceive`, `think`, `weapons`, `move`, `morale`, `other`; `think.*` are parts of `think`). Only parts over 0.5 ms are shown |
| paths | Path searches on the 1 m grids for men and for tanks: how many were asked for, how many were answered from memory (see Speed-up 2), and how many thousand squares the rest searched |
| state | The **fingerprint**: a hash of every man's position, status, nerve and magazine, and of all the log text so far |

At the end it prints the whole run's totals. `--until n` stops at battle-second n.

Code: `sim/GroundWar.Sim/PerfTimeline.cs`, option parsing in `sim/GroundWar.Runner/Program.cs`.

### Checking a speed-up changed nothing
1. Build `main` in a second folder, run `--perf 600 --until 5400` on both, and compare the `state` column: every line
   must match. Any difference means the change altered the battle.
2. Run `--realism-suite --battles 100` on both and diff the outputs: they must be identical.
3. `dotnet test sim/GroundWar.Sim.Tests`.

### Finding hot spots
The `--perf` parts say which part of the tick is slow. To see which function, sample the runner with `dotnet-trace`
(`dotnet tool install -g dotnet-trace`):
```
dotnet-trace collect --format Speedscope -o run.nettrace -- dotnet sim/GroundWar.Runner/bin/Release/net8.0/GroundWar.Runner.dll --scenario scenarios/rail_battalion.json --perf 600 --until 2400
```
and open `run.speedscope.json` at speedscope.app (left-heavy view), or sum it with a short script.

## Where the time went (rail battalion, seed 1, before any speed-up, 3 Dec 2026)

| Battle time | Speed | Main cost |
|---|---|---|
| 0:00 to 0:20 | 19 to 30x | `morale` 17 ms per battle-second, of which most was the friendly-tank check |
| 0:20 to 0:45 | 5 to 7x | `think` 120 to 180 ms per battle-second: tanks searching for paths they could never find |
| 0:45 to 1:30 | 30 to 37x | `morale` again |
| 1:30 on (contact) | under 20x | the fight itself (see the open list below) |

## Speed-ups

### 1. Friendly tank nearby (Dec 2026)
**What was slow.** Every man, every tick, asks "is one of our tanks within 40 m?" ([vehicle support](vehicle-support.md)).
It walked all the 20 m squares within 40 m in the soldier hash (49 squares) and every man in them, about a million
square lookups per battle-second at battalion size: 37% of the whole tick early in the rail battle.

**What it does now.** The soldier hash keeps a short list of each side's tanks as it is rebuilt each tick, with the
square each stands in. `SoldierHash.AnyTankNear` checks only those (16 a side), using the same squares and the same
distance test as before, so it gives exactly the same answer.

**Where.** `sim/GroundWar.Sim/Units/SoldierHash.cs` (`AnyTankNear`), called from `FriendlyTankNear` in
`Combat/Battle.Morale.cs`.

**Result.** `morale` 17 → 4 ms per battle-second; the first 10 battle-minutes ran at 49x instead of 30x. Fingerprints
identical.

### 2. Path answers remembered (Dec 2026)
**What was slow.** A tank that can't find a way (its goal is behind a wood, or across a river it can't reach within
the search limit) stays where it is and asks again on its next thought, every few seconds. Each failed search on the
1 m tank grid looks at 40,000 squares before giving up. From 0:20 to 0:45 of the rail battle some 15,000 such searches
were made every 5 battle-minutes, nearly all the same question asked again, and the battle slowed to 5x.

**What it does now.** The 1 m grids (`NavGrid`, for men and for tanks) remember the answer to each search: the start,
the goal and the search limit, and the path found or the fact that none was. The grids never change once built (walls,
buildings and woods are in them from the start; works and wire don't change them), so the same question always has the
same answer, and a repeat gets the remembered one at once. Each caller gets its own copy of the path. If anything ever
blocks a square after the start, the memory is emptied. It holds up to 8,192 answers, then starts again empty.

**Where.** `sim/GroundWar.Sim/Map/NavGrid.cs` (`FindPath`, `_found`; the search itself is now `Search`).

**Result.** First 40 battle-minutes of the rail battle: 229 s → 47 s (4.9x faster). Tank searches answered from memory:
about 93% from 0:25 on. Fingerprints identical.

**How to tune.** `FoundLimit` in `NavGrid.cs` (8,192). There is nothing else to tune; it can't change a battle.

### 3. Looking 400 m: only the squares with men in them (Dec 2026)
**What was slow.** Each look round (`Battle.Perceive`) asks the soldier hash for enemies within 400 m, nearest
first. The hash walked every 20 m square in that radius in ring order, about 1,400 squares per look, nearly all of them
empty. In the fight this was a quarter of the whole tick.

**What it does now.** As the hash is rebuilt each tick it also lists, per side, the squares that hold men. When that
list is shorter than the number of squares in the radius, `SoldierHash.Near` goes through the list instead: it keeps
the squares inside the radius, puts them in the same ring order the walk would have used (each square's place in the
ring order is worked out once, in `_ringIndex`), and gives the men in exactly the same order. Small searches (a friend
within 15 m) still walk the rings, which is quicker for them. Same men, same order, so the same battle.

**Where.** `sim/GroundWar.Sim/Units/SoldierHash.cs` (`Near`, `NearByOccupied`, `NearByRings`, `RingsWithin`).

**Result.** Rail battle (seed 1, on `main` after PR #90's garrisons), `perceive` in the fight (1:50 to 2:10): 15-20 →
5-8 ms per battle-second; the first 2:10 ran in 232 s instead of 266 s. Fingerprints identical to `main` up to 2:10;
realism suite identical at 100 battles.

## In the game: the frame meter (F3)
F3 in the game shows, averaged over the last second: frames per second; milliseconds per frame spent running the battle
(and how many 0.1 s steps each frame ran), updating the soldiers and tanks, the effects (smoke, comms, map table,
sound, battle cam) and the HUD; the renderer's own CPU and GPU time and draw calls; and how many frames the battle
couldn't keep up with the chosen speed (it is slowed down then rather than freezing). It only reads clocks.
In screenshot mode `--overlays=m` turns it on. Code: `game/FrameMeter.cs`, timed in `Main._Process`.

Reading it: if **battle** is most of the frame, the simulation is the limit (the speed-ups above help, and higher game
speeds run more steps a frame); if **render GPU** is, it is the graphics card; **soldiers**, **effects** or **HUD**
point at the Godot code in `game/`.

## Open: still to look at
See the profile report linked from the performance thread; this list is updated as speed-ups land.
- The contact phase (1:30 on): perception, the soldier brain's choice of what to do (`think.execute`) and cover search.
- The Godot side at 1,000 a side on the zoomed-out map table.
