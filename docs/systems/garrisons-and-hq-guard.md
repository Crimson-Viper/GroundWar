# Garrisons, and every commander guarding his own HQ

## What it is
Two habits of a battalion commander that keep the ground behind his front from being empty:

- **Garrisons.** When he takes a company off a town (key point) it holds, to send it somewhere else, the order
  says "leave a squad here". The company commander picks which squad stays. That squad leaves the company, holds
  the place, and answers to battalion from then on. While it is there, the place is still his.
- **Guarding the HQ.** When enemy are seen close to his HQ, a company comes back to guard it. This used to be
  something only a commander with the posture "defend" did. Now every commander does it, an attacker too. If
  nobody is free, he calls the nearest company off whatever it is doing.

Code:
- `sim/GroundWar.Sim/AI/BattalionCommander.cs`: `GarrisonFor`, `HasGarrison`, `GuardHq`, and the garrison check in
  `UpdateHeld`.
- `sim/GroundWar.Sim/AI/CompanyCommander.Garrison.cs`: the company commander choosing the squad (`LeaveGarrison`).
- `sim/GroundWar.Sim/Combat/Battle.Battalion.cs`: `Battle.LeaveGarrison`, the squad leaving its company.
- `Order.Garrison` (`Comms/Messages.cs`), `Battalion.Garrisons` and `Battalion.LastHqThreat`
  (`Units/Battalion.cs`), `Group.IsGarrison` (`Units/Group.cs`).
- Numbers: `battalion` in `data/rules.json`.

## Why
The [rail battalion battle](rail-battalion.md) (1,000 men a side, 8 km, four hours) showed two holes in the
battalion commander:

- **He stripped the towns behind him.** A company holding a quiet town counted as "free", so it was sent off to
  the next attack and the town was left with nobody in it. Small enemy parties then walked into towns far behind
  the front, and he had to send companies back to retake places he had already won.
- **An attacker never looked after his own base.** Both battalions in that battle attack, so neither reacted when
  enemy turned up at his rail hub. The hub is the HQ, and losing it loses the battle
  ([The rail hub is the HQ](hub-is-the-hq.md)). In one run a raiding party reached Blue's base unopposed.

A real battalion commander leaves a small party in every place he takes, and protects his headquarters whatever
else he is doing. It also matters for the design rule that **the front forms by itself** (Core AI Spec,
"Frontlines"): nobody draws a line, so the only thing that makes ground "held" is men standing on it. A town with
a squad dug in is held; an empty one is not.

Battalion still **orders companies, never squads**. He says "leave a squad"; which one is the captain's choice.

## How it works

### Leaving a garrison
1. The battalion commander decides to send a company somewhere (an attack, a counterattack, back to guard the HQ).
2. If that company is holding a key point, and no other company and no garrison is staying there, the order
   carries the place to garrison (`Order.Garrison`, from `GarrisonFor`).
3. The order travels like any order (radio, runner), so nothing happens until it reaches the company commander.
4. He counts his steady rifle squads: full squads (eight men or more at the start, so not the anti-tank team
   or a machine-gun section), not broken, not wavering, not out on patrol, at least 5 fit men (`garrisonMinMen`). If he has fewer than 5 such squads (`garrisonMinSquads`) he keeps them all and says so
   ("too few squads to leave one behind").
5. Otherwise he leaves his **weakest** steady squad (fewest fit men; the nearest to the place if tied), so the
   attack keeps his best. The log says "Capt. Hale: leaves A 3rd Squad to hold Dunstead".
6. That squad leaves the company. It gets a hold order on the place, digs in like any squad ordered to hold
   ([Digging in](digging-in.md), [Trenches and wire](trenches-and-wire.md)), and reports straight to battalion HQ.
7. The rest of the company plans its new order without it.

### Who holds a place
A key point is his while a company of his holds it, **or while its garrison is still there**: at least 2 fit men
of the squad, within 150 m of the place. He always knows this, because his own men are never hidden from him. With
a garrison in place, enemy seen near the town don't make him write it off. Once the garrison is gone and enemy
are seen there, the place "has fallen" and he deals with it as before (an attacker attacks it again, a defender
counterattacks).

A garrison is one squad. It will stop a few raiders and tell battalion; it will not stop a company. That is
intended: holding a town against a real attack is a job for a company, and sending one is his decision.

### Guarding the HQ
Each time he looks (every 20 s), he counts the enemy known within 350 m of his HQ (`hqThreatRange`). If nobody is
guarding it and there are 3 or more (1 for a cautious man, caution 4+), he sends for a guard, in this order:

1. his **reserve**, if it is free;
2. a company **holding somewhere quiet** (it leaves a garrison behind, as above);
3. if there is nobody, **the nearest company fit to fight** (30% of its men or more), whatever it is doing. Its
   attack is called off: "Enemy close to HQ (4 seen) and nobody to spare: calls B Company back to guard it."

The company gets a hold order on the HQ and its commander makes a defence plan there
([Company defence](company-defence.md)).

An **attacker** lets the guard go once no enemy has been known near the HQ for 10 minutes (`hqGuardStandDown`):
the company is his reserve again if it was before, or free for the next attack. A **defender** keeps his guard at
the HQ, as he always did.

## How to tune it
`data/rules.json` → `battalion`:

| Number | Default | What it does |
|---|---|---|
| `garrisonTowns` | true | `false`: companies leave nobody behind (as before) |
| `garrisonMinSquads` | 5 | a company with fewer steady rifle squads than this keeps them all. Lower it to garrison with small companies; raise it to keep attacks stronger |
| `garrisonMinMen` | 5 | a squad with fewer fit men than this doesn't count and is never left as a garrison |
| `hqThreatRange` | 350 m | enemy this close to the HQ bring a guard back. Raise it on big maps to react earlier |
| `hqGuardStandDown` | 600 s | how long the HQ must be quiet before an attacker frees his guard |

The older small battles are not changed by garrisons: their companies have three or four squads, under the
5-squad rule.

## How to test it
`dotnet test sim/GroundWar.Sim.Tests --filter GarrisonTests`:
- a company told to leave a garrison leaves one squad, which holds the place, is out of the company and has no
  part in its plan; nothing happens before the order arrives;
- a company with few squads keeps them all;
- battalion's order to a company leaving a key point carries the garrison; with the garrison there the place stays
  his even with enemy seen at it, and falls once the garrison is gone;
- an attacker sends his reserve back to guard his HQ, and it is his reserve again once the HQ is quiet;
- with nobody free, he calls a company off its attack.

In a battle: `--scenario scenarios/rail_battalion.json --seed 1 --watch 900` and look for "leaves ... to hold",
"is to guard it" and "HQ quiet again" lines.

## Results
Checked on 3 December 2026.

**Rail battalion battle, four hours, seeds 1 to 3** (with this change and
[Attacks after a long march](long-marches.md); full table in [The rail battalion battle](rail-battalion.md)):
- garrisons left per battle: 15, 14 and 12. In every seed Dunstead, Dunby, Belcourt and Marmere had a squad in
  them by 0:35, and each town taken later got one as its company moved on;
- at 4:00 most towns are held by about 10 men, which is a garrison;
- **no enemy came near either hub**, so no HQ guard was called back in a battle. That part is still only covered
  by the tests.

**Rail battalion battle, seed 1, first 70 minutes** (both battalions attack):

| | Before | After |
|---|---|---|
| Dunstead after B Company is sent on at 0:27 | empty | held by B 10th Squad (10 men) from 0:28 on |
| Red's Dunby, Normere, Marmere, Elby after their companies move on | empty | a squad left in each |
| Blue's orders up to 0:27 | | the same, minute for minute |

The log shows each one, for example "Capt. Moore: leaves B 10th Squad to hold Dunstead". The first version left
the company's anti-tank team (five men, his "weakest squad"); now only a full rifle squad is left behind.

**Battalion battle** (the small one, three companies a side), seeds 1 to 3: Red won seed 1 and Blue seeds 2 and 3.
Its companies are too small to leave garrisons. Red is the defender there and guarded his HQ as before, once in each
battle.

Not yet seen in a battle: an attacker's HQ guard (nobody got near either hub, in the first 70 minutes or in
the four-hour battles). The tests cover it.

## Not done yet
- A garrison stays for the rest of the battle. It never rejoins its company, and battalion doesn't relieve or
  reinforce it.
- A garrison reports to battalion by runner unless a telephone line ends at the town, so on a big map battalion
  hears from it late. (He still sees it on his map, as he sees all his own men.)
- The player's own companies don't leave garrisons on the player's orders; only a battalion commander's orders
  (the enemy's, or your second in command's) ask for one.
