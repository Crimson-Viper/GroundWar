# The rail battalion battle: a full battalion a side on a rail-hub map

## What it is
A test scenario, `scenarios/rail_battalion.json`, that puts everything built for big maps into one battle at the
size the design asks for: **a full battalion a side, about 1,000 men each**, with tanks on both sides, mortars, MG
sections, artillery, supply trucks, carrying parties and a train bringing reinforcements, on an **8 km map with ten
towns joined by roads and each side's main base a rail hub**. It runs for **four hours of battle time**.

Until now each of those things had been tested on its own: rail hubs, towns and trains in the
[rail hubs scenario](rail-hubs-and-towns.md#the-rail-hubs-scenario) (one company against one, and one-sided: only
Blue had a tank), trucks in their tests, long hours in the [long-hold drill](long-hold.md) (a company a side). This
is the first battle where they all happen at once, at full size, with both battalions run by their commanders.

It comes with:
- a **mirrored map** (`data/maps/rail_battalion.json`, made by `tools/make_mirror_map.py`), so both sides face
  exactly the same ground;
- a **scenario generator** (`tools/make_rail_battalion.py`), so the two battalions are exactly the same too;
- a **battalion watch** in the runner (`--watch n`), a short report every n battle-seconds that can be read at this
  size (the long-hold `--timeline` prints every squad, which is unreadable at 190 squads).

![The rail battalion map](../screenshots/rail-battalion-map.png)

*The 8 x 8 km map. Blue's main base (rail hub) on the west edge, Red's on the east, each with its railway in from
its own edge. Ten towns (red circles), five a side, mirror images of each other, joined by roads (white). The pairs
nearest the middle (Dunstead and Dunby, Ysstead and Elby, Valford and Valwick) are 1.0 to 1.4 km apart: that is
where the two battalions are expected to meet. The long horizontal line is a barrier (an embankment) crossed only
at gaps.*

## Why
The game is meant to be played at this size, on maps this big, for hours. Things that never show in a small battle
show here: a march of 3 km taking longer than an attack is allowed to take, a commander juggling six companies, 190
squads thinking at once, supply walked and driven several kilometres, trucks meeting the enemy on a road, the front
forming (or failing to form) where two battalions meet. It is also the yardstick for performance at full size.

Both battalions attack. Neither is told where the front is. Each commander takes the towns nearest his own HQ
first, then the next ones, so where the two meet is decided by how fast they march and how the fighting goes. That
is the design's rule: the front forms on its own, never drawn by anyone (Core AI Spec, "Frontlines").

## The map
`tools/make_mirror_map.py` takes a map from the generator (`--write-map 8000 --seed 1`, see
[Main bases, towns and roads](rail-hubs-and-towns.md)) and keeps only its west half, then adds the mirror image of
that half (x becomes 8000 - x) as the east half:

- Blue's main base, railway and towns are kept; Red gets their mirror image (Red's base, railway and towns from the
  generator are dropped);
- a road that crossed the middle line is cut there, and its mirror meets it at the same point, so the road net
  stays joined (road points within 2 m are one junction, see [Roads for vehicles](roads-for-vehicles.md));
- walls, hedges and barriers are cut at the line; woods and fields are clipped to it; a hill sitting on the line is
  moved onto it and kept once; a ridge crossing it is cut there;
- a town within 200 m of the line would be moved onto it and kept once (this map has none);
- mirrored towns get new made-up names.

Mirroring left to right (rather than turning the map half a turn, as the meeting fields do) keeps every road
crossing of the middle line joined. North and south are not swapped, so Blue's north flank is Red's north flank;
the two sides still face the same ground.

```
dotnet run -c Release --project sim/GroundWar.Runner -- --write-map 8000 /tmp/generated.json --seed 1
python3 tools/make_mirror_map.py /tmp/generated.json data/maps/rail_battalion.json --name rail_battalion
python3 tools/render_map.py data/maps/rail_battalion.json docs/screenshots/rail-battalion-map.png --px 1400
```

## The scenario
`tools/make_rail_battalion.py` writes `data/scenarios/rail_battalion.json` (edit the script, not the file). Each
side, Red's the mirror image of Blue's:

| What | Where | Men |
|---|---|---|
| Battalion HQ (12 staff, radio) | the rail hub itself ([the hub is the HQ](hub-is-the-hq.md)) | 12 |
| Off-map artillery (4 guns, 60 HE, 12 smoke) | called by battalion HQ | - |
| Mortar section (4 tubes, 80 HE, 24 smoke), 2 MG sections (2 HMGs each, battalion assets) | 200-250 m in front of the base | 20 |
| Six rifle companies, A to F: company HQ (4, radio), 14 squads of 10 (8 rifles, a light MG, a sub-machine gun), an anti-tank team (3 rifles, 2 bazookas) | assembly areas 400 to 1,100 m in front of the base | 894 |
| A tank section (2 tanks) in each of A, B, C and D Companies | with its company | 8 tanks, 40 crew |
| F Company is the battalion reserve | nearest the base | (above) |
| A train at 30 minutes: 2nd Tank Platoon (4 tanks) and three reinforcement squads, which join F Company at 40 minutes | off the train at the hub | 4 tanks, 20 crew, 30 men |

That is 956 infantry and 16 tanks (80 crew) a side, 1,016 men in all. Supply comes from each side's railhead (two
carrying parties and a truck). Both battalion commanders (Maj. Ashford for Blue, Maj. Kessler for Red) have posture
**Attack**, the same traits (all 3), and their companies' captains are all 3 too. `"victory": "Hq"`: overrunning the
enemy's HQ wins at once. Otherwise, at four hours (`"endWhenQuiet": false`, so a lull doesn't end it), the side
left clearly stronger wins, or it is a draw (both attack, so there is no defender to "hold on").

## The battalion watch
```
dotnet run -c Release --project sim/GroundWar.Runner -- --scenario scenarios/rail_battalion.json --battles 1 --seed 1 --watch 900
```

Every 900 battle-seconds it prints a block (`sim/GroundWar.Sim/BattalionWatch.cs`):

```
=== 1:30  Blue 784/980 fit, tanks 12/12, trucks 1/1 (2 trips), squads supplied 79/80 | Red 904/980 fit, ...
    towns: Dunstead contested 22:2, Dunby empty, Belcourt Blue 280, ...
    front: [1-2 km: B 3645 R 4346] [2-3 km: B 4888 R 3312] ...
    Maj. Ashford: attacking: A Company (Valford), B Company (Valford); holding: C Company (Belcourt), ...
    STUCK: ...
```

- **fit**: fighting men not hit or broken, out of those on the battlefield (men still on the train aren't counted;
  tank crews inside their tanks aren't "fit" men, the tanks are counted separately). Tanks alive, how many are stuck
  (immobilised) or dry (out of fuel). Trucks running and their trips. Squads supplied (a clear line to a depot in
  reach), and `HUB LOST` if the railhead has been taken.
- **towns**: who has fighting men inside each town's radius right now (the truth, not what either side believes).
- **front**: for each 1 km band from north to south, the furthest east of Blue's fighting men and the furthest west
  of Red's. Where they are close (or Blue's number is bigger than Red's: mixed up) there is fighting; where a band
  has only one side, nobody has gone there.
- the battalion commanders' tasks for their companies, as the game's battalion panel shows them.
- **STUCK**: a group with an order to advance or attack, not there yet, that hasn't moved 25 m in 20 minutes while
  out of any fight (not under fire for 5 minutes, not in contact) and not immobilised. A healthy run has none.

Between the blocks come the battalion commanders' log lines, trains, trucks wrecked, the hub and HQs.

## What to expect
A healthy run of this battle shows:

1. **Both battalions march out along the roads in the first half hour** and take the towns on their own side.
2. **They meet in the middle belt** (x 3,000 to 5,000) somewhere between 45 minutes and an hour and a half, and a
   front forms there by itself: in the watch, the bands where both sides have men close together grow from one to
   several. Where it forms differs from seed to seed.
3. **Supply keeps flowing**: nearly every squad supplied while the front holds; trucks making trips from the
   railhead along the roads; a truck or a carrying party sometimes caught by the enemy, more often later in the
   battle when the front is ragged.
4. **The hubs matter**: the hub is the HQ, so a side that pushes through to the other's base and takes it wins
   (and a lost hub cuts all supply and stops trains), so each commander guards his base.
5. **No stuck groups**, and nobody wandering: a company that has taken a town holds it.
6. **A roughly even fight**: over several seeds, neither side should win much more often than the other (the map
   and the battalions are mirror images), and most battles should still be going at four hours or end with one HQ
   overrun late.
7. **Performance**: the runner manages the four hours at about 10 to 25 times real time with three battles running
   at once on a 4-core machine (quiet marching is fastest, the big fights slowest).

## Results
The first runs (seeds 1 to 3, the first 90 minutes) showed that the battle did not yet play like that:

- **Almost nobody fought for an hour and a half.** Each commander sent two companies at his nearest town; the march
  there (about 2 km) took longer than the 15 minutes an attack was allowed (`battalion.attackTimeLimit`), so the
  attack was called off as "got nowhere" while the companies were still on the road. They took the town anyway, but
  the commander no longer counted them as holding it, so he sent them on to the next town, and the next. Towns were
  taken and left behind, and in seed 1 neither side had lost a man at 1:30.
  **Fixed:** an attack is now given extra time for a long march (1 s per metre beyond 1 km, see
  [Battalion commander](battalion-commander.md)). That wasn't enough: companies reached their town in about 20
  minutes but forming up and going in took longer than was left, so attacks were still called off at about 24
  minutes. Now, after a long march, the attack's 15 minutes start when the company is within 500 m of the place.
  With it, a company takes its town (seed 1: Blue takes Dunstead at 26 minutes, 31 since squads follow their routes round walls) and holds it.
- **Red's squads started "unsupplied"** for the first 10 seconds (the first supply check ran before each squad's
  position had been worked out, so every squad was taken to be at the map's top-left corner, which is in reach of
  Blue's railhead but not Red's). **Fixed** (see [Supply](supply.md)).

- **Tank sections ran off into the enemy's rear.** A section told to hold at a town drove the way it faced, past
  the town and on for kilometres: Red tanks were seen at x = 222, inside Blue's base, cutting Blue's supply lines.
  Once that was fixed, the same sections sat 350 m short of their town with "can't find a way through", because
  their place in the formation was in a wood. **Fixed** (both, see [Tanks](tanks.md)).

- **Whole companies stood for an hour at the railway embankment.** In every 4-hour run, on both sides, the
  watch reported A Company's squads STUCK for 30 to 75 minutes just south of the embankment (y 2523). Their squad
  leaders had planned good routes along it to the gap, but skipped ahead along the route through the embankment
  and headed for a waypoint on the far side, so they walked into it, and the men couldn't find a way for such a
  long leg. **Fixed:** a squad leader only skips ahead to a waypoint his men can walk to in a straight line (see
  [Squad routes](squad-routes.md)).

The rest are being fixed in their own changes; this page will be updated with the results after them.

## How to tune
- The battalion: `tools/make_rail_battalion.py` (companies, squads per company, tanks, the train, traits), then run
  it to rewrite the scenario. Keep both sides the same: the point of this battle is that only the dice and the AI
  differ.
- The map: a different generator seed, then `tools/make_mirror_map.py`.
- Rules that matter most at this size: `battalion` and `strength` in `data/rules.json` (how commanders attack and
  patrol), `supply` (reach, carrying parties), `activity` (how much quiet squads think, which sets the speed).

## How to test
`dotnet test sim/GroundWar.Sim.Tests --filter RailBattalionTests`:
- the map is the same from both sides (every wall, hedge, wood, field, road, hill and town has a mirror twin; the
  bases are mirror images), with at least eight towns;
- both battalions are the same (same men, same tanks, every Blue group has a Red twin with the same men at the
  mirrored place), about 1,000 men a side, both attacking, each HQ inside its own base, a train each;
- the watch reports every town, the same numbers for both sides at the start, and no stuck groups;
- a group with somewhere to go that hasn't moved for 20 minutes, out of any fight, is reported stuck.
- a squad just south of the embankment, sent to a place north of it, follows its route to the gap and through
  within 25 minutes (`ASquadFollowsItsRouteThroughTheEmbankmentGap`).
