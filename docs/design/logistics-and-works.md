# Ground War: Logistics and Works Design

> Repo copy of the Claude Doc "Ground War: Logistics and Works Design" (https://claude.ai/artifact/BA5P64qy1KE6Pn93hxhaJY), 12 December 2026. If the two differ, the Claude Doc wins and this
> file should be updated to match. Nothing in it is built yet. Part of the AI rewrite: see also
> [soldier brain](soldier-brain.md), [commanders and messages](commanders-and-messages.md), [vehicles](vehicles.md),
> [logistics and works](logistics-and-works.md) and the [Core AI Spec](core-ai-spec.md).

## Purpose, requirements and what this replaces

**Status (Jimmy, 12 Dec 2026): to be reworked.** "I also think that logistics needs to be reworked, not sure how yet." Jimmy chose (12 Dec 2026): park it and keep supply simple for now. Each squad has an ammo number (tanks ammo and fuel) that refills slowly within a set distance of its company HQ, and company HQs refill from the rail hub the same way; no trucks, depots or carrying parties; a unit cut off from its HQ stops refilling. The real logistics design waits until the new squads have been watched fighting; a flowing supply network or a player-run logistics game are the candidates then. The rest of this doc is a parked draft and is not to be built. This doc designs, from scratch, everything that keeps a battalion fighting over hours: supply, carrying parties, the casualty chain, units cut off from their side, digging in and field works, and what the player builds. It is the fourth design of the AI rewrite, after the [soldier brain](soldier-brain.md), [commanders and messages](commanders-and-messages.md) and [vehicles](vehicles.md) designs. Nothing here is built yet. It replaces today's depots' decisions, carrying parties, cut-off squads heading home, digging, positions deepening, trenches and wire. No code is carried over.

The idea in one line: **logistics is men walking.** Every load, every stretcher, every spade of earth is moved by a man with the soldier brain, on ground that can be fired on. What the player sees in the rear is as alive as the front.

### Requirements this design must meet

Jimmy's decisions, from the Logistics and Fortification design doc and the Core AI Spec:

- **Five supply types:** soldier (rations, water), ammunition, medical, mechanical (parts, fuel, tools), building (wire, timber, sandbags).
- **Player tools:** logistics, building sites, frontline fortifications.
- **AI commanders and squads build simple works themselves; the player plans advanced works.**
- **Each side's main base is its rail hub;** everything enters and leaves through it. Trains are backstory only: never seen or hit, and the railway can't be cut (Agreed).
- **Fortifications decay if not supplied** (Agreed, Q14).
- **Positions deepen the longer they are held and supplied** (Agreed).
- **Men dig in on their own after a while** with no orders (Agreed, Q7).
- **Supply caps readiness;** attacks run out of steam (Agreed).
- **Squads cut off from their side try to get back** (Agreed).
- **Out-of-fuel tanks are recovered when fuel is brought** (Agreed, Q15). **Trucks are the first soft vehicle** (Agreed, Q17).

### Rules for this design

- **Need is a belief.** No one in the rear knows what a squad needs except from its reports. "The line to the depot is cut" is something someone believes from his picture, not a fact read from the map.
- **Bookkeeping is not AI.** How much is in a depot is a number; who decides to send it, and who carries it, is AI.
- Everything below is **Default** unless marked. Ideas in our own words and numbers; determinism stays.

## The rear

Everything a side has enters at its rail hub and walks or drives forward from there; the wounded come back the same roads.

```
Rail hub depot (battalion HQ) --trucks--> forward dumps --carrying parties--> companies / squads
Rail hub aid station <--ambulances/trucks-- collecting point <--stretcher bearers-- wounded at the front
```

| Place | Where | Holds | Run by |
| --- | --- | --- | --- |
| **Rail hub depot** | At the rail hub (the battalion HQ) | Stocks of all five supply types; topped up from the rail on a schedule set by the scenario (trains are backstory: stock just appears) | The battalion quartermaster |
| **Company supply point** | Set by the company commander 300 to 800 m behind his company, in cover, on a track a truck can reach; moved when the company moves far | A small stock, refilled by truck from the hub | The company quartermaster sergeant |
| **Company aid post** | Beside company HQ | The two medics' supplies; wounded waiting to go back | The medics |
| **Dressing station** | At the rail hub | Wounded out of the battle | (No AI: men who arrive are safe) |
| **Building sites** | Where the player places them (see the last section) | Building supplies for works nearby | The engineers |

Stocks are numbers (bookkeeping). Every movement between places is men or trucks the AI runs, with all their delays and dangers.

## The five supply types

Each type is carried by men, used by men, and missed by men in a way the soldier brain feels.

| Type | What it is | Who uses it, how fast | Running short does |
| --- | --- | --- | --- |
| **Soldier** | Rations and water | Every man, one day's worth over 24 hours; a man carries a day's worth | After a day without, tiredness recovers at half rate and readiness is capped at 60%; after two, nerve recovery halves too |
| **Ammunition** | Rifle and MG rounds, grenades, mortar bombs, anti-tank rounds, tank rounds | By firing; a rifleman's load lasts a hard 20 to 40 minutes of fighting | The soldier design's ammunition states: sparing, critical, empty, with their stress and firing limits |
| **Medical** | Dressings, morphine, stretchers | By the medics, one unit per man treated | Medics with none can't treat: badly wounded men die on their clocks |
| **Mechanical** | Fuel, spare parts, tools | Tanks and trucks by driving and idling; parts by repairs | Vehicles immobilised; repairs impossible |
| **Building** | Wire, timber, sandbags, pickets | Works: deepening holes past a scrape, trenches, wire belts, upkeep | Holes can't be deepened and wear back to scrapes; works decay (Agreed) |

**Readiness** (Agreed: supply caps it) is each unit's fitness to attack, worked out from fit men, nerve, tiredness, ammunition state and rations. The commanders design uses it to decide who can be sent.

## Asking: how need travels up

Nobody in the rear can see a rifleman's pouches. Need travels up the chain as messages, with the same delays as everything else.

1. **The man.** His ammunition state drops to sparing or worse. He first takes from mates nearby (soldier design, Fetch ammo).
2. **The squad leader** adds up his men's states on each think. When a third of his men are sparing or worse, or any type of the squad's (grenades, MG belts, anti-tank rounds) is critical, he puts a **supply request** in his next situation report (or sends it at once, urgent, if the squad is in contact and critical).
3. **The company commander** hears it, with its delay. He passes it to his quartermaster sergeant, who either sends from the company supply point or asks the battalion quartermaster.
4. **The battalion quartermaster** at the hub sends trucks to company supply points.

Rations and building supplies are asked for the same way, on a slower clock (each situation report carries the squad's ration state; a squad told to dig in asks for building supplies when it starts).

**What a request carries:** who, where they are (as last reported), what and how much, and how urgent. When it arrives, the squad may have moved, and the carrying party has to find it like a runner does.

## The quartermaster: who decides what goes where

Two new thinkers run supply: a **quartermaster sergeant** at each company supply point and a **battalion quartermaster** at the hub. Both are men with the soldier brain and a picture (commanders design), plus this job. They think every 30 s and at once when a request arrives.

### The company quartermaster sergeant

1. **Sorts requests** by urgency: squads in contact and critical first, then sparing, then routine (rations, building).
2. **Checks the way.** From his picture: is the route from the supply point to the squad watched by believed enemy? A route with a believed enemy within 60 m of it is **closed**; one within 200 m is **dangerous** (send at night later; for now, send fewer men, by the most covered way).
3. **Sends a carrying party** for each request he can fill: how many men, what they carry, the route, and "come straight back".
4. **Asks the battalion quartermaster** for what his point runs short of, and for a truck to move the supply point if the company has moved more than 800 m from it.
5. **Reports can't** to the company commander when a squad can't be reached (closed route), so the captain can weigh it (a squad that can't be supplied is a squad to pull back).

### The battalion quartermaster

1. Keeps each company supply point stocked: a truck goes when a point falls under half of any type, by the safest road (vehicles design: truck drivers).
2. Sends fuel to tanks that report empty, by truck if the road to them is safe, otherwise a carrying party with cans (Agreed, Q15).
3. Sends medical supplies forward with each truck and brings wounded back on the return trip.
4. Tells the battalion commander when hub stocks of any type fall under a quarter, which counts against readiness for the whole battalion.

### Personality

Quartermasters have the commander traits. A **cautious** one waits for safe routes and lets squads run lower; a **bold** one sends parties down dangerous routes and loses more carriers. Neither ever knows exactly what is at the front.

## Carrying parties as men

A carrying party is a small group (2 to 6 men) from the company's HQ and supply point, with the soldier brain and a short order: take this load to that squad, come back.

- **Load:** each man carries one load: 600 rifle rounds, or 4 MG belts, or 12 grenades, or a day's rations for 8 men, or 2 fuel cans, or a roll of wire with pickets. Loaded men walk at three quarters of normal pace and can't run far.
- **Route:** planned like a runner's, by cover and by ground his side holds, from the party leader's picture.
- **Under fire:** they are soldiers: they go to ground, crawl, wait, and only fire back in self-defence (rules of engagement: return fire only). A man who is hit drops his load where he falls; another can pick it up.
- **Finding the squad:** they go to where the squad was last reported, then ask men of their side nearby (from those men's memory), like a runner.
- **Handing over:** at the squad, loads are shared out to the men who need them most (5 s per man). The squad leader's next report says the squad is resupplied.
- **Coming back:** with wounded walking with them if there are any, then waiting at the supply point for the next job.
- **Lost parties:** a party that has not come back in twice its expected time is reported missing by the quartermaster sergeant; its loads count as lost.

Carrying parties are never counted as fighting strength and are never sent to attack. They are exactly what an enemy who gets round a flank finds and shoots, and that is part of the war.

## Casualties: from the field to the rear

The soldier design covers the first minutes after a man is hit: the mate-down reflex drags him to cover, a company medic treats him, walking wounded walk back. This section is the rest of the chain.

| Stage | Who | Where to | How long |
| --- | --- | --- | --- |
| Dragged to cover | A mate (reflex) | Nearest cover within 15 m | Seconds |
| Treated | A company medic | Where he lies | 30 to 90 s |
| Carried back | Two men of his squad when it is out of contact, or a carrying party on its way back | Company aid post | Walking pace with a stretcher (about half normal) |
| Taken to the rear | A truck on its return trip from the supply point, or walked if he can | Dressing station at the hub | As the truck drives |

- **Medical supplies** run out at the aid post if not sent forward: medics without them can't treat, and the badly wounded die on their clocks (soldier design).
- **The aid post is not safe** if the front moves onto it; the medics and wounded there are men like any other, and can be captured.
- **Counting:** a man is lost to his side for the battle once wounded (Agreed), whether or not he reaches the rear. Whether treated men come back is open question 2 of the soldier design.
- **What the player sees:** stretcher parties walking back, trucks with wounded, a casualty count per company with how many are at the aid post, on the way, and safe.

## Cut off

A unit is **cut off** when, in its own leader's picture, every route back to its supply point is closed (a believed enemy within 60 m of it). It is a belief: a squad can think itself cut off when it is not, or not know it is.

- **For each man**, the soldier design's way-back-cut test already adds stress and changes his survival reactions.
- **For the squad:** the squad leader reports cut off (if he can get a message out: radio, or a runner who may not make it). Supply stops reaching it, so its ammunition and rations run down.
- **What the company commander does:** if he believes it, he can try to open the way (a counterattack on the blocking enemy, fire on it), tell the squad to hold, or tell it to break out.
- **Breaking out on its own:** a squad with no orders (it can't hear from its company) that has been cut off for 10 minutes, or whose ammunition is critical, makes for its own side on its own: its leader picks the route with the fewest believed enemy, aiming 30 m behind the nearest group of his side he believes is supplied, and moves by bounds with its leader's plan steps (Break contact, Approach). This is the Agreed rule that cut-off squads try to get back.
- **Surrendering:** cut off counts as no way out for surrender (soldier design), so cornered men in a pocket may give up when an enemy is at hand.

No unit is ever told "you are cut off" by the game. A pocket is something men find themselves in, believe, and act on.

## Digging in

Digging is the soldier's Dig part (soldier design), driven by the rules here. A hole is a cover point the man makes himself.

### When men dig

- **Ordered:** a squad whose order is Hold, Screen or Defend digs once it is in place and nothing has happened near it for 10 s. A company commander tells squads to dig when he holds ground his picture marks as contested.
- **On their own** (Agreed, Q7): a squad holding where it ended up, with no new order and no fire near it for 3 minutes, digs.
- **Never under fire:** a man drops the spade the moment fire lands near him, and picks it up again after 20 s of quiet.
- **Shifts:** after the first holes are done, a squad holding for a long time digs in shifts, half the men digging and half watching, so it is never all heads down.

### How deep

| Stage | Protection | Takes one man | Needs |
| --- | --- | --- | --- |
| **Scrape** | 0.5 | 3 minutes | Nothing |
| **Foxhole** | 0.75 | 15 more minutes | Nothing |
| **Deep foxhole** | up to 0.9, deepening slowly over an hour while he holds it (Agreed) | the rest of the hour | Building supplies (timber for the sides) |

Digging tires a man like marching does (soldier design: tiredness). Hard ground (the map's rocky or built-up patches) takes twice as long; woods take half again as long (roots).

### Holes decay

A hole nobody is in loses depth and, after an hour empty, caves in (Agreed). A held hole whose squad is out of building supplies wears back to a foxhole over an hour (Agreed: fortifications need supply). Shell bursts within 3 m collapse a hole to a scrape.

### Holes in the enemy's picture

A hole or trench seen by an enemy becomes a **dug-in** contact in his picture, remembered until someone sees it empty (soldier design: memory by kind). Spotting one man in a dug-in position shows the outline of the position he is in.

## Field works: wire, trenches, upkeep and decay

Simple works are built by squads on their own; advanced works are planned by the player and built by engineers (Agreed). Both follow the same rules once they exist.

### What squads build by themselves

Once most of a squad's holes are deep foxholes and it has building supplies:

1. **A wire belt** 30 to 40 m in front of its holes, across the ground the enemy is believed to come from. Two men go out to lay it, under the cover of the rest; it takes 20 minutes and a roll of wire per 25 m. The men laying it are exposed, and a careful squad leader waits for a quiet spell.
2. **Trench** joining its holes, a stretch at a time, so men can move between posts under cover. 30 minutes per 10 m for two men.
3. **An MG pit** for its gun, with a firing step and overhead cover against splinters.

### Upkeep

Every work costs building supplies to keep (Agreed): wire needs mending, trench sides need revetting. A squad's works use a share of its building supplies each hour. Without supplies, wire sags (less of an obstacle), trenches crumble back to holes, and pits lose their cover, over a few hours.

### Shells and wire

- A shell bursting on wire cuts a gap. A heavy barrage cuts many.
- **Attackers at wire** stop and cut a gap: 20 s for a 3 m gap, by a man who is exposed while he does it. Attackers whose picture holds a known gap go for it instead of cutting a new one.
- **Defenders** mend gaps they know of when it is quiet (one man, 5 minutes per gap, a roll of wire).
- A gap is a fact on the ground; knowing it is there is a belief.

### What decays, and how fast

| Work | Left empty | Held, no building supplies | Shelled |
| --- | --- | --- | --- |
| Deep foxhole | Back to scrape over an hour, then caves in | Back to foxhole over an hour | Burst within 3 m: scrape |
| Trench | Crumbles to a ditch over 3 hours | Crumbles over 6 hours | Burst on it: that stretch becomes a crater |
| Wire | Stays, sagging | Sags over a few hours | Gap cut |
| MG pit | Loses its cover over 2 hours | Over 4 hours | Burst within 3 m: destroyed |

## What the player builds and plans

The player's tools are logistics, building sites and frontline fortifications (Agreed). He never carries a crate or digs a hole himself; he decides where effort goes, and AI men do the work.

### Logistics orders

- **Priorities:** the player sets which companies come first for each supply type ("ammunition to B Company first"). Quartermasters sort requests by it.
- **Supply points:** he can tell a company where to put its supply point, or leave it to the company commander.
- **Routes:** he can mark a road or track as the supply route; trucks and parties prefer it while their pictures say it is safe.

### Building sites

A **building site** is a place the player marks for a job, stocked with building supplies by truck from the hub. Jobs:

| Job | Built by | Does |
| --- | --- | --- |
| **Trench line** (drawn by the player as a path) | Engineers, helped by quiet squads nearby | A connected trench along the path, with fire bays |
| **Wire obstacle** (drawn as a path) | Engineers | A wire belt along the path |
| **Bunker** | Engineers | A covered position for an MG or squad: strong against shells and bullets, slow to build |
| **Anti-tank ditch** (drawn as a path) | Engineers | Stops tanks; men can cross slowly |
| **Gun position** | Engineers and the gun crews | A dug-in site for a battery or mortar section (Agreed: the player builds artillery sites) |
| **Supply dump** | The quartermaster's men | A forward stock, nearer the front than the hub |

### Engineers

Each company has a few engineers (Agreed). They are soldiers with the soldier brain and an extra part, Build, that works through the player's jobs in the order he set, nearest first. They build only out of contact and stop under fire. Quiet squads within 100 m of a site lend half their men to it when the player marks the job as "all hands".

### What the player sees

Each job's progress, what it is waiting for (supplies, quiet, men), and the works his side has built, wearing down where they are not supplied. Works the enemy has built appear only as his side has seen them.

## How we know it works, and build order

### Build order

Built slowly up from the AI (Jimmy, 12 December 2026). Digging comes with the soldier and squad layer; everything else here needs the company layer (quartermasters, reports) and comes after it, with trucks from the vehicles design. Each step with its docs page, tests and a drill.

1. **Digging in** (with the soldier layer): when men dig, depth stages, decay, holes in the enemy's picture.
2. **Stocks and places:** the hub depot, company supply points, aid posts, the five supply types and what running short does.
3. **Asking:** supply requests in squad reports.
4. **Carrying parties** and the company quartermaster sergeant.
5. **The casualty chain** past the medic: stretchers, the aid post, the trip back.
6. **The battalion quartermaster and trucks.**
7. **Cut off,** reports and breaking out.
8. **Field works by squads:** wire, trench, MG pits, upkeep, shells and wire, cutting and mending gaps.
9. **The player's tools:** priorities, supply points, routes, building sites, engineers, advanced works.

### Tests

| Test | Passes when |
| --- | --- |
| Need is a belief | A squad whose reports never arrive is never resupplied, however short it really is |
| Request travels | A squad going sparing gets a carrying party only after its report reaches the quartermaster sergeant |
| Closed route | A route with a believed enemy within 60 m gets no party; the sergeant reports can't |
| Party under fire | A party fired on goes to ground and returns fire only in self-defence; a hit man drops his load |
| Wounded clock | A badly wounded man with no medical supplies at the aid post dies on his clock |
| Break out | A squad cut off with no orders for 10 minutes makes for the nearest supplied group of its side |
| Dig rules | Men never dig while fire lands near them; a squad left alone for 3 minutes starts digging |
| Decay | An empty deep foxhole is back to a scrape in about an hour; a held one without building supplies wears to a foxhole |
| Wire | Attackers cut a gap in about 20 s; attackers who know a gap use it |

### Realism measures

| Measure | Target |
| --- | --- |
| Share of carrying parties that take casualties, in a battle with contact | 5 to 25% |
| Time from a squad going critical to being resupplied, open route | 5 to 20 minutes |
| Share of badly wounded who reach the aid post | 50 to 80% |
| Squads that run out of rifle ammunition in a four-hour hold | under 10% when routes are open |

## Open questions for Jimmy

All open questions of the rewrite are also gathered in one place: [Open questions for the rewrite](open-questions.md). Until answered, the Default in brackets is what the design does.

1. **Quartermasters.** A company quartermaster sergeant and a battalion quartermaster as new AI thinkers who decide what goes where? (Default: yes.)
2. **Company supply points** 300 to 800 m behind each company, refilled by truck? (Default: yes.)
3. **Rations.** Should running out of food and water matter within a battle (after a day)? Battles are usually hours long. (Default: yes, but only felt in long battles.)
4. **Player's advanced works.** Trench lines, wire, bunkers, anti-tank ditches, gun positions and supply dumps, built by engineers at building sites? Anything to add or drop? (Default: that list.)
5. **Mines.** Not in any design yet. Add them as a player work later? (Default: no, not for now.)
6. **All hands.** Should quiet squads help build the player's works when he asks? (Default: yes, half their men.)
7. **Night.** Some of this (carrying parties, wire laying) is what armies did at night. Night is listed as later in the design doc; keep it later? (Default: yes.)
