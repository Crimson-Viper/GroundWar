# Main bases, towns and roads

## What it is
Jimmy's decision (30 November 2026, in the Logistics and Fortification design doc): **each side has one main base,
and it is a rail hub.** Everything comes into the battlefield through it (supplies, fuel, reinforcements, vehicles)
and everything that leaves the battlefield leaves through it. **The map between the two bases has towns joined by
roads.**

What is built so far:

- **Map data.** A map can list `towns` (named places), `railways` (lines) and `bases` (each side's main base). The
  houses and streets of a town are ordinary walls and roads.
- **The rail hub is the top of the supply chain.** A side whose map gives it a main base gets a depot at the base,
  the **railhead** (`Depot.IsRailHub`), instead of the old dump at its HQ. It has carrying parties like any depot.
  Forward depots a scenario lists are kept beside it.
- **Towns are the places to fight over.** A battalion scenario that lists no key points of its own has its
  battalion commanders fight over the map's towns.
- **Trains.** A scenario can give a side trains: at a set time a train brings groups (reinforcements, tanks) to the
  side's rail hub. Until then the men wait at the hub, out of the battle. If the hub has been lost, the train never
  comes. A broken man within 400 m of his hub runs for it and leaves the battlefield there by train.
- **Trains and the railway are backstory, not part of the battle** (Jimmy, 30 November 2026: "They are just the
  explanation for how soldiers, supplies, etc get to the battlefield"). A train is never seen on the map and can't
  be shot, shelled or bombed: men aboard are `SoldierStatus.OnTrain`, which keeps them out of the spatial hash, so
  no eye, bullet, blast or commander ever finds them. The railway line can't be cut: the battle never reads
  `railways` at all, they are drawn on the map and nothing more. Cutting a side off is done by taking its hub
  (which ends the battle) or by getting across the roads and paths its supply walks and drives along from the
  railhead, never by touching the line.
- **Battle maps of any size, up to 20 km**, can be made with towns, a joined-up road net, both bases and their
  railways (`TestMapGenerator.Generate(size, seed, withBases: true)`, or the runner's `--write-map`), and drawn
  top-down with `tools/render_map.py`.

![A generated 20 km battle map](../screenshots/rail-country-20km.png)

*A generated 20 x 20 km battle map (seed 1): Blue's main base on the west edge, Red's on the east, each with its
railway in from its own edge (black line with sleepers), 48 named towns (red circles) and the roads joining them
(white). Woods are dark green, fields yellow, the thin black lines are hedges, and the two long straight lines are
barriers (an embankment and a canal) crossed only at gaps.*

## Why
Supply until now came out of thin air at a depot beside the HQ. On a R.U.S.E.-sized map that is not enough: the
question of where supplies come from, how far they have to travel and along which roads is a big part of the
battle. A rail hub gives each side one place where everything starts, at its own rear. Everything else (forward
depots, trucks, carrying parties) is about getting things from there to the front, and the enemy can fight over
any step of it. Roads make that travel fast for vehicles, which ties supply to the road net and the towns that sit
on it, and so gives the battle its natural places to fight over, without anyone drawing a front.

## How it works

**Map data** (`sim/GroundWar.Sim/Data/MapDef.cs`):

```json
"towns":    [ { "name": "Dunstead", "position": [4419.7, 15280.6], "radius": 150 } ],
"railways": [ { "points": [[0, 8165.7], [150, 8178.6], [300, 8183.9], [450, 8187.9], [600, 8191.4]] } ],
"bases":    [ { "side": "Blue", "name": "Blue main base", "position": [600, 8191.4], "radius": 120 } ]
```

A side has at most one base (a second is an error). A base for a side that isn't in the scenario is ignored.

**In the battle** (`sim/GroundWar.Sim/Combat/Battle.RailHubs.cs`): `SetUpRailHubs` reads the towns and bases
before supply is set up. `Battle.Hub(side)` is the side's `RailHub` (or null), `Battle.Towns` the towns.

**Supply** (`Battle.SetUpSupply`, see [Supply](supply.md)): each side gets its listed depots, then the railhead if it
has a base. Only a side with no base and no listed depots gets a dump at its HQ, as before. The railhead never runs
dry (no depot does yet). It is taken like any depot, when enemy fighting men stand on it and none of its own side
do, and then `RailHub.Lost` is true and it supplies nobody.

**Key points** (`Battle.SetUpBattalions`): if the scenario lists none, each town becomes one, named after the town,
at its middle, with a radius of the town's own radius but at most 60 m (the middle of a town is what is held, not
its whole spread).

**The HQ and the base.** The rail hub *is* the battalion HQ (Jimmy, 30 Nov 2026): the HQ stands at the hub's middle
whatever position the scenario gives, and taking the hub loses the battle and cuts the side off in the same moment.
See [The rail hub is the HQ](hub-is-the-hq.md).

**Trains** (`Battle.SetUpTrains`, `UpdateTrains`). A side lists its trains in the scenario:

```json
"trains": [ { "time": 900, "groups": ["Blue Tank", "Blue Reserve Squad"] } ]
```

The groups are ordinary groups in the side's `groups`, with their orders and objective, but they must not be in a
company (a train brings them under battalion) and the side must have a main base. At the start they are put at the
hub (their own spawn place is ignored) with every man, and a tank's crew, `SoldierStatus.OnTrain`: not drawn, not
seen, not counted as lost, no brain, no supply. When the train is due, every man becomes active (crews go back
inside their tanks), and the group is given its scenario order as if it had just arrived by radio, with a march
route along the roads for a long way. The log says "Train in at Blue main base: ...". If the hub's railhead has been
taken by then, the train is cancelled ("can't come in: the hub has been lost") and its groups never arrive.
`Battle.Trains` lists them.

**Leaving through the hub** (`Battle.FleeToHub`, `AtOwnHub`). A broken man whose side's hub (not lost) is within
400 m (`ai.fleeToHubWithin`) runs for it instead of for the map edge. Within the hub's radius he leaves the
battlefield ("on a train out from the rail hub"), counted like a man who fled off the map edge. Further away he
runs for the edge as before (on a big map his own edge is behind his hub anyway).

**Generated battle maps** (`sim/GroundWar.Sim/Map/Bake/TestMapGenerator.cs`, `withBases: true`). On top of the usual
made-up country (hills, woods, fields, hedges, villages of walled houses joined by roads to their two nearest
neighbours, barriers with gaps):
1. Each village becomes a named town (made-up names from two halves, no repeats).
2. The road net is joined up: villages' roads only reach their neighbours and leave islands, so the nearest towns
   of two islands are joined by a road until every town is on one net.
3. Each side's base is 600 m in from its own edge (Blue west, Red east), somewhere in the middle third of the
   height on open ground (no woods within 80 m), with a railway curving in from the edge, three big sheds, and a
   road to each of its two nearest towns.
4. No hedge crosses a road (gates), so vehicles can use every road ([Roads for vehicles](roads-for-vehicles.md)).

These use their own random numbers and are made before the houses (which keep off them), so everything else is
placed as it would be without them. Without `withBases` the map is exactly what it always was: the route tests
and the huge-map benchmark are measured on those.

## The rail hubs scenario
`scenarios/rail_hubs.json` on `maps/rail_country.json` (a 6 km battle map, `--write-map 6000 --seed 4`): four towns
(Osmont, the crossroads in the middle, Salvale and Salmere to the north, Wenby to the south). Each battalion HQ is
inside its base and each side is supplied from its railhead (Red's company in Osmont is 2.4 km from it). Red holds
Osmont with three squads. Blue's three squads march 2.1 km up the road from the base to a start line 700 m short of
the town and attack at 25 minutes. A train brings Blue a tank and a reserve squad at 15 minutes, and Red a reserve
squad at 20; the tank drives up the road to Osmont.

![The 6 km rail hubs map](../screenshots/rail-country-6km.png)

```
dotnet run -c Release --project sim/GroundWar.Runner -- --scenario scenarios/rail_hubs.json --battles 8
dotnet run -c Release --project sim/GroundWar.Runner -- --scenario scenarios/rail_hubs.json --battles 1 --timeline 300
```

Result, 8 battles: Blue 8, Red 0 (Blue loses nobody: Red has no anti-tank weapon, so the tank, arriving at about
20 minutes, decides it). It is a showcase of the hub, the trains and the roads, not a balanced battle. It runs at
about 700x real time.

## How to tune
- A map file: `towns`, `railways`, `bases` as above. `radius` on a base is how far the base reaches (for drawing);
  on a town, how far the built-up area reaches.
- Supply numbers (reach, carrying parties) are in `"supply"` in `data/rules.json` and apply to the railhead as to
  any depot. Note `maxReach` (4 km): on a big map the railhead can't supply squads further out than that; they need
  a forward depot.

## How to test
`dotnet test sim/GroundWar.Sim.Tests --filter RailHubTests`:
- a side with a main base is supplied from its railhead, not an HQ dump, and a side without one keeps its HQ dump;
- forward depots a scenario lists are kept beside the railhead;
- a taken railhead means the hub is lost;
- a side can't have two main bases;
- a battalion with no key points of its own fights over the towns, and a scenario's own key points win;
- maps without bases are unchanged (no repo map has any yet);
- trains: groups wait at the hub out of the battle until the train is in, then go to their posts (a tank arrives
  with its crew inside); a train for a lost hub never comes; trains need a hub and groups not in a company; a broken
  man near his hub leaves the battlefield there; in the rail hubs scenario both HQs are in their bases and the tank
  comes up the road by train; men on the train can't be seen or hit even by an enemy beside the hub
  (`MenOnTheTrainCantBeSeenOrHit`); the same battle with the railway taken off the map plays out exactly the same,
  so the line is scenery only (`TheRailwayLineIsSceneryAndChangesNothing`) (`TrainTests`);
- a generated battle map has two bases near their own edges, railways in from each edge, uniquely named towns, one
  road net joining every town and both bases, and a commander route from base to base that runs mostly on roads.

To look at a map:
```
dotnet run -c Release --project sim/GroundWar.Runner -- --write-map 20000 rail_country.json --seed 1
python3 tools/render_map.py rail_country.json rail_country.png --px 2400            # whole map
python3 tools/render_map.py rail_country.json base.png --crop 0,7200,2000,9200      # 2 km round Blue's base
```

## Results
Nothing changes in today's older battles: only the rail hubs scenario's map has bases, towns and roads.
- Realism suite (100 battles each): 51 of 60, the same battles.
- 1,000-a-side stress test: 11x real time, the same battle.

## Not done yet
- **Vehicles on roads**: see [Roads for vehicles](roads-for-vehicles.md).
- **More through the hub.** Trains bring groups. Fuel and supplies don't arrive by train (the railhead never runs
  dry), and the wounded, wrecks and units relieved don't leave by train yet; only broken men do.
- **Trains in companies.** A train brings groups under battalion; they can't join a company yet.
- **Forward depots fed from the hub.** Depots never run dry, so nothing is carried from the railhead to them yet;
  that needs depot stock and trucks.
- **In the game.** Roads, railways, towns and bases are not drawn in the Godot view yet (towns show as key points
  when they are used as such); `tools/render_map.py` draws them top-down.
- The hub's open questions are all settled (30 Nov 2026): the hub is the HQ (moving the HQ, losing the hub, using a
  taken hub), trains are never seen or hit, and the railway can't be cut.
