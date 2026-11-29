# Readiness and preparation in the attack decision

## What it is
Two rules from the Core AI Spec (Agreed 29 November 2026):

- **Readiness, not only odds.** "An attack needs a local advantage and companies fit to make it: nerve, ammunition
  and tiredness all count. A commander will not throw a spent company in, even at good odds."
- **Preparation pays.** "An attack goes better the longer it was prepared: ground scouted, artillery registered, men
  in place and settled. Changing the plan again and again throws that away."

## Why
Before this, both commanders looked only at numbers: how many fit men against how many enemy. A company that had
just stormed a village, was out of breath, shaken and down to its last clips counted the same as a fresh one with
the same headcount, and could be sent straight at the next objective. And an attack thrown together the moment an
order arrived was judged the same as one the company had been settling into for ten minutes.

## How it works

**Readiness** (`Battle.Readiness(company)`), from 0 to 1, over the men still fit to fight (losses are already
counted in strength):

| Part | Weight | What it measures |
|---|---|---|
| Rested | 0.4 | 1 − tiredness (see [Tiredness](tiredness.md)) |
| Steady | 0.35 | each man's nerve over his bravery (see [Morale](morale-and-suppression.md)) |
| Ammunition | 0.25 | rounds left over rounds he started with |

A fresh company is 1. Every report a company sends up carries its readiness, so battalion knows it only as of the
last report.

- **The company commander** refuses an attack order when his readiness is under 0.55 (`readiness.companyMinimum`),
  unless the order is insisted on. He says why: "We can't attack: the men are worn out, their nerves are gone."
  (worn out = average tiredness over 40; nerves gone = average nerve under 60% of bravery; short of ammunition =
  under 40% of rounds left). The company holds and rests.
- **The battalion commander** won't pick a company for an attack whose last reported readiness is under 0.6
  (`readiness.battalionMinimum`), and won't insist on an attack a spent company has refused.

Supply will cap readiness when logistics exists (a company short of supply can't get back to full however long it
rests). Today the ammunition part is the stand-in: ammunition is never resupplied, so a company that has shot off
its rounds stays less ready.

**Preparation**, from 0 to 1, is how long a company has been settled with no new order, over 5 minutes
(`readiness.prepTime`).

- **Company commander:** when an attack order arrives, the time since his last order is his preparation. A fully
  prepared attack is expected to cost 20% less (`readiness.prepLossCut`), which feeds into his plan choice and his
  death-trap check. Every re-plan sets his preparation to 0: changing the plan throws it away. Patrol orders don't
  reset it.
- **Battalion commander:** the odds he wants before attacking are cut by up to 20% (`readiness.prepThresholdCut`)
  for companies that have been settled a while (time since he last gave them an order).

The real benefits of preparation already in the game (mortar fire booked on call ahead of the assault, squads in
their start positions) still come from the company plan. This adds the commanders' confidence in a prepared attack.

## Where in the code
- `sim/GroundWar.Sim/Combat/Battle.Readiness.cs`: `Readiness`, `AmmoShare`, `Preparation`.
- `sim/GroundWar.Sim/AI/CompanyCommander.cs`: `ReceiveOrder` (preparation), `MakePlan` (loss cut, readiness
  check), `RefuseSpent`.
- `sim/GroundWar.Sim/AI/BattalionCommander.cs`: `Free` (readiness), `Attack` (`NeedFor`, `Prepared`), `CheckTasks`
  (no insisting on a spent company).
- `Company.SettledSince`, `Company.Preparation`, `CompanyNews.Readiness`, `Message.Readiness`.

## How to tune
`"readiness"` in `data/rules.json`: `enabled`, the three weights, `companyMinimum`, `battalionMinimum`,
`prepTime`, `prepLossCut`, `prepThresholdCut`.

## How to test
`dotnet test sim/GroundWar.Sim.Tests --filter ReadinessTests`: a fresh company is fully ready and a tired, shaken,
empty one is not; a spent company refuses an attack and says why; battalion won't pick a company that said it was
spent; preparation grows while settled.

## Results
| | Before | After |
|---|---|---|
| Realism suite (100 battles each) | 50 of 60 | 50 of 60, the same battles |
| Battalion battle, seeds 1 to 12: Blue wins | 7 | 6 |
| 1,000-a-side stress test | 9x real time | 9x real time |

- The realism scenarios are squad and company fights that start fresh, so readiness never stops an attack there and
  every battle comes out exactly as before.
- In the battalion battle a company is rarely worn down far enough to refuse (seed 3 has none); the main change is
  that a company that has been settled a while plans with a lower expected loss. Blue 7 to 6 of 12 is within chance.
  Readiness matters most where fights are long and companies are sent in again and again, which the bigger maps
  will bring.
