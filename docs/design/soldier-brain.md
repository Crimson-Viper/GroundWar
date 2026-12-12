# Ground War: Soldier Brain Design

> Repo copy of the Claude Doc "Ground War: Soldier Brain Design" (https://claude.ai/artifact/RJzL76hTtVrRB4ui78x17c), 12 December 2026. If the two differ, the Claude Doc wins and this
> file should be updated to match. Nothing in it is built yet. Part of the AI rewrite: see also
> [soldier brain](soldier-brain.md), [commanders and messages](commanders-and-messages.md), [vehicles](vehicles.md),
> [logistics and works](logistics-and-works.md) and the [Core AI Spec](core-ai-spec.md).

## Purpose, rules and status

This doc designs a new soldier brain for Ground War from scratch: how one man looks, decides and acts, what he remembers about the enemy, how his will to fight drains and breaks, how he is wounded, treated or taken prisoner, and how his squad plans and fights as one. It is a **total rewrite** of the soldier and squad AI we have today, not a set of changes to it. Nothing here is built yet; this is the design to build from.

**Agreed (Jimmy, 12 December 2026):** "Time to zoom back in. I want Defilade's AI for our soldier level." And: "this is a total rewrite of the current AI we have, not a modification." Battalion scaling is paused while the soldier is rebuilt. Jimmy asked for the write-up only, very detailed, before any code.

**What is replaced (Jimmy, 12 December 2026):** "Anything that touched the AI or was touched by the AI needs to be redone." So the rewrite is not only the soldier and squad. Every system that makes a decision, feeds one, or reads one is redone: commanders, tanks and trucks, carrying parties, digging and works, messages and reports, the battle's own score-keeping and the game's panels that show the AI's thinking. What stays is what has no mind of its own: the map, weapons and how bullets and shells fly, the replay machinery, and the drawing. The full list is in "Scope: everything the AI touches" below. This doc designs the soldier and squad in detail; the other rewritten systems get their own detailed designs next, and may change how parts of the game work (Jimmy: "we may need to rethink parts of the game with the new system").

**Why Ground War can do this better than Defilade (Jimmy, 12 December 2026):** in Defilade the player can command soldiers who also run their own AI, and the two pull against each other. In Ground War the player only ever orders commanders. A soldier's brain never shares him with the player, so everything he does comes from him and must look right on its own. There is nothing to hide a weak soldier behind.

### Rules for this design

- **Jimmy's decisions still hold; the old code does not.** Every Agreed rule in the Core AI Spec (stay alive first, risk tolerance per man, reactions chosen from the situation, surrender, orders as objectives, firing gives you away, and the rest) is a requirement the new brain must meet. Nothing in today's code is a requirement. Where this design would change something Jimmy agreed, it is an open question instead.
- **Determinism stays.** Same seed and same orders give the same battle. Every new random draw uses the battle's own random stream, in a fixed order; cosmetic effects stay out of it.
- **Document as we build.** Each build step lands with its `docs/systems` page, tests and before-and-after realism numbers, in the same PR (standing rule).

### How to read the marks

- **Agreed**: Jimmy decided it.
- **Default**: proposed here; build it this way unless Jimmy says otherwise.
- **Open question**: listed at the end; not built until Jimmy answers.

Everything in this doc is a **Default** unless marked otherwise.

## Scope: everything the AI touches

Every system in today's simulation, sorted by Jimmy's rule. **Redo** means rewritten from scratch, with no code carried over. **Stays** means kept as it is, because it makes no decisions and holds no beliefs. Where a system is a mix, the split is spelled out. The Stays list is provisional: Jimmy said on 12 December 2026, "We are scrapping the current AI and probably the whole build of the game." If the whole game is rebuilt, the map, path search, ballistics, replays and drawing are kept only if the rebuild chooses to keep them. What does not change either way is the rule: whatever holds a belief or makes a decision is rewritten to these designs.

The rewritten systems are designed in four docs: this one (soldier and squad), [Ground War: Commanders and Messages Design](commanders-and-messages.md), [Ground War: Vehicles Design](vehicles.md) and [Ground War: Logistics and Works Design](logistics-and-works.md). In the table, "Next: commander design" means the commanders and messages doc, "Next: works design" and "Next: logistics design" mean the logistics and works doc.

### Redone

| System | Why it is touched | Designed in |
| --- | --- | --- |
| Soldier brain, senses, memory | It is the AI | This doc |
| Squad leader, tactics, drill, routes, standing orders, ambushes | It is the AI | This doc |
| Morale, suppression, risk tolerance, cohesion, surrender | It is the AI | This doc |
| Activity level of detail | Decides how often men think | This doc (Clocks) |
| Grenades: when to throw | A decision (the blast itself stays) | This doc (parts, reflexes) |
| Walking a path, keeping spacing | The act step of every man | This doc (Act); path search stays |
| Tiredness | Feeds his decisions and stress | This doc, folded into Morale and Act |
| Digging, positions deepening, trenches and wire | Men decide when and where to dig and build | Next: works design |
| Company commanders: plans, brief-backs, refusals, defence, garrisons, patrols, successors, attachments | They are the AI | Next: commander design |
| Battalion commanders: key points, strength map, thresholds, reserves, HQ guard, H-hour, support | They are the AI | Next: commander design |
| The commanders' picture of the enemy, readiness | Feeds commander decisions | Next: commander design |
| Messages, runners, radio, reports | Runners are men; orders and reports carry what the AI decides and believes | Next: commander design |
| Mortar, gun and artillery calls | Who asks for fire, on what, and when is a decision (shells in flight stay) | Next: commander design |
| Tanks: crew brain, nerve, hull-down, fuel and ammo, working with infantry | They are the AI | Next: vehicle design |
| Trucks | Where to drive, when to turn back | Next: vehicle design |
| Carrying parties, cut-off squads heading home, depots' decisions | Men walking loads and choosing routes; "line cut" is a belief | Next: logistics design |
| HQ guard at the rail hub | A decision (the rule that losing the hub ends the battle stays) | Next: commander design |
| The battlefield grid's control layer | Today it is worked out from where men really are; the AI must only use what its side knows | Next: commander design |
| Units: soldier, squad, company, battalion data | Shaped around the old brains | Each design defines its own |
| Rules file sections for all of the above | Tuning for the old brains | Each design |
| Realism report, timelines, battalion watch, after-action report | They read the AI's state and words | Rewritten alongside each design |
| Game panels: soldier, squad, company, battalion, plan arrows, comms view | They show the AI's thinking | Rewritten alongside each design |
| Tests and docs pages for all of the above | They test and describe the old brains | Replaced as each part is rebuilt |

### Stays

| System | Why it stays |
| --- | --- |
| Terrain, heights, woods, crops, hedges, buildings, roads, rail hubs as places | The ground has no mind |
| Path search on the 1 m grid, the map bake, road routes | A tool any brain calls; the brain decides where to go |
| Sight lines and what blocks them | Physics; who looks, and what he does with it, is redone |
| The battlefield grid's cover, view and height layers | Facts about the ground (the cover-point graph is rebuilt from them) |
| Weapons data, firing, bullets, hits, near misses, blasts, shells and smoke in flight | Physics; who fires and at what is redone |
| Vehicle data (speed, armour, fuel use) and vehicle movement | Physics |
| Depots and stock as places and numbers | Bookkeeping; who carries what where is redone |
| Victory rules (the rail hub is the HQ; losing it ends the battle) | Agreed design, not AI |
| Ticks, random streams, replays, the state fingerprint, the runner, the speed report's timing | The machinery the new AI runs on |
| Spatial index for finding men near a spot | A tool |
| Godot drawing of men, tanks, map, effects, sounds, camera | Draws whatever the sim says |

### Parts of the game to rethink

The new brain may change what makes sense above it. These are worth Jimmy's eye before each next design is written:

- **Key points.** Commanders today fight over named places. With men who believe, forget and get fooled, the front can form from what each side knows instead.
- **What the player orders.** With squads that commit to plans and men who can be fooled, the player's battalion orders may need fewer, broader kinds (take, hold, screen, withdraw) and clearer intent.
- **Messages.** Runners become real men with this brain: they can be pinned, hit, captured or lost, so an order can fail to arrive for a reason you can watch.
- **Logistics.** Carrying parties, medics and stretcher-bearers all walk the same ground; supply and casualty care may become one rear-area design.
- **Tanks.** Crews get the same parts, reflexes and memory, so a tank can be fooled, lose a target or panic like infantry.
- **Realism targets.** The realism suite's targets were tuned to the old brain; several should be set again from history rather than from what the old code did.

## One moment in a soldier's head

Every decision a man makes goes through the same three gates, in the same order: a reflex if one applies, survival if the danger is past what he can take, and only then his orders and habits. Whatever wins, the act step carries it out every tick until the next decision.

```
Look around
   -> A reflex applies?        yes -> reflex handles him  -> Act
   -> no: danger past tolerance? yes -> survival reaction -> Act
   -> no: Decide (orders, then habits)                    -> Act
Act every tick (aim, fire, move, keep his spot) -> next look
```

A worked example. Private Doyle's squad is advancing across a field. A grenade lands two metres away: the grenade reflex throws him flat away from it, and nothing else is considered. Two seconds later the grenade has gone off and he is unhurt, but an MG he had not seen is now firing on him from the flank. No reflex applies; his danger is far past his tolerance, so survival takes over and he crawls into the ditch eight metres to his left. Thirty seconds on, the MG has shifted to another target and his danger has fallen back under his tolerance. His order (advance) was never dropped, only set aside, so he picks it up again from the ditch, moving when his team moves.

## Look, decide, act: three clocks

A man's thinking is split into three steps that run on their own clocks. Looking and deciding are expensive and happen now and then; acting is cheap and happens every tick. This split is what lets a thousand men a side think without the battle slowing down, and it keeps each step simple enough to explain.

### What each step does

| Step | What it does | What it may change | What it may not change |
| --- | --- | --- | --- |
| **Look** | Checks who he can see and hear, updates his memory of each enemy (see "Each man's picture of the enemy"), hears call-outs from mates | His own memory, his danger inputs | What he is doing |
| **Decide** | Runs the reflex check, the survival check, then picks an activity from his orders and habits | His activity, target, destination, stance, which cover point he holds | His memory (except marking a spot he chose to fire at) |
| **Act** | Carries out the activity: walks the path, aims, fires, reloads, digs, drags, keeps his spot | Position, facing, ammunition, the progress of what he is doing | His activity, except to mark it finished or failed for the next decide |

Keeping these walls is what makes the brain readable: if something looks wrong on screen, the act step shows what he is doing, the decide step's one-line reason says why, and the look step's memory says what he believed.

### How often

The rates depend on the squad's activity level, which is chosen from the battle, never the camera:

| Squad level | When | Look every | Decide every | Act |
| --- | --- | --- | --- | --- |
| **Contact** | An enemy seen or heard close, fire on the squad, a new order, assaulting, falling back | 0.5 s | 0.5 s | every tick (0.1 s) |
| **Alert** | No contact for 30 s, but an enemy known within 1 km, or holding ground with a front | 1 s | 1.25 s | every tick |
| **Quiet** | No enemy known within 1 km: marching, in reserve, far behind the line | 2 s | 2 s | every tick |

- **Staggered.** Each man's clocks start at a different offset (set from his id when the battle starts), so a squad's men don't all look and decide on the same tick.
- **A man who looks less often sees as well.** His spotting chance on each look is raised as if he had made the looks he skipped, so a quiet squad doesn't spot an enemy later than an alert one would.
- **Events cut the wait.** These make a man decide on the very next tick, whatever his clock says: he is hit or a near miss passes him for the first time in 10 s; a grenade lands within 10 m; a new enemy is seen or called out to him; a mate within 10 m goes down; his squad's plan step changes; a reflex he was in finishes; his activity is marked finished or failed.
- **A budget only for the calm.** Men in Contact squads always look and decide on time. Men in Alert and Quiet squads share a budget of looks and decisions per tick; when it runs out the rest wait for the next tick, and the next tick starts where the last one stopped, so everyone gets a turn in a fixed order. A big army never reacts more slowly in a fight because it is big.
- **Fixed order.** Within a tick, men look in id order, then decide in id order, then act in id order. Nothing depends on the order a computer happens to pick, so battles replay exactly.

### Why three steps and not one

Today's brain looks and decides together and lets weapons and movement run elsewhere. The new brain makes the three steps the man's own, with walls between them. Three things come from that: the cost of each step can be measured and budgeted on its own; a reflex or event can force a decision without forcing a look; and later the look step (the most expensive, all those sight lines) can run on several cores at once, because it changes nothing but each man's own memory.

## Reflexes

A reflex is a reaction too fast and too obvious to need a decision. Before a man decides anything, a short fixed list of reflexes is checked in order. The first that applies takes him over for its few seconds; nothing below it is checked. Reflexes are why a sudden event never waits for the next decision, and why men never look scripted when something goes bang.

### General rules

- **Order matters.** The list runs top to bottom. A man in the middle of a lower reflex is pulled out of it by a higher one (a grenade beats dragging a mate).
- **Each reflex has a set length.** It runs until it is done or its time is up, then forces a decision on the next tick. Nothing re-triggers the same reflex for the same cause (the same grenade, the same wounded man).
- **Who gets which.** A pinned man still gets reflexes 1 to 3. A broken man gets only 1 and 2. A man who has surrendered gets none.
- **Every reflex writes its line.** The soldier panel shows it ("Grenade! Diving clear"), and the battle log keeps the dramatic ones (a grenade thrown back, a man dragged out).

### The list

1. **Grenade landed near him.**
   - *Trigger:* a live enemy grenade lands within 8 m of him and he saw it land, or heard a mate shout "grenade" within 10 m of him (the shout reaches mates 0.3 s after the man who saw it).
   - *What he does:* throws himself flat away from it, up to 3 m, into a cover point between him and the grenade if one is that close. This takes 0.6 s; lying flat cuts his chance of being hit by the blast.
   - *Throwing it back:* if it is within 2 m, he is steady (danger under 0.6 of his tolerance), and at least 1.5 s of fuse is left, he may pick it up and throw it back towards where it came from instead: 20% chance, 35% for a veteran. If he fails the roll he dives as above. A grenade thrown back lands with a wide error and can still go off near its thrower.
   - *Ends:* 1 s after the blast.
2. **Shells or mortar bombs coming in.**
   - *Trigger:* he hears a round coming that will land within its burst's fear radius of him (shells are heard 2.5 s ahead, mortar bombs 1.2 s, as Agreed in the Core AI Spec).
   - *What he does:* drops flat where he is. In a hole or trench he gets down in it. The first rounds of a barrage give no warning to men who have not heard that kind of round yet.
   - *Ends:* 1 s after the last round he heard lands.
3. **Enemy at point blank.**
   - *Trigger:* he sees an enemy within 8 m, or an enemy he did not know about appears within 25 m.
   - *What he does:* turns and fires at that man first, ignoring every other target. Within 3 m, if his weapon is empty or the other man is in his trench, it is hand to hand: each man has an even chance each second, shifted by bravery and wounds.
   - *Ends:* the enemy is down, gone from sight, or has surrendered.
4. **A mate goes down beside him.**
   - *Trigger:* a man of his squad is wounded within 6 m of him, the wounded man lies where his cover is poor (protection under half against the known fire), there is better cover within 15 m of the wounded man, and he himself is under 0.8 of his tolerance. Only the nearest such man reacts; he claims the wounded man so nobody else does.
   - *What he does:* goes to him (crawling if fire is landing near), then drags him to the cover at 1 m/s, both of them low. Dragging makes both easy to hit, which is the drama.
   - *Ends:* both are in cover, the wounded man dies, or the dragger's danger passes his tolerance (he lets go and survival takes over).
5. **Smoke before a crossing.**
   - *Trigger:* his team is about to cross more than 30 m of open ground that a known enemy can see, and he carries a smoke grenade. (Each squad starts with two: the squad leader and one rifleman.)
   - *What he does:* throws smoke into the gap between the team's path and the enemy, and the team waits 4 s for it to thicken before moving. Smoke blocks sight lines for about 60 s, drifting with no wind for now.
   - *Ends:* when the smoke is thrown. One grenade per crossing.

### Reflexes not in the list

Things that look like reflexes but are decisions stay out of the list: taking cover under steady fire (that is survival, the next gate), returning fire (the decide step), and ducking from a near miss (suppression feeds danger; it does not grab the man). Keeping the list short is what makes it readable and cheap.

## A thin brain with parts

The brain itself does only one job: choose. Everything a man can actually do lives in a separate **part**, a small piece of code that knows one behaviour well. The brain asks each part whether it has something to offer, compares the offers, and hands the man to the winner. This is what keeps a brain with many behaviours maintainable: adding dragging the wounded never touches how firing works.

### What a part is

Every part has the same five things:

1. **A switch** in the rules file (`soldierParts.<name>.enabled`). Off means the part never offers anything; the game runs as if the behaviour did not exist.
2. **A tier**: survival, orders or habits. An offer from a higher tier always beats a lower one (the goal tiers already Agreed in the Core AI Spec).
3. **An offer**: when asked, it says whether it can do something for this man now, with a score from 0 to 100 and a one-line reason ("Firing at the MG in the hedge, 120 m").
4. **An act**: once chosen, it runs the man every tick until it is finished, fails, or is replaced.
5. **Its own doc page and tests**, written in the same PR as the part.

### How the brain chooses

- Reflexes and the survival check come first (see "One moment in a soldier's head"). Only when neither applies are the parts asked.
- Within the winning tier, the highest score wins.
- **Stickiness:** the activity he is already doing gets +10, so he does not flicker between two near-equal choices. An activity that is half done (a man two metres from his cover, a grenade half thrown) gets +25.
- **Set aside, not dropped:** when a higher tier takes over, the lower activity is remembered. When the higher one ends, the remembered one is offered again first, so a man who dived for cover carries on with the advance without a new order.
- The winner's reason becomes the man's thought line in the soldier panel.

### The parts

| Part | Tier | Offers when | Does |
| --- | --- | --- | --- |
| **Survive** | Survival | His danger is past his tolerance | Picks go to ground, crawl to cover, fall back, freeze, run to the rear or surrender from his situation (see Morale) |
| **Rally** | Survival | He is broken | Withdraws to the squad's rally point, lies low, gets his nerve back |
| **Surrender** | Survival | Cornered with someone to surrender to | Hands up, then follows his captor |
| **Follow the plan** | Orders | His team has a place to be | Moves to his place in the team, keeps spacing, bounds when his team bounds |
| **Fire** | Orders | He has a target in sight and ammunition | Aims and fires; picks his target (see below) |
| **Pop up** | Orders | He holds high cover and has a target | Stays down, rises to fire a burst, drops again |
| **Suppress** | Orders | No target in sight, but his team is told to fire on a spot, or he remembers one (see memory) | Fires at a spot to keep heads down |
| **Assault** | Orders | His squad's plan step is assault | Rushes the enemy position, fires on the move, throws grenades at close range |
| **Throw grenade** | Orders | An enemy within 30 m behind cover he cannot hit, and he has a grenade | Throws it |
| **Cover me** | Orders | A mate asked for cover and the squad leader gave the job to him | Fires on the threat to the moving mate until he arrives |
| **Take cover** | Orders | Better cover is close and he is exposed, but not past tolerance | Moves to the best free cover point |
| **Fetch ammo** | Habits | His ammunition is critical or empty and a supply is near | Takes rounds from a mate, a crate or a fallen man |
| **Medic** | Habits | He is a medic and a wounded man is known | Goes to him, treats him |
| **Escort** | Habits | He was told to take a wounded man or a prisoner back | Walks him to the rear |
| **Dig** | Habits | Holding, in place, quiet | Digs or deepens his hole |
| **Watch** | Habits | Nothing else | Holds his spot, faces the likely threat, scans |

Reflexes are parts too, with their own switches, but they are checked before the brain chooses rather than offering scores.

### Measuring with the switches

- The speed report (`--perf`) times each part separately and can turn any of them off (`--parts-off grenade,smoke`), to see what each costs.
- The realism suite can run with a part off, to see what it changes in the battle. A part that costs a lot and changes nothing is a part to cut or simplify.
- New parts can go in switched off, be tried, and switched on when they prove themselves.

## Activities: what a man is doing

At any moment a man is in exactly one named **activity**. The activity is what the act step carries out every tick, what the soldier panel shows, and what the game draws (his pose and animation later). Each part owns one or more activities.

| Activity | Entered when | What he does each tick | Leaves when | Stance |
| --- | --- | --- | --- | --- |
| **Advancing** | Follow the plan sends him to a place | Walks or runs the path, keeps spacing, fires on the move only in an assault | Arrives, or a decision replaces it | Standing, crouched under fire |
| **Moving to cover** | Take cover or Survive picks a cover point | Runs or crawls to it; the point is his while he goes | Arrives (then In cover) | Low |
| **In cover** | Arrives at a cover point | Faces the threat, stays low, fires if the point lets him | A decision moves him | Crouched behind low cover, prone in holes |
| **Popping up** | Pop up, behind high cover with a target | Stays down 2 to 4 s, rises for 1 to 2 s to fire a short burst, drops again; only seen and hittable while up | No target for 5 s, or a decision moves him | Down, then up |
| **Firing** | Fire picks a target | Aims (0.4 to 1 s, shorter when close), fires, reloads | Target gone, out of ammo, or a decision | Whatever his spot allows |
| **Suppressing** | Suppress picks a spot | Fires bursts at the spot at a slow rate | Told to stop, spot forgotten, or ammo sparing | As firing |
| **Shifting** | His spot is seen and being hit, better cover within 15 m to the side | Moves a few metres along the cover so the enemy loses him | Arrives | Low |
| **Assaulting** | Squad plan step is assault | Rushes the position, fires from the hip, grenades at 30 m and under | Position taken, or the assault fails | Running |
| **Holding to the last** | Cornered, no one to surrender to, and steady enough | Stays in his spot and fires at anything close; ignores the plan | Danger falls away, or he is hit | Low |
| **Going to ground** | Survive: his spot is already good against the fire | Flat, doesn't fire, waits for danger to drop | Danger under 0.8 of tolerance | Prone |
| **Freezing** | Survive: no cover in reach, danger not overwhelming | Flat where he is, doesn't fire | Danger drops | Prone |
| **Withdrawing** | Survive (fall back, run to rear) or Rally | Moves back towards cover or the rally point, not at a sprint when broken | Reaches cover or rally point | Low, then running |
| **Digging** | Dig | Digs or deepens his hole; drops the spade the moment fire lands near | Hole done, or a decision | Kneeling |
| **Dragging** | Mate-down reflex | Hauls the wounded man to cover at 1 m/s | Both in cover | Low |
| **Treating** | Medic | Works on a wounded man for 30 to 90 s | Done, or the medic's danger passes tolerance | Kneeling |
| **Escorting** | Escort | Walks a wounded man or prisoner to the rear at walking pace | Delivered, or fired on (both go to ground) | Standing |
| **Fetching ammo** | Fetch ammo | Goes to a mate, crate or fallen man within 40 m and takes rounds (5 s) | Has rounds | Low |
| **Hands up** | Surrender | Drops his weapon, stands still, then follows his captor | Delivered, or freed | Standing |
| **Watching** | Nothing better | Holds his spot, scans, faces the likely threat | Anything else | As his spot allows |

### Cover points

Cover is a graph of **cover points** worked out when the map is made, not searched for in the moment. Each point records:

- **What it is:** low wall, high wall, building corner, window, hedge, ditch, crater, foxhole, trench bay, tree.
- **Which way it faces:** the arc of directions it protects against, and how well (0 to 1) from each.
- **Whether he can fire from it:** low cover and holes let him fire lying or kneeling; high cover only from its ends or windows, which is where popping up comes in.
- **Who holds it:** one man at a time. A man claims a point when he starts towards it and lets it go when he leaves; nobody else picks a claimed point, so two men never fight over a spot.

Dug holes and trenches add points as they are dug; a hole that caves in loses its point. Choosing cover scores each free point within reach by how well it protects against the threats he believes in (his own memory, see below), how far away it is, whether it is towards or away from the enemy, whether he can fire from it, and whether a squad mate is within 5 m of it (worse, to keep spacing). Cover always protects less the closer the enemy is (Agreed).

## Each man's picture of the enemy

Every man carries his own picture of the enemy, and nothing else. No soldier, and no squad leader, ever reads where the enemy really is. A man knows what he has seen, what he has heard, and what his mates have called out to him, and his picture fades as time passes. Most of what makes soldiers feel fallible and fair comes from this one rule: the enemy exists for each man only as well as that man actually knows him.

### What he remembers about each enemy

Each entry in a man's memory (a **contact**) holds:

| Field | What it is |
| --- | --- |
| Who | The enemy man, if he was seen. For something only heard, an unknown "someone" at a place |
| Kind | Rifleman, machine gun, anti-tank team, tank, gun, or dug-in position |
| Where | The place he was last seen or heard |
| Error | How far off that place might be, in metres |
| When | The time of the last sighting or sound |
| In sight now | Yes or no |
| How sure | 1.0 down to 0: falls as time passes since he last saw him |
| Grade | **Confirmed** (seen) or **suspected** (only heard or told), as Agreed in the Core AI Spec |
| How he knows | Saw, heard, or told by whom |

A man keeps at most 12 contacts. When a 13th arrives, the one he is least sure of is dropped.

### How sureness fades

While an enemy is in sight, sureness is 1.0 and the place is exact. From the moment he drops out of sight, sureness halves every so often, faster for things that move fast, and the error grows with how far the enemy could have gone:

| Kind | Sureness halves every | Error grows by | Forgotten when |
| --- | --- | --- | --- |
| Rifleman or small group | 20 s | 1.5 m a second, up to 50 m | Sureness under 0.1 (about a minute) |
| Machine gun or anti-tank team | 60 s | 0.5 m a second, up to 30 m | Under 0.1 (about 3 minutes) |
| Tank | 90 s | 3 m a second, up to 150 m | Under 0.1 (about 5 minutes) |
| Dug-in position, bunker, MG nest | Never | Never | Only when someone looks at the spot and sees it empty (Agreed) |

A man who sees an enemy go down forgets him at once. A man who sees the place an enemy should be, with no enemy there, drops that contact's sureness to a third.

### Hearing

Sounds make suspected contacts, never confirmed ones. A rifle shot is heard up to 500 m, a machine gun 900 m, running men 40 m, a tank 300 m, all with a position error that grows with distance (about 5 m plus 8% of the range, as Agreed). A sound starts the contact at sureness 0.3 to 0.5, louder and nearer being surer. Each new sound from the same place refreshes it and shrinks the error by a third. A machine gun firing for a minute from one hedge becomes a well-placed suspected contact without anyone seeing it.

### Calling out

Men share what they know by shouting, and shouting takes time and only carries so far.

- When a man sees a new enemy, loses one, or sees one go down, he calls it out.
- The call reaches every man of his side within 40 m, half that under heavy fire, after 0.5 to 1 s. Men within 15 m always hear it. Men of other squads hear it too if they are in range.
- A man who hears a call gets a contact as **told**: sureness 0.8 of the caller's, the caller's error plus 5 m, and the grade the caller had.
- A man does not repeat a call he only heard. News travels along a line of men only as far as each one actually saw.

The squad leader's picture is simply his own memory: what he saw, heard and was called. When he plans, he plans on that. Reports to the company go by runner or radio as today, with their delays.

### Firing at a remembered spot

When his target drops out of sight, a man does not stop dead. While he is still at least half sure, he keeps firing at the spot he last saw the enemy for 3 to 6 s (a machine gunner 8 to 10 s): suppressing fire into the hedge where the man went to ground. Then he stops firing and watches the spot, weapon on it, ready. If the enemy is really still there, the bullets are real and can hit; if he has crawled away, they hit nothing. Suppressing fire ordered by the squad leader works the same way, on a spot from the leader's memory.

### Being fooled

Because each man acts on his own picture, men can be wrong. An enemy squad that slips round a flank unseen is not there for anyone until someone sees or hears it: the defenders keep facing the wrong way, and the first man to spot it calls out, the men near him turn, and the men further down the line are the last to know. A man firing at the hedge an enemy has already left is wasting rounds. A squad leader planning a flank against a position that has moved is planning against a ghost. All of this is meant to happen.

### Choosing what to shoot

The Fire part picks a target only from confirmed contacts in sight now:

- **Point blank first:** any enemy within 8 m, whatever else is going on (the reflex).
- Otherwise score each one: how dangerous he is (machine gun 2, anti-tank team against a tank 2, rifleman 1, squad leader 1.3) × his chance to hit him × closeness, × 1.5 if that enemy is firing at him, × 1.2 if firing at his mates, × 1.3 if it is his current target.
- Never fire where a friend is within 4 m of the line to the target.
- Ammunition state limits how far and how often he fires (see Ammunition states).
- Suspected contacts are never aimed at; they are watched, or fired on only as a suppression spot.

## Morale: stress, support and resolve

Morale has a fast half and a slow half. The **fast half** decides, moment to moment, whether a man is too frightened to follow orders: his danger against his tolerance, as Agreed in the Core AI Spec. The **slow half** decides how his will to fight drains away over a battle and when he breaks: stress against support and resolve. Both are new code; together they replace today's morale, suppression, risk tolerance and cohesion.

### The numbers on every man

| Number | Range | Speed | What it is |
| --- | --- | --- | --- |
| **Bravery** | 40 to 95 | Fixed | Built in when he is made: a bell curve around 72, most men near average (Agreed); veterans +8 |
| **Resolve** | about 0.6 to 1.6 | Fixed for the battle | Bravery ÷ 72, × 1.15 for a veteran, × 1.2 for a squad leader or officer |
| **Suppression** | 0 to 100 | Fast | Fire passing close right now |
| **Danger** | 0 up | Each look | How much harm he is in right now |
| **Tolerance** | 0 up | Each look | How much danger he will take before survival takes over |
| **Stress** | 0 up | Each look | Everything wearing on him right now |
| **Nerve** | 0 to his bravery | Slow | His will to fight; starts at his bravery |

### Suppression

Each near miss adds its weapon's fear weight (rifle 6, machine gun 10, mortar burst 35, shell burst 50, grenade 45; Agreed that each weapon has its own). Fire from a shooter he did not know about counts double (surprise). Fire while he is hidden in woods, crops or smoke counts × 0.75 (concealment). Two seconds after the last near miss it fades by 10 a second.

### Danger and tolerance: the fast half

**Danger** is worked out on every look:

- suppression × 1.3, reduced by up to half by cover that faces the fire, and × 1.3 if the fire comes from his side or behind (more than 70° off the way his cover faces);
- plus up to 25 for a known enemy within 60 m (more the closer);
- plus 25 for an enemy tank within 200 m with no anti-tank weapon of his side within 50 m (halved with his own tank within 40 m);
- plus 8 if no mate is within 15 m;
- plus 20 if he is surrounded (see the next section).

**Tolerance** is: his nerve, plus 8 with a leader near (his sergeant or any officer within 30 m, or a veteran within 20 m, as Agreed), minus 30 × the share of his squad that is down, minus 10 if he is lightly wounded and still fighting (open question 1), minus 15 if his ammunition is empty.

While danger is under tolerance, he follows his orders. Over 0.6 of it he is **shaken** (aims 20% worse). Past it he is **pinned**: survival takes over until danger falls back under 0.8 of tolerance. Which survival reaction he picks comes from his situation (Agreed):

| Reaction | When |
| --- | --- |
| Go to ground | His spot already protects him at least 0.6 against the fire |
| Crawl to cover | A cover point at least 0.25 better within 8 m |
| Fall back to cover | Better cover within 40 m that is no nearer the enemy |
| Run to the rear | No cover in reach, danger at least 1.6 × tolerance, and the fire not so heavy that standing up is death |
| Freeze | No cover in reach, danger not that high |
| Surrender | Cornered, with someone to surrender to (see below) |

### Stress, support and resolve: the slow half

**Stress** is added up on every look from these terms:

| Term | How it is measured | Adds |
| --- | --- | --- |
| Fire on him | Suppression ÷ 2 | 0 to 50 |
| Mates hit near him | Each man of his side killed or wounded within 25 m in the last 60 s, fading over that minute | 10 each, at most 40 |
| His own wound | Lightly wounded and still fighting (only if open question 1 is answered yes) | 15 |
| Ammunition | Sparing / critical / empty | 5 / 15 / 30 |
| Outnumbered | Known fit enemy within 150 m against fit friends within 150 m; nothing until the enemy outnumbers him | 10 × (ratio − 1), at most 30 |
| Fire from many directions | The spread of directions fire has come from in the last 20 s: nothing under 90°, rising to the full amount at 180° | 0 to 20 |
| Squad losses | Share of his squad dead, wounded, broken or captured | up to 40 |
| Enemy tank | Within 200 m with no anti-tank weapon of his side within 50 m | 25 |
| Enemy on top of him | A known enemy within 15 m | 20 |
| No leader | His squad has lost its leader and nobody has taken over yet | 10 |
| Surrounded / way back cut | See the next section | 40 / 30 |
| Fighting back | He is firing from cover at a confirmed enemy | − 15 |

**Support** eases it: each fit mate within 25 m counts 1, within 10 m counts 2, up to 8 in all; a leader or veteran near adds 3; his own side's tank within 40 m adds 3. Ease is 1 + 0.1 × support, so a man in a tight, led squad (support 11) takes stress at less than half the rate of a man alone.

**Resolve** is the man himself (table above).

**How nerve drains.** Every man has a stress threshold of 25 × his resolve. Stress under it does nothing. Above it, nerve drains each second by:

> 0.02 × (stress − threshold) ÷ (ease × resolve)

**How nerve recovers.** While stress is under his threshold, nerve comes back by 0.3 a second, +0.3 in good cover, +0.3 with a leader near, and +3 at once each time he sees an enemy go down. It never goes above his bravery.

**Breaking.** When his nerve falls under 15 he **breaks**: the Rally part takes him back to the squad's rally point (about 110 m to the rear, out of the enemy's sight if the ground offers it), at a jog, not a sprint, so pursuers can catch him. He rallies there once his nerve is back over 40 and no known enemy is within 80 m. When half a squad has broken, every other man in it takes +30 stress for 30 s: squads tend to go together, but it comes out of the men, not a squad switch.

### Worked example

Private Hale: bravery 72 (resolve 1.0, threshold 25, nerve 72). He is in a hedge with four mates within 25 m, two of them within 10 m, sergeant near: support 6 + 3 = 9, ease 1.9.

- An MG he had not seen opens from 300 m. Suppression climbs to 60 (surprise doubled it). Stress: fire 30, nothing else = 30. Five over threshold: nerve drains 0.02 × 5 ÷ 1.9 = 0.05 a second. Barely anything.
- A mate beside him is hit, then another. Stress: 30 + 20 + squad losses (2 of 8, 10) = 60. Drain 0.02 × 35 ÷ 1.9 = 0.37 a second. In a minute his nerve is down to 50.
- The sergeant is hit and the squad has no leader. Support drops to 4, ease 1.4. Stress 60 + 10 for no leader + 5 more for the third man down = 75. Drain 0.02 × 50 ÷ 1.4 = 0.71 a second. In 50 s he breaks, unless he can fire back: spotting the MG and firing at it from his hedge takes 15 off his stress and slows the drain by a third, which may be enough for a new leader to take over.

The same man alone, outnumbered, with fire from two sides, breaks in well under a minute; the same man in a full, led squad behind a wall, trading fire, holds for many minutes. That spread is the point.

## Surrounded and way back cut

Two situations are not just more stress. Each is a sharp step towards breaking, and each counts as "no way out" for surrender. They are what make pockets and encirclements collapse, and they fit the organic front (Agreed): nobody draws a pocket, it simply happens to the men inside it.

### Surrounded

Worked out on each look, from his own picture only:

1. Take the directions, from him, of every confirmed or suspected enemy he knows within 300 m, and of every shot fired at him in the last 20 s.
2. Find the widest gap between neighbouring directions. The rest of the circle is the **threat arc**.
3. He is **surrounded** when the threat arc is 240° or more **and** no fit man of his side is within 50 m in the gap (a friend in the gap means a way out).

Surrounded adds 20 to his danger and 40 to his stress, and lowers his tolerance by 10. It stops when the arc shrinks under 200°, so he doesn't flicker at the line.

### Way back cut

Worked out every 2 s for each man on his squad's way back (the squad's rally point, or failing that the nearest group of his side):

1. Draw the straight line from him to the way back.
2. His **way back is cut** when a confirmed enemy he knows is within 30 m of that line, between him and it, or the line runs through more than 50 m of open ground a known enemy machine gun can see.

Way back cut adds 30 to his stress. A man with his way back cut never picks "run to the rear" as a survival reaction (he freezes, goes to ground or holds to the last instead), and a broken man with his way back cut looks for another way out before running into the enemy.

### What the squad sees

The squad leader is a man like the others, so his own surrounded and way-back-cut tests feed his plan: a leader who finds himself surrounded switches the squad's plan to recover (break out towards the gap) or to holding in place, by the plan rules in "The squad". This replaces today's squad-level flanked and cut-off flags.

### Surrender: only to someone

A man surrenders only when all of these hold (Agreed: surrender exists; the details here are Default):

1. He is pinned or broken. A steady or shaken man never surrenders, nor does a man committed to an assault.
2. **Someone to surrender to:** an enemy within 30 m who can see him, fit to fight (a tank counts, a truck doesn't). With no enemy at hand he routs, freezes or holds to the last instead, however hopeless it is.
3. **No way out**, any one of: surrounded, way back cut, ammunition empty, no fit mate within 20 m, or no cover he could reach.

Then on each decision there is a 35% chance he gives up, so a cornered group doesn't all throw up their hands on the same tick. When one man gives up, men of his side within 15 m who are also pinned or broken, with an enemy watching them, may give up with him (each rolls once, 50%). Steady men nearby fight on. What happens to a prisoner is under "The wounded, medics and prisoners".

## Ammunition states

Each man counts his own rounds (Agreed). Rather than many separate rules keyed to percentages, his ammunition is in one of five states, and each state sets how he fires, whether he goes looking for more, and how much it weighs on him. Each line has a margin: he drops to a lower state at the line, but only climbs back once he is 5 points of his load above it, so he never flips back and forth.

| State | Share of his load | How he fires | Goes for more? | Stress |
| --- | --- | --- | --- | --- |
| **Plenty** | over 70% | Freely, out to his weapon's range, covering fire when asked | No | 0 |
| **Steady** | 45 to 70% | Normally, but no covering fire at spots further than 200 m | No | 0 |
| **Sparing** | 20 to 45% | Only at confirmed targets within 150 m, or anyone firing at him; slower rate; suppressing only if the squad leader orders it | Takes from a mate or crate if one is within 15 m and quiet | 5 |
| **Critical** | 1 to 20% | Only at targets within 80 m with a fair chance to hit, or a man firing at him; never suppressing | Yes, within 40 m, from a mate with plenty, a crate or a fallen man | 15 |
| **Empty** | 0 | Can't fire; grenades and hand to hand only | Yes, first thing | 30, and − 15 tolerance |

- **Holding fire still wins.** A squad told to hold fire (an ambush, rules of engagement) holds whatever its state, apart from self-defence within 30 m.
- **Taking from mates.** A man in a state of plenty can hand over a third of what he carries, down to steady; it takes both of them 5 s. A fallen man's rounds can be taken in 5 s. Crates come from carrying parties and depots (supply stays as it is).
- **Machine guns** count belts the same way, and the gun team's loaders carry the spare belts, so a gun whose loaders are down goes to critical fast.
- **Grenades and smoke** are counted separately and do not set the state.

## The wounded, medics and prisoners

Today a wounded or surrendered man simply leaves the fight. In the new brain he stays on the field as a man the others react to: dragged out, treated, carried back, captured, escorted, sometimes freed. The Core AI Spec left medics and carrying the wounded "for later" (Agreed, Q6); this is that later. The Agreed rule that a wounded man stops fighting and takes no more orders still holds.

### What a hit does

Every hit that does not kill outright leaves him in one of two states:

| State | Share of non-fatal hits | What he can do | If untreated |
| --- | --- | --- | --- |
| **Walking wounded** | 40% | Stops fighting; walks back on his own to his company's aid post if his way back is not cut, otherwise crawls to cover within 6 m and waits | Nothing worse happens |
| **Badly wounded** | 60% | Can't walk; crawls to cover within 6 m if he can, then lies there calling for a medic | Dies after 5 to 20 minutes (drawn when he is hit) |

Both count as lost to their side for the battle (Agreed). A wounded man is never deliberately shot again. His cries ("Medic!") are a call-out: every man within 40 m knows where he is.

### Getting him out of the fire

- The **mate-down reflex** drags a man hit in the open into cover (see Reflexes).
- When his squad is not in contact, two men of it carry a badly wounded man back to the aid post (Escort part), at walking pace. They are out of the fight for the trip there and back, which is the real cost of casualties.

### Medics

- Each company has **two medics**, with its HQ. They carry no rifle and never fire.
- A medic hears every call for a medic in his company (call-outs, plus the squad's report to company). He goes to the nearest badly wounded man first, then walking wounded who could not get back.
- He goes only while his own danger is under his tolerance, crawling the last stretch if fire is landing near. Medics get +10 tolerance for this (they are chosen for nerve).
- **Treating** takes 30 to 90 s. A treated badly wounded man no longer dies, and waits to be carried back; a treated walking wounded man walks back.
- The **aid post** is at company HQ. Men who reach it are safe and out of the battle.
- Whether treated men go back to the fight within the same battle is open question 2. Until Jimmy answers, they don't.

### Prisoners

- A man who surrenders drops his weapon and stands with his hands up where he is. He is never shot at again.
- When the capturing squad is not in contact, its squad leader sends one man to take each group of up to four prisoners back to his company's HQ (Escort). Until then they stay put, hands up.
- At the HQ prisoners are out of the battle and counted as captured.
- **Freed:** if men of the prisoner's side come within 30 m of him while no enemy fit to fight is within 30 m of him, he is free. He has no weapon, so he goes back to his squad's rally point, picks up a weapon if one is there or at any fallen man on the way, and counts as his side's again. An escort who is fired on drops to the ground with his prisoners, and that is often when they are freed.
- Whether prisoners should be taken back at all, or simply leave the battle as now, is open question 3. This design takes them back.

## The squad: a plan that sticks

The fire-and-manoeuvre doctrine lives in the squad, not in each man. The squad leader is a soldier with the same brain as everyone else, plus one more job: he turns the squad's order into a **plan**, a short series of steps, and gives each team its place and its task for the current step. Each man then only needs to know his team, his place and his job; whether he gets there crawling or running, and whether he ducks on the way, is his own business.

### Who is in a squad

| Role | Usually | Job |
| --- | --- | --- |
| **Squad leader** | 1 | Plans, places the teams, calls targets, asks company for help |
| **Gun team** | Gunner, loader, 1 to 2 riflemen | The base of fire: pins the enemy |
| **Rifle team** | The rest, 4 to 6 | The manoeuvre element: moves, flanks, assaults |
| Second in command | Leads the gun team | Takes over if the leader falls |
| Smoke carriers | Leader + 1 rifleman | Carry the squad's two smoke grenades |

### Plan steps

Each order has its own steps. The leader is always in exactly one step.

| Order | Steps, in order |
| --- | --- |
| **Attack** a place | Approach → Fix → Flank → Assault → Consolidate |
| **Advance** to a place | Approach → (contact) Fix, or Break contact if too strong → Approach again → Occupy |
| **Hold** a place | Occupy → Defend or Ambush → Counter (retake a lost spot) |
| **Suppress** a place | Approach the support position → Suppress |
| Any order | **Recover**: when hurt, the squad goes to cover, regroups and reckons up; then picks up the order again or reports it can't |

| Step | Gun team | Rifle team | Moves on when | Fails when |
| --- | --- | --- | --- | --- |
| **Approach** | Bounds with the rifle team | Bounds with the gun team | First contact, or arrived | — |
| **Fix** | Takes a firing position and pins the enemy | Takes cover, adds fire | Enemy pinned (no fire from it for 4 s) and a covered flank route exists → Flank; enemy pinned within 60 m → Assault | Squad loses a third of its men → Recover |
| **Flank** | Keeps the enemy pinned | Moves round by the route the leader planned, to 50 m off the enemy's side | Rifle team in place → Assault | Rifle team pinned or halved → Recover |
| **Assault** | Fires until the rifle team is 25 m out, then lifts and follows | Rushes in, grenades at 30 m, fires on the move | Position clear → Consolidate | Assault stalls for 20 s → Recover |
| **Consolidate** | Faces the likely counterattack | Clears the position, takes cover in it | Quiet for 30 s → Defend (hold what was taken) | — |
| **Defend** | Covers the most likely approach | Spreads into the best cover in the area | (stays) | Can't hold: fewer than 40% fit, or surrounded → Recover |
| **Ambush** | Lies still, holds fire | Lies still, holds fire | Enemy within 50 m, or within 100 m and past his closest point, or the squad is seen, fired on or loses a man (Agreed) → Defend | — |
| **Recover** | Gets to cover | Gets to cover | Quiet for 20 s and at least half fit → back to the order's step; otherwise reports "can't" to company and holds | — |

### Keep, switch or wait

Today's tactics are picked fresh on every think from a chain of conditions, which makes squads twitch between them. The new leader commits. Each time he thinks (every 1.5 s in contact), he weighs three choices:

- **Keep going** with the step: scored by how well it is working (enemy fire on the squad falling, teams reaching their places).
- **Switch** to another step: scored by how strongly its "moves on" or "fails" condition holds.
- **Wait**: scored when something he needs is a few seconds off (smoke thickening, the other team arriving, covering fire not yet on).

A switch only happens when it has won **three thinks in a row** (about 4.5 s), so a single lucky moment doesn't change the plan. Three things switch at once without the wait: the leader finds himself surrounded, the position is taken, or a new order arrives. Every switch writes one line in the log with its reason ("2nd Squad: enemy pinned, flanking left by the ditch").

### Route, formation and stopping point

The squad leader decides these (Agreed, Q2):

- **Route:** planned on the map's cover and the ground he believes the enemy can see (from his own picture), favouring hedges, ditches, woods and dead ground.
- **Formation:** column on roads and in woods, a wedge across open ground with no enemy known, a line facing the enemy once in contact.
- **Stopping point:** each bound ends on a line of cover the leader picks ahead, at most 40 m on (25 m under close fire).

### Bounding: three styles

One team always covers while the other moves (Agreed: nobody crosses open ground uncovered if the squad can help it).

| Style | How | When |
| --- | --- | --- |
| **Successive** | Team A moves to the next cover line; Team B moves up level with it; repeat | Under close fire: slow, but both teams are never far apart |
| **Leapfrog** | Team A moves; Team B moves past A to the cover line beyond; repeat | Advancing with good cover and no close fire: faster |
| **Peel** | The man furthest forward runs back past the others to the rear of the line, then the next, and so on | Breaking contact under fire |

### Covering fire on request

Before a team or a man crosses more than 15 m of ground a known enemy can see, the leader names who covers: the other team, or the nearest two men in firing positions. The movers wait until the coverers are firing on the threat (or on its remembered spot), up to 5 s, then go. Each coverer runs the Cover me part until the movers arrive.

### If the leader falls

The squad has no leader for 15 s (stress for every man, see Morale). Then the second in command takes over, or if he is down, the steadiest man left (highest nerve, veterans first). He plans from his own picture, which may be worse than his old leader's, and starts in Recover before picking up the order. (Default, as in the Core AI Spec.)

### Habits under a Hold

With no new orders, a holding squad moves to better cover within 60 m (never forward), goes back to its post after a fight, and digs in after 3 minutes of quiet (Agreed: men dig in on their own after a while).

### Room and stairwell clearing

Left out for now. Our fights are in fields, woods and villages on large maps seen from above.

## How we know it works

A brain that only looks right in one screenshot is not done. Each part is checked four ways: a test that pins its rule, a drill scenario that shows it on screen, a realism measure over many battles, and the speed report.

### Tests (one file per part)

| Test | Passes when |
| --- | --- |
| Clocks | Men in a Contact squad never wait for the budget; a quiet squad's men spot an enemy about as soon as an alert squad's over 200 trials |
| Walls between steps | Look changes nothing but memory; act changes no activity except to mark it done |
| Reflex order | A grenade landing pulls a man out of dragging a mate; a broken man never drags |
| Grenade | Men within 8 m who saw it dive; throw-backs happen only within 2 m and only when steady |
| Memory fades | A rifleman out of sight is forgotten after about a minute; a dug-in MG only when its spot is seen empty |
| Call-outs | A man 60 m from the caller does not learn of the enemy; a man 10 m away does, about 0.5 to 1 s later |
| Fooled | An enemy squad that flanks unseen draws no fire and no facing change until someone sees or hears it |
| Remembered spot | A man whose target ducks out of sight fires at the spot for 3 to 6 s, then watches it |
| Stress | The worked example in Morale gives the same numbers |
| Support | The same fire breaks a lone man at least three times sooner than a man in a full, led squad |
| Surrounded | Enemies on three sides with no friend in the gap mark him surrounded; a friend in the gap clears it |
| Surrender | Never with no enemy within 30 m who sees him; never a steady man; a cornered group does not all give up on one tick |
| Ammo states | A man at the line between two states does not flip back and forth |
| Plan sticks | A squad attacking a pinned enemy switches step at most once per 4.5 s, except for the three instant switches |
| Wounded | A badly wounded man left untreated dies in 5 to 20 minutes; a treated one does not |
| Determinism | Two runs of the same seed and orders give the same state fingerprint tick for tick |

### Drills to watch

Small scenarios that show one behaviour, for Jimmy to watch in the game: a grenade into a trench, an MG ambush on a squad crossing a field, a flank the defenders don't see coming, a squad cut off in a farm, a medic working under fire, a squad attack from Approach to Consolidate. Each drill page says what you should see.

### Realism measures

The realism suite (100 battles a scenario) keeps its current measures and adds these, each with a target range:

| Measure | Target |
| --- | --- |
| Squad plan switches per squad-minute in contact | 0.5 to 2 |
| Rounds fired at spots with no enemy, share of all rounds | 15 to 40% |
| Men hit while dragging or treating, share of draggers and medics | 5 to 25% |
| Surrenders with no enemy within 30 m | 0 |
| Men who break while in a full, led squad vs alone | alone at least twice as often |
| Time for a surrounded group to break or surrender | 1 to 5 minutes |
| Defenders who turn to face an unseen flank before it fires | under 20% |

### Speed budget

- 1,000 men a side must still run at least 10 times real time headless (the stress scenario), and the four-hour rail battalion battle must not take longer than it does today.
- The speed report shows look, decide and act, and each part, separately; any part over 10% of the tick needs a reason.
- Long runs (battalion battles, 100-battle suites) go on Jimmy's PC, as today.

## Build order and where it goes in the code

**Jimmy (12 December 2026): "We are going to build slowly up from the AI."** The soldier brain is built first, on its own, before anything else exists around it. Then the squad on top of it, then the company, then the battalion, vehicles and logistics, one layer at a time, each layer proven before the next starts. The new brain does not plug into today's game: today's AI is scrapped, and probably most of today's build with it. The file names below are a suggested layout for the new code, not changes to the old.

### Suggested layout, against today's files

| Today | Replaced by |
| --- | --- |
| `AI/SoldierBrain.cs` | `Soldier/Brain.cs` (the chooser), `Soldier/Parts/*.cs`, `Soldier/Reflexes/*.cs` |
| `AI/SquadBrain.cs`, `SquadBrain.Ambush.cs`, `.Routes.cs`, `.StandingOrders.cs` | `Soldier/Squad/Plan.cs`, `Soldier/Squad/Steps/*.cs`, `Soldier/Squad/Bounding.cs` |
| `Combat/Battle.Perception.cs`, `Battle.Hearing.cs`, squad and side sightings in `Units/SideKnowledge.cs` | `Soldier/Memory.cs` (each man's contacts), `Soldier/CallOuts.cs`, `Soldier/Senses.cs` |
| `Combat/Battle.Morale.cs`, `Battle.Cohesion.cs` | `Soldier/Morale.cs` (fast and slow halves), `Soldier/Encirclement.cs` |
| `Combat/Battle.Surrender.cs` | `Soldier/Parts/Surrender.cs`, `Soldier/Prisoners.cs` |
| Ammunition rules spread across files | `Soldier/Ammo.cs` |
| (nothing) | `Soldier/Casualties.cs`, `Soldier/Parts/Medic.cs`, `Soldier/Parts/Escort.cs` |
| `Activity LOD` in `Battle.Activity.cs` | `Soldier/Clocks.cs` |

### Building up from the soldier

- **Bottom up.** Soldier first, then squad, then company and battalion (see the commanders and messages design), then vehicles, then logistics and works. Each layer gets its own detailed design and is built only when the layer under it works.
- **A test field, not the game.** While only soldiers and squads exist, they are tried on small test maps with orders written into the scenario by hand ("2nd Squad: take the farm at 00:30"), standing in for the commanders that don't exist yet. Those scripted orders are thrown away when the company layer is built.
- **No adapters to the old code.** Nothing new talks to today's commanders, tanks or supply.
- **Whatever the rebuild keeps** of the map, physics, replays and drawing (see the provisional Stays list) is used as it is; whatever it doesn't, is rebuilt simply enough to test the brain on.

### Build steps, one PR each

Each step comes with its docs page, tests and a drill on the test field, and is not started until the step before it works. Long runs on Jimmy's PC.

1. **One man.** Clocks, the chooser, activities, cover points, his memory (seen only), and the parts Fire, Take cover and Watch. One man against a target range and a few scripted enemies: he finds cover, fires, remembers, forgets.
2. **His fear.** Suppression, danger and tolerance, stress, support and resolve, the Survive and Rally parts. A man under an MG goes to ground, crawls, breaks and rallies, for reasons the panel shows.
3. **Hearing and calling out**, firing at remembered spots. Several men who share what they see by shouting, and can be fooled.
4. **Reflexes** and smoke grenades.
5. **Ammunition states** and fetching ammunition.
6. **The squad.** Squad leader, teams, plan steps, keep-switch-wait, three bounding styles, covering fire on request, the leader falling, ambushes, digging. Squad against squad on the test field, with hand-written orders.
7. **Surrounded, way back cut and surrender.**
8. **The wounded, medics and prisoners** (as Jimmy answers the open questions).
9. **Switches and measuring:** every part switchable, timed in the speed report, and a realism suite with targets set from history.
10. **Ready for the next layer:** many squads at once within the speed budget. Only then does the company layer start (see the commanders and messages design).

## Open questions for Jimmy

Answer here in a comment or in the project chat. All open questions of the rewrite are also gathered in one place: [Open questions for the rewrite](open-questions.md). Until answered, the Default in brackets is what the design does. In the Core AI Spec these are open questions 18 to 24, in the same order.

1. **Lightly wounded men.** Should a lightly wounded man keep fighting, more frightened and less steady? You agreed on 2 December that any wounded man stops fighting, so this design keeps that. (Default: no, every wound takes him out.)
2. **Treated men.** After a medic treats a man, can he go back to the fight in the same battle? (Default: no, he goes to the aid post and is out.)
3. **Prisoners.** Walk them back to the capturing side's HQ, and let them be freed if their side retakes the ground, or just remove them from the battle as today? (Default: walk them back, and they can be freed.)
4. **Throwing grenades back.** Keep it as a rare reflex of a steady man? (Default: yes, 20% within 2 m, 35% for a veteran.)
5. **Hand to hand.** Should men fight hand to hand within 3 m when a weapon is empty or the enemy is in their trench? (Default: yes.)
6. **Medics.** Two per company, unarmed, treated like any other man by enemy fire? (Default: yes.)
7. **Where to build.** A fresh project for the rebuild, taking over only what proves useful (maybe the map and ballistics), or start inside today's repository and clear it out? (Default: a fresh project, since most of today's build is likely scrapped.)
