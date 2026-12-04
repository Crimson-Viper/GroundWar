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
**Attack** and the same traits: aggression 4 (bold enough to attack two towns at once when he has companies to
spare), everything else 3. Their companies' captains are all 3. With aggression 3 each commander took his own five
towns one at a time and the first shots came only after about 2 hours 15 minutes of a 4-hour battle; at 4 the two
battalions meet at about 1 hour 30. `"victory": "Hq"`: overrunning the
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
  (immobilised) or dry (out of fuel). Men who have surrendered and men who fled the field (left on a train or off
  the map), when there are any. Trucks running and their trips. Squads supplied (a clear line to a depot in
  reach), and `HUB LOST` if the railhead has been taken.
- **towns**: who has fighting men inside each town's radius right now (the truth, not what either side believes).
- **front**: for each 1 km band from north to south, the furthest east of Blue's fighting men and the furthest west
  of Red's. Where they are close (or Blue's number is bigger than Red's: mixed up) there is fighting; where a band
  has only one side, nobody has gone there.
- the battalion commanders' tasks for their companies, as the game's battalion panel shows them.
- **STUCK**: a group with an order to advance or attack, not there yet, that hasn't moved 25 m in 20 minutes while
  out of any fight (not under fire for 5 minutes, not in contact) and not immobilised. A healthy run has none.

Between the blocks come the battalion commanders' log lines, garrisons left in towns, trains, trucks wrecked, the hub and HQs. (The battle
log keeps only its last 20,000 lines and a battalion fills that in well under an hour, so the watch counts lines by
`BattleLog.Added`, not by index; before, it skipped the commanders' news once old lines were dropped.)

### Pictures of the battle
```
dotnet run -c Release --project sim/GroundWar.Runner -- --scenario scenarios/rail_battalion.json --battles 1 --seed 1 \
    --watch 900 --snapshots 3600,7200,10800,14000 /tmp/rb
python3 tools/render_map.py data/maps/rail_battalion.json /tmp/rb_7200.png --px 1600 --units /tmp/rb_7200.json
```
`--snapshots` (only with `--watch`) writes where every man, tank and truck stands at each of those battle-seconds
(`BattalionWatch.WritePositions`: side, kind, fit/broken/down, x, y; men on the train or riding are left out).
`render_map.py --units` draws them on the map: fit men as dots in their side's colour, broken men pale, men down
grey, tanks as squares, trucks as diamonds, and the battle time in the corner.

## Watching it in the game
The battle is the last scenario in the game (`game/Main.cs`, `Scenarios`): start the game and press **Shift+Tab** once
(Shift+Tab goes back through the list, so the last one is one press from the first), or start it with
`godot --path . -- --scenario=16`. It loads in 10 to 30 seconds and runs at the game's normal speeds; 7 and 8
fast-forward the first hour's march. In the game you are Blue's battalion commander, so Blue does nothing until you
give orders; press **K** to hand Blue to your second in command (the runner does this at the start).

The game was made for battle-sized maps (a few hundred metres), so a few things change on a map this big, all
decided by the map's size, so small maps look exactly as before:

- **The camera zooms out far enough to see the whole map** (`game/CameraRig.cs`: the furthest it goes is 0.9 times the
  map's width, at least 520 m; the camera's far plane is 2.5 times that). It starts out that far, so the first view
  is the [map table](spectacle.md) with the whole battlefield on it.
- **The map table shows the roads, railways, towns and main bases**, with the town and base names, and on a map over
  2 km wide a 1 km grid instead of a 50 m one (`game/TableView.cs`, `Paint`). The counters and names grow as the
  camera goes out (`cameraDistance / 600`), so they stay readable from 7 km up. V shows the enemy's counters too
  (fog of war off).
- **The haze thins out as the camera goes up** (`game/Main.cs`, `HazeDensity`, `HazeFullUpTo`): full strength up to
  500 m, then less in proportion, so from 7 km the map isn't lost in it (Jimmy, 3 Dec 2026: "very foggy"). The map
  table ignores the haze altogether.
- **The ground is drawn with coarser squares** (`game/MapView.cs`, `BuildTerrain`): about 1,000 a side at most, so 12 m
  squares on 8 km instead of 4 m (4.4 million points would be too slow to build and draw).

The game reads the map's roads, towns and bases through `Battle.MapDef` (read only).

## What to expect
A healthy run of this battle shows:

1. **Both battalions march out along the roads in the first half hour** and take the towns on their own side.
2. **They meet in the middle belt** (x 3,000 to 5,000) somewhere between an hour and an hour and three quarters, and a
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
7. **Performance**: a battle on its own runs at about 16 times real time while the battalions march, slowing to 2
   to 4 times when both are fighting. Three battles at once on a 4-core machine take about two hours for the four
   hours.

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

- **The first shots came only after about 2 hours 15 minutes** of a 4-hour battle: each commander (aggression 3)
  took the five towns on his own side one at a time before going further. **Tuned:** both commanders now have
  aggression 4 and attack two towns at once when they have the companies, so the battalions meet at about 1:15 to
  1:45.
- **The watch skipped the commanders' news** once the battle log was full (it keeps the last 20,000 lines, and a
  battalion fills that in well under an hour). "Has taken" lines were missing from whole 4-hour runs. **Fixed:** the
  watch counts lines by `BattleLog.Added`.

### After the fixes (30 Nov 2026)
Seeds 1 to 3, four hours each, with every fix above:

| | Seed 1 | Seed 2 | Seed 3 |
|---|---|---|---|
| First losses | 1:15 to 1:30 | 1:00 to 1:15 | 1:30 to 1:45 |
| Fit at 4:00 (Blue / Red, of 1,040) | 287 / 454 | 393 / 482 | 432 / 255 |
| Tanks left (Blue / Red, of 12) | 4 / 7 | 2 / 6 | 3 / 3 |
| Result | Red holds the objective | draw | draw |
| Groups reported STUCK | none | none | one squad, once |

What that shows against the list above:
1. Both battalions march out along the roads and take their own nearest towns in the first half hour.
2. **The front forms on its own** in the middle belt, around the four middle towns (Dunstead, Dunby, Ysstead, Elby),
   and changes hands there: in seed 1 Dunstead is fought over from 1:30 to the end, held by Blue, then Red, then
   Blue, then Red again, and small parties of both sides end up in each other's back towns. Nobody draws a line;
   where the fighting is differs from seed to seed.
3. **Supply flows**, by carrying parties and trucks from each railhead along the roads. Squads that push far into
   the enemy's half go unsupplied (beyond the 4 km reach): in seed 3, Blue took Red's towns Marmere and Normere
   and by 4:00 only 3 of its 48 squads had supply. **Trucks get hit**: in seed 1 Red's truck was caught on the road
   and wrecked at 2:33. Trucks also turn back when the road ahead is blocked or under fire (3 to 7 times a run).
4. **The hubs matter**: in seed 3 a Red party slipped round the north and reached Blue's base by 3:15, and
   cut off nearly all of Blue's supply for a while. It did that by standing across the ground between Blue's
   railhead and its squads (a supply line is cut when an enemy is across it), not by touching the railway, which
   can't be cut (trains are backstory only, Jimmy 30 Nov 2026).
5. **No stuck companies.** One squad in seed 3 stood 45 minutes on the embankment line itself, 50 m from a gap
   (still open, see below).
6. **An even fight**: one win each way would be the ideal; over three seeds Red won one, and the two draws ended
   one with Red stronger and one with Blue much stronger. Both sides lose 55 to 75% of their fit men and most of
   their tanks by four hours.
7. **Speed**: a battle on its own runs about 16 times real time while the battalions march, and slows to 2 to 4
   times once both are fighting; three battles at once on a 4-core machine take about two hours for the four hours.

**3 Dec 2026:** a closer look at seed 1 found attacks on empty towns being reported as failed (three by 0:35),
because company commanders gave a 2 km march five minutes before calling it stalled.
Fixed in [Attacks after a long march](long-marches.md). Re-run below ("With the battalion command layer").

Still open:
- the squad standing on the embankment line (seed 3, A 1st Squad at 1429, 2522 for 45 minutes);
- a battalion commander strips the garrison of a town once it is quiet (a company holding a quiet town is free for
  the next attack), so towns behind the front are often left empty and change hands to small raiding parties.
  **Fixed 3 Dec 2026:** a company sent on from a town leaves a squad to hold it, and an attacking commander now
  brings a company back when enemy are near his hub ([Garrisons and the HQ guard](garrisons-and-hq-guard.md)).
  The four-hour results above are from before this change; the ones below are with it.

### With the battalion command layer (3 Dec 2026)
Seeds 1 to 3, four hours, run twice: once with only the first two changes (garrisons and the HQ guard; attacks
after a long march), and once with all six (those two, plus
[help for a hard-pressed company](helping-a-pressed-company.md), [successors](successor.md), [H-hour](h-hour.md)
and [the commander giving out his machine guns](attaching-support.md)). Every battle ran the full four hours and
ended on time; none crashed.

| | Seed | Winner | Lost Blue | Lost Red | Broke Blue / Red | Tanks knocked out (of 24) |
|---|---|---|---|---|---|---|
| First two changes | 1 | Red | 303 | 296 | 155 / 165 | 14 |
| | 2 | Red | 322 | 320 | 193 / 97 | 7 |
| | 3 | Red | 229 | 284 | 129 / 135 | 7 |
| All six | 1 | Blue | 234 | 267 | 124 / 165 | 8 |
| | 2 | Red | 262 | 263 | 120 / 144 | 9 |
| | 3 | Blue | 333 | 281 | 207 / 157 | 13 |

What the battalion watch shows (seed 1 / 2 / 3):

| Lines | First two changes | All six |
|---|---|---|
| "has taken" (a town taken) | 19 / 17 / 16 | 17 / 15 / 17 |
| attacks that "got nowhere" | 3 / 4 / 5 | 4 / 2 / 2 |
| attacks reported failed | 4 / 2 / 3 | 2 / 2 / 3 |
| garrisons left ("leaves ... to hold") | 15 / 14 / 12 | 13 / 13 / 14 |
| attack called off, "the odds have turned" | 4 / 4 / 2 | not counted |
| HQ guard called back | 0 / 0 / 0 | 0 / 0 / 0 |
| orders with an H-hour | | 19 / 20 / 21 |
| machine-gun sections given out | | 4 / 4 / 4 |
| battalion hears "hard pressed" | | 0 / 2 / 2 |

What this does and doesn't show:
- **Garrisons work.** In every battle the first four towns had a squad in them by 0:35, and 12 to 15 squads were
  left over the four hours. Most towns at 4:00 are held by about 10 men: a garrison.
- **The HQ guard was never needed**: no enemy got near either hub in any of the six battles.
- **Three seeds can't say who is favoured.** Red won three of three before the last four changes and one of three
  after, on a mirrored map. Part of that was a real lean towards Red, found afterwards: Blue's captains still waited
  for the player to approve their plans after the battalion was handed over (see the next section; fixed).
- **H-hour, the machine guns and "hard pressed" all happen** in a full battle (the counts above). Whether a
  company waited for its H-hour, and what a captain did with his section, was not in the watch output for these
  runs: those are the captains' own lines, and the watch only showed the battalion commanders'. It shows them now
  ("H-hour", "has joined", "leader takes over").
- **Late in the battle attacks are called off "10 against 20"**: after about 2:40 a worn company (strength about
  10) is sent at a town he assumes is garrisoned (20), and he calls it off again. Two to four times a battle. Not
  looked into yet.
- **Blue's supply truck was lost in all three battles with all six changes** (Red's in none; neither side's in the
  first batch). Not looked into yet. It may be chance, or the hub being emptier now that its machine-gun sections
  go forward.
- **Speed**: the second batch took 14 minutes a battle against 42 to 97 for the first, on the same machine. The
  wide-search speed-up that merged between the two is the likely reason; it was not measured separately.

Seed 1 at 1:30, 2:30 and 3:53 from the 30 November runs (Blue's base on the left, Red's on the right; dots are men, pale ones broken, grey
ones down; squares are tanks):

![Seed 1 at 1:30](../screenshots/rail-battalion-seed1-1h30.png)
![Seed 1 at 2:30](../screenshots/rail-battalion-seed1-2h30.png)
![Seed 1 at 3:53](../screenshots/rail-battalion-seed1-3h53.png)

### 3 Dec 2026: with the Core AI answers, garrisons and HQ guards
Re-run on main after the Core AI answers (surrender and running to the rear, leaders steadying men, holding fire to
save ammunition, digging in unordered: PRs #85 to #88) and garrisons with HQ guards (#90), before #91 to #98 (run at
the same time as the section above). Seeds 1 to 3, four hours:

| | Seed 1 | Seed 2 | Seed 3 |
|---|---|---|---|
| Before #90 (#84 to #88 only) | Blue holds the objective (289 / 483 lost) | draw | not finished |
| Main with #90 | **Red overran Blue's HQ at 2:14** | **Red overran Blue's HQ at 2:47** | Red holds the objective |
| With the brief-back fix below | draw (fit 286 / 299) | Blue holds the objective (291 / 229) | Blue holds the objective (439 / 280) |
| Surrendered by the end, Blue / Red (with the fix) | 192 / 127 | 136 / 223 | 89 / 123 |
| Groups reported STUCK | none in any run | | |

- **Red won all three on a mirrored map.** In every run Blue lost more men than Red at first contact (seed 1:
  Blue 841 fit to Red 968 at 1:30). The cause was not the map. Blue is the player's side. The runner (and K in the
  game) hands Blue to Maj. Ashford, but Blue's captains still **briefed back their plans and waited** for the player
  to approve: the message up, 10 seconds, the reply down, for every new plan. Red's captains start at once. So Blue
  was a step behind in every fight. **Fixed:** once the battalion is handed over, the player's captains get on with it
  like the enemy's (`CompanyCommander`, see [Company commander](company-commander.md#the-brief-back); test
  `WithTheBattalionHandedOverNobodyWaitsForTheBriefBack`). With the fix: a draw and two Blue wins. Three seeds is too
  few to call that a Blue bias; the earlier runs gave Red one win and two draws.
- **Surrender happens but there is no mass surrender**: 90 to 220 men a side by four hours (10 to 20% of the
  battalion), most of them late in the battle when squads are cut off and broken. A handful of men a side flee the
  field.
- **Battle length**: no battle ended early once the fix was in; both sides lose 55 to 75% of their fit men by four
  hours, as before. Contact at about 1:15 to 1:30, as before. No stuck groups, no stalls, no endless fights.
- **Speed**: about 4 times real time per battle with three at once on 4 cores (as before).
- The realism suite is identical with the fix (51 of 60 at 100 battles): its battles have no battalion to hand over.

Seed 1 with the fix at 1:30, 2:30 and 4:00:

![Seed 1 at 1:30](../screenshots/rail-battalion-dec3-seed1-5400.png)
![Seed 1 at 2:30](../screenshots/rail-battalion-dec3-seed1-9000.png)
![Seed 1 at 4:00](../screenshots/rail-battalion-dec3-seed1-14400.png)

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
  within 25 minutes (`ASquadFollowsItsRouteThroughTheEmbankmentGap`);
- the positions file for the pictures has every man on the ground, and the same number for both sides at the start
  (`ThePositionsFileHasEveryoneOnTheGround`);
- the log counts every line even after dropping old ones (`TheLogCountsEveryLineAfterDroppingOldOnes`).
