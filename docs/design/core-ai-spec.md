# Core AI spec: the soldier's brain

> This is the design spec for the soldier-level AI, written 29 November 2026 after Jimmy redefined the core AI
> from scratch. The living copy is the Claude Doc "Ground War: Core AI Spec" (linked from the design docs index);
> if the two differ, the Claude Doc wins and this file should be updated to match.
> This page describes what the game **should** do. The pages in [docs/systems](../systems) describe what is
> **built** today. The gap list at the end says where they differ.
>
> Updated 29 November 2026 (later the same day): added Defaults for surprise fire, holding fire, order leashes,
> memory length, how commanders read local strength, and how the brain scales to huge maps (time scale, level of
> detail, route planning, zoom ladder).
>
> Updated again 29 November 2026: added Defaults from the Halo Wars study (goals stacked in tiers that resume after
> an interruption, a two-part squad plan with the arrival worked out late, marching at the slowest man's pace,
> "firing at me" in target choice, rules of engagement on orders, a softer leash, shared company orders, enemy groups
> in the commander's picture, a retreat check on attacks, squads in contact always thinking on time, and a separate
> random stream for cosmetic effects).
>
> Updated again 29 November 2026: Jimmy agreed four rules after the Gates of Hell, Foxhole and Hearts of Iron IV
> studies: firing gives a man's position away, each weapon has its own fear weight (artillery both kills and
> terrifies), cover protects less the closer the enemy is, and fortifications decay if they are not supplied.
>
> Updated again 29 November 2026: Jimmy agreed the rest of the study suggestions except a drawn front line (the front
> must form by itself): suspected and confirmed contacts, a point-blank threat first, company commanders on the
> strength map, readiness and preparation in the attack decision, attacks that run out of steam, supply capping
> readiness, positions that deepen while held, and patrols sent to suspected contacts.
>
> Updated again 29 November 2026: Jimmy asked for the same rules to apply to vehicles. Added a Vehicles section:
> the crew's survival is the vehicle's baseline drive, danger is judged from what can actually hurt it, hull-down
> and reverse-out-of-sight as its cover, fuel and ammunition, vehicles and infantry together, and soft vehicles.
>
> Updated 30 November 2026: Jimmy answered open questions 14 to 17. Crews are braver inside a tank and ordinary
> infantry once out of it; a tank out of fuel is immobilised but recovered when fuel is brought to it; infantry do not
> ride on tanks; trucks are the first soft vehicle.
>
> Updated 2 December 2026: Jimmy answered open questions 1 to 13. All five reactions past tolerance exist, surrender
> included; the squad leader decides route, formation, stopping point and who covers and who moves; men hold fire to
> save ammunition; most men sit near average bravery; officers and veterans count as a leader nearby; the four old
> defaults (wounds, low ammunition, succession, impossible plans) are agreed; men dig in on their own after a while with
> no orders; hearing gives a rough position; real time scale; the four-rung zoom ladder (tentatively); and a separate
> [Presentation](presentation.md) design doc. The weighting of local strength and whether the player sets rules of
> engagement stay Defaults.

> Updated 12 December 2026: Jimmy asked to zoom back in and rebuild the soldier level from scratch on the ideas in the
> Defilade reference: "a total rewrite of the current AI we have, not a modification." The detailed design is
> [Soldier brain design](soldier-brain.md); a short section below says what it adds. Jimmy then widened it: anything
> that touched the AI is redone, and the game is built up again from the soldier. The other designs of the rewrite are
> [Commanders and messages](commanders-and-messages.md), [Vehicles](vehicles.md) and
> [Logistics and works](logistics-and-works.md). Every open question from them (including 13 and 18 to 24 below) is
> gathered in [Open questions for the rewrite](open-questions.md).

## Purpose and status

This spec defines the soldier-level brain of Ground War: how one man decides what to do, and how squads of such men
end up forming and holding a front. It was redefined from scratch with Jimmy in November 2026 because the first
version was defined too loosely. It covers the soldier and his squad leader, not the company or battalion commanders.

It replaces the soldier section of the How the AI Works design doc. Where the two disagree, this spec wins.

Three kinds of statement appear below:

- **Agreed**: decided by Jimmy. Code must follow it.
- **Default**: proposed by Claude because Jimmy was unsure. Build it this way until Jimmy says otherwise.
- **Open question**: not settled. Do not build a final answer; ask Jimmy first.

## Core theme: watching a war

**Agreed.** The player should feel they are watching a war, and above all watching frontlines form. The inspiration
is Foxhole: a front is not drawn by anyone, it appears where two sides meet, contest the ground and dig in to hold it.

Everything in this spec serves that feeling. Soldiers who care about staying alive, who take cover, trade fire, and
hold the best ground they can find will, in numbers, produce a believable line. The spectacle comes from the line
bending, breaking and reforming on its own, not from scripted moments.

## The soldier

### Baseline drive: stay alive

**Agreed.** Each soldier thinks for himself. His baseline drive is self-preservation. Orders, his squad and the
objective all pull on him, but staying alive is the default he falls back to whenever nothing else outweighs it.

### What he decides from

**Agreed.** Every decision is made from his own situation:

| Input | What it means |
| --- | --- |
| His location | Where he stands, the ground under him, how exposed he is |
| Cover near him | Distance to each piece of cover and which side of him it lies on (towards or away from the enemy) |
| Cover rating | How well that cover protects him from where the fire is coming from |
| Direction of fire | Where incoming fire comes from: front, flank or rear |
| Teammates' positions | Where his squad mates are, whether he is alone, whether they are moving or covering |
| Orders | The squad's current objective and the leader's plan for reaching it |

Cover is always rated against the direction of fire. A wall that protects from the front is worthless against fire
from the flank.

### Senses and memory

**Agreed.** A soldier knows only what he senses himself plus what his squad shares:

- **Sight**: what he can see from where he is.
- **Hearing**: gunfire and movement he can hear, which tells him roughly where, not exactly who.
- **Squad-shared information**: what his squad mates have seen or heard and called out.
- **Memory**: he remembers where he last saw an enemy, and keeps acting on that position after the enemy drops out of sight.

No soldier ever reads the true enemy positions. Everything he does works from this picture, including its mistakes.

**Agreed (2 Dec 2026, open question 9).** Hearing gives a rough position, not only a direction: the error grows with
distance (in the prototype about 5 m plus 8% of the range). It is never a sighting.

**Default.** How long something is remembered depends on what it is. Fixed things (a bunker, an MG nest, a dug-in
position) are remembered for the whole battle until someone sees they are gone. A moving squad is remembered for a
few minutes. Ground he has just looked at stays "recently seen" for a short while after he looks away, then fades.

**Default.** A fixed position is forgotten only when someone looks at the spot and finds it empty, not after a set
time. Spotting one man of a dug-in position reveals its outline (where its trenches or foxholes are, not who is in
them), which rewards scouting.

**Agreed (29 Nov 2026).** Firing gives a man's position away. After he fires, the enemy can mark where he is for a
short while. Heavier weapons are seen and heard from further off and stay marked longer: a machine gun more than a
rifle, a mortar or gun more than a machine gun. Silenced weapons give away little. Running, aiming and throwing a
grenade also expose a hidden man briefly. This is the price of opening fire, and the reason a hidden squad holds it.

**Agreed (29 Nov 2026).** Knowledge comes in two grades. A **suspected** contact has only been heard or vaguely
reported: a rough place and no strength. A **confirmed** contact has been seen. Soldiers and commanders keep the two
apart. Men fire at confirmed enemies and watch or search towards suspected ones, and a commander treats a suspected
group as uncertain until someone sees it.

### Risk tolerance

**Agreed.** Each soldier has a risk tolerance: how much danger he will accept before self-preservation takes over.
It varies between men (some are built braver than others) and shifts during battle with:

- his own wounds;
- the health of his squad (losses around him);
- whether a leader is nearby;
- how the battle is going around him.

Danger is judged from the inputs above: how much fire, from which direction, how good his cover is against it, how
close the enemy is and how alone he is.

**Agreed (2 Dec 2026, open question 4).** "Most should be average." Built-in bravery sits on a bell curve: most men
close to average, only a few clearly brave or clearly shaky (about one in twenty each way in the prototype).

**Agreed (2 Dec 2026, open question 5).** "A leader nearby" is not only the squad leader: **officers** and
**veterans** count too. **Default:** a veteran is a soldier with a simple veteran trait: about one man in ten, braver
than most, and steadying to the men around him the way a sergeant is. There are no named soldiers; a veteran is just a
trait.

**Default.** Three refinements to how danger is felt:

- **Surprise.** Fire from a shooter he did not know about counts several times more than fire from an enemy he
  already knew was there. Ambushes and flank fire break men; a long, expected firefight wears them down slowly.
- **Concealment.** Being hidden (woods, crops, smoke) lowers how frightening incoming fire is, not only how likely it
  is to hit. A man who believes he cannot be seen holds on longer.
- **Recovery.** Fear drains only after a quiet spell with no fire near him. It does not recover while rounds are
  still landing close.

**Agreed (29 Nov 2026).** Each weapon has its own fear weight, separate from how deadly it is. Artillery does both:
it kills, and it frightens men far beyond what it kills, pinning and breaking whole squads. Rifles frighten little,
machine guns more, mortars and guns most. Men who hear shells coming drop flat, which cuts the harm from blast.

### When danger exceeds tolerance

**Agreed.** Survival beats orders when danger is high. What he does then depends on the situation, not on a fixed
rule. The worked example: his order says advance, he is under heavy fire, and the only cover is behind him. He falls
back to that cover, even though it means giving up ground.

**Agreed (2 Dec 2026, open question 1).** Jimmy: "all". A man past his tolerance has five reactions, chosen from his
situation: **go to ground** where he is, **crawl** to nearby cover, **freeze**, **run to the rear**, and
**surrender**. Surrender exists now.

**Default.** How each is chosen:

- **Go to ground** when the spot he is on already protects him well against the fire.
- **Crawl** to better cover a few metres away; **fall back** to better cover behind him if that is the nearest (the
  worked example above).
- **Freeze** when there is no cover in reach and the danger is not overwhelming.
- **Run to the rear** when there is no cover in reach and the danger is far past his tolerance: he gets up and runs
  back towards his own side until he finds cover or the fire stops. He is not broken; once safe he comes back under
  his orders.
- **Surrender** only when he is cornered: the enemy is close (a few tens of metres) and can see him, he is pinned or
  broken, and he has no way out (no cover to crawl or fall back to, or he is out of ammunition, or his squad around
  him is gone). Men nearby who are just as cornered may give up with him. A man who has surrendered drops his weapon,
  takes no further part, is never shot at again and counts as lost to his side, like a man killed.

When danger drops back under his tolerance, his orders take over again.

**Default.** A man whose nerve has broken falls back, but not at a sprint: he moves slowly enough that pursuers can
catch him, and he is easy to overrun or capture (with surrender in, a broken man the enemy catches up with gives
himself up).

**Default.** His goals are stacked in tiers, highest first: **stay alive**, then **the objective and his leader's
plan for it**, then **standing habits** (contest from the best cover, go back to his post after a fight). A higher
tier takes over from a lower one while it lasts. The lower goal is not dropped: it is set aside and picks up again
by itself when the higher one is done. So a man who dives for cover in the middle of an advance carries on with the
advance once the danger passes, without anyone ordering it again.

## Fighting

### Targets and holding fire

**Agreed.** Each soldier picks his own targets from what he knows. He sometimes holds fire: for example to stay
hidden, to wait for a better shot, or because firing would give away his position.

**Agreed (2 Dec 2026, open question 3).** Men also hold fire to save ammunition, on their own judgement, not only on
the leader's word. **Default:** the less he has left, the closer the enemy must be and the better the shot before he
fires: with plenty he shoots at anything in range; at half his load he begins to let long, poor shots go; nearly out,
he waits for the enemy to come close. A man being fired on still shoots back at the man firing at him.

**Default.** A squad that is concealed and has no attack order holds fire until the enemy comes close or it is
spotted, then opens up together. This turns any quiet squad in woods or a hedge into a natural ambush.

**Default.** A soldier keeps shooting at a target he is about to put down rather than switching to a new one each
time he looks around.

**Default.** In choosing a target, a man who is firing at him pulls hardest, ahead of a closer or easier target.
That follows from self-preservation: the man trying to kill you is the one you deal with first.

**Agreed (29 Nov 2026).** One thing outranks the man firing at him: an enemy a few metres away. At point-blank range
he is the most immediate threat, whoever else is shooting.

**Default.** A field commander can attach **rules of engagement** to an order: **hold fire**, **return fire only**,
or **fire at will** (the normal case). The squad follows them without needing a new order. Jimmy was unsure whether
the player can set them too (open question 13, 2 Dec 2026: "idk"), so for now only the AI commanders set them; that
part stays open.

### Cover up close

**Agreed (29 Nov 2026).** Cover protects less the closer the enemy is. Against a distant shooter it gives its full
worth; within a few metres it is worth little, because he can fire over, around or into it. This holds in most
cases; exceptions such as a bunker's firing slit are left to tuning. Close assaults therefore clear positions instead
of stalling into point-blank firefights.

### Fire and movement

**Agreed.** Men cover each other. Some fire to keep the enemy's heads down while others move. Nobody crosses open
ground without someone covering him if the squad can help it.

### Ammunition

**Agreed (2 Dec 2026, open question 6).** Each soldier tracks his own ammunition. As it runs low he becomes more cautious and shoots less, saving
rounds for clear targets. Out of ammunition, he stops firing and his risk tolerance drops. Resupply belongs to the
logistics system and is not part of this spec.

### Wounds

**Agreed (2 Dec 2026, open question 6).** A wounded man stops fighting and seeks cover. He no longer takes orders or fires. Medics, buddy aid and
carrying the wounded are left for later.

Wounds also lower the risk tolerance of the men around him (see Risk tolerance). A lightly wounded man who keeps
fighting is not part of the default.

## Orders and the squad leader

### Orders are objectives, not scripts

**Agreed.** Orders work like capture points in Battlefield: "take this farm", "hold this hedge line". An order says
what, never how. Each soldier chooses how he gets there and how he survives on the way.

**Default.** Every objective carries a **leash**: a radius around it. Inside the leash the squad fights its own way,
chasing, flanking or shifting cover as it sees fit. Outside the leash it comes back. A hold order has a short leash;
an attack order a longer one. After driving off a local enemy push, a squad returns to its position.

**Default.** The leash has three parts so squads don't twitch at its edge: a **notice distance** (how close an enemy
must come before an idle squad reacts), the **leash** itself (how far from its post it will follow), and a small
**dead zone** around the post where it doesn't bother moving. After a chase it waits a short while before walking
back.

**Default.** A squad whose men are badly shaken cannot count as holding or taking an objective. Ground is only won by
men steady enough to stay on it.

### Chain of command

**Agreed.** Orders come down from the field commanders (company level and above). The squad leader turns the
objective into a plan for his squad, and each soldier carries out his part while looking after himself.

| Level | Decides |
| --- | --- |
| Field commander | The objective, and whether to hold and dig in |
| Squad leader | How the squad reaches the objective |
| Soldier | His own route, cover, targets and when to move, inside the leader's plan |

**Agreed (2 Dec 2026, open question 2).** The squad leader's plan decides the **route**, the **formation**, the
**stopping point**, and **who covers and who moves**. Nothing more, nothing less: each man still picks his own cover,
targets and moment inside it.

**Default.** The squad leader's plan has two parts, made at two different times:

1. **When the order arrives**: the route and the travel formation. On the way the men hold loose places in it.
2. **Late, near the objective** (when the leading men come within fighting range of it, or the squad reaches the
   last leg of its route): the stopping point and who goes where, worked out from what the squad can see then.

Orders in Ground War are written on old information and arrive late; working out the arrival late means an order
based on a stale picture still ends in a sensible position.

**Default.** A group on the march moves at the pace of its slowest man (or vehicle). Men who have fallen behind their
place hurry, men ahead of it ease off, so the group arrives together instead of strung out. A company that moves
infantry, carriers and guns together splits them into march groups by kind and speed.

**Default.** A company task is one **shared order** held by every squad carrying it out. It counts as done only when
the last squad has reported done, so the commander knows when the whole company has finished (and learns it with the
usual report delay).

**Agreed (30 Nov 2026).** Jimmy: "the hub is the HQ." On a map with main bases, battalion HQ is the side's rail hub and
never moves. Every order starts there and every report ends there, so order delay is measured from the hub. The win
rule is unchanged (destroy the enemy HQ), so taking the enemy's hub wins: enemy soldiers at its centre with none of the
owner's for 15 seconds. The hub's fall also cuts that side off from supplies, fuel and trains
([The rail hub is the HQ](../systems/hub-is-the-hq.md)).

### If the squad leader dies

**Agreed (2 Dec 2026, open question 6).** The next most senior man takes over after a short delay. During the delay the squad has no plan, and
each man falls back on his own judgement and the last orders he heard.

### If the plan is impossible

**Agreed (2 Dec 2026, open question 6).** If the squad leader judges the objective cannot be reached, he picks a fallback (for example the best
cover short of the objective) and radios up to his field commander to say so. He does not wait for an answer before
taking the fallback. Radio messages are delayed, as all orders and reports are in Ground War.

## Frontlines

### How a front forms

**Agreed.** A front forms when both sides contest the same ground and dig in to hold it. Nobody draws it. It is the
line where two sets of soldiers, each seeking the best cover they can hold, meet and stop.

**Agreed (29 Nov 2026).** The front is never drawn, by commanders or by the game. No one plans it as a line or cuts it
into sectors. It forms by itself wherever squads holding the best cover they can find meet the enemy and stop.
Commanders judge strength around places and enemy groups, never along a line.

### Who decides to dig in

**Agreed.** The field commander decides when to hold and dig in.

**Agreed (2 Dec 2026, open question 7).** Soldiers also dig in **on their own** after a while with no orders. This
replaces the earlier line that soldiers never decide it themselves. **Default:** a squad left on a spot with no new
order, and no enemy firing on it, starts scraping foxholes after a few minutes of quiet, the same holes an ordered
hold would dig. An order to move, or fire coming in, stops the digging. A field commander's hold order still starts
it at once.

**Agreed (29 Nov 2026).** A held position deepens the longer it is held and supplied: foxholes become trenches and wire
is added. Left alone or unsupplied, it decays (see below).

### Fortifications need supply

**Agreed (29 Nov 2026).** Fortifications decay if they are not supplied. Every dug position, wire belt and bunker
needs upkeep from the supply chain (building supplies). Cut off or neglected, it starts to fall apart after a while
and is eventually lost. A front held far from its supply wears down, so cutting the enemy's supply weakens his line
before any attack. The supply side is in the Logistics and Fortification design doc.

### With no new orders

**Agreed.** When soldiers have no new orders, they contest the ground they are on from the best cover available.
They do not wander, retreat or stand idle in the open. This is what keeps a front alive between attacks.

### What moves a front

**Agreed.** A front moves mainly on local strength, where one side is stronger at that point. In order of weight:

1. Manpower
2. Equipment
3. Supply routes
4. Armour
5. Artillery

**Default (2 Dec 2026, open question 8).** Jimmy was unsure ("idk"), so the weighting stays the prototype's working
one and is tunable in `data/rules.json` (`strength`): a man counts 1, a machine gun 3, a tank 8, mortars 6 and guns
12 on the side that has them; supply caps readiness rather than adding strength. Change it when battles show it is
wrong.

### How commanders read local strength

**Default.** Field commanders, not soldiers, judge local strength:

- Each commander keeps a coarse **strength map** of his sector, built only from reports reaching him: his own men,
  heavy weapons, armour, supply and artillery against what he believes the enemy has, weighted in the order above.
  Delayed or wrong reports give a wrong map, and he acts on it.
- The front, as he sees it, is where that balance tips from his side to the enemy's.
- He proposes attacks where his side is clearly stronger, and launches one only when his local advantage clears a
  **threshold**.
- **Failure makes him careful.** Each failed attack on the same ground raises his threshold there and makes him wait
  before trying again. This gives stalemates and stops endless repeated assaults on a position that keeps winning.
- Commanders differ by **personality** (cautious, aggressive, methodical), which only changes their thresholds and
  weights, not how they think.
- Squads with no task follow standing rules: contest from the best cover, return to post after a fight, help a
  neighbouring squad that is under pressure.
- **He thinks in enemy groups, not single sightings.** Reports are clustered into known enemy groups, each with a
  centre, an estimated strength and when it was last seen. Groups that overlap merge; a group nobody can account for
  any more fades. These groups are what he scores, attacks and defends against.
- **Attacks keep checking.** While an attack is under way he compares his strength near the target with the enemy's
  there, and calls it off and pulls back to the nearest friendly position when the ratio drops below a floor.
- **"Go and look"** is one of his tasks: send a patrol to where an enemy group was last seen.

**Agreed (29 Nov 2026).** More rules for commanders:

- **Company commanders use the strength map too.** Each reads the ground around his own company from the same kind of
  reports, instead of a private loss estimate.
- **Readiness, not only odds.** An attack needs a local advantage and companies fit to make it: nerve, ammunition and
  tiredness all count. A commander will not throw a spent company in, even at good odds.
- **Preparation pays.** An attack goes better the longer it was prepared: ground scouted, artillery registered, men in
  place and settled. Changing the plan again and again throws that away.
- **Attacks run out of steam.** Marching tires men, and taking ground tires them more. An attack weakens as it goes
  and stops on its own when it is spent, which helps a front settle where both sides are worn out.
- **Supply caps readiness.** A company short of supply cannot reach full readiness, however long it rests. Squads cut
  off from their side try to get back to friendly lines.
- **Patrols go to suspected contacts.** "Go and look" is sent to suspected contacts and to enemy groups that have
  faded, to confirm or clear them.

## Vehicles

**Agreed (29 Nov 2026).** Jimmy: "apply what we have to vehicles". Every rule above holds for vehicles too, read
through the eyes of the crew. Where a rule only needs translating, it is marked **Agreed (carried over)**; where the
vehicle needs its own detail, it is a **Default**.

### The crew is the brain

**Agreed (carried over).** A vehicle thinks the way a man does, because it is men: the crew. Its baseline drive is
the crew staying alive. Orders, the platoon and the infantry it supports pull on it, but survival is what it falls
back on.

**Default.** The vehicle commander does the deciding, and the crew's nerve is his tolerance. Each crewman has his own
bravery like any soldier; the vehicle's nerve starts at the crew's average and is lowered by the same kinds of
things: men hit inside, hits on the hull, friendly vehicles brewing up nearby, being alone. A crew that loses its
commander fights on under the next man, buttoned up and more nervous.

**Agreed (30 Nov 2026, open question 14).** Jimmy: "in a tank, yes. out of a tank, no." A crew is braver than
infantry while it is inside its tank: the armour around them steadies them. The moment they are out of it (bailed out
or abandoned), each crewman has his own ordinary infantry nerve again, with no armour bonus.

### What a crew decides from

**Agreed (carried over).** The same inputs as a soldier, translated:

| Soldier input | For a vehicle |
| --- | --- |
| His location | Where the vehicle stands, the ground, how exposed its hull is |
| Cover near him | Crests to go hull-down behind, buildings and woods' edges to hide beside, dead ground to reverse into |
| Cover rating | How much of the vehicle the enemy can see and which armour faces him |
| Direction of fire | Which side the threat is on: front armour is thick, sides thinner, rear thinnest |
| Teammates' positions | Its platoon mates, and above all its own infantry nearby |
| Orders | The platoon's objective |

### Danger is what can hurt it

**Default.** A crew only fears what can get through its armour. Rifle and machine-gun fire rings off and adds
almost nothing (a little for the commander with his head out). What counts, from most to least:

- a round that got through, or men hit inside;
- a known enemy weapon that **can** get through the armour facing it from where it is: an enemy tank or anti-tank
  gun in sight, a bazooka or other close anti-tank weapon near;
- hits that bounced off (somebody is trying);
- enemy infantry close with no infantry of its own near (tank-hunters);
- being alone, far from its platoon and infantry.

**Default.** Surprise counts here as for men: a hit from a gun nobody had seen frightens far more than a duel the
crew could see coming. Being unseen (hull-down, in a wood's edge, in smoke) lowers how frightening threats are.
Nerve only recovers after a quiet spell.

### Reactions past tolerance

**Agreed (carried over).** Survival beats orders when danger is too high, and the reaction depends on the situation.

**Default.** What a crew does, in order of preference:

1. **Reverse out of sight**: back away from the threat, front armour kept towards it, until the ground, a building
   or a wood hides it. This is a vehicle's "fall back to cover behind him". It never turns its back to do so if it
   can help it.
2. **Go hull-down** if a crest is close and the threat is in front.
3. **Pull back to its own infantry** if they are behind it.
4. **Freeze** if it can't move: it fights where it stands (an immobilised tank already does this).
5. **Abandon** the vehicle when too many crew are down or it is stuck with tank-hunters on top of it (already built).

When the danger drops, it carries on with its order from where it is, as men do (goal tiers).

### Cover for a vehicle

**Default.** A vehicle's cover is the ground. **Hull-down**: behind a crest so that only the turret shows to the
enemy; a hull-down tank is much harder to hit and can only be hit on the turret front. **Hidden**: behind a building
or at a wood's edge where it can't be seen at all. When a tank halts to fight or holds ground, its commander looks
for such a spot close by, against the threats he knows, the way a soldier looks for cover against the direction of
fire.

### Firing gives it away

**Agreed (carried over).** A tank's gun is a heavy weapon: firing it marks the tank for longer and from further off
than any infantry weapon. Its engine is heard from far off when it moves. A hidden tank that holds fire stays hidden.

### Targets and holding fire

**Agreed (carried over).** The point-blank rule and "the one firing at me" pull hardest for a crew too, but only
from things that can hurt the vehicle: an enemy tank or anti-tank gun firing at it outranks everything; a rifleman
firing at it does not. A tank holding an ambush position with no attack order holds fire like a hidden squad.

### Orders are objectives

**Agreed (carried over).** A platoon is ordered to take or hold a place, never driven like a remote-controlled car.
The platoon leader picks the formation and bounds; each commander picks his own spot, his targets and when to back
off.

### Fuel and ammunition

**Agreed (carried over).** Supply matters to vehicles more than to men.

**Default.** A vehicle has fuel and main-gun rounds (armour-piercing and high explosive kept apart). Low on
ammunition, the crew save rounds for clear targets, as men do; out of armour-piercing, it avoids enemy tanks. Low on
fuel, it stops making long moves. Out of either, it reports and drives back to a depot to fill up, then returns to its
order. A vehicle that runs dry of fuel where it stands is stuck until fuel is brought up.

**Agreed (30 Nov 2026, open question 15).** Jimmy: "it is immobilized, but can be recovered if fuel can be delivered
to it." A tank that runs out of fuel in the field is immobilised: it can't move, but it still fights where it stands
if it can. It is recovered when fuel is delivered to it, by a fuel truck or a carrying party with fuel cans; then it
drives on (back to a depot to fill up properly if it is low). Its crew may still abandon it under the stuck-tank rule.

### Tiredness

**Default.** Crews tire like men, but slower when riding than marching. A tired crew is slower to load and to spot.
(Low priority; the effect is small in today's battles.)

### Vehicles and infantry

**Agreed (carried over).** A group on the march moves at the pace of its slowest man or vehicle; tanks and infantry
going to the same objective arrive together.

**Default.** Tanks and infantry need each other: tanks will not close with enemy infantry without infantry of their
own (already built), and infantry with tanks nearby feel safer against enemy tanks and machine guns. Attached tanks
keep near the infantry they support rather than racing ahead.

**Agreed (30 Nov 2026, open question 16).** Infantry do not ride on tanks. There are no tank riders.

### Soft vehicles

**Default.** Trucks, carriers and half-tracks follow the same brain with a far lower tolerance: anything that can
hurt them (machine guns, rifles at close range, shells) is a threat, and they never go looking for a fight. They
keep behind the front, back off at the first fire and unload men out of reach of the enemy. They come with
logistics (they carry supplies), not as fighting vehicles.

**Agreed (30 Nov 2026, open question 17).** Trucks come first. A truck hauls supplies (ammunition, building
supplies, rations) and fuel between depots and the squads and vehicles that need them. It is soft: rifles, machine
guns and shells can wreck it, its load is lost with it, and its driver keeps it away from the enemy. Armoured carriers
and towed guns come later.

## Scale: R.U.S.E.-sized maps

**Agreed (15 Nov 2026).** Maps are much bigger than first planned, similar to R.U.S.E. maps, with a zoom from single
soldiers out to a strategic view.

**Agreed.** Fights must play out the same whether the player is watching or not. The camera never changes what the
simulation does.

### Time and distance

**Agreed (2 Dec 2026, open question 10).** Real scale: real distances, real marching speeds, real weapon ranges. The player controls game speed
(including a fast-forward) to get through long marches and quiet hours. Distances and speeds are not compressed to
make the map feel smaller.

### Level of detail

**Default.** Each squad runs at one of three levels, chosen from its tactical situation, never from the camera:

| Level | When | What runs |
| --- | --- | --- |
| Contact | Enemy seen or heard within fighting range, under fire, or ordered to assault | The full soldier brain for every man |
| Alert | Enemy known nearby but not engaged, or holding a front | Men think less often; senses only check men nearby |
| Moving or reserve | Marching, in reserve, or far behind the front | The squad moves as one block along its route; men keep their formation places; no individual senses |

- The level is decided from simulation state only, so battles stay deterministic and replays match.
- A squad jumps to Contact the moment anything could matter (a shot within earshot, an enemy spotted nearby, a new
  order) and drops back only after a quiet spell.
- On waking, each man starts from his formation place and decides at once, so nothing visibly pops.
- **Squads in Contact always think on time.** Any limit on how much thinking is done per tick only ever delays
  Alert and Moving squads, which take turns. A big army must never react more slowly in a fight because it is big.
- Path searches share a budget per tick that is split fairly between the two sides, so one side's mass re-plan cannot
  starve the other. A squad whose route keeps failing tries a few times, then skips ahead to its next coarse
  waypoint, then reports its route as blocked.
- **Cosmetic randomness has its own stream.** Random choices that only affect what is seen or heard (voice lines,
  effects, which animation plays) never draw from the battle's random numbers, so they can never change a battle or
  break a replay.

### Route planning

**Default.** Routes are planned at three levels:

1. Commanders plan on a road and region graph (kilometres).
2. Squad leaders plan on a coarse grid of large merged areas (hundreds of metres), with routes costing more through
   ground the enemy is known to watch, so covered approaches come naturally.
3. Soldiers path on the fine 1 m grid only in a small window around them, to their next piece of cover.

Each map goes through a **bake step** when it is made, which builds the coarse graph, merged areas and cover points
once and saves them with the map. Path searches share a fixed budget per tick, so many squads re-planning at once
cannot stall the battle.

### Senses at scale

**Default.** Sight and hearing checks only run between men in nearby grid cells, and only for squads at Contact or
Alert level.

### Zoom ladder (presentation only)

**Agreed, tentatively (2 Dec 2026, open question 11: "i think").** The view has four rungs, each a band of camera height above the ground: individual soldiers, then squad
markers, then company counters, then the war-room map table (which exists today). Markers grow with height so they
stay readable, each swap is hidden in a short fade, haze or cloud, and the heights scale with the size of the map.
This is drawing only; the simulation never knows where the camera is. How battles are made readable at every rung is
in the [Presentation](presentation.md) design doc (open question 12, agreed 2 Dec 2026).

## The soldier's brain, second pass (December 2026)

**Agreed (12 Dec 2026).** Jimmy: "Time to zoom back in. I want Defilade's AI for our soldier level" and "this is a total
rewrite of the current AI we have, not a modification." The soldier and squad AI are to be rewritten from scratch. Jimmy added: "anything that touched the AI or was touched by the AI needs to be redone" (commanders,
messages, vehicles, logistics and works too; the map, physics, replays and drawing stay), and "we may need to rethink
parts of the game with the new system." The
Agreed rules in this spec are requirements the new brain must meet; today's code is not. The full design, with every
number and open question, is [Soldier brain design](soldier-brain.md). In short (all **Default** unless marked):

- **Look, decide, act** on three clocks, with walls between them; deciding is budgeted, men in contact never wait.
- **Reflexes before decisions:** grenade, incoming shells, point-blank enemy, a mate down beside him, smoke before a crossing.
- **A thin brain with parts:** the brain only chooses; each behaviour is a part with its own switch, timed and switchable in the speed report.
- **Named activities**, including popping up from high cover to fire, and a cover-point graph with claimed points.
- **Each man's own picture of the enemy**, fading by kind of enemy, shared only by calling out over a short range; men fire at remembered spots and can be fooled.
- **Morale in two halves:** danger against tolerance (as Agreed) decides pinned; stress against support and resolve drains nerve and breaks men.
- **Surrounded and way back cut** worked out for each man, as sharp steps towards breaking; surrender only to someone close who sees him.
- **Five ammunition states** with margins; men fetch rounds from mates, crates and the fallen.
- **The wounded, medics and prisoners** stay on the field: dragged, treated, carried back, escorted, freed.
- **A squad plan that sticks:** plan steps per order, keep-switch-wait over three thinks, three bounding styles, covering fire on request.

Open questions 18 to 24 below come from that design.

## Open questions for Jimmy

Answer by commenting on the Claude Doc or in the project chat.

13. **Rules of engagement.** Should the player be able to set hold fire, return fire only or fire at will on an
    order, or only the AI commanders? (2 Dec 2026: "idk". Until decided, only the AI commanders set them.)

18. **Lightly wounded men** keep fighting? (Default: no, as agreed on 2 Dec; every wound takes him out.)
19. **Treated men** go back to the fight in the same battle? (Default: no.)
20. **Prisoners** walked back to the captors' HQ and freed if their side retakes the ground? (Default: yes.)
21. **Throwing grenades back** as a rare reflex? (Default: yes.)
22. **Hand to hand** within 3 m? (Default: yes.)
23. **Medics:** two per company, unarmed, no special treatment by enemy fire? (Default: yes.)
24. **Where to build:** a fresh project for the rebuild, taking over only what proves useful (maybe the map and
    ballistics), or inside today's repository after clearing it out? (Default: a fresh project, since most of today's
    build is likely scrapped. Jimmy: "We are going to build slowly up from the AI.")

Answered: questions 1 to 12 on 2 December 2026, and 14 to 17 on 30 November 2026. Each answer is written into its
section above, marked with the date and the question number. Question 8 (weighing local strength) was answered "idk"
and stays a tunable Default.

## Gap list: prototype vs this spec

The prototype on main against this spec, updated as each piece is built (last: the long-hold drill and fast-forward, November 2026).
Gaps only; this is not a plan. Rows marked Built match the spec.

| Spec area | Prototype today | Gap |
| --- | --- | --- |
| Self-preservation as baseline | Danger against tolerance every tick; past it the man drops his orders ([Risk tolerance](../systems/risk-tolerance.md)) | Built |
| Risk tolerance per soldier | Built-in bravery on a bell curve, most men near average; tolerance = nerve + leader nearby − squad losses − no ammo ([Risk tolerance](../systems/risk-tolerance.md)). A leader nearby is his sergeant or any officer of his side within 30 m, or a veteran within 20 m; about one man in ten is a veteran, +8 braver ([Leaders and veterans](../systems/leaders-and-veterans.md)) | His own wounds don't count (wounded men are out of the fight); the wider battle only reaches him through nerve |
| Reaction depends on situation | Past tolerance he goes to ground in good cover, crawls to cover within 8 m, falls back to cover behind him, runs to the rear when far past it with no cover in reach, or freezes; cornered (an enemy within 30 m who sees him, no way out) he may surrender, and cornered men near him with him ([Surrender and running to the rear](../systems/surrender.md)) | Built. Prisoners aren't escorted or freed |
| Teammates' positions | Men keep about 5 m apart: open-ground places, not the cover next to a squad mate, keeping the interval on the move ([Squad drill](../systems/squad-drill.md)); alone counts as danger | A man doesn't weigh whether his mates are moving or covering him |
| Cover rated against direction of fire | Cover scored against known threats; danger rated against his own cover and the direction each man is shot from | Built |
| Hearing | Gunfire (500 to 900 m), running men (40 m) and moving tanks (300 m) give a rough position, never a sighting ([Hearing and holding fire](../systems/hearing-and-holding-fire.md)); incoming mortar bombs and shells are heard just before they land ([Battalion support](../systems/support-fire.md)) | The guns and mortars firing aren't heard, so nobody learns where they are |
| Memory of last-seen enemy | Sightings kept 30 s, squads within 80 m share | Matches the spec; memory length is short for a front that holds for hours |
| Holding fire | A hidden squad holding ground lies flat and still and opens up together when the enemy is within 50 m, or within 100 m and past his closest point; or when it is spotted, fired on or loses a man ([Hearing and holding fire](../systems/hearing-and-holding-fire.md)). A squad ambushed on the move assaults through or breaks contact by fire and movement ([Squad drill](../systems/squad-drill.md)) | The killing ground isn't picked beforehand; no cut-off party |
| Ammunition | Under half his load a man holds fire for closer targets, down to 80 m when nearly out, but always answers the man firing at him ([Saving ammunition](../systems/saving-ammunition.md)). Under 30% left: no covering fire, only good shots, slower fire; out of ammo lowers tolerance. A squad under 60% is sent a carrying party from its depot: real men who walk the ammunition out and can be shot on the way ([Supply](../systems/supply.md)) | Built. Grenades, mortar bombs and anti-tank rounds are not resupplied |
| Wounds | A wounded man is out of the fight and crawls to cover within 6 m if there is some ([Standing orders](../systems/standing-orders.md)) | No medics, carrying or treatment |
| Orders as objectives | Squad orders Hold, Advance, Attack, Suppress; tactics picked by if-chains ([Squad AI](../systems/squad-ai.md)) | Squad leader runs fixed tactics; soldiers choose cover and targets but not their own route |
| Squad leader succession | Next man takes over at once, squad loses morale | No delay without a plan |
| Impossible plan | Squad gives up an attack (wavering) and holds; company re-plans twice | Squad doesn't radio up a fallback itself |
| Contest ground with no orders | A squad holding a spot it chose moves to better cover within 60 m (never forward); after a fall-back it goes back to its post when quiet; out of position it moves there as a squad ([Standing orders](../systems/standing-orders.md)). A company holding ground keeps a squad back, sends it up behind a post that is pressed and counterattacks a lost post when it has the men ([Company defence](../systems/company-defence.md)) | Squads outside a company don't help a neighbour; a squad doesn't pick ground for its field of fire |
| Field commander decides dig in; men dig in on their own after a while | A squad ordered to hold digs in after 10 s of quiet; a squad holding where it ended up by itself, or in a quiet support position, digs in on its own after 3 minutes with no new order and no fire ([Digging in](../systems/digging-in.md)) | Commanders don't tie hold-and-dig-in to contested ground on their strength map |
| Front moves on local strength | The battalion commander judges local strength key point by key point ([Strength map](../systems/strength-map.md)) | None: the front is never drawn and forms where squads meet (Agreed 29 Nov 2026) |
| Surprise, concealment, recovery | Fire from an unknown shooter counts double for 4 s; woods and crops ease fear; nerve recovers only when quiet | Smoke doesn't count as concealment |
| Order leash | Squads move to and hold positions | No leash radius; shaken squads still count as holding |
| Memory by kind of thing | Soldiers keep sightings 30 s; battalion and company commanders keep enemy groups on their maps 10 minutes after the last report ([Strength map](../systems/strength-map.md)) | Soldiers don't remember fixed positions longer |
| Commander strength map | The battalion commander weighs the enemy at each key point against what he could send, attacks only at his threshold (2 to 1 by default, set by personality), and raises it after each failed attack there ([Strength map](../systems/strength-map.md)) | Company commanders keep a strength map of their own (enemy groups, seen or heard, remembered) and plan against it ([Strength map](../systems/strength-map.md#company-commanders-use-it-too)); no equipment or supply in the weighing. Readiness (rest, nerve, ammunition) and preparation are in both commanders' attack decisions ([Readiness](../systems/readiness.md)) |
| Goal tiers that resume | Survival mode drops orders while danger is high and orders take over again ([Risk tolerance](../systems/risk-tolerance.md)) | No explicit tiers; standing habits ([Standing orders](../systems/standing-orders.md)) only run under a Hold, not as their own tier; company and squad orders aren't kept and resumed after an interruption |
| Two-part squad plan, slowest-man pace | Squad tactics pick bounds and positions as they go | Arrival layout isn't worked out late as its own step; no pacing to the slowest man |
| "Firing at me" and rules of engagement | Target score favours men firing right now (×1.3). Rules of engagement (fire at will, return fire, hold fire) on a squad, set in the scenario | Not "firing at me" specifically; no AI commander sets rules of engagement yet |
| Leash parts, shared company order | Squads move to and hold positions; company tracks phases | No notice distance, dead zone or recall delay; no shared order |
| Enemy groups, retreat check, "go and look" | The battalion commander clusters sightings into enemy groups and calls off an attack whose odds fall below 0.8 to 1 ([Strength map](../systems/strength-map.md)) | Built: patrols go to suspected and faded groups, and a spot seen empty is cleared; with nothing to look at, to ground none of his men have had in view ([Patrols](../systems/patrols.md)). "Seen" is a reach round each man, not sight lines |
| Contact always on time, cosmetic stream | Squads in Contact always think on time; men in Alert and Quiet squads share a per-tick budget and take turns ([Activity LOD](../systems/activity-lod.md)). Sounds and effects in Godot use Godot's own random numbers, never the battle's | None |
| R.U.S.E.-sized maps | Maps 3 to 5 km; each squad is at Contact, Alert or Quiet, chosen from the battle, and men in quiet squads look and think less often; a quiet squad on the move marches as one block around its sergeant, with no senses for each man ([Activity LOD](../systems/activity-lod.md)); one battlefield grid for paths; one map-table zoom switch | Vehicles and guns don't join the block; one zoom rung instead of four. The map bake, commander routes on areas and roads, squad routes with watched-ground costs and the per-tick route budget exist ([Huge maps](../systems/map-bake.md)). Squad leaders plan their moves on it ([Squad routes](../systems/squad-routes.md)); company commanders give march routes on the commander level and men march faster on roads ([Commander routes](../systems/commander-routes.md)) |
| Fear weight per weapon, artillery | Each weapon sets its own fear for near misses (`data/weapons.json`); mortar and shell bursts frighten men out to 30 and 45 m. Men hear rounds coming (shells 2.5 s, mortar bombs 1.2 s ahead) and most drop flat, halving the harm from the blast; the first rounds catch men by surprise ([Battalion support](../systems/support-fire.md)). A test checks that a mortar barrage pins far more men than it hits | Built |
| Firing gives position away | Each weapon has a signature and a marked time (rifle 3 s, MG 8 to 10 s, mortar and guns 10 to 12 s). While marked a man is easy to pick out, from further off the heavier the weapon, and can't lie hidden; throwing a grenade marks him, aiming makes him easier to see, and a man just off a run can't vanish at once ([Spotting and shooting](../systems/spotting-and-shooting.md)) | Built (no silenced weapons yet) |
| Cover up close | Against bullets, cover keeps its full worth from 20 m out and 30% of it at 3 m or less (foxholes a bit more); blasts don't fade ([Close quarters](../systems/close-quarters.md)) | Built (no bunker slits yet to make exceptions for) |
| Fortifications need supply | A foxhole nobody is in loses its depth and in the end caves in ([Positions](../systems/positions.md)). Squads get building supplies from a depot (at the rail hub, which is the HQ, on maps with main bases) while no enemy stands across the line to it, brought by carrying parties of real men who walk them out, so the further out, the longer the wait; a squad out of them can't deepen its holes and the ones it holds wear back to scrapes ([Supply](../systems/supply.md)) | Trucks take loads to squads more than 500 m from the depot ([Supply trucks](../systems/trucks.md)); no convoys; depots never run dry |
| Suspected vs confirmed | Soldiers: hearing gives a rough position, never a sighting ([Hearing and holding fire](../systems/hearing-and-holding-fire.md)). The battalion commander's groups are confirmed (seen) or suspected (heard); suspected count for half and never draw artillery ([Patrols](../systems/patrols.md)) | Built: company commanders keep them apart too ([Strength map](../systems/strength-map.md#company-commanders-use-it-too)) |
| Point-blank threat first | An enemy within 8 m is a tier of his own, ahead of men firing right now ([Close quarters](../systems/close-quarters.md)) | Built |
| Attacks run out of steam, supply caps readiness | Companies report readiness and a spent company is not sent in ([Readiness](../systems/readiness.md)). Every man tires marching, more running and assaulting, more again taking ground, and rests slowly; tired men march slower (up to 25%), shoot worse and give up sooner; a squad worn out stops its attack where it is ([Tiredness](../systems/tiredness.md)) | Rations cap readiness: a company short of them can't get back to full ([Supply](../systems/supply.md)). A squad holding ground cut off from supply for ten minutes makes for friendly lines: behind the nearest squad of its side still supplied ([Supply](../systems/supply.md)) |
| Positions deepen while held | Foxholes are dug during the battle, and a man holding quiet ground keeps deepening his, from 0.75 to 0.9 protection over an hour ([Positions](../systems/positions.md)) | Built: once most of a squad's holes are deep it lays a wire belt in front and joins its holes with trenches; works need building supplies, shells cut wire, and left alone they decay ([Trenches and wire](../systems/trenches-and-wire.md)). Attackers at the enemy's wire stop and cut a gap (20 s) that anyone can then pass. Men lay wire from their holes; attackers don't yet look for a gap already cut |
| Vehicles: crew survival and danger | A tank's nerve is its crew's average bravery plus 12 for the armour round them; out of the tank each man has his own infantry nerve again ([Crew nerve](../systems/crew-nerve.md)); danger counts only hits and known weapons that can get through the armour it shows them, plus tank-hunters close and being alone; past tolerance it reverses out of the threat's sight, front first, then carries on with its order ([Crew nerve](../systems/crew-nerve.md)). It holds back from enemy infantry without its own, and the crew abandon a tank too badly hurt ([Tanks](../systems/tanks.md)). Hull-down to a gun, the crew fear it less | No report to the commander |
| Vehicles: hull-down and cover | Tanks keep their front armour towards anti-tank threats when halted. A halted tank looks within 30 m for a spot where a crest hides its hull from the main threat and its turret sees over; there it is half as easy to spot, 0.4 as easy to hit, shows only its turret front, and its crew fear that gun less ([Hull-down](../systems/hull-down.md)). Backing off, a tank reverses to a spot the threats can't see ([Crew nerve](../systems/crew-nerve.md)) | Buildings, walls and woods' edges don't hide a tank yet; approaches aren't planned to reach hull-down ground |
| Vehicles: fuel and ammunition | HE and AP rounds counted; tanks burn fuel driving and idling, and out of fuel can't move. Low on HE they fire only at clear targets; out of rounds, or low on fuel, they drive back to the nearest depot they can reach, refuel and rearm in 2 minutes and return to their order. A tank out of fuel in the field is immobilised but fights, and is recovered when fuel is brought to it: by its depot's truck if it is safe to drive there, else a carrying party with fuel cans ([Vehicle supply](../systems/vehicle-supply.md)) | Trucks bring fuel, not tank rounds; out of AP a tank doesn't avoid enemy tanks; depots never run dry |
| Vehicles and infantry | Attached tanks get a part in the company plan and hold back from infantry alone. An attached tank more than 60 m ahead of its company's advancing infantry waits for them; with our own tank within 40 m, men fear an enemy tank half as much ([Tanks and infantry](../systems/vehicle-support.md)) | Vehicles don't join the march block; no moving cover or tank riders; infantry not steadier against MGs near tanks |
| Soft vehicles | Supply trucks (Agreed 30 Nov 2026, trucks first): each depot with room for it has one; it drives supplies and fuel to squads more than 500 m out and to stranded tanks, won't go where its side knows of enemy within 300 m of the drop, turns back at the first shot, and bullets, grenades and shells can wreck it with its load ([Supply trucks](../systems/trucks.md)) | No carriers or towed guns; trucks drive the road net like tanks but don't run in convoys; the driver isn't a man of his own |
| Time and distance: fast-forward through quiet hours | Real distances and speeds. The game runs at ¼× to 8×, and 30× or 120× fast-forward (keys 7, 8). A four-hour long-hold drill on a 3 km map runs in the runner at 100 to 300 times real time, with a timeline of supply, works, cut-off squads and tanks ([Long hold](../systems/long-hold.md)) | No automatic jump over quiet spells; no day and night |
