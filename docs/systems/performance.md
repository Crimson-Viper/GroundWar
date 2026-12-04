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
| runners out | Runners on their way, and how many have been out over 30 minutes (should be 0: a runner who never arrives means an order that never does) |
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

## Two kinds of speed-up (Jimmy, 4 Dec 2026)
Speed-ups 1 to 3, 5 and 6 are **exact**: the battle plays out tick for tick as before (same fingerprints). From 4 Dec
2026 speed-ups may also be **statistically the same**: single battles differ in detail, but the realism suite at 100
battles stays inside its noise against `main`, and the rail battalion battle's outcomes over several seeds look the
same. Speed-up 4 is the first of that kind. Each such speed-up has a number in `data/rules.json` that turns it off, so
the old behaviour can always be compared.

### 4. Runners plan on the coarse map (Dec 2026, statistically the same)
**What was slow.** A runner carrying a message searched the 1 m grid all the way to the squad he was looking for, and
again every 10 s because the squad moves. On an 8 km map most of those searches gave up after 40,000 squares (he then
ran in a straight line, through walls). In the heavy fighting of the rail battle (dozens of runners out) this was the
biggest single cost: 14% of the whole tick, 430 million squares searched in 15 battle-minutes.

**What it does now.** A runner with more than `comms.runnerPlanBeyond` (150 m) to go plans his way once on the map
bake's 64 m route graph, the same one squad leaders use ([squad routes](squad-routes.md)), with no extra cost for
watched ground. Every 10 s, or sooner when he reaches the end of the stretch he planned, he searches the 1 m grid only for the next stretch of that route (about
36 m ahead). He plans the long way again when the squad has moved more than `comms.runnerReplanMoved` (100 m). Inside
150 m he searches the whole way as before. He runs at the same speed and is shot at the same way; his route can differ
(it now goes round woods and through gaps instead of straight), so messages arrive at slightly different times and
battles differ in detail.

**A lesson from the first version.** A runner only crossed places off his route when he looked again, so one who
had just passed a place planned his next stretch back through it, and ran to and fro for ever. His order never arrived.
Small battles hid it (the realism suite barely moved); four seeds of the rail battle showed it at once: much less
fighting on every seed. Each planned stretch now marks which places it passes, and those are behind him however he
replans. `--perf` prints runners out over 30 minutes, and `NoRunnerIsLeftRunningRoundInCirclesInTheRailBattle` tests it.
Check a statistical speed-up on the big battle, not just the suite.

**Where.** `RunnerPath` and `MoveRunner` in `sim/GroundWar.Sim/Combat/Battle.Comms.cs`; `RunnerRoute` on `Message`.

**How to tune.** `"comms"` in `data/rules.json`: `runnerPlanBeyond` (0 = the old way, exactly), `runnerReplanMoved`.

**Result** (speed-ups 4 to 6 together; full 4-hour rail battle on Jimmy's PC, an i5-12600K, 4 battles at once):

| Seed | `main` | With speed-ups 4 to 6 |
|---|---|---|
| 1 | 470 s (31x), Blue wins | 242 s (60x), Blue wins |
| 2 | 390 s (37x), Blue wins | 290 s (50x), Red wins |
| 3 | 514 s (28x), Blue wins | 306 s (47x), Blue wins |
| 4 | 708 s (20x), Blue wins | 353 s (41x), Red wins |

1.75x faster over the four. `other` (messages and runners) fell from 10-22 to under 3 ms per battle-second. Share of
squads in contact at 4:00: 43/69/66/75% against 71/67/66/82% on `main`. The battles are different battles (two seeds
change winner on this mirrored map), which is what "statistically the same" allows; four seeds are too few to say
anything about which side wins more often. Realism suite at 100 battles: 51 of 60 on both, only the farmhouse scenario
moved (Blue wins 60 → 63).

### 5. A stuck tank doesn't ask again (Dec 2026, exact)
A tank that found no way from where it stands to where it wants to go asked again every time it thought, some 500
times a battle-second across the stuck tanks, and each time worked out a road route and a bake route before the
remembered path answers said no. `Battle.SetTankMove` now remembers the last question that had no answer
(`Soldier.NoWayFrom`, `NoWayTo`) and says no at once to the same one. The map doesn't change, so the answer can't.

### 6. The 400 m search borrows its list (Dec 2026, exact)
Speed-up 3 made a new list for every wide search, which had become 12% of the tick in heavy fighting. The lists now come from a
small pool in `SoldierHash` and go back when the caller is done.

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
- A runner's danger check (enemies within 250 m who can see him, once a second per runner) is now most of what
  runners cost.
- Men's own moves in the fight (`SetMove` on the 1 m grid) and the cover checks against walls.
- The Godot side: the battle runs on the main thread; on its own thread the frame rate would stop waiting on it.
