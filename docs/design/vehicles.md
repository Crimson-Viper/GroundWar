# Ground War: Vehicles Design

> Repo copy of the Claude Doc "Ground War: Vehicles Design" (https://claude.ai/artifact/KC1eu8diSd9aF3EQeMvdyG), 12 December 2026. If the two differ, the Claude Doc wins and this
> file should be updated to match. Nothing in it is built yet. Part of the AI rewrite: see also
> [soldier brain](soldier-brain.md), [commanders and messages](commanders-and-messages.md), [vehicles](vehicles.md),
> [logistics and works](logistics-and-works.md) and the [Core AI Spec](core-ai-spec.md).

## Purpose, requirements and what this replaces

This doc designs, from scratch, the AI of every vehicle: tanks first, then trucks. It is the third design of the AI rewrite, after [Ground War: Soldier Brain Design](soldier-brain.md) and [Ground War: Commanders and Messages Design](commanders-and-messages.md). Nothing here is built yet. It replaces today's tank brain, crew nerve, hull-down, vehicle supply, tank-and-infantry pacing and truck driving. No code is carried over.

The idea in one line: **a vehicle has no brain of its own; its crew does.** Each crewman is a soldier with the soldier brain, sitting in a steel box that changes what he can see, what can hurt him and what he can do. Everything in the soldier design (look, decide, act; reflexes; parts; memory; stress, support and resolve) applies, with the changes below.

### Requirements this design must meet

Jimmy's decisions, from the Tanks design doc and the Core AI Spec:

- Tanks are **precious**: losing one should hurt. They turn fights, but smart infantry can kill them, and they need infantry support.
- Tanks have **their own crew AI**, separate from squad AI.
- Tanks are a **battalion asset**, attached to companies for tasks. Working number: one platoon of 3 to 5 per side, **separate from** the \~1,000 soldiers.
- **One medium tank type** to start. Named tanks later.
- The **crew's survival** is the vehicle's baseline drive; danger is judged from what can actually hurt it (Agreed, Vehicles section).
- **Crews are braver inside** the tank, ordinary infantry once out (Agreed, Q14).
- **Out of fuel, a tank is immobilised** but still fights, and is recovered when fuel is brought to it (Agreed, Q15).
- **No infantry riding on tanks** (Agreed, Q16).
- **Trucks are the first soft vehicle** (Agreed, Q17).
- Firing gives a vehicle's position away; hull-down and backing out of sight are its cover (Agreed).

Everything below is **Default** unless marked. Ideas in our own words and numbers; determinism stays.

## The crew is the brain

A medium tank has five men. Each has the soldier brain and a post. The **tank commander** decides for the tank, the way a squad leader decides for a squad; the others do their jobs and feed him what they see.

| Post | Job | Sees through | If he is hit |
| --- | --- | --- | --- |
| **Commander** | Picks targets, cover, where to go; talks to the platoon and the infantry | His open hatch (wide, far) or periscopes when buttoned up (narrow) | The gunner takes command after 10 s; the tank fights worse (gunner's view is narrow) |
| **Gunner** | Aims and fires the main gun and the coaxial MG | His gun sight: far, but only where the turret points | The commander or loader moves over (20 s), fire is slower and less accurate |
| **Loader** | Loads the main gun | Nothing much | Main gun rate of fire drops to a third |
| **Driver** | Drives | His forward vision slit | Bow gunner moves over (20 s); until then the tank can't move |
| **Bow gunner / radio** | Fires the hull MG; works the radio | His MG sight, forward only | No hull MG; radio lost unless the commander takes it |

### One picture for the crew

The crew talk on the intercom, so a call-out inside the tank reaches every crewman at once (no shouting range, no delay). The tank's picture is the soldier memory of its crewmen joined together. Its eyes are the sum of five narrow views, which is the point: a buttoned-up tank is half blind.

### Hatch open or shut

The commander decides each look whether to ride with his head out:

- **Head out:** he sees all round, far, and spots infantry close by. He can be shot by any rifleman who sees him.
- **Buttoned up:** he is safe from small arms but sees only through periscopes: a narrow arc, shorter range, and infantry within 30 m are hard to see.
- He buttons up when small-arms fire hits the tank or passes close, or when shells land within 50 m; he opens up again after 30 s of quiet. A bold commander (high bravery) opens up sooner, and sees more, and dies more often. That trade is the drama of tank command.

### The tank is not a squad

The crew are not infantry while they are inside: they do not take cover, crawl or dig. Their choices are the tank's choices (move, turn, fire, back off). Once they bail out they are five ordinary soldiers with ordinary nerve (Agreed), and the soldier brain runs them on foot.

## Look, decide, act for a tank

The same three clocks as a soldier, run for the tank as one:

- **Look** (every 0.5 s in contact, 1 s alert, 2 s quiet): each crewman looks through his own view; what any of them sees joins the tank's picture at once.
- **Decide** (every 0.5 s in contact, 1.5 s otherwise): the tank commander runs the reflexes, then the survival check, then the tank's parts.
- **Act** (every tick): the driver drives, the turret turns at its own speed (a full turn takes about 20 s), the gunner aims and fires, the loader loads.

Tanks never share the infantry's thinking budget: there are few of them and they always run at full rate when in contact.

### Reflexes

Checked in order before any decision, like a soldier's:

1. **Hit by an anti-tank round that did not get through,** or one passes within 5 m: the crew knows roughly where it came from. The commander turns the front armour towards it and backs to cover if any is within 30 m behind; otherwise he turns the gun on it and fires at the spot.
2. **Anti-tank team or gun sighted within its killing range:** turn front to it and fire on it at once, ahead of every other target.
3. **Infantry within 15 m** (a man who could climb on or throw a charge): button up, fire the MGs at them, and move away from them (forward or back, whichever has no known anti-tank weapon).
4. **Shells coming in:** button up.
5. **Track hit:** stop; the tank can't move until repaired; fight from where it is.

## Danger, nerve and stress for a crew

A crew uses the soldier design's two halves of morale, with one rule above all: **only what can hurt the tank counts** (Agreed).

### Danger: the fast half

The tank's danger is the commander's, worked out on each look:

| Source | Counts when | Adds |
| --- | --- | --- |
| Hits and near misses by anything that can get through the armour it showed | Anti-tank rifles and guns, other tanks, close-range charges | Each hit 30, near miss 12, fading as suppression does |
| A known anti-tank weapon that can see it and is within its killing range | From the tank's picture | 25, more the closer |
| Infantry with anti-tank weapons within 50 m | From the picture | 20 |
| Being alone: no friendly infantry within 100 m and no other tank of the platoon within 150 m |  | 10 |
| Shown flank or rear to a known threat |  | the above × 1.5 |
| Small-arms fire | Only on a commander riding head out | As for a soldier, on him alone |

Rifle and machine-gun fire on a buttoned-up tank adds nothing. A tank under a hail of bullets is calm; a tank that has just been hit by a round that bounced is not.

**Tolerance** is the crew's average nerve, plus 12 for the armour round them (Agreed, Q14), plus 8 with the platoon commander's tank within 150 m, minus 15 for each crewman lost. Past it, the crew's survival reactions are tank-shaped:

| Reaction | When |
| --- | --- |
| **Back out of sight** | A spot behind it, within 60 m, that the threats it knows can't see: it reverses there, front kept towards the threat |
| **Go hull-down** | A crest within 30 m that hides its hull from the threat |
| **Smoke and reverse** | No cover near, smoke dischargers loaded: fires smoke and backs away through it |
| **Charge through** | No way back and the threat is close and weak (a single anti-tank team): goes at it |
| **Bail out** | Badly damaged, burning, or the gun is out and the threat still there |

### Stress: the slow half

Crew stress uses the soldier terms that make sense in a tank: hits on the tank, crewmen lost, other tanks of the platoon knocked out (20 each, within sight), ammunition and fuel (critical 15), being alone, and an unseen gun that has fired at it (20 until it is found). Support comes from the platoon's other tanks in view and friendly infantry close by. A crew that breaks reverses to the rear by the safest route it knows and stops answering orders until it rallies (out of contact, nerve back over 40).

## Activities and parts for a tank

The tank commander chooses through the same thin brain as a soldier: survival first, then orders, then habits, each behaviour a switchable part with its own doc page and tests.

| Part | Tier | Offers when | Activity it runs |
| --- | --- | --- | --- |
| **Survive** | Survival | Danger past tolerance | Backing out of sight, going hull-down, smoke and reverse, charging through, bailing out |
| **Rally** | Survival | The crew has broken | Withdrawing to the rear |
| **Follow the order** | Orders | Its order gives it a place to be or a route | Driving: by road where it can, keeping its place in the platoon, never more than 60 m ahead of the infantry it supports |
| **Overwatch** | Orders | Its platoon or infantry is moving and it is told to cover | Halted in a firing position (hull-down if one is near), watching the arc the movers are heading into |
| **Engage** | Orders | A target in the picture it can hurt | Turning the turret or hull, aiming, firing (main gun on tanks, guns and positions; MGs on infantry) |
| **Support infantry** | Orders | Infantry it is attached to report an MG or strongpoint | Moving to a spot that sees it and firing on it |
| **Shift** | Orders | It has fired three times from the same spot | Moving 20 to 50 m to a new firing spot, because its flash gives it away |
| **Refuel and rearm** | Habits | Fuel or rounds critical | Driving to the depot by the safest road, then back to its order |
| **Watch** | Habits | Nothing else | Halted, turret on the likely threat, hatch open if quiet |

### Moving as a platoon

Tanks of a platoon move in one of two ways, chosen by the platoon commander (the senior tank commander) like a squad leader's bounding:

- **Together,** in a loose line 50 m apart, when no anti-tank threat is known.
- **By bounds,** one or two tanks halted in overwatch while the others move to the next hull-down spot, when a threat is known or suspected.

A tank whose platoon commander is knocked out keeps to its order and follows the next senior tank.

## Cover for a vehicle

A tank can't lie flat. Its cover is the ground and what stands on it, and how it shows itself.

| Cover | How it works | Found by |
| --- | --- | --- |
| **Hull-down** | Behind a crest so only the turret shows to the threat: half as easy to spot, much harder to hit, and the crew fears that threat less | Searching within 30 m of where it halts for a spot where the ground hides the hull from the main threat and the gun can still see over |
| **Out of sight** | Behind a crest, a building, a wood's edge or a hedge bank where the threat can't see it at all | Searching within 60 m behind it, from the threats in its picture |
| **Building corner** | Hull behind a building, gun round the corner | The cover-point graph, which marks corners big enough for a tank |
| **Wood's edge** | Just inside the trees: hidden until it fires, hard to see into | The map's woods; the tank stays within 10 m of the edge so it can see out |
| **Front to the threat** | The front armour is the thickest: a halted tank keeps it towards the worst known anti-tank threat | Every decide |

Cover is always judged against the threats in the tank's own picture, which can be wrong: a tank hull-down to the gun it knows about can be shot in the flank by one it doesn't.

## Targets, firing and being seen

### Choosing a target

From confirmed contacts in sight, the commander scores each:

- **What it can do to us:** enemy tank or anti-tank gun 3, anti-tank team 2.5, machine gun 1.5, infantry group 1, truck 0.2.
- × the chance this gun can hurt it (armour-piercing against armour, high explosive against men and guns), × the chance to hit at that range, × 1.5 if it is firing at us, × 1.3 if it is our current target.
- Point blank first: anything that can hurt the tank within 50 m.
- The weapon follows the target: main gun armour-piercing on armour, main gun high explosive on guns, positions and groups, MGs on men in the open.
- Out of armour-piercing rounds, a tank avoids enemy tanks: it backs away from them and asks for help.

### Turning and aiming

The turret turns at its own speed, and a target far off the gun's line costs seconds: a tank surprised from the side is slow to answer, which is how ambushes kill tanks. The first shot at a new target is the least accurate; each shot after it at the same halted target is better. Firing on the move is far less accurate, so tanks halt to fire unless an order says otherwise.

### Being seen and heard

- A tank is big and loud: heard moving out to 300 m, seen much further than a man.
- Firing the main gun marks it for 10 to 12 s, seen from far off (Agreed: firing gives a vehicle away). Hull-down halves how easy it is to spot.
- A tank standing still with its engine off, hull-down or in a wood's edge, can lie hidden like a squad holding fire.

## Tanks and infantry

Tanks need infantry, and infantry are steadier with tanks (Agreed). The two talk the way soldiers do: by voice when close, by the company's runners and radio when not, so working together has the same delays and failures as everything else.

### What the tank does for the infantry

- **Fires on what the infantry report.** A squad leader near an attached tank can shout a target to it (voice, within 40 m, and the tank commander must be riding head out to hear) or send a runner. The tank's Support infantry part moves it to see the target and fire.
- **Keeps pace.** An attached tank never goes more than 60 m ahead of the infantry it supports, and waits for them in cover.
- **Gives support.** A friendly tank within 40 m counts as support in every nearby man's stress, and halves the danger an enemy tank gives them.

### What the infantry do for the tank

- **Watch its blind side.** Infantry within 100 m count as support for the crew, and the tank's danger from close infantry is ignored while its own infantry are between it and them.
- **Kill anti-tank teams.** A squad that sees an anti-tank team near its tank treats it as its first target (the Fire part's danger score for anti-tank teams is doubled within 100 m of a friendly tank).
- **No riding.** Infantry never ride on tanks (Agreed, Q16).

### Infantry against tanks

The soldier design covers how infantry fear tanks (danger and stress terms). What they can do against them:

- Men with anti-tank rifles or launchers fire at tanks within range, preferring the side and rear.
- A man within 15 m of a tank's blind side with a charge or grenade bundle may try to place it (a Close assault part, offered only to steady men in cover with the tank buttoned up). This is how smart infantry kill tanks (Agreed: they can).
- Men without anti-tank weapons take cover and let the tank go by, or fall back, as their danger says.

## Fuel, ammunition, damage, bailing out, recovery

### Fuel and rounds

A tank counts its fuel, its armour-piercing rounds, its high-explosive rounds and its MG belts, each in the five states of the soldier design (plenty, steady, sparing, critical, empty).

- **Sparing:** main gun only at good targets; MGs in short bursts.
- **Critical** fuel or rounds: the Refuel and rearm part offers to drive to the nearest depot it can reach by a road its picture says is safe. Refuelling and rearming take 2 minutes there; then it goes back to its order.
- **Empty fuel:** it is **immobilised but still fights** where it stands (Agreed). Its crew reports it; the logistics design sends fuel by truck if the way is safe, or by a carrying party with cans if not.

### Damage

A hit that gets through does one of these, by where it struck:

| Damage | Effect |
| --- | --- |
| **Track or wheels** | Can't move until repaired (crew repair, 5 to 10 minutes, only out of contact; they get out to do it) |
| **Engine** | Can't move; may catch fire (20%) |
| **Gun** | Main gun out; MGs still work |
| **Turret ring** | Turret can't turn; the whole tank must turn to aim |
| **Crew hit** | One or more crewmen wounded or killed (see the crew table) |
| **Ammunition or fuel fire** | The tank burns; crew must bail out at once; it is destroyed |

### Bailing out

The crew bail out when the tank burns, when it can neither move nor fire, or when Survive picks it. Each man gets out (3 to 6 s, under fire if there is any), and from then on is an ordinary infantryman with ordinary nerve (Agreed), carrying a pistol or SMG, heading for the nearest cover and then his own lines. Bailed-out crews are precious too: a crew that gets home can man a recovered tank.

### Recovery

A tank that is immobilised (no fuel, track or engine) but not burnt out can be recovered: fuel brought to it, or its crew repairing it out of contact. A knocked-out tank with its crew gone stays on the field as cover and a landmark. The loss of a tank is reported up the chain like a lost squad, and the battalion commander's picture counts it.

## Trucks and soft vehicles

Trucks are the first soft vehicle (Agreed, Q17). A truck has one man, the **driver**, with the soldier brain and nothing to fight with. He is the most frightened man on the road, and he should be.

### What a truck is for

Carrying loads (ammunition, rations, building supplies, fuel) from a depot to units far from it, and bringing back wounded. Which loads go where is decided by the logistics design; the driver only decides how to get there and whether to keep going.

### How the driver decides

- **Route:** by road where he can, choosing the road his picture says is safest (no believed enemy within 300 m of it), even if longer.
- **Danger:** any fire that can hit the truck counts (bullets go through a truck). His tolerance is his nerve with no armour bonus. A near miss on a truck adds as much as on a man in the open.
- **Reactions past tolerance:** stop and get out into cover (the truck stays where it is), or turn round and drive back the way he came, whichever his situation says (cover near: get out; road behind clear: turn back).
- **Turning back at the first shot** is his habit on any delivery near the front: one shot at the truck and he heads back unless his order says "at any cost".
- **Won't go** where his side believes enemy within 300 m of the drop point; the job is reported back as can't.

### What can happen to it

Bullets, grenades and shells can wreck a truck and its load. A wrecked truck is a burning landmark; its driver, if alive, is an infantryman with no rifle heading home. A truck left by its driver can be driven off again once it is safe.

### Later soft vehicles

Carriers, towed guns and staff cars use the same pattern when they come: a driver with the soldier brain, danger from anything that can get through, no armour bonus, and a job set by whichever layer owns them.

## Orders and commanders for vehicles

Tanks are a battalion asset (Agreed). They get orders the same way companies do, in the same order parts (task, place, intent, when, rules of engagement, limit of loss), from the commanders and messages design.

| Who | What he does with tanks |
| --- | --- |
| **Battalion commander** | Keeps the platoon under his hand, or attaches it (or part of it) to a company for one task. He gives tanks to attacks first, and keeps them out of places his picture says are full of anti-tank guns unless the odds need them |
| **Company commander** | Gives an attached tank a part in his plan: fire base (overwatch and engage), assault support (go in with the rifle squads), or flank guard. His brief-back names what the tanks will do |
| **Platoon commander** | The senior tank commander: turns the order into moves for his tanks (together or by bounds) and passes targets between them |
| **The player** | Attaches tanks to companies like any support; never drives a tank |

### What tanks report

Like squads: contact (especially enemy tanks and anti-tank guns), situation (fuel, rounds, damage, crew), done, can't ("anti-tank gun covers the road, can't go on without infantry"), need help, and **tank lost**. A tank that backs out of a fight reports why, so its company commander can call fire on the gun that drove it off.

### Order kinds for a tank

| Order | Does |
| --- | --- |
| **Support** a company | Joins its plan as the captain says |
| **Overwatch** a place | Takes a hull-down position watching it and fires on what appears |
| **Move** | Drives to a place by road where it can, ready to fight |
| **Hold** | Stays in a position and fights from it |
| **Withdraw** | Backs out to a place by the safest route |

## How we know it works, and build order

### Build order

Built slowly up from the AI (Jimmy, 12 December 2026). Vehicles come after the soldier and squad layer works, and after the company layer, because tanks are given orders by commanders and work with squads. Each step with its docs page, tests and a drill.

1. **One tank, its crew and their picture.** Posts, hatch open or shut, look-decide-act, turret and driving. One tank on the test field against target boards.
2. **Danger and nerve.** Only what can hurt it counts; tank survival reactions; crew stress and breaking.
3. **Cover, targets, firing and being seen.** Hull-down, out of sight, front to the threat; target choice; turret speed; shifting after firing.
4. **Reflexes.**
5. **Damage, bailing out, recovery.** Crews on foot become soldiers.
6. **Tanks and infantry,** including infantry against tanks.
7. **Platoons and orders** from company and battalion commanders.
8. **Fuel and rounds.** Needs the logistics layer for depots and deliveries.
9. **Trucks.** Needs the logistics layer for jobs.

### Tests

| Test | Passes when |
| --- | --- |
| Only what hurts | A buttoned-up tank under heavy rifle and MG fire is not pinned; one hit by a bouncing anti-tank round is |
| Head out | A commander riding head out spots infantry at 30 m that a buttoned-up crew misses; he can be shot |
| Front to threat | A halted tank keeps its front within 30° of the worst known anti-tank threat |
| Hull-down | A tank halting near a crest with a known threat beyond picks the hull-down spot |
| Ambush | A tank surprised by a gun 90° off its turret takes several seconds to answer |
| Shift | A tank does not fire more than three times from one spot while a threat can see it |
| Bail out | A burning tank's crew get out and act as infantry with ordinary nerve |
| Out of fuel | An empty tank does not move, still fires, and moves again when fuel arrives |
| Pace | An attached tank is never more than 60 m ahead of its infantry for more than 10 s |
| Truck turns back | A truck fired on during a delivery turns back unless ordered at any cost |

### Realism measures

| Measure | Target |
| --- | --- |
| Tanks lost to infantry close assault, share of tank losses when infantry are present | 10 to 30% |
| Tanks knocked out while alone (no infantry within 100 m), against with infantry | alone at least twice as often |
| Shots fired from hull-down, share of shots by halted tanks with a crest nearby | over 50% |
| Commanders hit while riding head out, share of tank commander casualties | 30 to 60% |

## Open questions for Jimmy

All open questions of the rewrite are also gathered in one place: [Open questions for the rewrite](open-questions.md). Until answered, the Default in brackets is what the design does.

1. **Hatch open or shut.** Should tank commanders ride with their heads out and button up under fire, trading sight for safety? (Default: yes.)
2. **Infantry close assault on tanks.** Should steady men be able to place charges or grenade bundles on a tank from its blind side? (Default: yes.)
3. **Smoke dischargers.** Do our medium tanks carry smoke to cover a retreat? (Default: yes, two volleys.)
4. **Crew repair in the field.** Should crews repair tracks and engines themselves out of contact? (Default: yes, 5 to 10 minutes.)
5. **Bailed-out crews manning recovered tanks.** (Default: yes.)
6. **Pointing out targets by voice.** Should squad leaders be able to point targets out to a tank by shouting, only when its commander is riding head out? (Default: yes.)
