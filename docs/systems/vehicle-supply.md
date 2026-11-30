# Vehicle fuel and ammunition

## What it is
Tanks now carry **fuel** as well as their main-gun rounds, and look after both the way men look after their
ammunition:
- **Fuel** burns while the tank drives (a metre of fuel per metre driven) and slowly while the engine idles. Out of
  fuel the tank is **immobilised**: it can't move but fights where it stands, and its crew may abandon it under the
  same stuck-tank rule. It is **recovered** when fuel is brought out to it (Core AI Spec, Agreed 30 Nov 2026, open
  question 15: "it is immobilized, but can be recovered if fuel can be delivered to it"). See
  [Recovering a stranded tank](#recovering-a-stranded-tank).
- **Low on rounds** (under a quarter of its high-explosive rounds), the crew save them for clear targets: a bunch of
  men, a machine gun or an anti-tank weapon, and no more shelling of places where the enemy was last seen.
- **Going back to fill up**: out of main-gun rounds altogether, or with only enough fuel left to be sure of reaching
  the depot (1.5 × the distance + 3 km), the commander reports and drives back to the nearest depot of his side that
  isn't lost and whose line isn't cut by the enemy. There it takes 2 minutes to refuel and rearm, then the tank takes
  up its order again.

Design: Core AI Spec, Vehicles, "Fuel and ammunition" (supply matters to vehicles more than to men). Code:
`Combat/Battle.VehicleSupply.cs` (`BurnFuel`, `LowOnRounds`, `NeedsResupply`, `DepotFor`, `FillUp`, and for
stranded tanks `Stranded`, `StrandedTankFor`, `Refuel`), fuel parties in `Combat/Battle.Carriers.cs`
(`UpdateParty`, `SetOutWithFuel`),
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
| Fuel cans per carrier, for a stranded tank | 5 km of driving each (two 20-litre cans), so a party of six brings 30 km | `supply.fuelPerCarrier` |
| Pouring the fuel in | 90 s, then the party walks back | `refuelTime` |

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

## Recovering a stranded tank
A tank that runs dry where it stands logs "out of fuel: immobilised, fighting where it stands until fuel is brought
up". From then on:
1. **Who goes.** At each supply check (every 10 s), a carrying party waiting at a depot looks for a stranded tank of
   its side whose nearest open depot is its own, whose line from the depot isn't cut by the enemy, and that nobody is
   already bringing fuel to. A stranded tank comes before any squad's ammunition or stores. Only one party goes to
   each tank.
2. **Loading and the walk.** The party loads up like any other (`supply.loadTime`), each man with two cans
   (5 km of driving), and walks out by the squad routes. It is a real group of men: it can be seen, shot at and killed,
   a man hit drops his cans, it turns back if half its men are hit or the enemy turns up across the way ahead, and it
   gives up if the tank is knocked out.
3. **Refuelling.** Within 30 m of the tank (`supply.handOverRadius`) it pours the fuel in: the tank is recovered and
   can drive at once ("B42: refuelled by Blue HQ dump carrying party 1: recovered after 640 s stranded (30 km of
   fuel)"). The party spends 90 s there, then walks back.
4. **Then the tank** carries on with its order, or, with less fuel than it needs to be sure of reaching the depot
   later, drives back to fill up properly (the rule above).

**Trucks first.** If the depot's supply truck is parked there and it is safe to drive to the tank (no enemy its side
knows of within 300 m, line not cut), the truck goes instead and the parties leave it alone: it brings 60 km of fuel
and is far quicker. See [Supply trucks](trucks.md). The long-hold timeline's summary counts "out of fuel" and "recovered".

## Results
Nothing changes in today's battles, which last under 15 minutes on maps a few kilometres across: no tank burns 160 km
of fuel or fires all 80 of its rounds there. Over 60 battles each (seeds 1-60), tank support is identical and tank
platoons stays at Blue 47 / Red 13, with one tank more knocked out of 360 (the low-rounds rule changes a few late
shots). The realism suite stays at 51 of 60, and the stress test runs as before. The rules come
into play on the 20 km maps and in long holds.

**Stranded tanks recovered (30 November 2026).** No tank runs dry in today's battles or in the long-hold drill
(seeds 1 to 8: out of fuel 0, so recovered 0; the low-fuel tanks go back to fill up before they run dry), so the
results above are unchanged. The tests strand a tank on purpose.

## How to test it
`dotnet test sim/GroundWar.Sim.Tests --filter VehicleSupply`: fuel burns driving and idling; out of fuel a tank stays
put; out of rounds it goes back, rearms in 2 minutes and goes again; low on fuel it heads back before it runs dry;
low on rounds the crew save them; a stranded tank is sent one party with fuel cans and is recovered when they reach it;
no fuel is sent along a line the enemy stands across; a side with no depot never runs out of fuel; a tank 300 m from a dump in a walled yard, and one 850 m away, find a way back.

## Not done yet
- Trucks bring fuel to stranded tanks but not tank rounds; a tank low on rounds still drives back.
- Depots never run dry of fuel or shells.
- Out of armour-piercing only, a tank doesn't yet steer clear of enemy tanks.
