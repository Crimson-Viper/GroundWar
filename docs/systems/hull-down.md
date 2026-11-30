# Hull-down: a tank's cover is the ground

## What it is
A tank is **hull-down** to an enemy gun when a crest between them hides the tank's hull while its turret can still
see and shoot over. That is a tank's version of a soldier's cover. When a tank halts to fight or to hold ground, its
commander looks close by for such a spot against the main threat he knows of, and moves into it. Hull-down, the tank
is half as easy to spot, much harder to hit, and only the front of its turret can be hit: no side shots and no broken
tracks. Its crew also feel safer from a gun that can only see the turret.

Design: Core AI Spec, Vehicles, "Cover for a vehicle" (Default) and "Danger is what can hurt it" (being unseen eases
danger). Code: `AI/TankBrain.HullDown.cs` (`MainThreat`, `SeekHullDown`), `Map/BattleMap.HullDown`,
`Map/Terrain.GroundBlocksAt`, `Battle.IsHullDown` in `Combat/Battle.Tanks.cs`, and its uses in `FireShell`,
`ArmourHit`, `Battle.HitChance` and `TrySee`. Tuning: `data/rules.json` → `hullDown`. Tests: `HullDownTests.cs`.

## Why
Soldiers already pick cover rated against the direction of fire. A tank sitting on the open forward slope of a ridge
while a hull-down enemy shoots at it is what the spec means by a vehicle ignoring its own survival. Real tank crews
fought from behind crests whenever they could, and a defender on a ridge was hard to dig out with tanks alone. This
gives the ground the same weight for tanks as for men.

## How it works

### Is a tank hull-down to a gun?
`BattleMap.HullDown(tank, from)` is true when both hold:
- the ground hides a point 0.9 m above the ground at the tank (`hullHeight`) from a gun at eye height (1.5 m) at
  `from`: the hull is behind the crest;
- the ordinary sight line between the two (eye height at both ends) is clear: the turret sees over, so it can still
  see and shoot.

On a flat map nothing is ever hull-down (and nothing extra is worked out). Walls and buildings don't count yet: only
the ground.

### What it changes
| Effect | Amount | Where |
|---|---|---|
| Hit chance against the tank, from guns, bazookas and anti-tank rifles | × 0.4 (`hitFactor`) | `FireShell`, `HitChance` |
| Armour a hit meets | always the front (the turret front); no broken track from a bounce | `ArmourHit` ("hit in the turret front, hull-down") |
| Chance an enemy spots it | × 0.5 (`spotFactor`) | `TrySee` |
| Danger the crew feel from that gun | × 0.6 (`dangerFactor`) | crew nerve threats ([Crew nerve](crew-nerve.md)) |

### Finding a spot
When the tank is halted, can drive, isn't backing off, and the platoon knows of the enemy, the commander looks
(at most every 8 s, `lookInterval`):
1. The **main threat** is the worst known gun that can get through its armour, else the nearest known enemy tank or
   anti-tank weapon within 800 m. None known: no search.
2. Already hull-down to it: stay.
3. Otherwise check spots in rings every 6 m out to 30 m (`searchRadius`) around its place (its slot in the platoon
   line, or the objective, or where it stands), 12 directions per ring, and drive to the nearest hull-down one.
   A tank on overwatch in the middle of a bound only looks 12 m (`overwatchRadius`) so the bound isn't held up.

The platoon leader's slot and the hull-down spot don't fight: a hull-down spot within 35 m of the tank's slot stands
in for the slot.

## Results
60 battles each, seeds 1-60, main (with crew nerve) → this change:

| Scenario | Result | Tanks knocked out | Hits on hull-down tanks |
|---|---|---|---|
| Tank platoons | Blue 56 / Red 4 → **Blue 47 / Red 13** | 191 → 220 of 360 | 37 |
| Tank support (flat) | Blue 51 / Red 9 → unchanged | 9 → 9 | 0 |

On the farmhouse map Red's tanks defend the ridge, and now they use it: Blue's platoon attacking up the open slope
loses more duels, and the farmhouse tank battle is less one-sided than before (it was 57 to 3 before vehicles got
the core rules). Battles without tanks are unchanged: the realism suite stays at 51 of 60, and the stress test
runs as before.

## How to test it
- `dotnet test sim/GroundWar.Sim.Tests --filter HullDown`: the ridge gives spots that hide the hull while the
  turret sees over; hit chance there is 0.4 of normal; tanks pick hull-down spots during a battle.
- `dotnet run -c Release --project sim/GroundWar.Runner -- --scenario scenarios/tank_platoons.json --battles 1 --log`
  and look for "hull-down" in the hits, or the runner's tank summary line.

## Not done yet
- Buildings, walls and woods' edges as places to hide a whole tank.
- The attacker doesn't plan its approach to reach hull-down spots; it only looks near where it halts.
- Only the main threat counts when choosing a spot; a spot hull-down to one gun may be open to another.
