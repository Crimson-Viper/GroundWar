# Supply trucks: the first soft vehicle

## What it is
Each depot now has a **supply truck** parked behind it. When a squad a long way from the depot runs short, or a tank
is stranded out of fuel, the truck loads up, drives out, stops near them and unloads, then drives back:

- **Fuel** goes into a stranded tank (and any other stranded tank of its side close by), which is recovered at once.
- **Ammunition, building supplies and rations** go to the squad it came for, then to any other squads of its side
  near the drop, as a carrying party would hand them over, but a truckload is far bigger (40 men's loads of
  ammunition, 4 squad loads of stores and of rations, 60 km of fuel; a party of six brings 24 loads, 3, 3 and 30 km).
- The truck is **soft**. It is a target like any man: the enemy sees it (easily: it is big and throws up dust) and
  shoots at it. Each rifle or machine-gun bullet that hits has a 15% chance to wreck it; a grenade, a shell or a tank's
  fire always does. A wrecked truck burns out where it stands and its load is lost.
- Its **driver keeps it out of the fight.** He won't take a job where his side knows of enemy within 300 m of the
  drop, or along a line the enemy stands across. On the way, the first shot at the truck (a hit or a near miss) or an
  enemy seen within 150 m of it turns him back to the depot with his load.
- **Carrying parties still do the short trips.** Squads within 500 m of the depot are walked to by the carrying
  parties as before ([Supply](supply.md)); a truck only takes jobs further out. A stranded tank is driven to however
  near it is, if it is safe; otherwise a carrying party takes fuel cans ([Vehicle supply](vehicle-supply.md)).
- **No truck where it could never be needed.** A depot gets no truck if no point of the map is more than 550 m from it
  (`minDistance` + 50 m): on the small drill maps (the farmhouse is 400 x 300 m) everything is in walking range, and a
  truck parked there would only be something for the enemy to shoot at. Today the long-hold drill, the battalion
  valley and the stress field have trucks.

Design: Core AI Spec, Vehicles, "Soft vehicles". Jimmy, 30 November 2026 (open question 17): "trucks" come first.
Agreed: a truck hauls supplies and fuel between depots and the squads and vehicles that need them; it is soft, its
load is lost with it, and its driver keeps it away from the enemy. Infantry don't ride on tanks (open question 16),
and nobody rides on the trucks yet either.

Code: `sim/GroundWar.Sim/Combat/Battle.Trucks.cs` (`Truck`, `SetUpTrucks`, `UpdateTruck`, `TruckJob`, `SafeDrop`,
`Unload`, `TruckHit`). A truck is a `Soldier` whose `Vehicle` is the `"truck"` type in `data/vehicles.json`
(`soft: true`): `Soldier.IsTruck` is true and `IsTank` false, so no tank or infantry code treats it as one of
theirs. Its group is `IsTrucks` and `IsCarriers` (not a fighting force: it never counts towards who is still
fighting). Hits in `Battle.ApplyHit` / `HitChance`, near misses in `AddSuppression`, the shared hand-over in
`Battle.HandOverLoad` (`Battle.Carriers.cs`). Drawing: `game/TruckView.cs`, model `models/truck.glb` from
`tools/make_models.py`, a ■ counter on the map table, and the details panel (I) shows what it is doing and has aboard.
Tuning: `data/rules.json` → `trucks`, and the `truck` entry in `data/vehicles.json`. Tests:
`sim/GroundWar.Sim.Tests/TruckTests.cs`.

## Why
Supply walked a kilometre by men with boxes was the only logistics there was. On R.U.S.E.-sized maps the depot is
kilometres behind the line, so trucks are what keeps a front supplied, and what an enemy can hurt by getting at the
roads behind it. The spec says soft vehicles follow the same brain as everything else with a far lower tolerance:
anything that can hurt them is a threat, and they never go looking for a fight.

## How it works
### Jobs
Every supply check (10 s) a truck parked at its depot looks for a job, in this order:
1. **A stranded tank** of its side whose nearest open depot is this one, that nobody is already bringing fuel to,
   and that it is safe to drive to (below). Carrying parties leave a stranded tank to the truck when the truck can go.
2. **The neediest squad** supplied from its depot that is more than 500 m away (`minDistance`), safe to drive to, and
   that no party or truck is already seeing to. Need is worked out as for carrying parties (ammunition under 60% of a
   full load first, then building supplies or rations under half).

**Safe to drive to**: the line from the depot isn't cut by the enemy, and no enemy that any group of its side has seen
in the last two minutes (`enemyMemory`) is within 300 m of the drop (`keepBack`). This is what the side *knows*, not
where the enemy really is: a truck can drive into an ambush nobody had spotted.

### The trip
| Step | Time | Setting |
|---|---|---|
| Loading at the depot | 4 minutes | `loadTime` |
| Driving out | at 9 m/s, twice that on a road; a drive of 600 m or more goes along the road net when that is quicker ([Roads for vehicles](roads-for-vehicles.md)) | `speed` in vehicles.json |
| Stops within 40 m of the squad (its middle) or the tank, and unloads | 2 minutes | `dropRadius`, `unloadTime` |
| Drives back and parks; whatever is left goes back into the depot | | |

Before it sets out it checks again that the job is still needed and still safe.

### Danger
| What happens | What the truck does | Setting |
|---|---|---|
| Shot at (a hit that doesn't wreck it, or a near miss) in the last 3 s, on the way or while unloading | Turns back to the depot with what it has left | `turnBackAfterFire` |
| An enemy its side knows of within 150 m of it on the way | Turns back | half of `keepBack` |
| A rifle or machine-gun bullet hits it | 15% chance it is wrecked | `wreckChance` (vehicles.json) |
| A grenade, mortar bomb, shell or tank fire hits it | Wrecked | |

Hitting it: a truck is 2.5 times as easy to hit as a man standing (`sizeHitMultiplier`), less when moving; a wall or a
wood between takes off half of the cover's worth (it is too big to hide behind one entirely). Seeing it: 3 times as
easy to spot as a man (`spotMultiplier`). Anti-tank weapons are not wasted on it (the soldier AI saves bazookas for
tanks). Riflemen and gunners will shoot at it, but rank it well below any man who can shoot back (a tenth of the
threat, `TruckThreat` in `SoldierBrain`): a parked truck is never a reason to stop shooting at the enemy's infantry. A truck has no gun and never fires.

The log says, for example, "Blue Battalion HQ dump truck 1 sets out for 2nd Squad (1105 m) with a full load", then
"... unloads 31 magazines and belts, stores and rations for 2nd Squad, 1st Squad", or "... turns back (under fire)",
or "B212: Blue Battalion HQ dump truck 1 wrecked by R140 at 180 m, its load lost".

## Results
Measured with the runner on the finished build, against main just before it:

- **Realism suite** (`--realism-suite --battles 100`): 51 of 60, every line identical to main. None of the suite's
  maps is big enough for a truck, so this checks that nothing else moved.
- **Long-hold drill** (3 km, 4 hours, seeds 1-8): Blue 3, Red 3, draws 2 (main: Blue 3 of 8). The truck runs out to
  the line squads 1.1 km away all through the hold, and the tanks it reaches are recovered on the spot.
- **Battalion valley** (1 km, seeds 11-40): Blue 15, Red 15 (main: Blue 9, Red 21). Only a few truck trips happen
  in an hour's battle there (one delivery tops up five of Blue's squads at once late in a long fight), and battalion
  results swing a lot with the seed (seeds 1-10 went the other way, Blue 6 on main and 3 with trucks), so read this as
  "no harm done" more than as trucks winning battles.
- **Stress field** (1,000 a side): still 9x real time.
- **Tests**: all 308 pass.

## How to test it
`dotnet test sim/GroundWar.Sim.Tests --filter TruckTests`: every depot has a truck that is soft and not a fighting
force; a truck drives fuel to a stranded tank and recovers it (the carrying parties leave it to the truck); a squad
far from its depot running short gets a truckload; no truck is sent to a squad next to the depot; bullets can wreck a
truck, a grenade always does, and the load is lost; shot at on the way, the driver turns back with his load; a truck
is easy to see.

To watch one: the long-hold drill (`scenarios/long_hold.json`, last in the game's list) has Blue's dump 1.1 km behind
its line. Fast-forward (key 7) to about 1:00 and the trucks start running supplies out to the line.

## Not done yet
- **Convoys, escorts and trucks bringing men forward.** One truck, one job; no troops ride in it.
- **The driver as a man.** The driver isn't modelled: a wrecked truck has no driver to bail out.
- **Depot stock.** A depot never runs dry, and nothing brings supplies to it from the rear yet (that will be the rail
  hub's job).
- **Other soft vehicles.** Armoured carriers and towed guns come later (spec, Soft vehicles).
