# Roads for vehicles

## What it is
Part of [Main bases, towns and roads](rail-hubs-and-towns.md). Vehicles now use the roads:

- **Faster on roads.** A vehicle on a road drives at twice its open-country speed, 1.4 times on a dirt track. Men
  march 1.4 times faster on a road and 1.15 times on a track, as before. Off the road nothing changes.
- **Long drives go by road.** A drive of 600 m or more is planned along the road net when that is quicker at
  vehicle speeds: across country to the nearest good way onto the road, along the roads (through junctions where
  roads share a point), and across country again from the best way off to the goal. A drive with no roads near, or
  where the road is a detour that doesn't pay, goes straight there as before.
- **A road is a way through.** A road or track through a wood is open to vehicles (a wood is otherwise closed to a
  tank), and on generated battle maps a hedge never crosses a road (it has a gate there).
- **Tanks drive the whole way when no enemy is known.** A tank sent far, with no enemy known to its group, drives to
  its goal by road in one go instead of bounding across country. With the enemy about it bounds and halts to fire
  as before, and its short bounds never use the road planning.

`Battle.DrivingRoute(from, to)` is the helper for anything driven: it gives the road points to drive through, or
null when straight there is as good. `SetTankMove` uses it, so anything driven through it (tanks today, trucks
next) takes the roads.

## Why
On a 20 km map, vehicles carry the battle's supply and move its armour from the rail hub to the front, and a WW2
vehicle on a road is roughly twice as fast as across fields. If roads didn't matter to vehicles, towns and
crossroads wouldn't matter either, and convoys would drive in straight lines over the country. Making roads fast
ties supply and movement to the road net, so roads, junctions and the towns on them become worth fighting over.

## How it works
- `sim/GroundWar.Sim/Map/RoadNetwork.cs`: the roads as a graph. Every road point is a node; roads meet where they
  share a point (within 2 m), the same rule as the commanders' graph ([Commander routes](commander-routes.md)). Road
  points are kept in 250 m buckets so the ways on and off near a spot are found quickly.
  `FindRoute(from, to, reach)` takes up to 8 road points within `reach` of the start (ways on) and of the goal (ways
  off) and runs one Dijkstra search from all the ways on at once. Costs are in metres of open grass: across country
  at 1, along a road at `distance / vehicleRoadSpeedFactor`. The search stops as soon as nothing left can beat the
  best way found or the straight drive. If no road way beats driving straight there, the answer is null.
- `sim/GroundWar.Sim/Combat/Battle.Roads.cs`: `Roads` (the network, made the first time a vehicle asks),
  `DrivingRoute` (only for drives of `vehicleRoadsBeyond` or more), and `RoadTankPath`, which turns the road points
  into a path on the 1 m tank grid leg by leg (a leg the grid search can't manage falls back to the map bake, as for
  long drives back to a depot).
- `sim/GroundWar.Sim/Combat/Battle.Tanks.cs`: `SetTankMove` tries the driving route first; `MoveTank` uses
  `Map.VehicleSpeedFactor` (the road speed for vehicles, otherwise the same hedge, woods, crops and slope factors as
  for men).
- `sim/GroundWar.Sim/AI/TankBrain.cs`: with no enemy known and a road route to its goal, the tank drives straight to
  the goal instead of a bound.
- `sim/GroundWar.Sim/Map/BattleMap.cs`: each road piece carries both speeds; `RoadFactor(pos, vehicle)`. The tank
  grid (`BuildTankNav`) leaves a woods square open when its middle is on a road or track.
- If any leg along the road can't be driven (something across the road), the road route is dropped and the vehicle
  drives the ordinary way, so a blocked road costs one quick search, not a long one every time it thinks.
- `sim/GroundWar.Sim/Map/Bake/TestMapGenerator.cs`: on battle maps (`withBases`), hedge pieces within 14 m of a
  road are left out, and each base is placed on open ground (no woods within 80 m of its middle).

## How to tune
`"terrain"` in `data/rules.json`:

| Number | Default | What it does |
|---|---|---|
| `vehicleRoadSpeedFactor` | 2.0 | a vehicle on a road goes this many times its open-country speed |
| `vehicleTrackSpeedFactor` | 1.4 | ...on a dirt track |
| `vehicleRoadsBeyond` | 600 m | drives at least this long are planned along the roads |
| `vehicleRoadReach` | 1500 m | how far from the start and the goal a vehicle looks for a way onto and off the roads |

## How to test
`dotnet test sim/GroundWar.Sim.Tests --filter RoadsForVehiclesTests`:
- a vehicle on a road goes faster than a man on it, and off the road no faster;
- a long drive goes along the road, joining it near the start and leaving it near the goal; a short drive, a map
  without roads and a road that would be a detour give no route;
- a tank sent 3.5 km drives most of the way on the road and gets there more than 15% sooner than without the road;
- roads join where they share a point, and a track that crosses without one doesn't join;
- in the rail hubs scenario the tank unloaded at Blue's hub drives 2.8 km up the road to Osmont in under 400 s
  (`TrainTests`).

## Results
Nothing changes in today's battles: no repo map has roads, so no vehicle finds a road route.
- Realism suite (100 battles each): 51 of 60, the same battles (it has no vehicles).
- Tank scenarios and the 1,000-a-side stress test: the same battles.

## Not done yet
- **Trucks.** Trucks (being built now) are meant to drive by `DrivingRoute` from their depot or the rail hub.
- **Road traffic.** Vehicles don't queue, keep spacing or block each other on a road, and a column doesn't form.
- **Avoiding danger.** The road route doesn't avoid ground the enemy can see or roads the enemy holds; a convoy can
  drive into an ambush. Tanks in contact don't use it, which keeps them off the roads in a fight.
- **Bridges and blown roads.** A road can't be cut yet.
