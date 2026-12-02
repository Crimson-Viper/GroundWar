# Hearing and holding fire

## What it is
Two things from the [Core AI spec](../design/core-ai-spec.md)'s gap list, built together because both decide who
knows about whom and who gives himself away by shooting:

- **Hearing.** A squad hears gunfire and loud movement it can't see. That tells it roughly where the source is, never
  exactly, and never counts as seeing him.
- **Holding fire.** A squad doesn't always shoot. A hidden squad holding ground lies in wait until the enemy comes
  close, then opens up together (an ambush). A commander can put rules of engagement on a squad's order: fire at will,
  return fire only, or hold fire. A man down to his last rounds saves them for good shots.

Code: `sim/GroundWar.Sim/Combat/Battle.Hearing.cs` (all of it), hooks in `Battle.Combat.cs` (a shot is heard; low
ammo slows the rate of fire), `Battle.Perception.cs` (movement is heard when a man isn't seen) and
`AI/SoldierBrain.cs` (holding fire, saving rounds). Tuning: `data/rules.json` → `hearing` and `fireDiscipline`.

## Why
**Hearing.** The spec (agreed with Jimmy) says a soldier knows what he sees, what he hears and what his squad tells
him. Until now the only hearing was a muzzle flash giving away a shooter to the men he was shooting at. A squad 300 m
from a firefight knew nothing about it. That's wrong for a front, where most of what a man knows about the enemy
comes from the noise.

**Holding fire.** The spec says soldiers sometimes hold fire to stay hidden, and its Default says a concealed squad
with no attack order lies in wait. Without it every squad opened up at the first enemy it saw, at any range, which
gave away every hidden position and made ambushes impossible. Rules of engagement are a Default from the Halo Wars
study. Saving the last rounds is the spec's Default on ammunition.

## How hearing works

### Gunfire
Every time a man fires a burst, each enemy squad within earshot learns roughly where he is:

| Weapon | Heard up to | Rule |
|---|---|---|
| Rifle | 500 m | `hearing.rifleRange` |
| Machine gun | 800 m | `hearing.machineGunRange` |
| Bazooka, anti-tank rifle | 900 m | `hearing.heavyRange` |

- "Within earshot" is measured from the middle of the listening squad.
- A shooter is heard once per burst, at most every 2 s (`hearing.shotInterval`), not every round.
- **The guess is rough.** It is off by about 5 m plus 8% of the distance (`hearing.errorBase`,
  `hearing.errorPerMetre`). That's about 13 m at 100 m and 45 m at 500 m. This is the answer to the spec's open question 9
  ("rough direction or rough position?"): a rough position, which gets rougher with distance.
- It goes into the squad's picture of the enemy as a contact with confidence **0.3**
  (`hearing.confidence`). For comparison, a sighting is 1.0 and a muzzle flash 0.5.
- **It never replaces a sighting.** If the squad has seen that man in the last 3 s, hearing him adds nothing. A heard
  contact is also never good enough to show the enemy soldier on the player's screen (that needs a sighting).

Tank guns and mortars are not heard this way yet. They are loud enough to be heard everywhere, so they need their own rule.

### Movement
When a man looks around and fails to see an enemy, he may still hear him:

- a man **running** within 40 m (`hearing.runningRange`). Walking and crawling men are quiet;
- a **tank moving** within 300 m (`hearing.tankRange`).

The result is the same rough guess as for gunfire.

### What a heard contact does
It works like any other contact, only vaguer. Men take cover facing it, the squad leader counts it when he works out
where the enemy is, and squads 80 m apart share it. A squad that has heard firing is not surprised when it comes under
fire. That matters for the [squad cohesion](morale-and-suppression.md) surprise shock and for the per-man surprise in
[Risk tolerance](risk-tolerance.md).

## How holding fire works
Every tick each squad works out whether it is holding fire (`UpdateFireDiscipline`). While it is, none of its men
shoot. They don't fire at men they can see and don't put down covering fire. They keep their heads down, and their
thought says why ("Holding fire: hidden, waiting for them to come closer (140 m)").

### Rules of engagement
Set on a squad's order: `"fire": "HoldFire"` or `"ReturnFire"` on a group in a scenario. The default is `"FireAtWill"`.
In code it is `Group.FireRule`.

| Rule | The squad shoots when |
|---|---|
| **Fire at will** | Whenever it likes (and it may set an ambush, below) |
| **Return fire only** | It has been shot at in the last 10 s (`fireDiscipline.returnFireWindow`), or an enemy is within 30 m |
| **Hold fire** | Only when an enemy is within 30 m: self-defence (`fireDiscipline.selfDefenceRange`) |

No AI commander gives these orders yet; they come from the scenario for now. Whether the player can set them is
the spec's open question 13.

### The ambush (spec Default)
A squad with **fire at will** lies in wait on its own when all of these are true:

- it is **holding ground** (a Hold order, defending its position);
- it is **hidden**: at least half its men are in woods, at a hedgerow or in standing crops, low enough that they are
  hard to see (`fireDiscipline.concealedShare`, `fireDiscipline.concealmentAtMost`);
- it **hasn't been spotted**: the enemy hasn't seen any of its men in the last 10 s (`fireDiscipline.spottedWindow`).

While it waits, its men **lie flat and still**: nobody digs, nobody moves to better cover, so the enemy can't pick
them out from beyond 60 m (see [Spotting and shooting](spotting-and-shooting.md)).

It holds its fire until any of these happens, then the **whole squad opens up together**:

- an enemy one of its men can see is in the **killing ground**: within 50 m (`fireDiscipline.ambushPointBlank`), or
  within 100 m (`fireDiscipline.ambushOpenRange`) and no longer getting closer: past his closest point, or halted for
  5 s (`fireDiscipline.ambushStallTime`). So a squad marching past is let in as close as its path brings it;
- it is spotted;
- it is fired on;
- one of its men goes down.

The log says so ("Red 1st Squad: opens fire at 85 m"). Once sprung, the ambush stays sprung until there has been a
minute with no shooting and nobody has seen the squad (`fireDiscipline.resetQuietTime`). Then it can lie in wait again.

A squad in a farmhouse or behind a wall is protected but not hidden, so it fights normally. A company or battalion
HQ never lies in wait.

### Saving the last rounds (spec Default)
A man with less than 30% of his ammunition left (`fireDiscipline.lowAmmoShare`) is careful with it:

- no covering fire at places where the enemy was seen, only at men he can see;
- only shots with at least a 6% chance to hit (`fireDiscipline.lowAmmoMinHitChance`);
- he fires 1.5 times slower (`fireDiscipline.lowAmmoSlowdown`).

Out of ammunition entirely, his risk tolerance drops (see [Risk tolerance](risk-tolerance.md)).

Since 2 December 2026 (spec open question 3) he also starts letting long shots go below half his load, and the
furthest he fires shrinks to 80 m as he runs out; see [Saving ammunition](saving-ammunition.md).

## What it did to the battles
100 battles of each scenario in the realism suite, before (main after the risk tolerance PR) and after.
A `*` marks a value outside its target.

| Measure | Target | Farmhouse | Squad attack | Meeting | Drill: MG | Drill: flanked | Drill: ambush |
|---|---|---|---|---|---|---|---|
| Men out of the fight who ran rather than were hit | 30–75% | 41% → 39% | 37% → 39% | 54% → 54% | 42% → 43% | 66% → 66% | 48% → 48% |
| Beaten side: men hit by the end | 10–40% | 38% → 39% | 41%* → 38% | 39% → 39% | 48%* → 49%* | 30% → 30% | 45%* → 46%* |
| Winning side: men hit by the end | 3–25% | 21% → 22% | 21% → 23% | 14% → 15% | 7% → 7% | 3% → 2%* | 9% → 8% |
| A squad breaks after losing | 15–45% | 36% → 36% | 39% → 38% | 39% → 39% | 50%* → 50%* | 30% → 30% | 46%* → 47%* |
| Squads shot down to half strength or less | 0–15% | 16%* → 21%* | 27%* → 27%* | 5% → 3% | 65%* → 67%* | 0% → 0% | 41%* → 46%* |
| Time under fire spent pinned down | 30–70% | 36% → 36% | 32% → 32% | 26%* → 26%* | 29%* → 29%* | 33% → 33% | 31% → 28%* |
| Moving men bunched up | 0–15% | 30%* → 29%* | 35%* → 35%* | 27%* → 27%* | 13% → 13% | 32%* → 32%* | 22%* → 23%* |
| Typical range of rifle and MG fire | 50–300 m | 195 → 185 m | 145 → 135 m | 175 → 175 m | 145 → 145 m | 95 → 95 m | 65 → 65 m |
| Rounds fired per man hit | 150–2,000 | 93* → 90* | 92* → 107* | 95* → 94* | 55* → 62* | 39* → 39* | 27* → 26* |
| Men hit who are killed outright | 20–35% | 29% → 27% | 30% → 30% | 31% → 31% | 28% → 29% | 30% → 28% | 26% → 28% |
| **In range** | | **7 → 7** | **6 → 7** | **7 → 7** | **5 → 5** | **8 → 7** | **5 → 4** |

**Overall: 38 of 60 before, 37 of 60 after.**

Winners (Blue / Red / draw), before → after: Farmhouse 47/49/4 → 43/51/6, Squad attack 42/56/2 → 29/69/2, Meeting
49/51/0 → 50/50/0, MG drill 93/5/2 → 98/2/0, Flanked drill 100/0/0 → 100/0/0, Ambush drill 16/84/0 → 10/90/0.

What it says, in plain words:
- **Hidden defenders are now dangerous.** In the squad attack the defenders' machine gun is hidden, and it now waits
  until the attackers are close. The attack gets in 29 times in 100 (was 42), and the attacker's beaten-side losses
  come into range. That is the point of an ambush.
- **The ambush drill got harsher, not more realistic.** The ambushers now open up together at close range, so the
  ambushed squad is hit harder in the first seconds (squads shot to half 41% → 46%). What should happen next is that
  it gets out of the killing ground; it still stays and trades fire. That is squad battle drill, the next step.
- **The one-point drop is two measures right on their edges.** The flanked drill's winner losses fell to 2% (target 3–25%).
  The ambush drill's pinned time fell to 28% (target 30–70%). Neither is a change in how those fights go.
- **Unchanged:** bunching and rounds per hit. Those belong to the next steps.
- **Speed:** the stress test (1,000 a side) runs at about 12 times real time (was 11).

## Tuning
| You want | Change |
|---|---|
| Squads to hear fights from further away | Raise `hearing.rifleRange`, `hearing.machineGunRange` |
| Heard positions to be more or less precise | `hearing.errorPerMetre` (0.08 = 8% of the distance) |
| Ambushes to be sprung closer in | Lower `fireDiscipline.ambushOpenRange` or `fireDiscipline.ambushPointBlank` |
| Hidden men to be seen from further off | Raise `perception.stillHiddenRange` |
| Fewer squads to count as hidden | Lower `fireDiscipline.concealmentAtMost` or raise `fireDiscipline.concealedShare` |
| Men to start saving rounds sooner | Raise `fireDiscipline.lowAmmoShare` |

## Tests
`sim/GroundWar.Sim.Tests/HearingTests.cs`:
- a shot is heard as a rough, low-confidence position, near the truth;
- hearing never replaces a sighting;
- a shooter is heard once per burst;
- running men are heard close by, walking men are not, and not beyond range;
- in the ambush drill the hidden squad lies in wait, then opens up together once the enemy is close, and the log says so;
- a squad that isn't hidden never lies in wait;
- "hold fire" squads don't shoot unless the enemy is on top of them;
- "return fire" squads shoot only once fired on;
- a man with almost no rounds left counts as low on ammunition.

## What it doesn't do yet
- Tank guns, mortars and artillery are not heard yet (they need a battlefield-wide rule).
- No AI commander sets rules of engagement yet. They come from the scenario.
- An ambush opens fire when the enemy is closest, not on a killing ground its leader picked beforehand, and it has
  no cut-off party or signal to fire.
- Hearing makes contacts, not a sense of "the fight is over there". A squad can't yet decide to go and help.
