# Surrender and running to the rear

## What it is
Two more things a man can do when danger goes past his [risk tolerance](risk-tolerance.md), added 2 December 2026
when Jimmy answered the Core AI Spec's open question 1 ("all"): every reaction exists, surrender included.

| Reaction | When | Built |
|---|---|---|
| Go to ground | His spot already protects him well against the fire | Before |
| Crawl to cover | Better cover within 8 m | Before |
| Fall back to cover | Better cover within 40 m that is no nearer the enemy | Before |
| **Run to the rear** | No cover in reach, danger at least 1.6 times his tolerance, and the fire on him not heavy | **New** |
| Freeze | No cover in reach and the danger not that overwhelming | Before |
| **Surrender** | Cornered: an enemy within 30 m who can see him, and no way out | **New** |

A broken man (nerve gone, running for the rally point) can also surrender: if an enemy who can see him gets within
25 m, he gives himself up.

## Surrender

### When a man gives up
All of these at once:
1. He is **past his tolerance** (pinned) or **broken**. A steady or shaken man never surrenders, and nor does a man
   still committed to an assault.
2. An enemy is **close**: within 30 m (`surrender.range`; 25 m for a broken man, `surrender.brokenRange`), fit to
   fight, and **can see him** (the enemy has him among the men he sees). An enemy who hasn't spotted him can't take
   him; he can still hope to slip away. Tanks count as captors; trucks don't.
3. He has **no way out**, any one of: he is **out of ammunition**; **no man of his squad fit to fight is within 20 m**
   (`surrender.matesRadius`); or there is **no cover he could reach** (none good enough where he is, none to crawl
   to, none to fall back to).

Then each time he thinks there is a 35% chance (`surrender.chancePerThink`) he gives up, so a cornered group doesn't
all throw their hands up on the same tick.

### Men who give up with him
When one man surrenders, men of his side within 15 m (`surrender.groupRadius`) who are themselves pinned or broken,
with an enemy within 30 m watching them, give up with him. Steady men nearby fight on.

### What happens to a man who surrendered
- His status becomes **Surrendered**. He drops out of the battle like a man killed: he never fires, moves, sees or
  is seen again, and no one shoots at him (he is not active, so nobody can target him and blasts pass over him).
- He **counts as lost to his side**: in his squad's losses, in its cohesion ceiling, in the after-action report
  (a new "surrendered" count), and in the HUD's "fled" number.
- He stays where he gave up, standing and facing his captor. In the game he is drawn pale off-white.
- The battle log has a key line: "B12 surrenders to R4 at 14 m (out of ammunition)".

Prisoners aren't marched off or guarded yet; they simply stop.

## Running to the rear
A man far past his tolerance (danger at least 1.6 times his tolerance, `surrender.runToRearRatio`) with no cover to
go to ground in, crawl to or fall back to within 40 m gets up and runs back towards his own side, **unless the fire on
him is heavy** (suppression 55 or more, `morale.suppressionPinned`): getting up under heavy fire gets a man shot, so
then he stays down and freezes. He runs when his danger comes from other things: the enemy close, being alone, an
enemy tank, fire from the flank. He runs:

- to the best cover up to 100 m back that is no nearer the enemy (`surrender.runToRearRadius`), or, with none,
- 60 m straight back (`surrender.runToRearDistance`).

He is **not broken**: his nerve is untouched, and when he gets there he thinks again. If the danger has dropped, his
orders take over and he works his way back (the goal tiers in the spec). A man who has just thrown himself flat for an
incoming shell doesn't get up to run until it lands.

Before this, a man with no cover in reach always froze flat in the open, however bad it was, and only a man whose
nerve broke ran. Now a man under fire he can't stand, with nowhere to hide, gives up ground instead.

## Why
The spec's baseline is self-preservation. Freezing in the open under heavy fire, or fighting to the death when the
enemy is ten metres away and the rifle is empty, are not what men try to stay alive by. Surrender also makes close
assaults end the way they did: a position overrun yields prisoners, not a last man shot at point-blank range.

## Code
- `sim/GroundWar.Sim/Combat/Battle.Surrender.cs`: `CaptorOf` (an enemy close enough who can see him),
  `SquadGoneAround`, `Surrender` (him, then the men giving up with him), `Surrenders` (count for the battle).
- `sim/GroundWar.Sim/AI/SoldierBrain.cs`: `TrySurrender` at the start of `Survive`; `RunToRear` between falling
  back and freezing; the broken man's check at the start of `Flee`.
- `SoldierStatus.Surrendered` in `Units/Soldier.cs`; counted in `AfterActionReport.cs`, `RealismReport.cs`
  (as "ran rather than hit", plus an information row "Men who surrendered"), `Battle.Cohesion.cs`, and in the game's
  `Hud.cs` and `SoldierCrowd.cs`.

## Tuning
`data/rules.json` → `surrender`:

| You want | Change |
|---|---|
| No surrender at all (and no running to the rear) | `enabled: false` |
| Men to give up only with the enemy right on top of them | Lower `range` and `brokenRange` |
| Men to hold out longer once cornered | Lower `chancePerThink` |
| More men to give up together | Raise `groupRadius` |
| Men to run for the rear sooner | Lower `runToRearRatio` |

## What it did to the battles
Realism suite, 50 battles of each scenario, before (with saving ammunition) and after (`--realism-suite --battles 50`):
**50 of 60 measures in range before, 49 of 60 after.** The one that crossed its line is Squad attack "squads shot down
to half strength or less", 13% to 16% (target 0 to 15%), within the noise of 50 battles. Farmhouse squads shot to
half fell from 13% to 6%: men cornered in the farmyard now give up instead of being shot one by one.

| Scenario | Men who surrendered | Men out of the fight who ran rather than were hit |
|---|---|---|
| Farmhouse | 7% | 41% → 51% |
| Squad attack | 2% | 45% → 46% |
| Meeting, drills | 0% | about the same |

Surrender happens where it should: in close assaults on a position (Farmhouse, Squad attack), not in open firefights
at 100 m and more (Meeting) or the short drills.

A first version let men run to the rear under any fire. In the ambush drill that got men shot getting up (men who ran
rather than were hit fell from 42% to 27%, out of range). Men now stay down when the fire on them is heavy, and the
ambush drill is back at 37%.

## Tests
`sim/GroundWar.Sim.Tests/SurrenderTests.cs`:
- a pinned man out of ammunition with an enemy 15 m away who sees him surrenders, and is no longer active;
- not when the enemy is 80 m off, or hasn't seen him, or surrender is turned off;
- a broken man the enemy catches gives himself up;
- a pinned man next to him gives up with him, a steady one doesn't;
- far past his tolerance with no cover, he runs for the rear and stays active;
- in ordinary Farmhouse battles some men surrender, and a man who surrendered is never hit afterwards.

## What it doesn't do yet
- Prisoners aren't escorted to the rear or guarded, and can't be freed by a counterattack.
- Whole squads don't surrender on an order from their sergeant; it is always man by man.
- Tank crews inside their tank don't surrender (they bail out under the [crew nerve](crew-nerve.md) rules first).
