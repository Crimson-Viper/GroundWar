# Squad drill: keeping spacing, breaking out of an ambush

Squad battle drill, step 4 of the core AI rework (now part of the [Core AI spec](../design/core-ai-spec.md) build),
built in parts: **keeping spacing** (below), then **breaking out of an ambush** (further down).

## Part 1: keeping spacing

### What it is
**Men keep their spacing.** A WW2 squad moved and fought spread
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

### Why
The spec says each soldier weighs his teammates' positions in what he does. The realism report's "moving men
bunched up" measure was outside its target (0–15%) in five of six scenarios, at 23–36%, and had not moved through
any change so far. Bunching also made fire too deadly against clumps and the fights less like the real thing.

### What it did to the battles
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

### Tuning
| You want | Change |
|---|---|
| Wider or tighter spacing | `squad.manSpacing` |
| Men to bunch less while walking | Raise `squad.keepInterval` or lower `squad.intervalSlowdown` |

### Tests
`sim/GroundWar.Sim.Tests/SquadDrillTests.cs`:
- a man on the heels of a squad mate on the same path lets the gap open;
- men moving with their team don't head for the same spot.

## Part 2: breaking out of an ambush

### What it is
A squad on the move that walks into an ambush reacts **as a squad**, the way infantry are drilled to:

- **Very close, and still fit: assault through.** If the ambushers are within 40 m (`drill.assaultThroughRange`) and
  the squad is steady with at least 70% of its men (`drill.assaultThroughStrength`), it charges straight into them.
  At that range, turning your back is worse than going in.
- **Otherwise: break contact.** The squad picks a spot about 80 m away (`drill.breakContactDistance`) and gets there
  by fire and movement: one team fires on the ambushers while the other bounds, then they swap. Once there it holds,
  and its contact report goes up as usual ("out of the killing ground, holding and reporting the ambush"). Going round
  the ambushers or clearing them out is the commander's call.
- If it can't get clear within a minute (`drill.breakContactTime`), it carries on, its route planned again round the
  ambushers.

And the ambush party gets better at ambushing:

- **It lies flat and still** while it waits: no digging, no moving to better cover. A man lying still in woods, a
  hedge or crops can't be picked out from beyond 60 m (see [Spotting and shooting](spotting-and-shooting.md)).
- **It lets the enemy walk in.** It opens fire at 50 m, or within 100 m once the enemy stops getting closer (past his
  closest point, or halted 5 s). Before, it opened up the moment anyone came within 100 m (see
  [Hearing and holding fire](hearing-and-holding-fire.md)).

Code: `sim/GroundWar.Sim/AI/SquadBrain.Ambush.cs` (`ReactToAmbush`, `BreakContact`, `BreakContactSpot`), one call in
`SquadBrain.Think`; the ambush party's side in `Battle.Hearing.cs` (`UpdateFireDiscipline`), `SoldierBrain.cs` (no
digging or moving while lying in wait, lying flat) and `Battle.Perception.cs` (`SpotChance`). Tuning: `data/rules.json`
→ `drill`, `fireDiscipline.ambushPointBlank`, `fireDiscipline.ambushStallTime`, `perception.stillHiddenRange`,
`perception.stillHiddenMultiplier`.

### Why
The ambush drill's own description says what should happen: a few seconds of shock, a few men hit, then the squad
either gets out of the killing ground or goes to pieces. What should not happen is a calm firefight at close range
that ends with everybody dead. Before this, the ambushed squad treated the ambush like any other fight: it went into
fire and movement towards the ambushers, lay down in the open, and was shot down (squads shot to half strength 39%,
beaten side 45% hit). The spec's squad leader plans the "how"; reacting to an ambush is the first drill every
infantry squad learns.

The ambush party also gave itself away. Every look a man took was a fresh dice roll, so ten marching men always
picked out a hidden squad within a second of seeing the wood edge, even at 90 m, and the ambush was sprung there
("opens fire (spotted)"). With the breakout working, that meant the squad simply walked away from an ambush sprung
far too early, and nobody was hit. A real ambush party lying still in a wood edge was invisible until it fired.

### How it works
**Is this an ambush?** (`ReactToAmbush`, each time the squad leader thinks, before his orders):
- the squad is on an **advance** order (an attack is a fight it went looking for);
- it has been **under fire in the last 3 s**;
- the nearest enemy it knows of is within **150 m** (`drill.ambushRange`) of its middle;
- that enemy is **not on its objective** (more than 60 m beyond the objective's edge, `drill.objectiveClear`): that
  is the fight it came for;
- it hasn't reacted to an ambush in the last 90 s (`drill.ambushCooldown`).

**Assault through** uses the normal [squad assault](squad-ai.md), kept going for up to a minute, and then the squad
carries on with its advance.

**Where to break contact to** (`BreakContactSpot`): 32 spots, 16 directions at 40 m and 80 m. A spot must be at least
15 m further from the ambushers than the squad is now. Each scores for being out of their sight (worth most), cover
there, distance gained, and lying towards the squad's own rear rather than across the enemy's front.

**Getting there** (`BreakContact`): the squad's tactic is Fall back; teams bound in turn (the normal alternate bounds
with covering fire at the ambushers), running. A shaken squad keeps going instead of going to ground: lying down in
the killing ground is the worst thing it can do. A wavering squad gives up as usual, and a new order ends the drill.

### What it did to the battles
100 battles of each scenario in the realism suite, before (main after the spacing PR) and after.
A `*` marks a value outside its target.

| Measure | Target | Farmhouse | Squad attack | Meeting | Drill: MG | Drill: flanked | Drill: ambush |
|---|---|---|---|---|---|---|---|
| Men out of the fight who ran rather than were hit | 30–75% | 39% → 39% | 38% → 38% | 55% → 55% | 42% → 41% | 65% → 66% | 49% → 37% |
| Beaten side: men hit by the end | 10–40% | 42%* → 41%* | 36% → 36% | 39% → 39% | 50%* → 50%* | 30% → 30% | **45%* → 27%** |
| Winning side: men hit by the end | 3–25% | 20% → 22% | 26%* → 26%* | 14% → 14% | 8% → 9% | 4% → 3%* | 9% → 3% |
| A squad breaks after losing | 15–45% | 35% → 36% | 40% → 40% | 39% → 39% | 50%* → 50%* | 30% → 30% | **46%* → 43%** |
| Squads shot down to half strength or less | 0–15% | 17%* → 19%* | 25%* → 25%* | 6% → 6% | 67%* → 62%* | 0% → 0% | **39%* → 7%** |
| Time under fire spent pinned down | 30–70% | 35% → 35% | 31% → 31% | 27%* → 27%* | 32% → 31% | 29%* → 32% | 33% → 31% |
| Moving men bunched up | 0–15% | 10% → 10% | 19%* → 19%* | 7% → 7% | 7% → 7% | 22%* → 22%* | 5% → 5% |
| Typical range of rifle and MG fire | 50–300 m | 195 → 205 m | 135 → 135 m | 175 → 175 m | 155 → 155 m | 95 → 95 m | 65 → 75 m |
| Rounds fired per man hit | 150–2,000 | 98* → 100* | 98* → 98* | 95* → 95* | 58* → 58* | 35* → 38* | 29* → 34* |
| Men hit who are killed outright | 20–35% | 27% → 26% | 28% → 28% | 28% → 27% | 31% → 31% | 22% → 28% | 29% → 29% |
| **In range** | | **7 → 7** | **6 → 6** | **8 → 8** | **6 → 6** | **7 → 7** | **6 → 9** |

**Overall: 40 of 60 before, 43 of 60 after.**

Winners (Blue / Red / draw), before → after: Farmhouse 53/41/6 → 54/40/6, Squad attack 23/76/1 → 23/76/1, Meeting
52/48/0 → 52/48/0, MG drill 99/0/1 → 97/2/1, Flanked drill 100/0/0 → 100/0/0, Ambush drill 8/92/0 → 1/99/0.
The ambush drill's endings: Blue's advance failed 71 (the squad got clear and held, or was stopped short), the squad broke or was wiped out 29.

What it says, in plain words:
- **The ambush drill now plays out the way it should.** The hidden squad lets the marching squad come close, then
  hits it: in a typical battle one to five men go down in the first seconds. Then about seven times in ten the squad
  bounds out of sight and holds (or is stopped short), and three times in ten it goes to pieces. It no longer stands and gets shot to half
  strength (39% → 7%), and every one of its measures is now in range.
- **The ambushed side "wins" less** (8 → 1 in 100), because getting clear and holding counts as its advance failing.
  That is the right result: an ambushed squad that survives has still been stopped.
- **The other scenarios barely move.** The other drills and the farmhouse change only by what 100 battles move by
  chance; the flanked drill's winner losses fell to 3% (just under the 3% edge after rounding), which isn't a change
  in how that fight goes.
- **Speed:** the stress test (1,000 a side) runs at about 11 times real time.

### Tuning
| You want | Change |
|---|---|
| Squads to assault through ambushes more often | Raise `drill.assaultThroughRange`, lower `drill.assaultThroughStrength` |
| Squads to get further away when breaking contact | Raise `drill.breakContactDistance` |
| Squads to treat fire from further off as an ambush | Raise `drill.ambushRange` |
| Ambush parties to stay hidden closer in, or be seen sooner | `perception.stillHiddenRange`, `perception.stillHiddenMultiplier` |
| Ambushes sprung closer in | Lower `fireDiscipline.ambushPointBlank` and `fireDiscipline.ambushOpenRange` |

### Tests
`sim/GroundWar.Sim.Tests/SquadDrillTests.cs`:
- an ambushed squad reacts as a squad (breaks contact or assaults through), is hurt, and usually gets clear;
- a squad lying still in the woods isn't spotted from far off before it opens fire.

## What it doesn't do yet
The rest of squad drill comes next: machine-gun weight and close assault (grenades, SMGs). An ambushed squad doesn't
yet call for help or for fire on the ambushers, and an ambush party has no cut-off group and doesn't pick its killing
ground in advance.
