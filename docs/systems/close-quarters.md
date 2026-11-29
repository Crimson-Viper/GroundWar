# Close quarters: cover up close and the point-blank threat

## What it is
Two rules for what happens when the enemy is only a few metres away. Both come from the Core AI Spec (Agreed
29 November 2026):

- **Cover up close.** Cover protects less the closer the shooter is. Against a man 20 m or more away a wall, a
  hedge, a crater or a foxhole gives its full worth. A few metres off it is worth little, because he can fire over
  it, around it or down into it.
- **Point-blank threat first.** When a man picks whom to shoot, an enemy within 8 m outranks everyone else, even a
  machine gunner who is firing at him right now.

## Why
Before this, a man behind a low wall was just as safe from a rifleman 3 m away as from one 300 m away. Close
assaults could stall into point-blank firefights across a wall where nobody could hit anybody. Real assaults clear
positions: once the attackers are on top of a hole, the men in it are in serious trouble. The spec also says the
man trying to kill you is the one you deal with first, and nobody is more dangerous than an enemy at arm's length.

## How it works
`BattleMap.FireProtectionAt(position, shooter)` works out the cover as before (walls, hedges, craters, foxholes,
trees, woods: see [Map and cover](map-and-cover.md)) and then scales it by range:

| Shooter's range | Share of the cover's worth kept |
|---|---|
| 20 m or more | all of it |
| between 3 m and 20 m | rises in a straight line |
| 3 m or less | 30% (a low wall's 0.7 becomes about 0.2) |

A **foxhole** keeps a quarter of what the others lose, so at point blank it is still a bit better than a wall
(about 0.36 against a wall's 0.21). A high wall that hides a man completely still hides him: you can't shoot what
you can't see. This is where future exceptions (a bunker's firing slit) are tuned.

The fade is used everywhere a **bullet** is involved: the chance to hit, the fear from near misses (cover shields
part of it), spotting a man in cover, and a soldier rating cover against the enemies he knows about (so men stop
hugging a wall when the enemy is right on the other side of it). It is **not** used for blasts and grenades: a
wall still stops fragments from a burst next to it, and the plain `BattleMap.ProtectionAt` is used there.

In `SoldierBrain.PickTarget`, every visible enemy is scored as before (how dangerous, how likely to hit, how close,
firing now, sticking with the same target). Enemies within `ai.pointBlankRange` (8 m) form a tier of their own: if
there is one, the best of them is chosen whatever the others score. Tanks and broken men running away don't count
as point-blank threats.

## Where in the code
- `sim/GroundWar.Sim/Map/BattleMap.cs`: `FireProtectionAt`, `ProtectionAt`, `Protection` (the fade is at the end).
- `sim/GroundWar.Sim/Data/Rules.cs`: `CombatRules.CloseCoverFactor` and its four settings; `AiRules.PointBlankRange`.
- `sim/GroundWar.Sim/AI/SoldierBrain.cs`: `PickTarget`.
- Tests: `sim/GroundWar.Sim.Tests/CloseQuartersTests.cs`.

## How to tune
In `data/rules.json`:

| Setting | Default | What it does |
|---|---|---|
| `combat.fullCoverRange` | 20 | From this range out, cover gives its full worth |
| `combat.pointBlankCoverRange` | 3 | At this range or closer, cover keeps only `pointBlankCoverWorth` |
| `combat.pointBlankCoverWorth` | 0.3 | Share of the worth kept at point blank (1 turns the rule off) |
| `combat.foxholeCloseKeep` | 0.25 | How much of the lost worth a foxhole keeps (1 = foxholes never fade) |
| `ai.pointBlankRange` | 8 | An enemy this close is shot first |

## How to test
`dotnet test sim/GroundWar.Sim.Tests --filter CloseQuarters`. The tests check a low wall at full worth far off,
less in between and 30% at point blank; that blasts still get the wall's full worth; that a high wall still hides a
man completely; and that a rifleman with a machine gunner firing at him from 120 m switches to an enemy who appears
6 m away.

In the game, watch the farmhouse or squad attack: men in an assault that reaches a wall now finish it instead of
trading shots across it. Click a casualty's log line: "cover 21%" at close range where it used to say 70%.

## Effect on the realism suite
50 battles of each scenario, before and after (see [The realism report](realism-report.md)). The change is small,
as expected: most fighting is at 75 to 200 m, where nothing changes.

| Measure (target) | Before | After |
|---|---|---|
| Measures inside their target (of 60) | 49 | 50 |
| Squad attack: squads shot down to half strength (0-15%) | 15%\* (just over) | 15% |
| Farmhouse: beaten side, men hit (10-40%) | 39% | 37% |
| Farmhouse: winning side, men hit (3-25%) | 19% | 19% |
| Farmhouse: Blue (attacker) wins | 32 | 29 |
| Squad attack: Blue (attacker) wins | 13 | 13 |
| Meeting: Blue / Red | 24 / 22 | 24 / 22 |
| 1,000-a-side stress test, speed | 9x real time | 10x real time |

Win rates moved within the usual run-to-run noise.
