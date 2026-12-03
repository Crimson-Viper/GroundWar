# Commander routes: march routes and roads

## What it is
The Core AI spec plans routes at three levels: commanders on a graph of roads and kilometre-sized areas, squad leaders
on 64 m sectors, and soldiers on the 1 m grid. The bottom two have been working for a while
([Squad routes](squad-routes.md)), and the top one was baked with every map ([Huge maps](map-bake.md#commander-routes-level-1)),
but no commander used it. Now they do:

- **March routes.** When a company commander sends a squad on a long move (600 m or more), he works out the way on
  the commander graph and sends it with the order as a list of places to pass through: points on roads, and the
  middles of areas the route crosses. The squad heads for each place in turn. Its sergeant plans each leg on his own
  level, round the enemy he knows about, as before.
- **Men march faster on roads.** A man on a road walks 1.4 times as fast as on open grass, and 1.15 times as fast on a
  track. A road through a wood or a field is clear going. This is the same speed the commander graph has always
  assumed, so a route that uses a road really is quicker.
- **The battalion commander reckons distance by march.** When he chooses which company to send, "nearest" now
  means the cheapest march on the commander graph (roads count, so do detours to a bridge) instead of a straight
  line.
- **A battle doesn't end mid-march.** "The fighting died down" waits until no squad is still on a march route.

## Why
On a R.U.S.E.-sized map, a squad asked to plan a cross-map route on its own 64 m sectors does a lot of searching
(see the timings in [Huge maps](map-bake.md)), and it has no idea of roads. A commander's route turns a 10 km march
into legs of a kilometre or so that the squad level plans quickly, and it sends the column along the roads, the way
real units moved. On the small maps we fight on today it changes nothing. That is intended: none of today's moves is
600 m long, and none of today's maps has roads.

## How it works
Code:
- `sim/GroundWar.Sim/Combat/Battle.Routes.cs`: `MarchRoute(from, to)` asks the bake for a commander route and leaves
  out the places within `viaTrim` (150 m) of either end. `MarchCost(from, to)` is the route's cost, in metres of open
  grass, for a long move, or the straight distance for a short one.
- `sim/GroundWar.Sim/AI/CompanyCommander.cs`: `GiveMarchRoute`. When a phase starts, each squad's order (advance,
  attack, hold or covering fire, but not for tanks) gets `Order.Via` if the move is long enough.
- `sim/GroundWar.Sim/Combat/Battle.Comms.cs`, `ApplyOrder`: the squad keeps its own copy (`Group.Via`, `ViaIndex`,
  `ViaGoal`).
- `sim/GroundWar.Sim/AI/SquadBrain.Routes.cs`: `MarchTo`. While the squad is heading for the goal the route was
  given for, it heads for the next place on it. A place counts as passed when the squad is within `viaReach` (60 m)
  of it, or when the goal is nearer than the place is. `Steer` then plans the leg to it as before. If the squad is
  sent somewhere else (a fall-back, an ambush drill), the march route doesn't apply to that move.
- `sim/GroundWar.Sim/Map/BattleMap.cs`: `RoadFactor` finds whether a spot is on a road or track, using buckets of
  road pieces, and `SpeedFactor` uses it.
- `sim/GroundWar.Sim/AI/BattalionCommander.cs`, `Pick`: scores companies by `MarchCost`.

## How to tune it
- `"routes"` in `data/rules.json`:
  - `commanderBeyond` (600 m): moves longer than this get a march route.
  - `viaReach` (60 m): how close a squad has to get to a place to count it as passed.
  - `viaTrim` (150 m): places this close to the start or the goal are left out.
  - `viaGoalMatch` (30 m): how close the squad's current goal must be to the order's goal for the march route to
    apply.
- `"terrain"` in `data/rules.json`:
  - `roadSpeedFactor` and `trackSpeedFactor` (1.4 and 1.15) set the speed on roads and tracks, for men and for the
    commander graph alike.
  - `roadWidth` and `trackWidth` (6 m and 4 m) set how wide each counts on the ground.

## How to test it
`sim/GroundWar.Sim.Tests/MarchRouteTests.cs` uses a 4 km strip of open country with a road 300 m from the company.
- A company told to hold a place 3.4 km away gives each squad a march route along the road.
- The squads make for the road first, not straight east, and the battle doesn't end while they are on the way.
- Men on the road are faster, and men 20 m off it are not.
- The farmhouse attack's short moves get no march route.
- March cost counts the road, and a short move costs its straight distance.

## Results
- **Today's scenarios:** no change. No move in them is 600 m long and no map has roads.
  - Battalion battle, seeds 1 to 12: Blue 5, Red 7, as before this change.
  - Realism suite: 50 of 60, as before.
- **Speed:** a commander route costs about a millisecond even on a 20 km map ([Huge maps](map-bake.md)), and one is
  asked for per squad per long move.

**Battles side by side.** A baked map is shared by every battle on it, and battles run side by side (the runner's
`--battles`, the tests). The search for the first and last stretch keeps its working arrays per thread
(`CommanderGraph._search`). Until 3 December 2026 it shared one set, so two battles reckoning a route at the same
moment could crash or get a wrong cost; `RailBattalionTests.CommandersRoutesCanBeReckonedInSeveralBattlesAtOnce`
covers it.

## Not done yet
- Squads march one by one along the same route, not as a company column with an order of march and spacing.
- The march route isn't redone if the enemy turns up on it. The squad level still steers each leg round enemy it
  knows about.
- No repo map has roads yet, so the road speed is only seen in the tests and on generated maps.
- Vehicles don't get march routes from their commander; they plan long drives along the roads themselves (see
  [Roads for vehicles](roads-for-vehicles.md)).
