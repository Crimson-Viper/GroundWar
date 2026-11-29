# Tiredness: attacks run out of steam

## What it is
Every soldier has a **fatigue** level from 0 (fresh) to 100 (done in). Marching tires him a little, running more, a
close assault most, and taking ground more again. Standing still with nobody shooting at him, he slowly gets his
breath back. A tired man shoots worse and gives up sooner, and a squad whose men are worn out stops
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
- `slowdown` would make a tired man run slower, but it is 0 (off). With it on (0.25), squads caught in the open
  spent longer there and the realism suite's "squads shot down to half strength" rose from 12% to 17% in the
  squad attack, so it stays off until marching is long enough for it to matter.

**Running out of steam** (`SquadBrain.RunOutOfSteam`). A squad on an attack or advance (not a plain move to a
waypoint) whose fit men average 65 or more (`spentAt`) stops where it is, holds that ground, and reports the attack
as failed. If it is under fire it first pulls back a short way to cover (half the usual pull-back distance), so a
spent squad doesn't lie in the open. It logs "A 1st Squad: the men are spent (tiredness 67), the attack stops here"
(or "...and they get back into cover"). A close assault already
going in is not stopped half way. A spent squad sent forward again stops again until it has rested.

`Group.Fatigue` is the average of its fit men, worked out once a tick.

## Where in the code
- `sim/GroundWar.Sim/Combat/Battle.Fatigue.cs`: `UpdateFatigue`, `Tired`, `TireForTakingGround`.
- `sim/GroundWar.Sim/Combat/Battle.Movement.cs` (running speed, when `slowdown` is on), `Battle.Combat.cs` `HitChance` (worse aim),
  `Battle.Morale.cs` `ToleranceOf` (less tolerance), `Battle.Comms.cs` (taking ground).
- `sim/GroundWar.Sim/AI/SquadBrain.cs`: `RunOutOfSteam`.
- `Soldier.Fatigue`, `Group.Fatigue`, `Group.Spent`; `FatigueRules` in `Data/Rules.cs`.

## How to tune
All in `"fatigue"` in `data/rules.json` (table above), plus `enabled` to switch it off and `spentAt` for when an
attack stops.

## How to test
`dotnet test sim/GroundWar.Sim.Tests --filter FatigueTests`: running tires more than walking and rest brings a man
back; a tired man shoots worse and takes less danger; taking ground tires the squad; a spent squad stops its attack
where it is, holds, and reports the attack failed.

In the game, click a soldier to see his tiredness in the side panel, and watch the log for "the men are spent".

## Results
| | Before | After |
|---|---|---|
| Realism suite (100 battles each) | 50 of 60 | 50 of 60 |
| Farmhouse: Blue (attacker) wins | 57 | 66 |
| Squad attack: Blue wins | 22 | 18 |
| Squad attack: winning side's men hit | 20% | 23% (target 3-25%) |
| 1,000-a-side stress test | 9x real time | 9x real time |

- In the farmhouse, attacks that would have failed after a long fight more often end with the objective taken: a
  tired defender gives up a little sooner too. In the squad attack more battles end with the defender holding to
  the time limit (48 to 60), the attack run out of steam rather than wiped out.
- With `slowdown` at 0.25 the suite lost two measures ("squads shot down to half strength" in the squad attack rose
  from 12% to 17%), which is why it is off.

## Not done yet
- Company and battalion commanders don't yet look at tiredness before sending a squad or company in (the readiness
  check comes next).
- No supply: food, water and rest areas come with logistics. Today the only cure is standing still.
