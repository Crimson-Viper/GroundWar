# Trenches and wire

## What it is
A squad holding quiet ground does not stop once its foxholes are dug deep. It goes on working: first it lays a belt
of barbed wire across its front, then it joins its holes with trenches, a short stretch at a time. Wire slows men
crossing it to a crawl, right where the squad's guns are aimed. A trench protects like a deep foxhole all along its
length, and men walk along it at full pace. Both take building supplies to build and to keep up (see
[Supply](supply.md)). Shellfire cuts wire, and wire left alone or unsupplied falls apart; a stretch of trench nobody
is in decays like an empty hole.

This is the Core AI Spec's "a held position deepens the longer it is held and supplied: foxholes become trenches and
wire is added" (Agreed 29 November 2026), and the field works the Logistics and Fortification design doc gives to
infantry: "simple trenches, wire and MG nests whenever they're told to hold".

## Why
A position held for hours should be a different thing from one held for minutes: wire in front, holes joined up, men
able to move along the line under cover. That is what makes a settled front stiffen on its own, so an attacker has to
shell the wire and the trench before he goes in. It also gives artillery a job beyond killing men.

The front is never drawn. Nobody plans a trench line: works grow wherever squads happen to hold, and only there.

## How it works

**When a squad works** (`Battle.PlanWorks`, every 5 s, `works.checkInterval`). A squad gets on with works only if:
- it is told to hold and is defending (not attacking, falling back or moving);
- it is not in a fight (its activity is Alert or Quiet, not Contact; see [Activity LOD](activity-lod.md));
- its nerve is steady;
- it has building supplies (a side with no supply system never runs short);
- at least half its fit men are in fully deep holes (`startWhenDeep`). Holes take an hour of work to get deep (see
  [Positions](positions.md)), so works start after that.

It does one job at a time.

**1. Wire first.** The squad's belt is a straight line 30 m long (`wireLength`), centred 35 m in front of the squad
(`wireDistance`), across the way it faces. Laying it takes 4 man-hours of work (`wireWork`): about half an hour for a
squad of eight. A belt being laid holds nobody up until it is a quarter done (`wireHoldsFrom`). Each squad lays one
belt.

**2. Then trenches.** The squad picks the closest pair of its own deep holes within 12 m of each other (`trenchLink`)
that are not yet joined, and digs a trench between them. The trench is dug in cells 1.5 m long (`trenchCell`), at 20
man-minutes a metre (`trenchWorkPerMetre`), so a 10 m stretch takes a squad of eight about 25 minutes. Each cell is in
use the moment it is dug: a deep hole a man can stand in, fire from, or walk through. When one stretch is finished it
starts the next, until every close pair of its holes is joined.

**Who does the work** (`Battle.WorkOnWorks`, from `SoldierBrain`'s dig option). A man in his own deep hole, who would
otherwise have nothing to do (the same conditions as digging: told to hold, in place, nobody shooting at him for
10 s, not lying in wait), works on the squad's job at a slightly lower score than deepening a hole. His thought reads
"Laying wire (40%)" or "Digging a trench (60%)". Each second of his counts as one man-second. For now the work is done
from where he stands: men don't walk out to the wire.

**What wire does** (`BattleMap.WireFactor`, used in `Battle.Move`). A man within 1.5 m of a belt (`wireHalfWidth`) is
slowed to 15% of his pace in an intact belt (`wireSlowest`), less slowed in a damaged one. It holds up anyone, the
squad's own men too. Tanks drive over it.

**What a trench does.** Each cell is a deep foxhole (protection 0.9, the same as a deep hole, fading up close like any
foxhole; see [Close quarters](close-quarters.md)), so a man anywhere along a dug trench is covered, and moving along it
he is covered all the way. Unlike a shell crater, men are not slowed walking through a trench.

**Cutting and decay** (`Battle.CutWire`, `Battle.UpdateWorks`).
- A mortar bomb or shell bursting within 5 m of a belt (`wireCutRadius`) cuts 30% of it (`wireCutPerHit`). Grenades
  and smoke don't.
- A belt whose squad has gone (no fit man of it within 80 m, `wireKeptWithin`) or has no building supplies falls
  apart over two hours (`wireDecayTime`).
- A stretch of trench is kept up while any fit man is in it, as long as his squad has building supplies. Nobody in
  it, it loses its depth over an hour and then caves in, cell by cell, like an empty hole (see [Positions](positions.md)).

**Upkeep** (`Battle.WorksUpkeep`, used by [Supply](supply.md)). A squad keeping up a belt uses building supplies half
as fast again as for its holes alone (`wireUpkeep`), and each finished trench adds a quarter (`trenchUpkeep`). So a
squad that has dug in thoroughly needs more supply, and suffers sooner when cut off.

**In the game** the wire is drawn as a row of pickets with a coil between them, as far as it has been laid, with gaps
where it has been cut. Trench cells are drawn like foxholes, so a finished trench shows as a dug line between two
holes. The log says when a squad starts and finishes its wire and each trench.

## Where in the code
- `sim/GroundWar.Sim/Combat/Battle.Works.cs`: `UpdateWorks`, `PlanWorks`, `WorkOnWorks`, `CutWire`, `WorksUpkeep`,
  `MannedTrench`, `HasWorks`, `WorksThought`.
- `sim/GroundWar.Sim/Map/Obstacles.cs`: `TrenchLink`, `WireBelt`, `Crater.Trench`.
- `sim/GroundWar.Sim/Map/BattleMap.cs`: `AddTrenchCell`, `AddWire`, `Wire`, `WireFactor`; `InCrater` leaves trench
  cells out.
- `sim/GroundWar.Sim/Combat/Battle.Positions.cs`: a deep hole's man goes on to the works; trench cells kept up while
  anyone is in that stretch.
- `sim/GroundWar.Sim/AI/SoldierBrain.cs`: the works option and its thought.
- `sim/GroundWar.Sim/Combat/Battle.Movement.cs`: the wire slowdown. `Battle.Support.cs`: shells cut wire.
- `Group.Wire`, `Group.Digging`, `Group.TrenchesDug` (`Units/Group.cs`); `WorksRules` in `Data/Rules.cs`.
- `game/MapView.cs`: `RebuildWire` draws the belts.

## How to tune
`data/rules.json`, `"works"`:

| Number | Default | What it does |
|---|---|---|
| `enabled` | true | false: holes only get deeper, as before |
| `checkInterval` | 5 s | how often squads' works are planned and wire upkeep checked |
| `startWhenDeep` | 0.5 | share of the squad's fit men in deep holes before works start |
| `wireDistance`, `wireLength` | 35 m, 30 m | where the belt goes and how long it is |
| `wireWork` | 14400 man-s | work to lay a belt (4 man-hours) |
| `wireHalfWidth` | 1.5 m | how close to the belt a man is caught in it |
| `wireHoldsFrom`, `wireSlowest` | 0.25, 0.15 | a belt holds men up from a quarter done; an intact one slows them to 15% |
| `wireCutRadius`, `wireCutPerHit` | 5 m, 0.3 | a burst this close cuts this much of a belt |
| `wireDecayTime`, `wireKeptWithin` | 7200 s, 80 m | a belt left alone or unsupplied falls apart over this long; its squad's men this close keep it up |
| `trenchLink` | 12 m | two of the squad's deep holes this close are joined by a trench |
| `trenchCell`, `trenchWorkPerMetre` | 1.5 m, 1200 man-s | trench cell length; work per metre |
| `wireUpkeep`, `trenchUpkeep` | 0.5, 0.25 | extra building supplies used for a belt and for each finished trench |

Battles in the realism suite last 10 to 25 minutes, so holes never get deep enough for works to start, and nothing
here happens in them. The numbers are set for long holds. Lower `positions.deepenTime`, `wireWork` and
`trenchWorkPerMetre` to watch it in a short battle.

## How to test
`dotnet test sim/GroundWar.Sim.Tests --filter WorksTests`:
- a squad dug in deep lays wire in front of it, then starts a trench between two of its holes;
- wire slows men crossing it to a crawl, and only once a quarter is laid;
- shellfire cuts wire, its squad's men keep it up, and with them gone it falls apart;
- a trench is dug a cell at a time and protects like a deep hole all along, with no slowdown;
- an empty trench decays and a manned one doesn't;
- turned off, there are no works; a fight stops the work;
- in a battle with the digging sped up, defenders holding quiet ground lay wire and dig.

## Results
| | Before | After |
|---|---|---|
| Realism suite (100 battles each) | 51 of 60 | 51 of 60, the same battles |
| 1,000-a-side stress test | 11x real time | 11x real time, the same battle |
| Battalion battle, seeds 1 to 6: Blue wins | 3 | 3, the same battles |

Nothing changed in today's battles, shot for shot: even the hour-long battalion battle ends before most holes are
dug deep (an hour of work), so no squad gets on to wire or trenches. A test with the digging sped up shows defenders
laying wire and digging trenches in a few minutes. The wire check in movement costs nothing while there is no wire.

## Not done yet
- **Walking out to the wire.** Men lay wire from their holes. They should go out to it, in the open, and come back.
- **Cutting a way through.** Attackers don't yet cut gaps or look for the gap; they push through slowly. Squad routes
  don't avoid wire, and commanders don't plan for it or ask for it to be shelled on purpose.
- **Seeing works.** The enemy's works are not yet spotted as works ("spotting one man of a dug-in position reveals
  its outline" in the spec).
- **MG nests, bunkers, communication trenches.** Only wire and fire trenches between neighbouring holes. Planned works
  by engineers come with the player's base building.
- **Block march.** Men marching as one block (quiet squads far from the enemy) are not slowed by wire.
