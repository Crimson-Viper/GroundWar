# Squad drill: keeping spacing

## What it is
The first part of squad battle drill (step 4 of the core AI rework, now part of the
[Core AI spec](../design/core-ai-spec.md) build): **men keep their spacing.** A WW2 squad moved and fought spread
out, several metres between men, because a clump is one burst of machine-gun fire or one grenade from being half
the squad. Ours walked in clumps: about a third of moving men had a squad mate within 2 m.

Three habits:
- **Places in the open are 5 m apart.** When a team is sent to open ground, its men line up across the way they are
  going, 5 m apart (`squad.manSpacing`), measured from the team's middle so every man is given a different place.
- **Don't take the spot next to a squad mate.** When a man picks cover, a spot within 5 m of where a squad mate is
  or is heading scores lower: by up to 0.5 when moving with his team, by up to 0.3 when diving for cover (staying
  alive still comes first). Along a wall the cover spots are 2 m apart, so men there may still end up 2 m apart.
- **Keep your interval.** A moving man with a squad mate less than 3 m ahead of him (`squad.keepInterval`, within
  60 degrees of the way he is going) slows to 40% of his speed (`squad.intervalSlowdown`) until the gap opens. Men
  strung along the same path spread out along it instead of walking on each other's heels. A man running away
  doesn't wait.

Code: `SoldierBrain.PickTaskSpot` and `SoldierBrain.Crowding` (`sim/GroundWar.Sim/AI/SoldierBrain.cs`),
`FindCover` in the same file, `Battle.MateRightAhead` (`Combat/Battle.Movement.cs`), and `SquadBrain.TeamArrived`
(a team counts as arrived with its outer men a few spacings beyond its radius). Tuning: `data/rules.json` → `squad`.

## Why
The spec says each soldier weighs his teammates' positions in what he does. The realism report's "moving men
bunched up" measure was outside its target (0–15%) in five of six scenarios, at 23–36%, and had not moved through
any change so far. Bunching also made fire too deadly against clumps and the fights less like the real thing.

## What it did to the battles
100 battles of each scenario in the realism suite, before (main after the squad routes PR) and after.
A `*` marks a value outside its target.

| Measure | Target | Farmhouse | Squad attack | Meeting | Drill: MG | Drill: flanked | Drill: ambush |
|---|---|---|---|---|---|---|---|
| Men out of the fight who ran rather than were hit | 30–75% | 40% → 39% | 38% → 38% | 54% → 55% | 43% → 42% | 67% → 65% | 48% → 49% |
| Beaten side: men hit by the end | 10–40% | 40%* → 42%* | 39% → 36% | 39% → 39% | 49%* → 50%* | 30% → 30% | 46%* → 45%* |
| Winning side: men hit by the end | 3–25% | 21% → 20% | 23% → 26%* | 15% → 14% | 7% → 8% | 2%* → 4% | 8% → 9% |
| A squad breaks after losing | 15–45% | 36% → 35% | 40% → 40% | 39% → 39% | 50%* → 50%* | 30% → 30% | 47%* → 46%* |
| Squads shot down to half strength or less | 0–15% | 18%* → 17%* | 28%* → 25%* | 3% → 6% | 67%* → 67%* | 0% → 0% | 46%* → 39%* |
| Time under fire spent pinned down | 30–70% | 35% → 35% | 31% → 31% | 26%* → 27%* | 29%* → 32% | 32% → 29%* | 28%* → 33% |
| **Moving men bunched up** | 0–15% | **29%* → 10%** | **36%* → 19%*** | **27%* → 7%** | **13% → 7%** | **32%* → 22%*** | **23%* → 5%** |
| Typical range of rifle and MG fire | 50–300 m | 195 → 195 m | 135 → 135 m | 175 → 175 m | 145 → 155 m | 95 → 95 m | 65 → 65 m |
| Rounds fired per man hit | 150–2,000 | 90* → 98* | 96* → 98* | 94* → 95* | 59* → 58* | 40* → 35* | 26* → 29* |
| Men hit who are killed outright | 20–35% | 28% → 27% | 31% → 28% | 31% → 28% | 28% → 31% | 24% → 22% | 28% → 29% |
| **In range** | | **6 → 7** | **7 → 6** | **7 → 8** | **5 → 6** | **7 → 7** | **4 → 6** |

**Overall: 36 of 60 before, 40 of 60 after.**

Winners (Blue / Red / draw), before → after: Farmhouse 50/45/5 → 53/41/6, Squad attack 32/66/2 → 23/76/1, Meeting
50/50/0 → 52/48/0, MG drill 98/2/0 → 99/0/1, Flanked drill 100/0/0 → 100/0/0, Ambush drill 10/90/0 → 8/92/0.

What it says, in plain words:
- **Bunching is fixed in four scenarios out of six**, and down by a third or more in the other two. The squad attack
  (19%) and the flanked drill (22%) still miss: both end in a rush onto a position, where men converge on the
  same spot by design, and the flanked drill's squad is caught moving in the open.
- **Spread-out squads lose men more slowly.** Squads shot down to half strength fell in three scenarios, most in the
  ambush drill (46% → 39%), though it rose in the meeting engagement (3% → 6%, still in range), and the MG and ambush drills' time spent pinned came into range.
- **The squad attack got harder for the attacker** (23 wins in 100, was 32). Spread out and keeping their interval,
  the attacking squad takes a little longer to cross the open, and the winners' losses (usually the defenders, who
  win most of these) went just past 25%. The attack itself (closing in, the assault) is the next part of squad drill.
- **Speed:** the stress test (1,000 a side) runs at about 12 times real time.

## Tuning
| You want | Change |
|---|---|
| Wider or tighter spacing | `squad.manSpacing` |
| Men to bunch less while walking | Raise `squad.keepInterval` or lower `squad.intervalSlowdown` |

## Tests
`sim/GroundWar.Sim.Tests/SquadDrillTests.cs`:
- a man on the heels of a squad mate on the same path lets the gap open;
- men moving with their team don't head for the same spot.

## What it doesn't do yet
The rest of squad drill comes next: machine-gun weight, close assault (grenades, SMGs), and breaking out of an
ambush's killing ground.
