# Core AI spec: the soldier's brain

> This is the design spec for the soldier-level AI, written 29 November 2026 after Jimmy redefined the core AI
> from scratch. The living copy is the Claude Doc "Ground War: Core AI Spec" (linked from the design docs index);
> if the two differ, the Claude Doc wins and this file should be updated to match.
> This page describes what the game **should** do. The pages in [docs/systems](../systems) describe what is
> **built** today. The gap list at the end says where they differ.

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

### Risk tolerance

**Agreed.** Each soldier has a risk tolerance: how much danger he will accept before self-preservation takes over.
It varies between men (some are built braver than others) and shifts during battle with:

- his own wounds;
- the health of his squad (losses around him);
- whether a leader is nearby;
- how the battle is going around him.

Danger is judged from the inputs above: how much fire, from which direction, how good his cover is against it, how
close the enemy is and how alone he is.

### When danger exceeds tolerance

**Agreed.** Survival beats orders when danger is high. What he does then depends on the situation, not on a fixed
rule. The worked example: his order says advance, he is under heavy fire, and the only cover is behind him. He falls
back to that cover, even though it means giving up ground.

The same logic should give other reactions in other situations: going to ground where he is if he is already in
decent cover, crawling to nearby cover, or freezing and refusing to move. Which reactions exist and how they are
chosen is partly an open question (see Open questions).

When danger drops back under his tolerance, his orders take over again.

## Fighting

### Targets and holding fire

**Agreed.** Each soldier picks his own targets from what he knows. He sometimes holds fire: for example to stay
hidden, to wait for a better shot, or because firing would give away his position. When and why he holds fire is not
fully defined (see Open questions).

### Fire and movement

**Agreed.** Men cover each other. Some fire to keep the enemy's heads down while others move. Nobody crosses open
ground without someone covering him if the squad can help it.

### Ammunition

**Default.** Each soldier tracks his own ammunition. As it runs low he becomes more cautious and shoots less, saving
rounds for clear targets. Out of ammunition, he stops firing and his risk tolerance drops. Resupply belongs to the
logistics system and is not part of this spec.

### Wounds

**Default.** A wounded man stops fighting and seeks cover. He no longer takes orders or fires. Medics, buddy aid and
carrying the wounded are left for later.

Wounds also lower the risk tolerance of the men around him (see Risk tolerance). A lightly wounded man who keeps
fighting is not part of the default.

## Orders and the squad leader

### Orders are objectives, not scripts

**Agreed.** Orders work like capture points in Battlefield: "take this farm", "hold this hedge line". An order says
what, never how. Each soldier chooses how he gets there and how he survives on the way.

### Chain of command

**Agreed.** Orders come down from the field commanders (company level and above). The squad leader turns the
objective into a plan for his squad, and each soldier carries out his part while looking after himself.

| Level | Decides |
| --- | --- |
| Field commander | The objective, and whether to hold and dig in |
| Squad leader | How the squad reaches the objective |
| Soldier | His own route, cover, targets and when to move, inside the leader's plan |

What the squad leader's plan contains is only partly decided. Likely parts are the route, the formation and the
stopping point, but Jimmy was unsure of the detail (see Open questions).

### If the squad leader dies

**Default.** The next most senior man takes over after a short delay. During the delay the squad has no plan, and
each man falls back on his own judgement and the last orders he heard.

### If the plan is impossible

**Default.** If the squad leader judges the objective cannot be reached, he picks a fallback (for example the best
cover short of the objective) and radios up to his field commander to say so. He does not wait for an answer before
taking the fallback. Radio messages are delayed, as all orders and reports are in Ground War.

## Frontlines

### How a front forms

**Agreed.** A front forms when both sides contest the same ground and dig in to hold it. Nobody draws it. It is the
line where two sets of soldiers, each seeking the best cover they can hold, meet and stop.

### Who decides to dig in

**Agreed.** The field commander decides when to hold and dig in. Soldiers do not decide that on their own.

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

How these are weighed against each other, and who measures them (soldier, squad or commander), is an open question.

## Scale: R.U.S.E.-sized maps

**Agreed (15 Nov 2026).** Maps are much bigger than first planned, similar to R.U.S.E. maps, with a zoom from single
soldiers out to a strategic view. That changes how this brain has to be built:

- **Level of detail**: every soldier cannot run the full brain every frame on a huge map. Soldiers far from any fight
  and off camera will need a cheaper mode. Fights must play out the same whether the player is watching or not, or
  the war the player sees zoomed out would not match the one up close.
- **Pathfinding**: routes are kilometres long. Long routes are likely planned at squad or commander level on a coarse
  map, and each soldier only path-finds locally to his next piece of cover.
- **Senses**: sight and hearing checks must only run between men close enough to matter.

How the cheaper mode works is an open question, and is a technical choice for Claude more than a design choice.

## Open questions for Jimmy

These are not settled. Answer by commenting on the Claude Doc or in the project chat.

1. **Reactions past tolerance.** Besides falling back to cover behind him, which reactions should a soldier have when
   danger exceeds his tolerance? Candidates: go to ground in place, crawl to nearby cover, freeze, run to the rear,
   surrender. Should surrender exist at all for now?
2. **Squad leader's plan.** What does the squad leader decide: route, formation, stopping point, who covers and who
   moves? Anything else, or less?
3. **Holding fire.** When should a soldier hold fire? To stay hidden for an ambush, to save ammo, only on the
   leader's word, or all of these?
4. **How much soldiers differ.** How wide is the built-in variation in risk tolerance? Should a few men be clearly
   brave or clearly cowardly, or should everyone sit close to average?
5. **Leaders and morale.** Does only the squad leader count as "a leader nearby", or also officers and veteran soldiers?
6. **Defaults.** Are the four defaults right: wounded men stop fighting and seek cover; low ammo makes men cautious;
   the next most senior man takes over after a short delay; the squad leader takes a fallback and radios up when the
   plan is impossible?
7. **Digging in without orders.** With no new orders, soldiers contest from the best cover. Should they also start
   digging in on their own after a while, or only when the field commander orders it?
8. **Weighing local strength.** Manpower, equipment, supply routes, armour, artillery: who judges this balance (each
   soldier from what he sees, the squad leader, or the field commander), and how does it make a front move?
9. **Sounds.** How precise is hearing? A rough direction only, or a rough position too?

## Gap list: prototype vs this spec

The prototype on main (after core AI rework step 3, PR #17) against this spec. Gaps only; this is not a plan.

| Spec area | Prototype today | Gap |
| --- | --- | --- |
| Self-preservation as baseline | Utility scores per option ([Soldier AI](../systems/soldier-ai.md)); run for cover scores 60 to 115 against follow orders 66 to 72 | No explicit danger vs tolerance check; survival only wins by score tuning |
| Risk tolerance per soldier | Morale starts 60 to 85 (sergeants +10), drops with losses, rises near the sergeant ([Morale](../systems/morale-and-suppression.md)) | No separate tolerance value; wounds to himself and changes in the battle don't shift it |
| Reaction depends on situation | Fixed states: shaken, pinned, broken (runs to rally point) | Reaction isn't chosen from the situation; no deliberate "fall back to the cover behind me" while ordered forward |
| Cover rated against direction of fire | Cover scored against known threats; won't run towards the enemy to hide | Close to spec; flanking fire is tracked per squad, not per man |
| Hearing | Muzzle flashes give a 50% sure guess of position ([Fog of war](../systems/fog-of-war.md)) | No general hearing of gunfire or movement |
| Memory of last-seen enemy | Sightings kept 30 s, squads within 80 m share | Matches the spec; memory length is short for a front that holds for hours |
| Holding fire | Never fires near a friend; otherwise fires whenever he can | No holding fire to stay hidden or for an ambush |
| Ammunition | Magazines tracked; out of ammo lowers morale | Low ammo doesn't make him cautious or shoot less |
| Wounds | A wounded man is out of the fight and drops where he is | Doesn't seek cover |
| Orders as objectives | Squad orders Hold, Advance, Attack, Suppress; tactics picked by if-chains ([Squad AI](../systems/squad-ai.md)) | Squad leader runs fixed tactics; soldiers choose cover and targets but not their own route |
| Squad leader succession | Next man takes over at once, squad loses morale | No delay without a plan |
| Impossible plan | Squad gives up an attack (wavering) and holds; company re-plans twice | Squad doesn't radio up a fallback itself |
| Contest ground with no orders | Defend tactic only under a Hold order; men dig foxholes when quiet | No default "contest from best cover" for any squad without orders |
| Field commander decides dig in | Hold orders come from scenario or company commander | No explicit hold and dig in decision tied to contested ground |
| Front moves on local strength | Not modelled | No notion of a front or of local strength |
| R.U.S.E.-sized maps | Maps 3 to 5 km; every soldier runs the full brain; one battlefield grid for paths | No level of detail and no long-range route planning |
