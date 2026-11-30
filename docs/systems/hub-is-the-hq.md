# The rail hub is the HQ

**Decision (Jimmy, 30 Nov 2026): "the hub is the HQ."** On a map with main bases, each side's battalion HQ *is* its
rail hub. There is no separate HQ to place or move: every order starts at the hub, every report ends there, and
taking the enemy's hub is how a battle is won. Written into the Logistics and Fortification design doc ("Main bases,
towns and roads", Agreed), the Design doc and the Core AI Spec ("Chain of command", Agreed).

## What it means in play

- **Orders and reports run from the hub.** Runners set off from it, phone lines are laid out from it, and order delay
  is measured from it. The further the front gets from your base, the longer every order takes, so good phone lines
  and radios matter more as the battle moves forward.
- **The HQ never moves.** It can't be pushed forward to shorten order delay.
- **Losing the hub loses the battle.** The win rule is unchanged (destroy the enemy HQ), so the first side to take
  the other's hub wins at once. This holds in *every* scenario on a map with bases, even one that isn't marked
  `"victory": "Hq"`.
- **The same moment cuts the side off.** When the hub falls, its railhead depot is lost with it (no more supplies or
  fuel from it, carrying parties and trucks stop) and no more trains come. The battle is over at that point anyway;
  the cut-off matters for anything that reads the depot or trains in the same tick, and for a future campaign.
- **A taken hub is never used by the enemy**, because the battle ends when it is taken.

## How the sim does it

| Piece | Where | What it does |
| --- | --- | --- |
| HQ position | `Battle.HqPosition` (`Combat/Battle.RailHubs.cs`), used by `Battle.SetUpComms` and `Battle.Spawn` | A side with a hub gets its HQ at the hub's middle, whatever `hq.position` the scenario gives; its staff spawn and hold there. A side with no hub keeps the scenario's position. |
| Link from HQ to hub | `Headquarters.Hub` (`Comms/Messages.cs`) | Set when the HQ is the hub. Everything that already used `Hq(side).Position` (runners, phone lines, the battalion commander's "own HQ" and "enemy HQ" points, the HQ threat check) now uses the hub without any other change. |
| Hub falls | `Battle.UpdateHqs` (`Combat/Battle.Battalion.cs`) | The usual HQ overrun rule: enemy men within `battalion.hqCaptureRadius` (30 m) of the hub's middle and none of its own, for `battalion.hqCaptureTime` (15 s). Runs for a hub HQ even when the scenario isn't an HQ-victory one. On the fall it also marks the railhead depot lost and logs "<base>, the rail hub and <HQ>, has been overrun!". |
| Railhead can't fall on its own | `Battle.UpdateSupply` (`Combat/Battle.Supply.cs`) | The depot-taken rule (25 m, one check) is skipped for a railhead whose hub is an HQ, so the hub and its depot always fall together. A side with a hub but no HQ in the scenario (some tests) keeps the old depot rule. |
| Battle ends | `Battle.CheckEnd` (`Battle.cs`) | A destroyed HQ ends the battle if the scenario is `"victory": "Hq"` **or** the HQ is a hub. Reason text: "Red overran Blue main base (Blue Battalion HQ)". |
| Trains | `Battle.UpdateTrains` (unchanged) | Reads `RailHub.Lost`, which is the depot's state, so a fallen hub cancels its trains as before. |

The scenarios on rail-hub maps (`rail_hubs.json`, `rail_battalion.json`, and `tools/make_rail_battalion.py`) now
give the HQ the hub's exact position, so the data says what the sim does. The position is ignored anyway when the
side has a hub.

## Why this way

- The capture rule is the existing HQ overrun rule, not a new one: one rule for "the HQ is taken" whatever the HQ is.
  It checks the hub's middle (30 m), not the whole 120 m base, so the enemy has to get into the heart of the base and
  clear it, and a few men slipping in at the edge don't end the battle.
- Making the railhead fall only with the HQ keeps the two the same thing. Before, the depot fell in one 25 m check,
  which could cut supply while the HQ 10 m away was still standing.

## Tuning

`data/rules.json` → `battalion.hqCaptureRadius`, `battalion.hqCaptureTime` (shared with every HQ).

## Testing

- `sim/GroundWar.Sim.Tests/HubIsTheHqTests.cs`: the HQ stands at the hub (and a side with no base keeps its own
  position); its staff stand there; taking the hub in the rail hubs scenario (not an HQ-victory scenario) ends the
  battle for the taker, loses the railhead, and the railhead does not fall before its HQ does.
- `RailBattalionTests` and `TrainTests.TheRailHubsScenarioHasEachHqInItsBase...` check both HQs are in their bases.
- Realism suite at 100 battles: identical to main line for line, 51 of 60 (none of its scenarios has a base).
- Rail battalion battle, seeds 1-3, 4 h each (30 Nov 2026, on the code before the bolder commanders of PR #81): Red
  win, Red win, draw, all at the time limit. Neither hub fell (raids reached a base's edge in each seed but never
  cleared its middle), supply and trucks kept running, at most one stuck group per run. Moving each HQ 10 m to the
  hub's middle changes the dice from the first minute, so a single seed's result differs from before (seed 1 was a
  draw before, a Red win now); the shape of the battle is the same.

## Not done yet

- The game view doesn't draw bases yet, so the HQ marker is the only sign of the hub on screen.
- (Settled 30 Nov 2026: trains are never seen or hit, and the railway line can't be cut. Trains are only the
  explanation for how men and supplies arrive; see [Main bases, towns and roads](rail-hubs-and-towns.md).)
