# Vehicle fuel and ammunition

## What it is
Tanks now carry **fuel** as well as their main-gun rounds, and look after both the way men look after their
ammunition:
- **Fuel** burns while the tank drives (a metre of fuel per metre driven) and slowly while the engine idles. Out of
  fuel the tank can't move: it fights where it stands, like an immobilised tank, and its crew may abandon it under
  the same stuck-tank rule (spec open question 15, working answer).
- **Low on rounds** (under a quarter of its high-explosive rounds), the crew save them for clear targets: a bunch of
  men, a machine gun or an anti-tank weapon, and no more shelling of places where the enemy was last seen.
- **Going back to fill up**: out of main-gun rounds altogether, or with only enough fuel left to be sure of reaching
  the depot (1.5 × the distance + 3 km), the commander reports and drives back to the nearest depot of his side that
  isn't lost and whose line isn't cut by the enemy. There it takes 2 minutes to refuel and rearm, then the tank takes
  up its order again.

Design: Core AI Spec, Vehicles, "Fuel and ammunition" (supply matters to vehicles more than to men). Code:
`Combat/Battle.VehicleSupply.cs` (`BurnFuel`, `LowOnRounds`, `NeedsResupply`, `DepotFor`, `FillUp`),
`AI/TankBrain.Supply.cs` (`Resupply`), fuel burnt in `Battle.MoveTank`, out-of-fuel in `Battle.DriveFactor`, low
rounds in `TankBrain.PickGunTarget`. Tuning: `data/rules.json` → `vehicleSupply`, and `fuelRange` in
`data/vehicles.json`. Tests: `VehicleSupplyTests.cs`.

## Why
A tank that never runs dry and never needs rearming can drive across a 20 km map and fight all day. The spec asks for
vehicles to depend on supply even more than men do, so that cutting supply lines and running an attack too far ahead
of its fuel are real things on R.U.S.E.-sized maps.

## How it works
| Rule | Amount | Setting |
|---|---|---|
| Fuel on a full tank | 160 km of driving | `fuelRange` (vehicles.json) |
| Idling | 0.3 m of fuel a second (about 1 km an hour) | `idleBurn` |
| Low on rounds | 25% of its HE rounds or fewer | `lowAmmoShare` |
| Clear target when low | target score 3 or more (two men close together, an MG with a mate, any anti-tank weapon) | `lowAmmoMinScore` |
| Head back for fuel | fuel < 1.5 × distance to depot + 3 km | `fuelMargin`, `fuelReserve` |
| At the depot | within 20 m, for 120 s | `depotRadius`, `resupplyTime` |

- **Depots** are the supply system's depots (by default one at each battalion HQ; see [Supply](supply.md)). This file
  only reads them and asks the supply system whether a line is cut; it never changes them.
- **No depot, no fuel use.** Like supply for men, a side with no depot (most small test scenarios) never runs out of
  fuel, because there is nowhere to fill up.
- **Survival first.** A crew backing out of sight ([Crew nerve](crew-nerve.md)) does that before driving back to the
  depot; a tank that can't move doesn't try.
- **The long way back** (`Battle.LongTankPath`). A tank's path is found on the 1 m grid, and that search gives up
  after 40,000 steps: enough for a few hundred metres, not for getting round a walled yard or across a big map. When it
  fails on a drive of 100 m or more (`routes.planBeyond`), the way is planned first on the map bake's 64 m sectors (the
  same search the squad routes use, see [Squad routes](squad-routes.md)) and then found on the 1 m grid one leg at a
  time. A leg a tank can't drive (a waypoint in a wood) is skipped; if the last leg can't be driven there is no way.
  Found by the [long-hold drill](long-hold.md): before this, a tank 300 m from its dump in a walled farm sat for an
  hour with "Can't find a way back to the depot". Drives that the 1 m search manages are planned exactly as before.
- The log shows "B42: out of main-gun rounds, going back to Blue Battalion HQ dump to fill up", then "filled up and
  rearmed ..., going back". The machine gun is refilled too.

## Results
Nothing changes in today's battles, which last under 15 minutes on maps a few kilometres across: no tank burns 160 km
of fuel or fires all 80 of its rounds there. Over 60 battles each (seeds 1-60), tank support is identical and tank
platoons stays at Blue 47 / Red 13, with one tank more knocked out of 360 (the low-rounds rule changes a few late
shots). The realism suite stays at 51 of 60, and the stress test runs as before. The rules come
into play on the 20 km maps and in long holds.

## How to test it
`dotnet test sim/GroundWar.Sim.Tests --filter VehicleSupply`: fuel burns driving and idling; out of fuel a tank stays
put; out of rounds it goes back, rearms in 2 minutes and goes again; low on fuel it heads back before it runs dry;
low on rounds the crew save them; a side with no depot never runs out of fuel; a tank 300 m from a dump in a walled yard, and one 850 m away, find a way back.

## Not done yet
- Fuel and ammunition trucks bringing supply forward (needs soft vehicles; spec open question 17). Today the tank has
  to drive back.
- A tank out of fuel in the field is stuck for good.
- Depots never run dry of fuel or shells.
- Out of armour-piercing only, a tank doesn't yet steer clear of enemy tanks.
