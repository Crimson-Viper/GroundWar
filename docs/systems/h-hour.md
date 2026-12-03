# H-hour: companies sent in together go in together

## What it is
When a battalion commander sends two companies against the same place, he now gives them a time: **H-hour**. No
company starts its assault before it. The company that gets there first waits at its start line; when H-hour
comes, both go in.

Code:
- `sim/GroundWar.Sim/AI/BattalionCommander.cs`: `Attack` sets H-hour and puts it in each order; `TimedOut` doesn't
  count an attack as late before its H-hour.
- `sim/GroundWar.Sim/AI/CompanyCommander.cs`: the wait at the end of the move-up phase, in `RunPlan`.
- `Order.NotBefore` (`Comms/Messages.cs`), `BattalionTask.HHour` (`Units/Battalion.cs`),
  `Company.WaitingForHHour` (`Units/Company.cs`).
- Numbers: `battalion` in `data/rules.json`.

## Why
An attacker **concentrates**: two companies on one key point ([The battalion battle](battalion-commander.md)).
Each company's commander is told the other is coming (`Order.Alongside`) and counts on the defenders' fire being
split between them when he weighs up his plan. But the two orders said nothing about *when*. On a big map one
company might have 600 m to march and the other 2 km, so the near one assaulted alone, a quarter of an hour or more
before its partner arrived. That is two attacks by one company each, which is exactly what concentrating is meant
to avoid.

A real battalion order gives a time for this reason. It is also the smallest piece of "timings" a commander can
give without scripting the battle: an H-hour is still an **objective, not a script** (Core AI Spec, "Orders are
objectives"). He says when; each captain still chooses how.

It does not touch the rule that **the front forms by itself**: nobody is given a sector or a line, only a place and
a time.

## How it works

### Battalion sets it
When he orders an attack with two companies or more, starting fresh (nobody is already attacking that place):

1. He reckons each company's march to the place, the same way he does for the time limit (`Battle.MarchCost`:
   roads count for less, a detour for more).
2. H-hour = now + 5 minutes (`hHourMargin`: the order getting there, the captain's plan and brief-back, forming up)
   + 0.9 s for every metre of the **longest** march (`hHourSecondsPerMetre`).
3. Both orders carry the same H-hour (`Order.NotBefore`). His log says it: "Orders B Company and D Company to
   attack Dunstead together, H-hour 0:41."

For a 2 km march that is about 35 minutes from the order. For the 300 m of the small battles, about 9 minutes.

A company sent **on its own**, or sent later to join an attack already going, gets no H-hour: it goes in as soon as
it is ready, as before.

### The company keeps it
The order travels like any order. The captain plans as he always did. H-hour matters at one moment only: when his
squads are in place at the end of **moving up**, and the next thing is covering fire or the assault.

- If H-hour has not come, he holds there. He says so once: "Capt. Hale: in place, waiting for H-hour (0:41)", and
  his status shows it.
- Covering fire needs time to build before the assault (`company.establishFireTime`, 20 s), so it starts that much
  **before** H-hour and the assault is due on the hour.
- If he arrives **after** H-hour he doesn't wait at all. H-hour means "not before", never "too late, call it off".
- While he waits his squads are at their start line under their own squad leaders: they take cover, shoot back and
  dig in on their own like any squad that has stopped ([Digging in](digging-in.md)).

If he has to re-plan (a stall, casualties), the new plan is under the same order, so the same H-hour holds.

### Battalion's patience
He gives an attack a time limit before he writes it off ([Attacks after a long march](long-marches.md)). With an
H-hour that clock can't start before H-hour: a company waiting on his own instruction is not "getting nowhere".

## How to tune it
`data/rules.json` → `battalion`:

| Number | Default | What it does |
|---|---|---|
| `hHour` | true | `false`: no H-hour, every company assaults as soon as it is ready (as before) |
| `hHourSecondsPerMetre` | 0.9 | seconds allowed per metre of the longest march. Raise it if companies keep arriving after H-hour; lower it if they all sit waiting |
| `hHourMargin` | 300 s | fixed time on top, for the order, the plan and forming up |

`company.establishFireTime` (20 s) is how long before H-hour the covering fire starts.

## How to test it
`dotnet test sim/GroundWar.Sim.Tests --filter HHourTests`:
- two companies sent in together get the same H-hour, far enough ahead, and the log says it;
- with `hHour` off, no order carries one;
- a company in place early says it is waiting and starts its covering fire just before H-hour, not minutes before;
- a company that is in place after H-hour goes in exactly when it would have without one.

In a battle: `--scenario scenarios/rail_battalion.json --seed 1 --watch 900`, and look for "H-hour" in the orders
and "waiting for H-hour" from the captains. (Set `GW_WATCH_WORDS="H-hour"` to see only those lines.)

## Results
Checked on 3 December 2026 with one short run, and then in the four-hour battles (seeds 1 to 3, table in
[The rail battalion battle](rail-battalion.md)): 19, 20 and 21 attack orders carried an H-hour, and the battles ran their full length with 15 to
17 towns taken each. The watch output for those runs did not show the captains' "waiting for H-hour" lines (it
does now), so how often a company waited, and for how long, is only known from the short run below.

**Rail battalion battle, seed 1, first 45 minutes** (both battalions attack, every first attack is two companies):

| Attack | H-hour | First company in place | Second in place | Taken |
|---|---|---|---|---|
| Blue B and D on Dunstead | 0:30:10 | 0:24:40 | 0:29:45 | 0:34:41 |
| Red B and D on Dunby | 0:30:13 | 0:24:12 | 0:28:39 | 0:34:55 |
| Red C and E on Marmere | 0:41:06 | 0:29:00 | 0:30:32 | 0:44:50 |
| Blue C and E on Belcourt | 0:44:35 | 0:30:01 | 0:32:28 | not by 0:45 |

- In all four, the first company waited for the second ("Capt. Moore: in place, waiting for H-hour (30:10)") and
  both were in place before H-hour. Before this change B Company went into Dunstead at 0:27 without waiting
  for D Company.
- At Dunstead and Dunby the slower company was in place less than two minutes before H-hour, so the default
  allowance is about right for a road march. At Marmere and Belcourt both companies waited 10 minutes or more:
  the allowance is reckoned on the longest route and was generous there.
- The cost: these towns were empty, and each was taken some minutes later than it would have been (Dunstead at
  0:34 instead of 0:27). Battalion does not know a town is empty when he gives the order, so he sets a time anyway.
- A company ordered to a town it is already next to has no move-up to wait at the end of, and walks straight in
  (Ysstead and Elby were taken a minute or two after the order, long before their H-hour).

Not yet seen in a battle: two companies assaulting a **defended** town on the same H-hour. None of the towns in
the first 45 minutes had enemy in them. The tests cover the wait itself.

## Not done yet
- H-hour is fixed when the order goes out. He doesn't move it if a company is held up on the way, and a company
  that is late doesn't tell him so beforehand; the punctual one goes in on the hour, alone if need be.
- The artillery he calls "ahead of the attack" still falls when he gives the order, not just before H-hour.
- A company waiting for H-hour only waits. It doesn't send a patrol to look at the place in the meantime.
- The order still doesn't say **what the attack is for** (take and keep, pin the enemy, delay him). Every attack
  means "take it".
- The player's own attack orders have no H-hour yet; only a battalion commander's do (the enemy's, or your second
  in command's).
