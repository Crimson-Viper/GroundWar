# Supply: depots, supply lines and upkeep

## What it is
The first piece of logistics. Each side has supply depots. Carrying parties take building supplies (wire, timber,
sandbags) and rations (food and water) from a depot to every squad, as long as the way from the depot to the squad is
open. A squad whose line is cut lives on what it has. Keeping dug positions up uses building supplies, so a cut-off
squad's holes slowly wear back to scrapes. Rations run down all the time, and a company short of them can't get back
to full readiness, however long it rests.

This is the Core AI Spec's "Fortifications need supply" and "Supply caps readiness" (both Agreed 29 November 2026),
and the "Upkeep" rule in the Logistics and Fortification design doc.

## Why
Without supply, a dug-in line was a fortress for ever, and the only way to beat it was to attack it. The spec wants a
second way: get across its supply and it wears down on its own, before any attack. It also wants a front held far
from its supply to be weaker than one held close to it.

The front is still never drawn. Nobody marks where "our side" ends. A line is cut only where enemy men are actually
standing across it, so a cut happens wherever a fight, a flanking move or an infiltration puts them.

## How it works

**Depots** (`Depot`, set up in `Battle.SetUpSupply`). A scenario can list depots for each side (`"depots"` in the side,
each a name and a position). With none listed, a side with a battalion HQ gets one depot at its HQ. A side with
neither (the older small scenarios) is never short of anything, so those battles are fought exactly as before. A depot
is fed from the rear without limit for now. It is **taken** when enemy fighting men are within 25 m of it and none of
its own side are (`depotTakenRadius`); a taken depot supplies nobody.

**Is a squad supplied?** (`Battle.UpdateSupply`, every 10 s per squad, `checkInterval`). For each of its side's depots
within 4 km (`maxReach`), nearest first, the straight line from the depot to the middle of the squad is checked. The
line is **cut** if any enemy fighting man is within 60 m of it (`cutRadius`). The last 80 m next to the squad is left
out (`frontGap`): the enemy a squad is fighting in front of it doesn't cut its supply, enemy men behind it do. The
squad is supplied from the nearest depot with an open line. If every depot in reach is cut off, it is "cut off"; if
none is in reach, "no depot in reach". The log says when a squad is cut off and when it has supply again.

**What it holds.** Each squad has two stocks, from 0 to 1 of a full load (`Group.Stores`, `Group.Rations`). Both start
full.

- **Building supplies** are used only while some of its men are in foxholes, keeping them up: a full load lasts two
  hours (`storesLastFor`).
- **Rations** are used all the time: a full load lasts four hours (`rationsLastFor`).
- **Carrying parties** bring both while it is supplied. A full load takes 15 minutes at the depot itself
  (`refillTime`) plus the walk there and back at 1.2 m/s (`carrySpeed`). So a squad 1.5 km out gets a full load in
  about 57 minutes, and a squad about 3.8 km out only just keeps up with what it uses: **the further from the depot,
  the thinner the supply**, and past that a line wears down even when it is open.

**Upkeep** (`Battle.UpdatePositions`, see [Positions](positions.md)). A foxhole someone is in is kept up as long as his
squad has building supplies. Once his squad has none:
- he can't deepen his hole any more (the dig option is not offered, and work stops);
- the hole wears back to a scrape over two hours (`unsuppliedDecayTime`). It doesn't cave in while he is in it: he
  keeps the scrape open, but all the depth dug over the hours is lost.

An empty hole decays as before, supplied or not. Wire belts and trenches add to a squad's upkeep and decay without building supplies too: see
[Trenches and wire](trenches-and-wire.md).

**Supply caps readiness** (`Battle.RationCap`, used by `Battle.Readiness`). A company's readiness (see
[Readiness](readiness.md)) can't go above a cap set by its squads' rations: no cap while they average half or more
(`hungryBelow`), falling in a straight line to 0.5 (`starvedReadiness`) when they are gone. A hungry company is
refused for attacks by its own commander and by battalion, as a tired or shaken one is.

**In the game**, the details panel (I) for a selected man shows his squad's supply: "Supply: CUT OFF stores 40%,
rations 70% (cut off: enemy across the line to the depot)".

## Where in the code
- `sim/GroundWar.Sim/Combat/Battle.Supply.cs`: `Depot`, `SetUpSupply`, `UpdateSupply`, `SupplyGroup`, `LineCut`,
  `RationCap`, `HasStores`.
- `sim/GroundWar.Sim/Combat/Battle.Positions.cs`: manned holes wear down without stores; no deepening without stores.
- `sim/GroundWar.Sim/AI/SoldierBrain.cs`: the "deepen his foxhole" option needs stores.
- `sim/GroundWar.Sim/Combat/Battle.Readiness.cs`: the ration cap.
- `Group.Stores`, `Group.Rations`, `Group.Supplied`, `Group.SupplyNote` (`Units/Group.cs`); `SupplyRules` in
  `Data/Rules.cs`; `DepotDef` and `SideDef.Depots` in `Data/ScenarioDef.cs`.
- `game/Hud.cs`: the supply line in the details panel.

## How to tune
`data/rules.json`, `"supply"`:

| Number | Default | What it does |
|---|---|---|
| `enabled` | true | false: nobody is ever short (the old behaviour) |
| `checkInterval` | 10 s | how often each squad's supply is worked out |
| `maxReach` | 4000 m | a depot further than this can't supply a squad |
| `cutRadius` | 60 m | an enemy fighting man this close to the line cuts it |
| `frontGap` | 80 m | the last stretch next to the squad that the enemy in front doesn't cut |
| `refillTime`, `carrySpeed` | 900 s, 1.2 m/s | a full load takes this long plus the walk there and back |
| `storesLastFor` | 7200 s | a full load of building supplies, keeping holes up |
| `rationsLastFor` | 14400 s | a full load of rations |
| `unsuppliedDecayTime` | 7200 s | a manned hole of a squad with no stores wears back to a scrape over this long |
| `hungryBelow`, `starvedReadiness` | 0.5, 0.5 | rations below this start to cap readiness, down to this cap |
| `depotTakenRadius` | 25 m | enemy this close to a depot, with none of its own side, take it |

To add depots to a scenario, give a side `"depots": [ { "name": "Forward dump", "position": [x, y] } ]`.

## How to test
`dotnet test sim/GroundWar.Sim.Tests --filter SupplyTests`:
- a side with an HQ gets a depot there, and a scenario with no HQ never runs short;
- a squad with an open line to its depot is refilled, and slower the further away it is;
- an enemy man half way to the depot cuts the line, but one 40 m in front of the squad doesn't;
- a cut-off squad uses up its building supplies, then its manned hole wears back to a scrape without caving in;
- a company short of rations can't reach full readiness;
- a depot is taken when the enemy is on it and none of its own side;
- turned off, nobody is ever short.

## Results
| | Before | After |
|---|---|---|
| Realism suite (100 battles each) | 51 of 60 | 51 of 60, the same battles |
| 1,000-a-side stress test | 11x real time | 11x real time, the same battle |
| Battalion battle, seeds 1 to 6: Blue wins | 2 | 2, the same battles |

Nothing changed in today's battles, shot for shot. The realism scenarios have no HQ, so they have no supply at all.
The battalion battle does, but it lasts about an hour: every squad starts with full stocks, and nobody is cut off long
enough to run out (a full load of building supplies lasts two hours, rations four). Supply is meant for the long
holds on R.U.S.E.-sized maps. To see it in a short battle, lower `storesLastFor` and `rationsLastFor`. The stress test
timing (27 s for 5 battle-minutes on this machine) is the same before and after.

## Not done yet
- **Ammunition, medical and mechanical supplies.** Only building supplies and rations move. Men still start with
  all the ammunition they will get.
- **Real carrying parties and convoys.** Supply is a flow along a straight line, not men and trucks on roads that can
  be ambushed or shelled. Routes, trucks and the player's supply orders are later logistics work.
- **Depot stock.** A depot never runs dry; nothing feeds it from the rear yet.
- **Cut-off squads heading home.** The spec wants squads cut off from their side to try to get back to friendly
  lines. Not yet: they stay and live on what they have.
- **Commanders weighing supply.** Supply is not in the strength map yet, and commanders don't yet aim to cut the
  enemy's supply on purpose.
