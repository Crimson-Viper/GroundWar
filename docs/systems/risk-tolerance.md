# Risk tolerance: when staying alive beats orders

## What it is
Every soldier has a **risk tolerance**: how much danger he will take before self-preservation takes over from his
orders. Every tick the game also works out the **danger** he is in right now. While danger stays under his
tolerance he does what his squad leader wants. When danger goes past it, he stops following orders and does
whatever keeps him alive in the spot he is in: goes to ground in the cover he has, crawls to better cover close by,
falls back to cover behind him (giving up ground), or freezes flat if there is nowhere to go. When the danger
drops again, his orders take over again.

This is the first item on the [Core AI spec](../design/core-ai-spec.md)'s gap list ("Self-preservation as baseline",
"Risk tolerance per soldier", "Reaction depends on situation"). It replaces the old stand-in, where a man's
**morale** number alone decided whether he was pinned, and survival only won over orders by score tuning.

Code: `sim/GroundWar.Sim/Combat/Battle.Morale.cs` (`ToleranceOf`, `DangerOf`, `Classify`) and
`sim/GroundWar.Sim/AI/SoldierBrain.cs` (`InSurvivalMode`, `Survive`, `FindFallBackCover`, `LeaderNearby`).
Tuning: `data/rules.json` → `risk`, and `soldier` → `bravery...`.

## Why
The spec's baseline (agreed with Jimmy): each soldier thinks for himself, and his default drive is to stay alive.
Orders, his squad and the objective pull on him, but survival beats orders when danger is high. Its worked example:
ordered to advance, under heavy fire, the only cover behind him, he falls back to it.

The old code could not do that. A man was "pinned" when suppression passed a fixed line, whatever cover he was in
and whichever way the fire came from, and all a pinned man could do was stop. Nothing let him give up ground on his
own. Now the decision is one comparison anyone can read in the soldier panel ("danger 64 > nerve 56"), and the
reaction comes from his situation.

## How it works

### Three numbers on every man
| Number | What it is | Where it comes from |
|---|---|---|
| **Bravery** | Built in. The most nerve he can have | Drawn once when he is created, on a bell curve (below) |
| **Nerve** | How he is holding up | Starts at his bravery. Knocked down by what happens around him, recovers in safety (the old "morale", renamed; see [Morale and suppression](morale-and-suppression.md)) |
| **Tolerance** | How much danger he will take right now | Nerve, plus a leader nearby, less his squad's losses and running out of ammunition. Worked out every tick |

And one for the moment: **danger**, on the same scale as tolerance.

### How brave men are (spec open question 4)
Bravery is drawn from a bell curve around **72** with a spread of **9**, kept between 40 and 95 (`braveryMean`,
`braverySpread`, `braveryMin`, `braveryMax`). Most men sit between 63 and 81. About one man in twenty is clearly
brave (over 90) and about one in twenty clearly shaky (under 54). Sergeants get +10 (`leaderBraveryBonus`).

This was the spec's open question 4; Jimmy agreed on 2 December 2026 that most men should be average, which is this
curve. Veterans (one man in ten) get +8 on top, up to the ceiling of 95. Widen `braverySpread` for more differences between men, or narrow it for a more uniform army.

### Tolerance
`tolerance = nerve + leader nearby − squad losses − out of ammunition`

| Part | Amount | Rule |
|---|---|---|
| Nerve | 0 up to his bravery | See [Morale and suppression](morale-and-suppression.md): friends hit nearby, his sergeant hit, near misses, being alone, an enemy tank all lower it; quiet, cover and a sergeant nearby restore it |
| A leader nearby | +8 | `risk.leaderNearby`, while his own sergeant or an officer of his side is within 30 m (`risk.leaderRadius`), or a veteran within 20 m (`risk.veteranRadius`); see [Leaders and veterans](leaders-and-veterans.md) |
| His squad's losses | −30 × share of the squad gone | `risk.squadLosses`. A squad of ten with 3 men killed, wounded or broken: −9 for every man left |
| Out of ammunition | −15 | `risk.noAmmo` |

"A leader nearby" was the spec's open question 5. Jimmy answered on 2 December 2026: sergeants, officers and
veterans all count. About one man in ten is a veteran; see [Leaders and veterans](leaders-and-veterans.md).

His own wounds are in the spec's list too, but in the prototype a wounded man is out of the fight (spec Default:
"a wounded man stops fighting"), so there is no wounded man still fighting whose tolerance could drop. If lightly
wounded men who fight on are added later, they get a tolerance penalty here.

### Danger
`danger = fire + enemy close + alone + tank`

| Part | Amount | Rule |
|---|---|---|
| **Fire** | suppression × 1.3, less up to half of that for cover facing the fire, × 1.3 if the fire comes from the flank or behind, × 2 for 4 s if the shooter was someone his squad didn't know about, × 0.75 if he is hidden in woods or standing crops | `risk.fireWeight`, `risk.coverEase`, `risk.flankFactor`, `risk.surpriseFactor` and `risk.surpriseTime`, `risk.concealedFactor`. Suppression (0 to 100) is the near misses around him (see [Spotting and shooting](spotting-and-shooting.md)). "Cover facing the fire" is how well the spot he stands on protects him from the enemies he knows of, so a wall that faces the wrong way does nothing. "Flank" is more than 70° (`risk.flankAngle`) off his squad's front, the direction the enemy first showed himself |
| **Enemy close** | up to +25 | `risk.closeDanger` when a known enemy is right on top of him, falling to 0 at 60 m (`risk.closeRange`); halved in good cover |
| **Alone** | +8 | `risk.aloneDanger`, no friend within 15 m (`morale.aloneRadius`) |
| **Enemy tank** | +25 | `risk.tankDanger`, an enemy tank in sight within 100 m and nothing in his hands that can hurt it; halved in good cover, halved again with one of our tanks within 40 m (`risk.friendlyTankRadius`, `friendlyTankEase`; [Tanks and infantry](vehicle-support.md)) |

Surprise and concealment are the spec's Defaults under "Risk tolerance" (added 29 November 2026): fire from a
shooter nobody knew about breaks men, a long expected firefight wears them down slowly, and a man who believes he
can't be seen holds on longer. Smoke does not count as concealment yet. The spec's third refinement, "recovery
only after a quiet spell", was already how nerve works: it only recovers while suppression is under 10.

Flanking fire is now judged **per man**, from the direction each man is being shot at from. (The squad-level
"flanked" check in [squad cohesion](morale-and-suppression.md#flanked) still runs on top.)

### From danger to state
| State | When |
|---|---|
| **Steady** | Danger under 0.6 × tolerance (`risk.shakenRatio`) |
| **Shaken** | Danger over 0.6 × tolerance, or nerve under 50. Shoots a little worse, moves a little slower |
| **Pinned** (survival mode) | Danger over his tolerance. He stays pinned until danger falls under 0.8 × tolerance (`risk.resumeRatio`), so he doesn't flick in and out. Also pinned, however brave: suppression of 80 or more (`morale.suppressionNoFire`), fire so heavy nobody can lift his head |
| **Broken** | Nerve under 18. Runs for the rally point (unchanged, see [Morale and suppression](morale-and-suppression.md)) |

A man in an **assault** is committed: he keeps going until danger is 1.4 × his tolerance (`risk.assaultRatio`).

### What he does in survival mode (spec open question 1)
He looks at where he is and picks one, in this order:

1. **Good cover here** (his spot protects at least 50% against the fire, `risk.goodCover`): he **goes to ground**
   where he is. If it isn't too hot he still shoots back from there; past 1.4 × his tolerance
   (`risk.headsDownRatio`), or at suppression 80 and up, he keeps his head down and doesn't shoot.
2. **Better cover within 8 m** (`risk.crawlRadius`): he **crawls** to it.
3. **Better cover within 40 m that is no nearer the enemy** (`risk.fallBackRadius`): he **runs back** to it, even
   though it gives up ground. This is the spec's worked example.
4. **Nowhere to go, and danger at least 1.6 times his tolerance**: he **runs to the rear**, to cover up to 100 m
   back or 60 m straight back, without breaking ([Surrender and running to the rear](surrender.md)).
5. **Nowhere to go**: he **freezes** flat in the open (and shoots back from there if it isn't too hot).

Before any of these, a man who is **cornered** (an enemy within 30 m who can see him, and no way out) may
**surrender** ([Surrender and running to the rear](surrender.md)). Both were added on 2 December 2026, when Jimmy
answered the spec's open question 1: all five reactions exist.

The thought line says which one he chose, for example "Too hot: falling back to low wall 14 m behind him" or
"Going to ground in good cover (danger 64 > nerve 56)".

### How it ties in with the squad
Nothing in the squad leader changed. The squad still counts its pinned men (a rifle team with half its men pinned
for 20 s gives up a flank) and squad cohesion still drains while men are pinned under fire. What changed is
*who* is pinned: a man in good cover facing the fire now usually keeps fighting, and a man in the open, or shot at
from the side, is pinned much sooner.

### Random numbers
Bravery is drawn with `Rng.Bell()`, which uses exactly one random number (the old code drew morale with one too).
That keeps every later random draw in a battle the same as before, so a seed sets up the same battle it did.

## What it did to the battles
100 battles of each scenario in the realism suite (`--realism-suite --battles 100`), before (main after the
spec PR) and after this change. A `*` marks a value outside its target.

| Measure | Target | Farmhouse | Squad attack | Meeting | Drill: MG | Drill: flanked | Drill: ambush |
|---|---|---|---|---|---|---|---|
| Men out of the fight who ran rather than were hit | 30–75% | 41% → 41% | 32% → 37% | 54% → 54% | 47% → 42% | 66% → 66% | 47% → 48% |
| Beaten side: men hit by the end | 10–40% | 40%* → 38% | 42%* → 41%* | 38% → 39% | 46%* → 48%* | 29% → 30% | 46%* → 45%* |
| Winning side: men hit by the end | 3–25% | 22% → 21% | 24% → 21% | 15% → 14% | 7% → 7% | 3% → 3% | 11% → 9% |
| A squad breaks after losing | 15–45% | 36% → 36% | 39% → 39% | 38% → 39% | 46%* → 50%* | 29% → 30% | 46%* → 46%* |
| Squads shot down to half strength or less | 0–15% | 21%* → 16%* | 31%* → 27%* | 6% → 5% | 59%* → 65%* | 0% → 0% | 39%* → 41%* |
| Time under fire spent pinned down | 30–70% | 39% → 36% | 36% → 32% | 28%* → 26%* | 44% → 29%* | 35% → 33% | 31% → 31% |
| Moving men bunched up | 0–15% | 31%* → 30%* | 37%* → 35%* | 30%* → 27%* | 19%* → 13% | 31%* → 32%* | 22%* → 22%* |
| Typical range of rifle and MG fire | 50–300 m | 175 → 195 m | 135 → 145 m | 165 → 175 m | 145 → 145 m | 95 → 95 m | 65 → 65 m |
| Rounds fired per man hit | 150–2,000 | 91* → 93* | 85* → 92* | 107* → 95* | 76* → 55* | 41* → 39* | 28* → 27* |
| Men hit who are killed outright | 20–35% | 26% → 29% | 25% → 30% | 27% → 31% | 29% → 28% | 25% → 30% | 28% → 26% |
| **In range** | | **6 → 7** | **6 → 6** | **7 → 7** | **5 → 5** | **8 → 8** | **5 → 5** |
| Broken men who rally | | 31% → 29% | 5% → 3% | 33% → 31% | 2% → 33% | 0% → 0% | 9% → 13% |
| Hit by machine guns | | 26% → 24% | 28% → 24% | 1% → 0% | 11% → 23% | 30% → 34% | 22% → 21% |

**Overall: 37 of 60 before, 38 of 60 after.**

Winners (Blue / Red / draw), before → after: Farmhouse 55/42/3 → 47/49/4, Squad attack 40/59/1 → 42/56/2, Meeting
52/48/0 → 49/51/0, MG drill 97/3/0 → 93/5/2, Flanked drill 100/0/0 → 100/0/0, Ambush drill 21/79/0 → 16/84/0.

What it says, in plain words:
- **The score holds and the behaviour is now the spec's.** This step was about *how* a man decides to save his own
  skin, not about moving numbers, and nothing got worse overall. The Farmhouse winner's losses and the squads
  shot to half came down a little, because men under heavy fire in the open now fall back to cover instead of
  standing and trading shots.
- **The MG drill moved most.** The machine gun now does 23% of the hits (was 11%), and a squad caught in the open
  rallies a third of the time (was 2%), because men fall back to cover rather than breaking on the spot. The gun
  still loses: that is step 4 (machine-gun weight and lethality).
- **Pinned time fell in the MG drill** (44% → 29%): men in good cover facing the fire now usually keep shooting
  instead of lying flat, which is the spec's intent but means a little less time counted as "pinned".
- **Unchanged and still out of range:** bunching and rounds per hit. Those belong to the next steps (squad drill
  and spacing, machine guns, holding fire).
- **Speed:** the stress test (1,000 a side) runs at about 11 times real time, was 13. The extra cost is the survival
  check in each man's think.

## Tuning
All in `data/rules.json`. Change a number, save, press R in the game.

| You want | Change |
|---|---|
| Men pinned more easily by fire | Raise `risk.fireWeight` |
| Cover to matter more | Raise `risk.coverEase` (1.0 = perfect cover facing the fire takes away all fire danger) |
| Flanking fire to be more frightening | Raise `risk.flankFactor` |
| Men to get back up sooner after the fire slackens | Raise `risk.resumeRatio` towards 1.0 |
| Sergeants to matter more | Raise `risk.leaderNearby` or `risk.leaderRadius` |
| Losses to sap the survivors faster | Raise `risk.squadLosses` |
| More difference between brave and timid men | Raise `soldier.braverySpread` |
| Men to give up ground less readily | Lower `risk.fallBackRadius` |

## Seeing it in the game
Click a soldier. The right panel shows **Danger** against **Tolerance**, his nerve and bravery, and his state.
**T** shows every man's thought above his head, which says when he is falling back, crawling or going to ground.

## Tests
`sim/GroundWar.Sim.Tests/RiskToleranceTests.cs`:
- bravery varies on a bell curve with a few clearly brave and clearly shaky men;
- tolerance rises with a leader near and falls with squad losses and no ammunition, by the amounts in the rules;
- the squad's loss share counts the men who can't fight;
- cover facing the fire lowers danger, flanking fire and a close or lone position raise it;
- a man past his tolerance stops advancing and never moves towards the fire;
- when the fire stops he goes back to his orders;
- across ordinary battles men fall back to cover behind them, go to ground in good cover and crawl to cover close by.

## What it doesn't do yet
- Lightly wounded men who fight on don't exist, so his own wounds never lower his tolerance.
- How the battle is going around him only reaches him through nerve (friends hit, enemies seen to fall). He has no
  sense of the wider front yet; that comes with commander strength maps.
- Low ammunition (as opposed to none) doesn't make him cautious yet. That is in the next step (holding fire).
