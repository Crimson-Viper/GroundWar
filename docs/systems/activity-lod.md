# Activity LOD: how much each squad thinks

## What it is
The Core AI spec's "Level of detail": a squad far from the fighting doesn't need every man looking round twice a
second. Each squad is at one of three levels, chosen from the battle only, never from the camera:

| Level | When | What changes |
|---|---|---|
| **Contact** | An enemy seen, a shot or a running man heard, under fire, a known enemy within 450 m, a new order, assaulting, falling back or broken | Nothing: every man looks and thinks at the full rate |
| **Alert** | No contact for 30 s, but an enemy known within 1 km, or holding a place with a front | Men look half as often and think 2.5 times less often |
| **Quiet** | No contact for 30 s and no enemy known within 1 km: marching, in reserve, far behind the line | Men look a quarter as often and think 4 times less often; the sergeant thinks half as often |

- **It wakes at once.** The moment anything could matter, the squad goes to Contact and every man looks and decides on
  that same tick, as does the sergeant. A shot heard or a new order is enough.
- **It drops back slowly.** A squad stays in Contact until nothing has happened for 30 s.
- **Looking less often doesn't mean seeing later.** A man who looks a quarter as often has a better chance on each
  look, as if he had made all four, so he spots an enemy about as soon as he would have.
- **Squads in Contact always think on time.** There is a budget of looks and thoughts per tick, but only men in Alert
  and Quiet squads count against it. When it runs out, the rest wait a tick and the next tick starts where it stopped,
  so everyone gets a turn. A big army never reacts more slowly in a fight because it is big.
- Tanks and gun crews always run in full. There are few of them, and they work to their own timers.
- **Cosmetic randomness stays out of the battle.** The Godot side (smoke, sounds, the map table) uses Godot's own
  random numbers and never draws from the battle's, so it can't change a battle or break a replay.

## Why
Ground War's maps are R.U.S.E.-sized, with a battalion a side and more to come. Most of those men, most of the time,
are marching, waiting in reserve or holding quiet ground. Running the full brain for each of them every half second
spends the time a fight needs. The spec asks for levels chosen from the situation, never the camera, so a battle plays
out the same whether the player is watching or not, and replays still match.

## How it works
Code: `sim/GroundWar.Sim/Combat/Battle.Activity.cs`, called from `Battle.Step`.

1. `UpdateActivity` (every tick, before anyone looks):
   - A squad whose order or objective has changed since the last tick is alarmed. This catches orders from any source:
     the player, a company commander or the scenario.
   - `Alarmed` checks: broken, assaulting or falling back; any man seeing an enemy or under fire; a known enemy
     within `contactRange`.
   - Contact lasts until `quietSpell` seconds have passed since the last alarm. After that the squad is Alert
     (a known enemy within `alertRange`, or holding with a front), or otherwise Quiet.
   - Going up to Contact calls `Wake`: each man's next look and next thought, and the sergeant's, move to now.
2. `Alarm(g)` is called by hearing (`Battle.Hearing.cs`, `Heard`) so a shot or a running man nearby wakes the squad
   in the middle of a tick.
3. `PerceiveAll` and `ThinkAll` replace the old loops. A man's wait between looks is multiplied by `PerceiveFactor`,
   and between thoughts by `ThinkFactor`. Men outside Contact share `budget`; the loop starts each tick where it
   stopped last time.
4. `TrySee` (`Battle.Perception.cs`): for a fresh sighting, the chance on one look becomes 1 − (1 − p)^k, where k is
   the look factor, capped at 95% as before.
5. The squad leader's think interval is doubled in a Quiet squad (`Battle.Step`).
6. **Marching as one block** (`UpdateBlock`, `MoveInBlock`). A Quiet squad that is on the move (any order but
   Hold, together, not broken) becomes one block: the sergeant, or whoever leads if he is down, looks, thinks and
   finds the way as usual. Every other fit man takes his place around him (where he stood when the block formed,
   pulled in to within `blockSpread` of the sergeant, kept in the sergeant's frame so the block turns with him) and
   simply walks to it each tick. Men in the block are skipped by `PerceiveAll` and `ThinkAll`: no looks, no
   thoughts, no route of their own.
   - The block breaks up (`EndBlock`) the moment the squad is anything but Quiet, gets a Hold order, loses its
     cohesion, or the sergeant halts for more than 3 seconds. A short pause at a turn doesn't count. Every man then
     looks and thinks that same tick, so a squad waking from the march reacts as fast as before.
   - A man who can't reach his place in a straight line (a wall, a hedge, water), or who falls more than
     `blockSlack` behind it, drops out on his own and finds his own way until the block next forms.

Everything is decided from simulation state, so the same seed still gives the same battle.

## How to tune it
`"activity"` in `data/rules.json`:

| Number | Default | What it does |
|---|---|---|
| `enabled` | true | false runs every squad in full (for comparisons) |
| `contactRange` | 450 m | a known enemy this close keeps a squad in Contact |
| `alertRange` | 1000 m | a known enemy this close (or holding with a front) makes it Alert rather than Quiet |
| `quietSpell` | 30 s | how long nothing must happen before a squad drops out of Contact |
| `alertPerceiveFactor`, `quietPerceiveFactor` | 2, 4 | how many times less often men look around |
| `alertThinkFactor`, `quietThinkFactor` | 2.5, 4 | how many times less often men think |
| `quietSquadThinkFactor` | 2 | how many times less often a quiet squad's sergeant thinks |
| `budget` | 400 | looks (and, separately, thoughts) per tick for men outside Contact |
| `blockMarch` | true | quiet squads on the move march as one block (false: every man walks for himself) |
| `blockSlack` | 30 m | a man this far from his place in the block drops out and finds his own way |
| `blockSpread` | 25 m | places in the block are no further than this from the sergeant |

If squads seem slow to react to something they should have noticed, lower the Quiet factors or raise
`contactRange`. The runner's `--profile` flag shows the time spent looking and thinking, and the share of squad time
at each level.

## How to test it
`sim/GroundWar.Sim.Tests/ActivityLodTests.cs`:
- a squad with nothing going on is Quiet and looks a quarter as often;
- an enemy known further off makes it Alert, and close by puts it in Contact;
- a shot heard wakes it at once, with every man looking and deciding that tick;
- a new order wakes it;
- it drops back only after the quiet spell;
- squads in Contact look on time whatever the budget, and quiet men take turns with none left out;
- turned off, every squad runs in full;
- the same seed gives the same battle.

`sim/GroundWar.Sim.Tests/BlockMarchTests.cs`:
- a quiet squad marching to the rear forms a block around its sergeant;
- men in the block neither look nor think, while the sergeant does;
- the block keeps together on the move, and breaks up when the squad is alarmed, with every man looking again at once.

In a battle: `--scenario scenarios/battalion.json --seed 1 --profile`.

## Results
| | Before | After |
|---|---|---|
| Realism suite (100 battles each) | 50 of 60 | 50 of 60 (one rally figure moved a few points, still inside its target) |
| Battalion battle, seeds 1 to 12: Blue wins | 5 | 6 |
| Battalion battle, seeds 1 and 2: speed | 31× real time | 54× real time |
| 1,000-a-side stress test, all in rifle range | 9× real time | 9× real time, the same battle |

- In the battalion battle squads spend about 87% of their time in Contact and 13% Quiet (reserves and the far
  flank). The map is only about a kilometre across, so a shot is heard almost everywhere. On bigger maps more of the
  army will be Quiet and the saving grows.
- Alert hardly happens on today's maps: on a map this small, any enemy a squad knows of is almost always within
  450 m. It will matter on the big maps.
- In the stress test every squad is in a fight the whole time, so nothing changes, and the battle comes out exactly
  the same. A fight is never slowed down or thinned out.

**Marching as one block** (battalion battle seeds 1 and 2, block march on against off, same code otherwise):

| | Off | On |
|---|---|---|
| Speed | 35x real time | 37x real time |
| Seed 1 | Red, 2409 s | Red, 2409 s, the same battle |

- On today's one-kilometre map squads are Quiet only 6% to 11% of the time, and a quiet squad is usually holding
  or in reserve, not marching, so the block rarely forms and the saving is small. It is built for the long marches
  of the big maps, where most of an army is on the move far from the enemy.
- The realism suite stays at 51 of 60 with it on (its squad fights start in contact, so no block forms).
- The 1,000-a-side stress test doesn't change (9x real time): every squad is in a fight the whole time.

## Not done yet
- **Blocks of vehicles and guns.** Tanks and towed guns still move for themselves; only infantry joins the block.
- **Senses only near.** Alert men still look out to full range; the spec has them check only men nearby.
