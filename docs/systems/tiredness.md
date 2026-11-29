# Tiredness: attacks run out of steam

## What it is
Every soldier has a **fatigue** level from 0 (fresh) to 100 (done in). Marching tires him a little, running more, a
close assault most, and taking ground more again. Standing still with nobody shooting at him, he slowly gets his
breath back. A tired man marches slower, shoots worse and gives up sooner, and a squad whose men are worn out stops
its attack where it is.

This is the Core AI Spec's "attacks run out of steam" (Agreed 29 November 2026): "Marching tires men, and taking
ground tires them more. An attack weakens as it goes and stops on its own when it is spent, which helps a front
settle where both sides are worn out."

## Why
Without it, a squad that had run 600 m and stormed a farmhouse was as fresh as when it started, and could be sent
straight on to the next objective. Real attacks lost their push as they went: men were exhausted, units had to stop,
reorganise and rest. That pause is part of what makes a front settle where it does, instead of one side rolling on
until it is all shot. The front is never drawn: it forms where attacks run out of steam and defenders hold.

## How it works
Each tick, after a man moves (`Battle.UpdateFatigue`):

| What he is doing | Fatigue per second | Tuning (`rules.json` → `fatigue`) |
|---|---|---|
| Walking | +0.012 (a 10-minute march: about 7) | `walkPerSecond` |
| Running (bounding, rushing to cover) | +0.10 | `runPerSecond` |
| Crawling | +0.06 | `crawlPerSecond` |
| Running in on a close assault | +0.22 | `assaultPerSecond` |
| Digging | +0.03 | `digPerSecond` |
| Still, nobody shooting at him | −0.025 (40 minutes from 60 back to 0) | `restPerSecond` |
| Still, under fire | no change | |

When a squad takes its objective, every fit man gets +12 at once (`takingGround`).

**Effects** grow with the square of fatigue: almost nothing at 30, a quarter at 50, the full amount at 100. A man who
has marched and fought a little is barely touched; one who has run, assaulted and taken ground feels it.

- his hit chance drops by up to 20% (`accuracyLoss`);
- his risk tolerance drops by up to 12 (`toleranceLoss`), so he goes to ground or falls back sooner
  (see [Risk tolerance](risk-tolerance.md));
- he **walks** slower, by up to 25% (`marchSlowdown`): a man at 100 fatigue marches at three quarters of his
  pace, one at 50 at about 94%. A squad marching as one block (see [Activity LOD](activity-lod.md)) goes at the pace
  its men's average tiredness allows. Crawling is not slowed.
- he **runs** at full pace (`slowdown` is 0). A man rushing between covers under fire finds the strength. With a
  running slowdown on, squads caught in the open spent longer there and lost more men (see the results below), so
  only marching is slowed.

**Running out of steam** (`SquadBrain.RunOutOfSteam`). A squad on an attack or advance (not a plain move to a
waypoint) whose fit men average 65 or more (`spentAt`) stops where it is, holds that ground, and reports the attack
as failed. If it is under fire it first pulls back a short way to cover (half the usual pull-back distance), so a
spent squad doesn't lie in the open. It logs "A 1st Squad: the men are spent (tiredness 67), the attack stops here"
(or "...and they get back into cover"). A close assault already
going in is not stopped half way. A spent squad sent forward again stops again until it has rested.

`Group.Fatigue` is the average of its fit men, worked out once a tick.

## Where in the code
- `sim/GroundWar.Sim/Combat/Battle.Fatigue.cs`: `UpdateFatigue`, `Tired`, `TireForTakingGround`.
- `sim/GroundWar.Sim/Combat/Battle.Movement.cs` (walking speed, `marchSlowdown`; running speed when `slowdown` is on),
  `Battle.Activity.cs` `MoveInBlock` (a block marches at its men's pace), `Battle.Combat.cs` `HitChance` (worse aim),
  `Battle.Morale.cs` `ToleranceOf` (less tolerance), `Battle.Comms.cs` (taking ground).
- `sim/GroundWar.Sim/AI/SquadBrain.cs`: `RunOutOfSteam`.
- `Soldier.Fatigue`, `Group.Fatigue`, `Group.Spent`; `FatigueRules` in `Data/Rules.cs`.

## How to tune
All in `"fatigue"` in `data/rules.json` (table above), plus `enabled` to switch it off and `spentAt` for when an
attack stops.

## How to test
`dotnet test sim/GroundWar.Sim.Tests --filter FatigueTests`: running tires more than walking and rest brings a man
back; a tired man marches slower but still runs flat out, and a little tiredness barely shows; a tired man shoots worse and takes less danger; taking ground tires the squad; a spent squad stops its attack
where it is, holds, and reports the attack failed.

In the game, click a soldier to see his tiredness in the side panel, and watch the log for "the men are spent".

## Results
**Tiredness slowing movement** (November 2026). It had been switched off because it cost realism. Four settings were
tried, 100 battles of each realism scenario, against main (51 of 60):

| Setting | Realism suite | What moved |
|---|---|---|
| Running 25% slower (`slowdown` 0.25), the old setting | 50 of 60 | squad attack: squads shot down to half 13% to 18% (target 0 to 15%) |
| Running 10% and walking 25% slower | 50 of 60 | squad attack: squads shot down to half 13% to 16% |
| **Walking 25% slower (`marchSlowdown` 0.25), chosen** | **51 of 60** | nothing outside its range; farmhouse squads shot down to half 12% to 10% |
| Walking 40% slower | 51 of 60 | farmhouse squads shot down to half 12% to 14%, near the edge |

Any slowdown on running costs the squad attack a measure: men rushing between covers stay in the open longer and
more of them are hit. Slowing only the walk keeps the suite in range, and it is where tiredness should show on a big
map: on the long march, not in the rush across open ground. 25% was kept over 40% for the margin.

| | Before | After |
|---|---|---|
| Realism suite (100 battles each) | 51 of 60 | 51 of 60 |
| 1,000-a-side stress test | 11x real time | 11x real time, the same battle |
| Battalion battle, seeds 1 to 6: Blue wins | 3 | 2 |

The stress battle lasts five minutes, too short for anyone to get tired enough to show, so it is the same battle. The
battalion battle is an hour of marching and fighting, and every battle came out differently: the attacker's companies
arrive a little later and more worn, and the battles Blue won ended later (55 to 59 minutes instead of 41 to 53).
Blue 3 to 2 of 6 is within chance.

## Not done yet
- Company and battalion commanders don't yet look at tiredness before sending a squad or company in (the readiness
  check comes next).
- No supply: food, water and rest areas come with logistics. Today the only cure is standing still.
