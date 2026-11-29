# Squad drill: spacing, ambushes, machine guns, close assault

Squad battle drill, step 4 of the core AI rework (now part of the [Core AI spec](../design/core-ai-spec.md) build),
built in parts: **keeping spacing**, **breaking out of an ambush**, **machine-gun weight** and **close assault**.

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

## Part 3: machine-gun weight

### What it is
The machine gun becomes the weapon that does the work, and the rifle goes back to being what it was in WW2: a
weapon men fired a lot and hit little with.

- **Riflemen hit less beyond close range.** The rifle's chance to hit a standing man in the open is now 20% at 25 m,
  8.5% at 50 m, 3.5% at 100 m and 1.4% at 200 m (it was 25%, 15%, 8% and 3.5%). Point-blank stays 40%.
- **The light machine gun fires more and frightens more.** Bursts of 8 rounds (was 6) every 2 s (was 2.5), each round
  adding 12 suppression (was 9) to men within 5 m of where it lands (was 4 m). Its accuracy per round is unchanged.
- **Squads holding ground start in position.** At the start of a battle a squad on a hold order is settled at once,
  its men are down (flat where there is something to hide in, otherwise crouched), and whether it is lying in wait is
  decided before its men first move. Before, they stood for the first half second, which was enough for an attacker
  180 m away to spot the "hidden" machine gun in the MG drill.
- **Men lying in wait crawl** when they shift place inside their position, and a man crawling in concealment counts as
  lying still for being spotted (see [Spotting and shooting](spotting-and-shooting.md)).

Code: `data/weapons.json` (`rifle.accuracy`, `lmg`), `Battle.Spawn` and `Battle.Step` (`Battle.cs`: settling squads
that hold at the start, fire discipline decided right after the sergeant thinks), `SoldierBrain.cs` (crawling while
lying in wait), `Battle.Perception.cs` (crawlers count as still). Also `drill.breakContactTime` went from 60 to 90 s:
with heavier machine-gun fire pinning men, getting out of an ambush's killing ground takes longer.

### Why
The realism report has said it from the start: rifles did 70–99% of the hitting, and every scenario fired under 100
rounds per man hit, a shooting gallery (target 150–2,000). In real WW2 battles riflemen hit very little; machine guns
and shells did most of the damage, and most small-arms fire was to keep the enemy's heads down. The review of the core
AI (November 2026) listed "MG weight and lethality" as part of squad drill.

### What it did to the battles
100 battles of each scenario in the realism suite, before (main after the ambush PR) and after.
A `*` marks a value outside its target.

| Measure | Target | Farmhouse | Squad attack | Meeting | Drill: MG | Drill: flanked | Drill: ambush |
|---|---|---|---|---|---|---|---|
| Men out of the fight who ran rather than were hit | 30–75% | 39% → 42% | 38% → 43% | 55% → 59% | 41% → 41% | 66% → 72% | 37% → 33% |
| Beaten side: men hit by the end | 10–40% | **41%* → 38%** | 36% → 30% | 39% → 30% | 50%* → 48%* | 30% → 26% | 27% → 20% |
| Winning side: men hit by the end | 3–25% | 22% → 18% | **26%* → 24%** | 14% → 9% | 9% → 11% | 3%* → 1%* | 3% → 2%* |
| A squad breaks after losing | 15–45% | 36% → 29% | 40% → 34% | 39% → 33% | 50%* → 50%* | 30% → 26% | 43% → 40% |
| Squads shot down to half strength or less | 0–15% | **19%* → 15%** | 25%* → 19%* | 6% → 0% | 62%* → 53%* | 0% → 0% | 7% → 2% |
| Time under fire spent pinned down | 30–70% | 35% → 39% | 31% → 36% | **27%* → 31%** | 31% → 31% | 32% → 47% | 31% → 35% |
| Moving men bunched up | 0–15% | 10% → 10% | 19%* → 19%* | 7% → 8% | 7% → 7% | 22%* → 23%* | 5% → 6% |
| Typical range of rifle and MG fire | 50–300 m | 205 → 205 m | 135 → 135 m | 175 → 145 m | 155 → 95 m | 95 → 95 m | 75 → 75 m |
| Rounds fired per man hit | 150–2,000 | 100* → 139* | **98* → 160** | **95* → 231** | 58* → 58* | 38* → 57* | 34* → 66* |
| Men hit who are killed outright | 20–35% | 26% → 29% | 28% → 29% | 27% → 27% | 31% → 28% | 28% → 27% | 29% → 28% |
| **In range** | | **7 → 9** | **6 → 8** | **8 → 10** | **6 → 6** | **7 → 7** | **9 → 8** |

**Overall: 43 of 60 before, 48 of 60 after.**

Who did the hitting (rifles / machine guns), before → after: Farmhouse 75/25 → 58/42, Squad attack 80/20 → 56/44,
MG drill 80/20 → 66/34, Flanked drill 66/34 → 35/65, Ambush drill 74/26 → 57/43. (The meeting engagement has
almost no machine-gun fire at its ranges: 95/5.)

Winners (Blue / Red / draw), before → after: Farmhouse 54/40/6 → 51/45/4, Squad attack 23/76/1 → 20/80/0, Meeting
52/48/0 → 46/49/5, MG drill 97/2/1 → 92/8/0, Flanked drill 100/0/0 → 100/0/0, Ambush drill 1/99/0 → 0/100/0.

What it says, in plain words:
- **Firefights now cost ammunition.** The three company and squad fights fire 140–230 rounds per man hit (was
  about 100), and two of them come into range. Fights hurt less: fewer squads shot to half strength, fewer men hit on
  both sides, and more of the men out of the fight ran rather than were hit.
- **Machine guns do a large share of the hitting** (34–65% where there are machine guns, was 20–34%), and men spend
  more of their time under fire pinned, which is what machine guns are for.
- **The MG drill's machine gun stays hidden now** until the squad is about 90 m away (it was seen at 180 m in the
  first half second). It still loses most of the time: a team of four that breaks once two men are hit, against ten.
  That fight's "half strength" and "beaten side" measures count a four-man team, where one man is 25%.
- **The drills still fire too few rounds per hit** (57–66). They are fights at 75–95 m, where a rifle still hits
  often. Close fights should cost fewer rounds than long ones, and the target was set for whole battles.
- **The ambush drill's winner losses fell to 2%** (target 3–25%): the ambushers are rarely hit now. That is the
  ambush working, not a fault.
- **Speed:** the stress test (1,000 a side) ran at about 9 times real time (was 11). Machine guns fire about 60% more
  rounds and each one is traced.

### Tuning
| You want | Change |
|---|---|
| Riflemen to hit more or less | `rifle.accuracy` in `data/weapons.json` |
| Machine guns to pin harder | Raise `lmg.suppression` or `lmg.suppressionRadius` |
| Machine guns to fire more | Raise `lmg.burstSize` or lower `lmg.fireInterval` |

### Tests
No new tests: the weapons are data, and the realism suite is their measure. The ambush tests were made sturdier
(several seeds, and "the ambush is sprung close in" rather than "never spotted"), because with fewer hits an ambushed
squad now and then gets away untouched.

## Part 4: close assault (grenades and SMGs)

### What it is
- **Hand grenades.** Every rifleman and squad leader carries two (`closeCombat.grenadesPerMan`); machine gunners,
  bazooka men and mortar crews carry none. A man throws one at an enemy he can see between 8 and 30 m away
  (`closeCombat.minThrowRange`, `closeCombat.throwRange`) when it is worth it:
  - the enemy is behind cover that protects him at least 0.3 from the thrower (`closeCombat.throwAtCover`): a wall,
    a foxhole, a window. That is what a grenade is for: it goes where a bullet can't;
  - or the thrower is assaulting;
  - or the enemy is within 20 m (`closeCombat.alwaysThrowRange`).

  He picks the enemy in the best cover, with a bonus for other enemies close to him. He won't throw if a squad mate is
  within 8 m of where it would land (`closeCombat.friendClear`), nor while his squad is lying in wait, broken, or he is
  too frightened to fire. After a throw he waits 8 s before the next (`closeCombat.throwCooldown`).
- **Where it lands and what it does.** It lands within 1.5 m plus 10% of the distance of where he aimed
  (`closeCombat.scatterBase`, `closeCombat.scatterPerMetre`), and bursts 2.5 s after the throw (`closeCombat.fuse`).
  The burst works like a small shell (`grenade` in `data/weapons.json`): fragments can hit anyone within 5 m, friend
  or foe, much less if he is lying flat or a wall is between him and the burst; everyone within 12 m gets a fright of
  up to 45 suppression. A wall protects the man behind it from a grenade that lands on the far side, not from one that
  lands next to him. Throwing gives the thrower away like firing does.
- **The squad leader's submachine gun.** In a rifle squad the sergeant carries an SMG (`smg` in `data/weapons.json`,
  `closeCombat.leaderSmg`) instead of a rifle: bursts of 5, about as good as a rifle within 25 m, little use past 100 m.
  The scenario's weapon counts are unchanged: the sergeant is one of its riflemen.

The log says "B3 throws a grenade at R59, 15 m", and a man hit by one is "wounded by a grenade from B3". The realism
report counts grenade casualties on their own line ("Hit by grenades") and leaves them out of rounds per man hit.

Code: `sim/GroundWar.Sim/Combat/Battle.Grenades.cs` (all of it), the burst in `Battle.Tanks.cs` (`Blast`), the SMG and
grenades handed out in `Battle.Spawn`/`AddSoldier` (`Battle.cs`). Tuning: `data/rules.json` → `closeCombat`;
`data/weapons.json` → `smg`, `grenade`.

### Why
The review of the core AI (November 2026) found no grenades, SMGs or close assault: a squad that reached a wall full
of defenders could only shoot at the top of the wall, and a defender in a foxhole could only be hit by the few
rounds that got through. In WW2 the last 30 m of an attack were grenade range, and the SMG was the squad leader's
close-quarters weapon.

### What it did to the battles
100 battles of each scenario in the realism suite, before (main after the machine-gun PR) and after.
A `*` marks a value outside its target.

| Measure | Target | Farmhouse | Squad attack | Meeting | Drill: MG | Drill: flanked | Drill: ambush |
|---|---|---|---|---|---|---|---|
| Men out of the fight who ran rather than were hit | 30–75% | 42% → 40% | 43% → 45% | 59% → 58% | 41% → 45% | 72% → 70% | 33% → 39% |
| Beaten side: men hit by the end | 10–40% | 38% → 36% | 30% → 31% | 30% → 31% | 48%* → 46%* | 26% → 28% | 20% → 22% |
| Winning side: men hit by the end | 3–25% | 18% → 21% | 24% → 19% | 9% → 9% | 11% → 9% | 1%* → 1%* | 2%* → 2%* |
| A squad breaks after losing | 15–45% | 29% → 27% | 34% → 33% | 33% → 33% | 50%* → 49%* | 26% → 28% | 40% → 39% |
| Squads shot down to half strength or less | 0–15% | 15% → 14% | **19%* → 14%** | 0% → 2% | 53%* → 56%* | 0% → 0% | 2% → 2% |
| Time under fire spent pinned down | 30–70% | 39% → 39% | 36% → 41% | 31% → 35% | 31% → 35% | 47% → 44% | 35% → 40% |
| Moving men bunched up | 0–15% | 10% → 10% | 19%* → 23%* | 8% → 7% | 7% → 6% | 23%* → 21%* | 6% → 6% |
| Typical range of rifle and MG fire | 50–300 m | 205 → 195 m | 135 → 135 m | 145 → 145 m | 95 → 95 m | 95 → 95 m | 75 → 75 m |
| Rounds fired per man hit | 150–2,000 | **139* → 161** | 160 → 181 | 231 → 227 | 58* → 78* | 57* → 63* | 66* → 71* |
| Men hit who are killed outright | 20–35% | 29% → 28% | 29% → 26% | 27% → 26% | 28% → 28% | 27% → 28% | 28% → 28% |
| **In range** | | **9 → 10** | **8 → 9** | **10 → 10** | **6 → 6** | **7 → 7** | **8 → 8** |

**Overall: 48 of 60 before, 50 of 60 after.**

Grenades did 10% of the hitting in the farmhouse and 2% in the MG drill; none elsewhere.

Winners (Blue / Red / draw), before → after: Farmhouse 51/45/4 → 61/36/3, Squad attack 20/80/0 → 26/73/1, Meeting
46/49/5 → 44/52/4, MG drill 92/8/0 → 86/14/0, Flanked drill 100/0/0 → 100/0/0, Ambush drill 0/100/0 → 0/100/0.

What it says, in plain words:
- **The farmhouse attack works better** (the attacker wins 61 in 100, was 51), and all ten of its measures are in
  range for the first time. Its fight is the one that ends at walls and windows at close range, and that is where
  grenades come in: one hit in ten there is a grenade, and the attacker's rifles no longer have to do all the work.
- **The squad attack's squads are shot to pieces less** (19% → 14%, now in range).
- **Elsewhere grenades rarely come up.** The squad attack is usually decided before anyone is within 30 m (the
  defender held to the time limit in half the battles), and the meeting engagement and drills are fought at 75–150 m.
- **Speed:** the stress test (1,000 a side) runs at about 12 times real time.

### Tuning
| You want | Change |
|---|---|
| More or fewer grenades | `closeCombat.grenadesPerMan` |
| Grenades thrown further, or more readily | `closeCombat.throwRange`, `closeCombat.alwaysThrowRange`, lower `closeCombat.throwAtCover` |
| Grenades to be deadlier or more frightening | `grenade.blastRadius`, `grenade.suppression` in `data/weapons.json` |
| Rifles for the squad leaders again | `closeCombat.leaderSmg: false` |

### Tests
`sim/GroundWar.Sim.Tests/SquadDrillTests.cs`:
- a rifleman 15 m from an enemy throws a grenade;
- the squad leader carries an SMG; riflemen and leaders carry grenades, machine gunners don't.

## What it doesn't do yet
- The assault itself is still a rush onto the position. Men don't fire on the move, clear a building room by room or
  fight hand to hand.
- In the game's view a grenade shows only as its burst (the same puff and bang as a shell landing); there is no
  throw yet. An SMG burst sounds like rifle shots.
- Heavy machine guns on tripods (longer range, grazing fire) come with the weapons they belong to.
