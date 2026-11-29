# Suspected contacts and patrols

## What it is
Two rules from the Core AI Spec (Agreed 29 November 2026):

- **Suspected vs confirmed.** The battalion commander keeps enemy he has only *heard about* apart from enemy someone
  has *seen*. A suspected group is a rough place and an unreliable strength, and he treats it as uncertain until
  someone sees it.
- **Patrols go to suspected contacts.** Every so often he sends a patrol to "go and look" at a suspected group, or at
  a confirmed one nobody has reported for a while, to confirm it or clear it.

The front is never drawn and never cut into sectors: a patrol is only ever sent to a *place*, never along a line.

## Why
Before this, a heard gunshot and a clear sighting went onto the battalion map the same way. A few rifle shots heard
in a wood could put a "group" there with the same weight as a platoon seen digging in, and the guns could be called
on a guess. And a group once seen stayed on his map for 10 minutes even after it had gone, with nobody ever going
to check. Real commanders sent patrols for exactly this, and the spot "seen empty" is how a picture gets corrected.

## How it works

**Confirmed or suspected.** Every report carries a confidence: a sighting is 1, a muzzle flash 0.5, a sound 0.3
(see [Hearing and holding fire](hearing-and-holding-fire.md)). When the battalion commander clusters reports into
enemy groups (see [Strength map](strength-map.md)), a group with at least one report of 0.5 or more is
**confirmed**; otherwise it is **suspected**. Then:

- A suspected group counts for **half** its estimated strength when he weighs the odds at a key point
  (`strength.suspectedWeight`).
- Hearing more shots where a group has already been seen keeps it confirmed with the strength that was *seen*: only
  a sighting gives a strength.
- **Artillery is never called on a guess**: only on enemy someone has seen.

**Seen empty.** A group that nobody has reported for 20 s (`clearAfter`) is struck off his map as soon as one of
his own men is within 35 m of it (`clearRadius`) and can see the spot. He logs "Nothing found where he suspected 6
enemy were heard near the farm: struck off the map." His own men are always on his map (own troops are never
hidden), so he knows when somebody is standing there.

**Go and look** (`BattalionCommander.SendPatrols`). Every 2 minutes at most (`patrolInterval`, and never in the
first 2 minutes) he looks for a group that is suspected, or confirmed but not reported for 150 s (`fadedAfter`),
that he hasn't patrolled in the last 5 minutes (`patrolRepeat`). He sends a **Patrol** order to the nearest company
within 500 m of it (`patrolRange`) that is holding or in reserve, never one that is attacking, and never one with a
confirmed enemy within 500 m seen in the last 2 minutes (`patrolQuiet`): patrols are for a quiet front. The order
goes by the usual channels and takes the usual time.

**The patrol** (`CompanyCommander.Patrols.cs`). A patrol order doesn't replace what the company is doing. The
company commander picks one squad: at least 5 fit men (`patrol.minMen`), not broken, not in a fight, not his
reserve or support squad, the nearest to the place. It goes on **return fire only**, so it looks rather than starts
a fight, and advances to the place. It is called back to its post (and its old rules of engagement) when:

- it gets within 25 m of the place (`patrol.arriveRadius`): it has had its look;
- its men see the enemy or come under fire: it has found them;
- it loses a man;
- it has been out 6 minutes (`patrol.timeLimit`).

Whatever it saw goes up in the normal reports, so the group is confirmed (with a real strength) or cleared.

## Where in the code
- `sim/GroundWar.Sim/AI/BattalionCommander.Strength.cs`: `UpdateEnemyGroups` (confirmed, seen empty),
  `EnemyStrengthAt` (suspected weight), `SendPatrols`.
- `sim/GroundWar.Sim/AI/BattalionCommander.cs`: calls `SendPatrols`; artillery only on confirmed enemy.
- `sim/GroundWar.Sim/AI/CompanyCommander.Patrols.cs`: `SendPatrol`, `WatchPatrol`.
- `sim/GroundWar.Sim/Units/Battalion.cs`: `EnemyGroup.Confirmed`, `PatrolledAt`; `Units/Company.cs`: `CompanyPatrol`.
- `OrderKind.Patrol` in `Comms/Messages.cs`.

## How to tune
`data/rules.json`, `"strength"`: `confirmedConfidence` (0.5), `suspectedWeight` (0.5), `fadedAfter` (150 s),
`patrolInterval` (120 s), `patrolRange` (500 m), `patrolRepeat` (300 s), `patrolQuiet` (120 s), `clearRadius`
(35 m), `clearAfter` (20 s). `"patrol"`: `minMen` (5), `arriveRadius` (25 m), `timeLimit` (360 s).

## How to test
`dotnet test sim/GroundWar.Sim.Tests --filter PatrolTests`: heard-only is suspected and counts for half until
someone sees it; heard again where seen stays confirmed with the seen strength; a spot his own men can see is
cleared; he sends a patrol from a holding company, one squad goes on return fire only and comes back with its old
rules; artillery is not called on a guess.

In the game, run the battalion battle and watch the log for "Sends a patrol", "goes on patrol", "back to its post"
and "struck off the map".

## Results
The battalion battle, seeds 1 to 12, before and after:

| | Before | After |
|---|---|---|
| Blue (attacker) wins | 6 of 12 | 5 of 12 |
| Average length | 54.5 min | 53.8 min |
| Patrols sent (both sides, seed 1) | none | 5 (3 came back: 1 had a look, 2 ran into the enemy) |
| Groups struck off as seen empty (seed 1) | none | 36 |

The battle stays close to even, within the run-to-run noise of 12 seeds. The realism suite has no battalion
commander, so it is unchanged. The commanders' maps are cleaner: groups that have gone are struck off once someone
stands there, instead of lingering for 10 minutes.

## Not done yet
- Company commanders keep their own picture without the suspected/confirmed split (they get it with the company
  strength map).
- Squads already weigh a heard contact at 0.3 against 1 for a sighting when they aim covering fire, and only ever
  fire aimed shots at men they see.
- No patrols to places nobody knows anything about (reconnaissance ahead of an attack).
