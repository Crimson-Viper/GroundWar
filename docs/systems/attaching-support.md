# The battalion commander gives out his machine guns and tanks

## What it is
A battalion has a few things that belong to no company: machine-gun sections, and sometimes a spare tank platoon.
Until now they joined a company only if the scenario said so, or if you ordered it. Now the battalion commander
does it himself:

- **An attacker** gives one machine-gun section (and one spare tank platoon, if he has one) to each attack.
- **A defender** gives them to the companies holding his key points, the one nearest the enemy first.

And a company commander who is sent a section **while his plan is already running** now gives it a job at once,
instead of leaving it behind his HQ until his next plan.

Code:
- `sim/GroundWar.Sim/AI/BattalionCommander.Support.cs`: `AttachSupport`, `FreeSupport`, `Has`.
- `sim/GroundWar.Sim/AI/CompanyCommander.Attached.cs`: `SectionJoined`.
- `Battalion.SupportSent` (`Units/Battalion.cs`); `Battle.HasScheduledOrder` (`Combat/Battle.Comms.cs`); the call
  to `SectionJoined` in `Battle.Attach` (`Combat/Battle.Support.cs`).
- The order itself (`OrderKind.Attach`) is the one you already had: see [Support fire](support-fire.md).
- Number: `battalion.attachSupport` in `data/rules.json`.

## Why
In the [rail battalion battle](rail-battalion.md) each side has two machine-gun sections (two heavy machine guns
each). They stood 250 m from the rail hub for the whole four hours and never fired, while companies attacked towns
with nothing heavier than their own light machine guns. Allotting his support weapons is one of the few things a
battalion commander really does in a battle, and the design gives that job to the player ("assigning support
units"); the computer's commander, and your second in command, had no way of doing it.

He still **orders companies, never squads**. He says which company gets the section. What it does there is the
captain's business.

## How it works

### What he has to give
Each time he looks (every 20 s) he counts what is still under his own hand: machine-gun sections and tank platoons
that
- are with no company,
- are on the battlefield (not still on a train),
- are not already on their way to a company,
- and have no order from the scenario still waiting for them.

Mortars are never given away: they fire for everyone from where they are ([Support fire](support-fire.md)).
The last rule keeps him out of the way of a scenario's own script: the rail battalion battle sends the tank
platoon from the 30-minute train to F Company itself, so he leaves that platoon alone.

### Who gets it
**An attacker**: each place he is attacking (or counterattacking) gets one section. If he has fewer sections than
attacks, the place where he believes the enemy is strongest comes first, then the attack he ordered first. Of the
companies attacking that place, the section goes to the strongest one (by its last report).

**A defender**: each company holding a key point gets one, the one nearest the enemy HQ first. A counterattack
counts too.

For both:
- one machine-gun section and one tank platoon to a company, counting any it already has (its own tank section
  counts);
- not to a spent company (under 30% of its men, `battalion.spentStrength`) or one whose commander is down;
- nearest spare section first.

He says so: "Maj. Ashford: Gives MG Section 1 to B Company for the attack on Dunstead."

The order goes to the section like any order (by runner, unless it has a wire or a radio), so it joins a minute
or more later. Until it has joined he counts it as given, and doesn't send it twice. Once given, a section **stays
with its company**: it goes with it to the next attack, and helps hold what the company takes.

### What the captain does with it
When the section's order arrives it joins the company ("MG Section 1 joins B Company") and walks to just behind
the company HQ, as before. Then:

- **No plan yet** (he is waiting for orders, or still weighing up): it is one of his squads from his next plan. As
  the squad with the most machine guns it will usually be the one he picks to give covering fire.
- **A plan already made or under way**: he adds it to the plan he has.

| His plan | The section's part |
|---|---|
| Pin and flank | Moves up beside the squad giving covering fire, fires on the objective with it, then follows on to the objective when it is taken |
| Frontal assault | Goes to the best fire position he can find and covers the assault from there |
| Defence | A post in the middle of the position |
| Covering fire only | Adds its fire |
| Advance | Follows the company |

His log says which: "Capt. Moore: MG Section 1 has joined. MG Section 1 gives covering fire beside B 3rd Squad."
If the plan is already in a later phase (the covering fire has started, the assault has gone in), the section gets
the last order it would have had by then, so it goes straight to its fire position and joins in.

Tanks that join were already handled this way ([Tanks](tanks.md)).

## How to tune it
`data/rules.json` → `battalion`:

| Number | Default | What it does |
|---|---|---|
| `attachSupport` | true | `false`: he keeps his sections and spare tanks at the HQ unless the scenario or the player sends them (as before) |

To keep one section out of his hands in a scenario, give it a scheduled order (he leaves those alone until the
order has gone out), or put it in a company from the start.

## How to test it
`dotnet test sim/GroundWar.Sim.Tests --filter AttachSupportTests`:
- an attacker with two attacks gives one section to each, to a company that is attacking; the tank platoon on the
  train is left alone; the order takes time to arrive; once the section has joined it has a part in the company's
  plan; it is sent once, and the company gets only one;
- with `attachSupport` off he gives nothing;
- a defender gives his section to the company holding the key point nearest the enemy, and it gets a post in that
  company's defence.

In a battle: `--scenario scenarios/rail_battalion.json --seed 1 --watch 900` and look for "Gives" and "has joined".

## Results
Checked on 3 December 2026 with one short run, and then in the four-hour battles (seeds 1 to 3, table in
[The rail battalion battle](rail-battalion.md)): all four sections were given out in every battle. The watch output for those runs did not show
the captains' "has joined" lines (it does now), so what they did with the sections later in the battle was not
seen. Blue's supply truck was lost in all three of those battles and in none of the three before this change;
whether the hub being emptier has anything to do with it has not been looked into.

**Rail battalion battle, seed 1, first 20 minutes:**

| | Before | After |
|---|---|---|
| Blue's two MG sections | at the hub all battle | MG Section 1 to B Company (attack on Dunstead), MG Section 2 to C Company (attack on Belcourt), ordered at 0:00, joined at 0:01:35 and 0:01:37 |
| Red's two MG sections | at the hub all battle | one each to Red B Company (Dunby) and Red C Company (Marmere), joined by 0:01:39 |
| What the captains did with them | | all four given covering fire in the plan already made |

Not yet seen in a battle: what difference the sections make to an attack on a defended town (nobody had met the
enemy in those 20 minutes), and a defender giving his out (the tests cover it; neither rail battalion defends).

## Not done yet
- He never takes a section back, or moves it from one company to another. A section given to the first attack stays
  with that company even if a later attack needs it more.
- He gives them out at once, to his first attacks, before he knows where the enemy is. He doesn't keep one in hand.
- Nothing is left to guard the HQ: the hub's sections go forward with the attacks. The HQ has its staff, and a
  company comes back if enemy are seen close ([Garrisons and HQ guard](garrisons-and-hq-guard.md)).
- Reinforcement squads that arrive by train are still sent to a company by the scenario, not by him.
- He doesn't move his HQ or direct his mortars himself (companies ask for mortar fire; he calls the artillery).
