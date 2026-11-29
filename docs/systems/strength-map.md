# The strength map and attack thresholds

## What it is
How the battalion commander judges whether he is strong enough to attack, as the Core AI spec describes it
("How commanders read local strength"):

- **Enemy groups.** He groups the sightings that reach his HQ into enemy groups. Each group has a centre, a count of
  men, machine guns and tanks, a weighted strength, and when it was last seen. Sightings within 80 m of each other
  belong to one group.
- **Memory.** HQ forgets a single sighting after two minutes, but a group stays on his map with its last estimate
  for ten minutes after anyone last reported it. Positions he has seen stay with him; the spec's "fixed positions
  remembered longer" comes from this.
- **Local strength.** The enemy at a key point is the strength of the groups there. A machine gun counts as 3 men
  and a tank as 8. At a place he believes the enemy holds, he assumes at least a garrison (20) even if he has seen
  fewer men. His own side is the fit men of the companies he would send, as they last reported, plus 12 for his
  artillery and 6 for his mortars.
- **Threshold.** He attacks only when his strength there is at least twice the enemy's. A cautious commander wants
  more, and a bold one less. If two companies aren't enough he adds more, his reserve included, as long as he has
  them. If he still can't reach the odds, he waits and shells the place meanwhile.
- **Failure makes him careful.** Each failed attack on a place raises his threshold there by a quarter. After the
  first failure he also waits longer before trying that place again.
- **Attacks keep checking.** Two minutes into an attack, he keeps comparing the companies attacking with the enemy
  at the place. If the odds fall below 0.8 to 1, he calls the attack off and the companies fall back.
- A defender's counterattack weighs the enemy on the lost place the same way, from what he has seen there. He
  doesn't assume a garrison, because the enemy have only just got there.

## Why
Before this, the battalion commander attacked one key point after another with two companies whatever he knew of
the enemy there. His only brakes were a company commander refusing, or an attack failing outright. The spec asks
for something closer to how a real battalion commander thought: what do I believe is there, what do I have, are the
odds good enough? Without this, there are no stalemates. It also stops endless repeated attacks on a position that
keeps winning.

## How it works
Code: `sim/GroundWar.Sim/AI/BattalionCommander.Strength.cs`, with a few lines in `BattalionCommander.cs`. Each look
(every 20 s), he does these in order:

1. `UpdateEnemyGroups`:
   - He clusters the sightings from the last 90 s (`battalion.contactAge`).
   - Each cluster replaces the estimate of the group it overlaps, or starts a new group.
   - Overlapping groups merge. If both were seen within `sameTime` (60 s) of each other, they add together;
     otherwise the fresher picture wins.
   - Groups older than `groupMemory` (600 s) fade from his map.
   - Each group is **confirmed** (someone saw it, or saw a muzzle flash) or only **suspected** (heard). A suspected
     group counts for half its strength. A group at a spot his own men can see, with nothing reported there for 20 s,
     is struck off: the spot has been seen empty. See [Patrols](patrols.md).
2. `CheckTasks`: as before. A failed or abandoned attack now goes through `CountFailure`, which keeps a count per
   place (`Battalion.Failures`).
3. `CheckOdds` checks the attacks that are under way (see above).
4. `Attack`:
   - **Odds:** he works out `EnemyStrengthAt(place)` against `OwnStrength(companies)`.
   - **Threshold:** `Threshold(place)` is `attackThreshold` × (1 + 0.15 × (caution − aggression)) × (1 + 0.25 ×
     failures there).
   - **Short odds:** he logs "Not strong enough to attack the farm yet (37 against 20, wants 2.5 to 1)" (no more
     than every 5 minutes per place) and calls the artillery on it.
   - **Retries:** the wait before trying a place again grows with each failure after the first.

What he believes comes only from reports reaching his HQ: own companies' strengths as they last reported, enemy as
sighted. A company cut to pieces counts as fresh until it says otherwise.

## Company commanders use it too
Core AI Spec, Agreed 29 November 2026: "Each reads the ground around his own company from the same kind of reports,
instead of a private loss estimate."

The grouping is shared code (`sim/GroundWar.Sim/AI/EnemyPicture.cs`): battalion and company commanders each keep
their own list of enemy groups, built only from the reports that reach *them*. Each company commander folds his
company's reports into groups every time he thinks (`CompanyCommander.UpdatePicture`), with the same rules:
confirmed or suspected, remembered after the reports go stale, faded after 10 minutes, struck off when his own men
see the spot empty.

When he weighs up a plan (`CompanyCommander.Threats`), the enemy he expects is:

- every enemy reported to him, where he was reported (a machine gun counts as three rifles), a man only **heard**
  counting for half (`strength.suspectedWeight`);
- every group on his map with no fresh report near it, at its centre, at 60% of its strength
  (`strength.rememberedWeight`): he hasn't forgotten the machine gun that was in that hedge five minutes ago;
- when he knows too little about the objective, an enemy he assumes is there (as before: 6 + 2 × caution rifles).

His expected losses and the death-trap check work from that picture as before (see
[Company commander](company-commander.md)). Heard-only enemy at the objective therefore look less certain, and the
gap is partly filled by what he assumes is there.

Results of this change:

| | Before | After |
|---|---|---|
| Realism suite (100 battles each) | 50 of 60 | 51 of 60 |
| Farmhouse (a company commander attacks): Blue wins of 100 | 66 | 68 |
| Battalion battle, seeds 1 to 12: Blue wins | 6 | 5 |
| 1,000-a-side stress test | 9x real time | 9x real time |

The farmhouse is the one realism scenario with a company commander; its numbers moved a little and one more
measure (the winning side's men hit in the ambush drill, 2% to 3%) came inside its target by chance. Blue 6 to 5 of 12 in the
battalion battle is within chance.

## How to tune it
All in `"strength"` in `data/rules.json`:

| Number | Default | What it does |
|---|---|---|
| `groupMerge` | 80 m | sightings this close together are one group |
| `groupMemory` | 600 s | how long a group stays on his map after the last report of it |
| `sameTime` | 60 s | overlapping groups seen this close in time are added; otherwise the fresher replaces the older |
| `machineGunWeight`, `tankWeight` | 3, 8 | what a machine gun and a tank count for, against 1 for a man |
| `assumedGarrison` | 20 | the least he believes holds a place the enemy has (×1.15 per point of caution over 3) |
| `artilleryWeight`, `mortarWeight` | 12, 6 | what his guns and mortars add to his side |
| `attackThreshold` | 2 | the odds he wants before attacking |
| `personalityStep` | 0.15 | how much each point of caution over aggression raises the threshold and the floor |
| `failureStep` | 0.25 | how much each failure at a place raises the threshold there |
| `retreatFloor`, `oddsCheckAfter` | 0.8, 120 s | an attack is called off below these odds, once it has been going this long |

Raise `attackThreshold` for a more careful attacker who waits more often (and draws more battles). Lower
`groupMemory` if commanders seem to fear places the enemy has left.

## How to test it
`sim/GroundWar.Sim.Tests/StrengthMapTests.cs`:
- sightings close together become one group, and machine guns count for more;
- a group is remembered after HQ forgets the sightings, then fades;
- a place held by the enemy is assumed to have a garrison until he knows better (but not for a counterattack);
- each failed attack raises the threshold there, and only there;
- he waits when the odds are short;
- an attack whose odds turn is called off and counted as a failure.

In a battle, run `--scenario scenarios/battalion.json --seed N --log` and look for Maj. Ashford's "odds", "Not
strong enough" and "The odds at ... have turned" lines.

## Results
Battalion battle, seeds 1 to 12, both battalions run by the computer:

| | Before | After |
|---|---|---|
| Blue (attacker) wins | 5 | 5 |
| Waiting for better odds | never | about 3 times a battle, mostly late on, with tired companies against the HQ or a place that has already thrown him back |
| Attacks called off because the odds turned | never | about once a battle |

Two versions were tried and rejected on the way:
- Assuming a garrison at a place the defender had just lost meant Red's reserve never counterattacked (0
  counterattacks in 12 battles, against 12 before), and Blue's wins rose to 5 for the wrong reason. The
  defender now goes by what he has seen there.
- Using only the men seen, with no garrison floor, meant Blue saw "odds 50 against 1" at places full of hidden
  men. That is believable fog of war, but it made the threshold meaningless.

The realism suite isn't affected: none of its scenarios has a battalion commander.

## Not done yet
- **Equipment and supply.** The spec's order of weight (manpower, equipment, supply routes, armour, artillery)
  is only partly here: men, machine guns, tanks and support fire. Supply comes with logistics.
- **The front.** It is never drawn (Agreed 29 Nov 2026): it forms where squads meet. He judges key point by key
  point and enemy group by enemy group, never along a line.
- **"Go and look"** is built: see [Patrols](patrols.md). He doesn't yet patrol places he knows nothing about at
  all, only suspected and faded groups.
- **Equipment and supply** don't yet weigh on the company commander's map either.
