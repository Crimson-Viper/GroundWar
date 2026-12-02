# Positions: deepening while held, decay when left

## What it is
A foxhole is not finished the moment it is dug. A man holding his hole with nothing to shoot at keeps working on it,
and it gets deeper and protects more the longer the position is held. A hole nobody is in loses its depth, and in
the end caves in, no better than a shell crater, until someone digs it out again.

This is the Core AI Spec's "a held position deepens the longer it is held and supplied" and "fortifications decay if
they are not supplied" (both Agreed 29 November 2026).

## Why
A position held for an hour should be much harder to take than one dug ten minutes ago. That rewards holding ground
and makes a settled front stiffen on its own, without anyone drawing it. The other half matters as much: a line
abandoned, or (once there is logistics) cut off from its supply, should not stay a fortress for ever. The front is
never drawn: it hardens wherever men stay, and softens where they leave.

## How it works
Each foxhole (`Crater` with `Foxhole` set) has a **depth** from 0 (a fresh scrape, just dug) to 1 (dug all the way
down).

**Protection** rises in a straight line with depth, from `combat.foxholeProtection` (0.75) for a scrape to
`combat.deepFoxholeProtection` (0.9) for a deep hole (`BattleMap.HoleProtection`). It still fades a little up close
like any foxhole (see [Close quarters](close-quarters.md)).

**Deepening** (`SoldierBrain`, the dig option, and `Battle.Deepen`). A man in his own foxhole who would otherwise do
nothing (same conditions as digging a new hole: squad holding, in his place, nobody shot at him for a while, not lying in
wait; see [Digging in](digging-in.md)) picks "deepen his foxhole" at a slightly lower score than digging a new one. Each second of work adds
1/3600 to the depth (`positions.deepenTime`: an hour of work from scrape to deep; men work in shifts, resting when the spade has tired
them, so by the clock it takes about two hours, see [Tiredness](tiredness.md)). His thought reads
"Deepening his foxhole (40% deep)". The work counts as digging for [Tiredness](tiredness.md).

**Decay** (`Battle.UpdatePositions`, every 5 s). A hole with an effective man of either side within 1.2 m of it is
kept up. A hole nobody is in loses depth: an hour (`positions.decayTime`) takes a deep hole back to a scrape. Once it
has no depth left and is still empty, after another half hour (`positions.caveInAfter`) it **caves in**: it protects
like a shell crater (0.6). A man told to hold who finds himself in a caved-in hole digs it out again (the full
`ai.digTime`), and it is a scrape once more.

**Supply.** A hole that someone is in is kept up only while his squad has building supplies (see
[Supply](supply.md)). A squad that has run out can't deepen its holes, and the holes its men are in wear back to
scrapes over two hours (`supply.unsuppliedDecayTime`), without caving in while they are manned.

## Where in the code
- `sim/GroundWar.Sim/Combat/Battle.Positions.cs`: `Deepen`, `UpdatePositions`, `Manned`.
- `sim/GroundWar.Sim/Battle.cs`: `Dig` (deepens an existing hole, or digs out a caved-in one), and the call to
  `UpdatePositions` in `Step`.
- `sim/GroundWar.Sim/AI/SoldierBrain.cs`: the dig option (step 5) and its execution.
- `sim/GroundWar.Sim/Map/BattleMap.cs`: `HoleProtection`, `Foxholes`, `Protection`.
- `Crater.Depth`, `Crater.CavedIn`, `Crater.BareFor`, `CoverPoint.Hole` (`Map/Obstacles.cs`); `PositionRules` in
  `Data/Rules.cs`.

## How to tune
| Number | Default | What it does |
|---|---|---|
| `combat.deepFoxholeProtection` | 0.9 | protection of a fully deep hole |
| `positions.enabled` | true | false: holes stay as dug, for good (the old behaviour) |
| `positions.deepenTime` | 3600 s | seconds of work from scrape to deep |
| `positions.decayTime` | 3600 s | seconds for an empty hole to go from deep to a scrape |
| `positions.caveInAfter` | 1800 s | seconds an empty scrape lasts before it caves in |
| `positions.checkInterval`, `positions.manRadius` | 5 s, 1.2 m | how often holes are checked; how close a man must be to keep one up |

Today's battles last 10 to 20 minutes, so a hole gets only about a quarter of the way down and nothing caves in. The
numbers are set for the long holds on R.U.S.E.-sized maps. Lower `deepenTime` to see it in a short battle.

## How to test
`dotnet test sim/GroundWar.Sim.Tests --filter PositionTests`:
- a deeper hole protects more, from the scrape's 0.75 to the deep hole's 0.9;
- defenders holding quiet ground keep digging their holes deeper;
- an empty hole loses its depth, then caves in and protects like a crater;
- a hole someone is in doesn't decay;
- turned off, holes stay as dug.

In the game, click a defender holding quiet ground: his thought reads "Deepening his foxhole".

## Results
| | Before | After |
|---|---|---|
| Realism suite (100 battles each) | 51 of 60 | 51 of 60 |
| Farmhouse: Blue (attacker) wins of 100 | 68 | 70 |
| Squad attack: Blue wins of 100 | 19 | 18 |
| Battalion battle, seeds 1 to 12: Blue wins | 5 | 4 |
| 1,000-a-side stress test | 9x real time | 8 to 9x real time, the same battle |

- In a 10 to 15 minute fight a defender's hole gets about a sixth of the way down (0.75 to about 0.78), so the
  realism scenarios hardly move; the changes above are within chance. The effect is meant for long holds.
- The stress test is the same battle to the shot; timed runs went 33 to 36 s and a profiled run was a
  little faster than before, so the speed difference is run-to-run noise.

## Not done yet
- **Trenches and wire** come after a hole is deep: see [Trenches and wire](trenches-and-wire.md).
- **Shellfire.** A shell bursting on a hole doesn't yet knock it back.
- **Drawing.** The game doesn't yet show how deep a hole is, or that it has caved in.
