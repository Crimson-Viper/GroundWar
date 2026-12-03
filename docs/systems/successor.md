# A successor for a company commander who is down

## What it is
When a company commander and his HQ are wiped out, the company used to be leaderless for the rest of the battle:
its squads carried on with their last orders and nobody planned anything for them again. Now, two minutes later,
**the leader of the company's strongest steady squad takes over**:

- his squad becomes the company's HQ (it leaves the line);
- he is **a little worse at the job** than the captain was: one point lower in competence and in initiative;
- **the company's radio is lost** with the old HQ, unless his own squad has a set. Orders from battalion and
  his reports now go by runner (or by telephone, if a line ends near him);
- he tells battalion, and if the company was in the middle of an order he makes his own plan for it and carries on.

This is a **Default**, not something Jimmy has decided: the Design doc lists "successor commanders" as an open
question with "a sensible default for the prototype". It is the Core AI spec's rule for squads ("the next most
senior man takes over after a short delay") applied one level up. Set `company.successorDelay` to -1 to turn it
off.

Code: `sim/GroundWar.Sim/AI/CompanyCommander.Successor.cs` (`TakeOver`), called from `CompanyCommander.Think`.
`Company.CommanderDownAt`, `Company.Successions`, and `HqGroup`, `CommanderName` and `Traits` can now change
(`Units/Company.cs`). Numbers: `company.successorDelay`, `company.successorPenalty` in `data/rules.json`.

## Why
At battalion scale a company is about 140 men, a seventh of the battalion. A company HQ is four men with a radio,
60 m behind the line; one mortar bomb or one flanking squad removes it. In the small battalion battle it happens
in almost every game (see Results). Losing a seventh of the battalion to one burst, for good, is wrong, and it
is not what happened in real battles: someone always took over, usually less able and less well connected.

That last part is the interesting one for this game. The successor has no radio, so the company goes from 30
seconds away to a runner's journey away. On a big map that is many minutes. The player (or the enemy battalion
commander) still has the company, but it is slow to steer.

## How it works
1. The commander is **down** when nobody in his HQ group is fit to fight (as before). The log says so, and
   battalion's commander notes "No word from A Company's commander" and counts the company as just holding.
   Squads report straight to battalion while there is no commander (as before).
2. Each time the company would have thought (every 5 to 13 s), it checks whether `successorDelay` (120 s) has
   passed.
3. Then it looks for a **steady rifle squad**: five riflemen or more, at least 3 fit men, not broken or wavering.
   The one with the most fit men is chosen. If there is none, nobody takes over yet, and it looks again next time.
4. That squad becomes the HQ group. It is taken out of the company's squads, so no plan gives it a job in the
   line, and like any company HQ it stays about 60 m behind the middle of the squads.
5. The new man's traits are the old commander's with competence and initiative one lower (`successorPenalty`),
   never below 1. So he takes stock less often, estimates worse, and is more likely to stop and ask for orders
   when a plan fails (see the traits table in [Company commander](company-commander.md)).
6. He is called "A Company's acting commander" in the log and panels.
7. He sends battalion "Capt. Hale is down: A 2nd Squad's leader has taken over the company", by the best means
   his squad has. Battalion counts the company as usable again when it hears from it.
8. If the company was carrying out an order (or waiting on a brief-back), he makes a fresh plan for that order
   and starts it without a brief-back, as a commander does when he changes plan. If the company had finished its
   order, it holds what it has, and he runs the defence ([Company defence](company-defence.md)).

It can happen more than once: if the acting commander's squad is wiped out too, the next strongest squad's
leader takes over two minutes later, another point worse.

## How to tune it
`data/rules.json` → `company`:

| Number | Default | What it does |
|---|---|---|
| `successorDelay` | 120 s | how long the company is leaderless. Negative: nobody ever takes over (as before) |
| `successorPenalty` | 1 | how many points of competence and initiative the new man loses. 0: as good as the captain |

To let the successor keep a radio, give squads `"radio": true` in the scenario (few WW2 squads had one).

## How to test it
`dotnet test sim/GroundWar.Sim.Tests --filter SuccessorTests`:
- with the HQ wiped out, the company is down, and after the delay a squad's leader has taken over: his squad is
  the HQ and out of the squads list, his competence and initiative are one lower, and battalion is told by runner;
- the new commander receives an order from battalion and makes a plan;
- with no squad fit to, nobody takes over;
- with the rule off, nobody takes over.

In a battle: `--scenario scenarios/battalion.json --seed 4 --log` and look for "takes over".

## Results
The small battalion battle, seeds 1 to 6, 3 December 2026:

- A company commander went down in **every** battle, between one and three of them. Nearly always Red's 2nd
  Company first (a 12-man company at the farm), four to nine minutes in.
- Each time a squad leader took over two minutes later. Battalion heard about it by runner about two and a half
  minutes after that.
- In five of the six battles the acting commander was later lost as well.
- Winners: Blue 2, Red 4. Before, the same six seeds gave Blue 3, Red 3. Six battles can't tell those apart;
  Red, the defender, is the side whose company HQs get overrun, so if anything it should help Red a little.

The 1,000-a-side battle has been run for four hours with this change (seeds 1 to 3, 3 December 2026, see
[The rail battalion battle](rail-battalion.md)) and nothing broke, but the watch output for those runs did not show a squad leader taking
over (it does now), so how often it happened there is not known.

## Not done yet
- The successor is "the strongest squad's leader". There are no platoon leaders or a named second in command.
- The radio is simply lost. Nobody recovers the set from the old HQ.
- The squad that becomes the HQ stops fighting as a squad, which costs a small company a third of its rifles.
- Battalion's own commander has no successor: if the battalion HQ is overrun the battle is over.
