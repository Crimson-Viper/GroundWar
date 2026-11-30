# Tanks and infantry together

## What it is
Two rules from the Core AI Spec section "Vehicles and infantry":
- **Tanks don't race ahead of their infantry.** A tank attached to a company that is advancing or attacking keeps
  pace with the company's own infantry going the same way. Once it is more than 60 m ahead of the leading man, it
  halts (still fighting from where it is) and waits for them to come up: "B42: 85 m ahead of our infantry, waiting
  for them to come up".
- **Men feel safer against enemy tanks with their own tank close by.** With one of our tanks within 40 m, an enemy
  tank drains a man's nerve half as fast and counts half as much in his danger.

This adds to what was already built: a tank won't close with enemy infantry without infantry of its own within 30 m
(the stand-off rule in [Tanks](tanks.md)), and attached tanks get a part in the company commander's plan.

Code: `AI/TankBrain.Infantry.cs` (`WaitForInfantry`), and `Battle.FriendlyTankNear` with its use in
`Battle.UpdateMorale` / `DangerOf` (`Combat/Battle.Morale.cs`). Tuning: `data/rules.json` → `vehicleSupport`
(`leadLimit`, `infantryRadius`) and `risk` → `friendlyTankRadius`, `friendlyTankEase`.
Tests: `VehicleSupportTests.cs`.

## Why
The spec's march rule says a group moves at the pace of its slowest man or vehicle, so tanks and infantry going to
the same objective arrive together. A tank that drives far ahead of its infantry meets the enemy's anti-tank teams
alone. And infantry fought much better against enemy armour with their own tanks beside them.

## How it works
### Waiting for the infantry
Each time the tank commander thinks, if his platoon belongs to a company and is on an Advance or Attack order:
1. Take the line from the tank to its objective.
2. Find the leading effective man (furthest along that line) of the company's squads that are themselves advancing or
   attacking, counting only men within 400 m of the tank (`infantryRadius`). Squads holding, broken squads, the HQ and
   tank crews don't count.
3. If the tank is more than 60 m (`leadLimit`) further along, it stops any move that would take it further forward
   and waits. Crew survival, going back to fill up and the stand-off rule all come first.

A tank with no company, or a company with no infantry advancing, doesn't wait.

### Safer with our own tank
Only on a side that has tanks (so a battle with no tanks costs nothing extra), each man checks for one of his side's
tanks within 40 m. If there is one, the enemy-tank part of his nerve drain and of his danger is halved
(`friendlyTankEase`). It doesn't make him braver against anything else.

A first try also raised every man's tolerance by 6 with a friendly tank near. In the tank support battle that cost
Blue 9 wins of 60 (infantry pushed on with the tank into the bazooka team, and the tank lost its cover more often),
so it was taken out. The spec's "safer against machine guns" part is not built for the same reason.

## Results
60 battles each, seeds 1-60, before → after:

| Scenario | Result | Tanks knocked out | Waits for infantry |
|---|---|---|---|
| Tank platoons | Blue 47 / Red 13 → Blue 47 / Red 13 | 221 → 221 of 360 | 1 |
| Tank support | Blue 51 / Red 9 → unchanged | 9 → 9 | 0 |

In today's scenarios the company commander already moves his tanks with the squads, so the wait rarely triggers: it
is a guard for long advances and big maps. The realism suite and the stress test have no tanks and are unchanged.

## How to test it
`dotnet test sim/GroundWar.Sim.Tests --filter VehicleSupport`: tanks 150 m ahead of their advancing infantry halt and
wait; a friendly tank halves the fear of an enemy tank.

## Not done yet
- Vehicles don't join a quiet squad's march block (they move on their own paths).
- Infantry don't use a tank as moving cover, and don't ride on tanks (spec open question 16).
- Tanks outside a company don't look for infantry to stay with.
