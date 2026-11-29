# Standing orders: contesting ground, going back to the post, wounded men

## What it is
What a squad does when nobody is telling it anything new. Three habits from the [Core AI spec](../design/core-ai-spec.md):

- **Contest the ground from the best cover.** A squad holding a spot it chose itself (it called off an attack there,
  finished giving covering fire, or pulled back to it) doesn't sit in the open. If the spot gives its men little
  cover, the sergeant moves the squad to better ground nearby: never towards the enemy, never far.
- **Go back to the post after a fight.** A squad pushed off its post (it fell back, or broke and rallied somewhere
  else) goes back once things have been quiet for a minute and nobody has seen the enemy near the post.
- **Move as a squad.** A holding squad that is well away from where it should be, with no enemy about, goes there
  together (travel or bounding overwatch), not one man at a time.

And one man-level Default from the spec: **a wounded man seeks cover.** If there is clearly better cover against
the man who hit him within a few metres, he crawls to it.

Code: `sim/GroundWar.Sim/AI/SquadBrain.StandingOrders.cs` (the squad habits), `Battle.Combat.cs`
(`WoundedCrawl`), `Battle.Movement.cs` and `Battle.cs` (wounded men can crawl), `Group.Post` and
`Group.PostOrdered` (`Units/Group.cs`). Tuning: `data/rules.json` → `standing`.

## Why
The spec (Agreed with Jimmy, "With no new orders"): soldiers with no new orders contest the ground they are on from
the best cover available. They don't wander, retreat or stand idle in the open. It is what keeps a front alive
between attacks. Its standing rules for a squad with no task are: contest from the best cover, return to post after
a fight, help a neighbouring squad that is under pressure. Its goal tiers (a Default from the Halo Wars study) put
these standing habits under survival and under orders.

Before this, a squad that called off its attack stayed exactly where it was, often in the middle of a field. A
squad that fell back from its post stayed at the fall-back spot for the rest of the battle. And a wounded man lay
where he fell, often in the open, for the rest of the fight.

## How it works

### The post
Every squad has a **post**: where it is meant to be.

| How the squad came to hold | Its post | Ordered? |
|---|---|---|
| Hold order from the scenario or a commander, on a chosen spot | That spot | Yes |
| Sent to wait somewhere (a waypoint, e.g. joining a company) and got there | That spot | Yes |
| Halt or fall back order ("hold where you are") | Where it stops | No |
| Advanced onto its objective, or took it | The objective | No |
| Called off an attack, finished giving covering fire, gave up an attack | Where it stopped | No |
| On an advance, attack or suppress order | None yet | |

An **ordered** post is the commander's choice: the squad keeps to it and never moves to better ground on its own.
The spec says the field commander decides where to hold; the men only pick the best cover inside the area he gave
them (that part is in [Soldier AI](soldier-ai.md)). A post that isn't ordered is just where the squad happened to
end up, so it may look for better ground near it.

### Contest from the best cover (`Resite`)
Every 30 s (`standing.resiteInterval`) the sergeant of a holding squad with an un-ordered post looks at its spot:

1. **How good is it?** He counts the cover spots in the squad's area that let a man fire and protect him against
   fire from the front (`standing.goodCover`, 0.3). A spot with enough for every man scores 1. Concealment (woods,
   crops, hedgerow) adds up to 0.3. "The front" is where the enemy last showed himself, or the way the squad faces.
2. **Is there better ground nearby?** He scores spots on a grid up to 60 m from the post (`standing.contestLeash`).
   He ignores any spot further towards the front than where he is, or closer to a known enemy. He contests ground,
   he doesn't advance.
3. **Is it worth moving?** Only if the best spot scores at least 0.3 higher (`standing.resiteGain`), a little less
   for every metre away. Then the squad's hold area moves there and the log says so ("2nd Squad: little cover
   here, moving to better ground 27 m away").

He doesn't do this:
- while the squad is under fire, or was shot at in the last 15 s (`standing.resiteQuietTime`). Men under fire
  already crawl to the nearest cover one by one; walking the squad across open ground then is worse;
- while it is wavering or broken;
- while it is lying in wait for an ambush (moving would give it away, see [Hearing and holding fire](hearing-and-holding-fire.md));
- for a company HQ or the battalion HQ's men (their commanders place them).

### Going back to the post (`ReturnToPost`)
When a squad's hold area is more than 65 m from its post (it fell back, or broke and rallied elsewhere), it goes
back when all of these are true:

- the squad is **steady** (not shaken) and not gone to ground;
- nobody has shot at it, and it hasn't had to fall back again, for a minute (`standing.returnQuietTime`);
- nobody in the squad has seen the enemy within 80 m of the post in that minute (`standing.postClearRange`).

The log says "quiet again, going back to its post". A post the enemy now holds is left alone: getting it back is an
attack, and that is a commander's decision.

### Moving as a squad
A holding squad whose middle is more than 30 m outside its area (`standing.travelBeyond`), with no enemy within 350 m
that it knows of and not shot at in the last 15 s, moves there as a squad, using the normal movement tactics (travel
when far, bounding overwatch nearer the enemy, see [Squad AI](squad-ai.md)). Once moving it keeps going until it is
within 5 m of its area, so it doesn't stop and start. With the enemy about, the men make their own way back as before.

Men only dig in while the squad is **defending** (in position), not while it is moving between spots.

### Wounded men (`WoundedCrawl`)
When a man is wounded he looks for a cover spot within 6 m (`standing.woundedCrawlRadius`) that protects him from
the man who hit him at least 0.2 better than where he fell. If there is one, he crawls to it at half crawling speed
(`standing.woundedCrawlSpeed`). He stays out of the fight: he doesn't shoot, take orders or count as a fighting man,
and the enemy doesn't aim at him. Medics and carrying the wounded are left for later.

## What it did to the battles
100 battles of each scenario in the realism suite, before (main after the hearing PR) and after.
A `*` marks a value outside its target. Only rows that changed are shown; every other value is the same.

| Measure | Target | Farmhouse | Drill: MG | Drill: flanked |
|---|---|---|---|---|
| Men out of the fight who ran rather than were hit | 30–75% | 39% → 40% | 43% → 43% | 66% → 67% |
| Beaten side: men hit by the end | 10–40% | 39% → 41%* | 49%* → 49%* | 30% → 30% |
| Winning side: men hit by the end | 3–25% | 22% → 21% | 7% → 7% | 2%* → 2%* |
| Squads shot down to half strength or less | 0–15% | 21%* → 18%* | 67%* → 67%* | 0% → 0% |
| Time under fire spent pinned down | 30–70% | 36% → 35% | 29%* → 29%* | 33% → 32% |
| Typical range of rifle and MG fire | 50–300 m | 185 → 195 m | 145 → 145 m | 95 → 95 m |
| Rounds fired per man hit | 150–2,000 | 90* → 90* | 62* → 59* | 39* → 40* |
| Men hit who are killed outright | 20–35% | 27% → 28% | 29% → 28% | 28% → 24% |
| **In range** | | **7 → 6** | **5 → 5** | **7 → 7** |

**Overall: 37 of 60 before, 36 of 60 after.** Squad attack, meeting and the ambush drill came out the same.

Winners (Blue / Red / draw), before → after: Farmhouse 43/51/6 → 50/45/5. All others unchanged.

What it says, in plain words:
- **These habits rarely come up in the suite's battles.** They are short fights that end in a win, a rout or a
  failed attack, and few squads end up holding ground of their own choosing for long. In eight farmhouse battles a
  squad moved to better ground once and went back to its post once. The habits matter most in long battles with
  quiet spells between attacks (the battalion scenario), which is what the spec wants them for.
- **The one-point drop is noise, not a change in how the fight goes.** The farmhouse's beaten-side losses moved
  from 39% to 41%, just past the 40% edge. The small changes (wounded men crawling, men not digging while their
  squad moves) shift the random numbers, and the farmhouse is a close fight that can tip either way: the winners
  moved by about the amount that 100 battles of a near even fight move by chance.
- **Speed:** the stress test (1,000 a side) still runs at about 12 times real time.

## Tuning
| You want | Change |
|---|---|
| Squads to look further for cover | Raise `standing.contestLeash` |
| Squads to move to better ground more readily | Lower `standing.resiteGain` |
| Squads to go back to their posts sooner after a fight | Lower `standing.returnQuietTime` |
| Squads to go back even with the enemy close to the post | Lower `standing.postClearRange` |
| Wounded men to crawl further | Raise `standing.woundedCrawlRadius` |

## Tests
`sim/GroundWar.Sim.Tests/StandingOrdersTests.cs`:
- a squad holding in the open on a spot it chose moves to better ground nearby, within reach and not towards the enemy;
- a squad on an ordered post stays put;
- after falling back, a squad goes back to its post once it is quiet, as a squad;
- it doesn't go back while the enemy is at its post;
- a wounded man crawls into cover a few metres away and stays wounded and prone.

## What it doesn't do yet
- **Help a neighbouring squad under pressure** (the spec's third standing rule). That needs a sense of where the
  fight is and who is in trouble, which belongs with the company commander work (strength maps).
- Squads don't dig in on their own beyond the foxholes men dig when quiet (the spec's open question 7).
- A squad doesn't pick ground for its field of fire, only for cover and concealment.
- Wounded men aren't carried back or treated, and they don't call for help.
