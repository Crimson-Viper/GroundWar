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

**Ground nobody has seen** (`BattalionCommander.PatrolUnseenGround`, spec: "patrols sent to ground nobody has
seen"). The battalion commander keeps a coarse map of when his men last had each patch of ground in view
(`Battalion.Seen`, 50 m squares, `seenCell`). His own men are always on his map, so at each look every square within
150 m of one of his fit men (`seenRadius`) counts as seen now. This is a rough reach, not a sight line: a man behind a
wall is taken to see round him as well as one on a crest. When a patrol is due and there is **no suspected or faded
group to look at**, he picks the square that:

- none of his men have had in view for 10 minutes (`unseenAfter`), or ever;
- is within 500 m (`patrolRange`) of a company that may send a patrol (the same rules as above: holding or in
  reserve, and no enemy seen close in front of it lately);
- is open ground a man can walk to, and not near an enemy group he already knows of (those have their own patrols);
- is closest to the places he doesn't hold (key points held by the enemy or by nobody he knows of, and the enemy HQ),
  counting the walk from the company too.

So patrols push towards the ground that matters and into the gaps between companies, never along a line. He logs
"Sends a patrol from A Company to look at ground nobody has seen near the village." The square counts as seen at
once, so the next patrol goes somewhere else. The patrol itself is the same as any other (below).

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
  `EnemyStrengthAt` (suspected weight), `SendPatrols`, `CanPatrolFrom`, `PatrolUnseenGround`, `UpdateSeenGround`.
- `sim/GroundWar.Sim/Units/Battalion.cs`: `SeenGround`, `Battalion.Seen`.
- `sim/GroundWar.Sim/AI/BattalionCommander.cs`: calls `SendPatrols`; artillery only on confirmed enemy.
- `sim/GroundWar.Sim/AI/CompanyCommander.Patrols.cs`: `SendPatrol`, `WatchPatrol`.
- `sim/GroundWar.Sim/Units/Battalion.cs`: `EnemyGroup.Confirmed`, `PatrolledAt`; `Units/Company.cs`: `CompanyPatrol`.
- `OrderKind.Patrol` in `Comms/Messages.cs`.

## How to tune
`data/rules.json`, `"strength"`: `confirmedConfidence` (0.5), `suspectedWeight` (0.5), `fadedAfter` (150 s),
`patrolInterval` (120 s), `patrolRange` (500 m), `patrolRepeat` (300 s), `patrolQuiet` (120 s), `clearRadius`
(35 m), `clearAfter` (20 s); ground nobody has seen: `patrolUnseen` (true; false turns it off), `unseenAfter` (600 s),
`seenCell` (50 m), `seenRadius` (150 m). `"patrol"`: `minMen` (5), `arriveRadius` (25 m), `timeLimit` (360 s).

## How to test
`dotnet test sim/GroundWar.Sim.Tests --filter PatrolTests`: heard-only is suspected and counts for half until
someone sees it; heard again where seen stays confirmed with the seen strength; a spot his own men can see is
cleared; he sends a patrol from a holding company, one squad goes on return fire only and comes back with its old
rules; artillery is not called on a guess.

In the game, run the battalion battle and watch the log for "Sends a patrol", "goes on patrol", "back to its post"
and "struck off the map".

## Results
Patrols to ground nobody has seen (November 2026):

| | Before | After |
|---|---|---|
| Realism suite (100 battles each) | 51 of 60 | 51 of 60, the same battles |
| 1,000-a-side stress test | 11x real time | 11x real time, the same battle |
| Battalion battle, seeds 1 to 6: Blue wins | 2 | 3 |

Only the battalion battle has battalion commanders, so nothing else changes. In it, a commander sends a patrol to
unseen ground two or three times an hour, between the patrols to heard and faded groups (seed 3: Blue's at 25 and
31 minutes). Four of the six battles came out differently. Blue 2 to 3 of 6 is within chance, so no claim is made
that it helps the attacker.

## Not done yet
- Squads already weigh a heard contact at 0.3 against 1 for a sighting when they aim covering fire, and only ever
  fire aimed shots at men they see.
- The "seen" map is a reach round each man, not real sight lines, and the enemy's own picture is not used: ground
  counts as seen when one of his men stood near it, whatever was in the way.
- Patrols to unseen ground come only from a battalion commander (the battalion battle). Company commanders on their
  own don't send them yet.
