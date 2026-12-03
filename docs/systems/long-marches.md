# Attacks after a long march

## What it is
Three fixes to how commanders handle an attack that starts with a long march, which is every attack on a big map:

- **A company commander allows time for the march.** His "move up" phase used to have five or six minutes,
  whatever the distance. Now it gets extra time for a long march: one second for every metre beyond the first
  300 m, reckoned for the squad with furthest to go.
- **He doesn't wait for the last few squads.** Once two thirds of his squads are in place he waits 90 seconds for
  the rest, then goes on without them. They follow.
- **Old news doesn't count against a new order.** A company's "taken", "failed" or "refused" report says which
  order it is about. If battalion has replaced that order in the meantime, the report is ignored.

Code:
- `sim/GroundWar.Sim/AI/CompanyCommander.cs`: `MarchAllowance` (set in `StartPhase`, used in `RunPlan`), and the
  two-thirds check in `RunPlan`. `Company.PhaseMarchAllowance` and `Company.PhaseQuorumAt` (`Units/Company.cs`).
- `Message.About` (`Comms/Messages.cs`), set in `Battle.SendUp` (`Combat/Battle.Companies.cs`);
  `BattalionTask.Order` (`Units/Battalion.cs`); the check in `Battle.HearFromCompany`
  (`Combat/Battle.Battalion.cs`).
- Numbers: `company` in `data/rules.json`.

## Why
In the [rail battalion battle](rail-battalion.md) the battalion commander kept being told that attacks on towns
with **no enemy in them** had failed. In seed 1, in the first half hour: Belcourt twice, Dunton once, then Ysstead
twice. Each "failure" made him more careful about that town (his threshold rises with each failed attack, see
[Strength map](strength-map.md)) and sent companies marching back and forth. Two causes:

1. **The march looked like a stall.** E Company was sent to Belcourt, 2 km away. Its commander gave the move-up
   phase five minutes. At 6:35 he logged "move up to the start line has stalled, making a new plan", made the same
   plan again, did so again at 11:42, and at 16:43 gave up: "holding where we are, waiting for orders". His
   company was still on the road. Battalion had already been taught to allow for the march
   (`battalion.attackMarchBeyond`, see [The battalion battle](battalion-commander.md)); the company commander
   had not.
2. **Reports crossed with orders.** D Company gave up its attack on Dunstead and said so. Before that report
   reached battalion, B Company took Dunstead and battalion sent D on to Dunton. The old "failed" report arrived
   40 seconds later and was counted against the Dunton attack, which had not begun.

Orders and reports are both delayed in this game, so they will always cross. A commander has to know what a
report is about.

The second fix (not waiting for stragglers) came out of the first. With time for the march, a company of fifteen
squads waited at its start line for the very last squad, and its attack ran out of battalion's time instead.

## How it works

### Time for the march
When a move-up phase starts, the company commander reckons the march for each squad from where it is to where he
is sending it, the same way battalion does (`Battle.MarchCost`: his route on the map's areas and roads, so roads
count for less and a detour to a gap counts for more). He takes the longest. Every metre beyond 300 m
(`company.marchFree`) adds one second (`company.marchSecondsPerMetre`) to the phase's time limit.

- A 2 km march adds about 28 minutes to the 5 minutes he had.
- A move of 300 m or less adds nothing, so the small battles are as before.
- If the phase still runs out of time, he does what he did before: goes on if half his squads are there, otherwise
  thinks again. When he thinks again and keeps the plan, the allowance is reckoned afresh from where the squads
  are now.

### Not waiting for the last squads
In a move-up phase with three squads or more, once two thirds of them are in place he notes the time. If the rest
are not there 90 seconds later (`company.stragglerWait`) he logs "10 of 15 squads in place, going on without the
rest" and starts the next phase. The squads still on the road get their next order like the others.

### What a report is about
Every report a company commander sends up carries the order he is working on (`Message.About`). Battalion keeps
the order he gave with each task (`BattalionTask.Order`). When "taken", "failed" or "refused" arrives about a
different order from the one the task now holds, battalion still updates the company's strength and readiness
from it, and takes the enemy sightings, but does not count it as news about the new order.

## How to tune it
`data/rules.json` → `company`:

| Number | Default | What it does |
|---|---|---|
| `marchSecondsPerMetre` | 1 | extra seconds per metre of march. Raise it if companies still "stall" on the road; 0 turns the allowance off |
| `marchFree` | 300 m | marches shorter than this get no extra time |
| `stragglerWait` | 90 s | how long he waits for the last third of his squads. Raise it for tidier attacks that start later; a very large number makes him wait for everyone, as before |

## How to test it
`dotnet test sim/GroundWar.Sim.Tests --filter LongMarchTests`:
- a company sent 2 km gets more than ten minutes of extra time to move up; the farmhouse company, forming up
  close by, gets none;
- with all squads but one in place he goes on after the wait, and with the wait set very long he doesn't;
- a "failed" report about an order battalion has replaced is not held against the new order; one about the order
  he did give is.

To follow one company through a battalion battle, the watch takes extra words to print:

```
GW_WATCH_WORDS="E Company,Capt. Grant" dotnet run -c Release --project sim/GroundWar.Runner -- \
    --scenario scenarios/rail_battalion.json --battles 1 --seed 1 --watch 600
```

## Results
Rail battalion battle, seed 1, Blue's battalion commander, first 70 minutes (3 December 2026):

| | Before | After |
|---|---|---|
| Attacks on empty towns reported "failed" or "got nowhere" by 0:35 | 3 (Belcourt twice, Dunton) | 0 |
| Towns Blue has taken by 0:35 | 1 (Dunstead, 0:27) | 3 (Dunstead 0:32, Belcourt 0:35, Ysstead 0:35) |
| The same by 1:10 | 2, after 7 failures | 3, after 2 |

Dunstead falls five minutes later than before, because B Company now forms up most of its squads before going
in instead of going in with the first few.

The small battles, checked for side effects: the farmhouse (60 battles) Blue 42, Red 18, which is 70% against 68%
before; the battalion battle, seeds 1 to 3, has the same winners as before (Red, Blue, Blue). The 100-battle
realism suite has not been re-run with this change.

## Not done yet
- **Attacks on far towns still run out of battalion's time.** After 1:05 in the run above, the attacks on Valford
  and Dunton "got nowhere". Not yet looked into.
- When two companies attack a town and one reports it taken, the other can be marked "got nowhere" in the same
  look. It makes no difference to what happens (both are free for the next job) but the log line is wrong.
- Four-hour battles, seeds 1 to 3, with this change (table in [The rail battalion battle](rail-battalion.md)): attacks that "got nowhere" 3, 4
  and 5 a battle, and attacks reported failed 4, 2 and 3, against 19, 17 and 16 towns taken. These were not sorted
  into real failures and marches that ran out of time.
