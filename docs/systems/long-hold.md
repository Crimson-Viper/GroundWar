# The long-hold drill: four hours on a quiet front

## What it is
A drill scenario, `scenarios/long_hold.json`, that runs for **four hours of battle time** on a 3 × 1.2 km map, and
a **timeline** that lets the runner show what happened in it hour by hour. It is the test bed for the rules that only
show over hours, which no other scenario reaches:

- positions deepening and decaying ([Positions](positions.md)), wire and trenches ([Trenches and wire](trenches-and-wire.md));
- supply: depots, carrying parties, lines cut by the enemy, upkeep ([Supply](supply.md));
- cut-off squads making for friendly lines ([Supply: cut-off squads head home](supply.md));
- attackers cutting gaps in the enemy's wire;
- tanks burning fuel, going back to a depot to fill up ([Vehicle fuel and ammunition](vehicle-supply.md));
- men tiring over hours of work ([Tiredness](tiredness.md)).

The four-hour run takes about one to three minutes in the runner (100 to 300 times real time; quiet hours run
fastest). In the game it is the last scenario (Tab round to it; it is now the one before last, after it comes the rail battalion battle), and keys 7 and 8 fast-forward at 30× and 120×.

## Why
Every scenario we had lasted an hour or less, and most under 25 minutes. Holes take an hour to dig deep, wire comes
after that, building supplies last two hours, a squad heads home after ten minutes cut off, and a tank's fuel lasts
160 km. So all of that was built and unit-tested but had never been seen working together in a battle. Several
problems only show when it does (see [What the drill found](#what-the-drill-found)).

It is also a first look at what the 20 km maps will be like: long quiet spells, supply walked over a kilometre,
tanks driving back a long way to fill up.

## The scenario
The map (`data/maps/long_hold.json`, made by `tools/make_long_hold_map.py`) is farmland. From west to east:

| Where | What |
|---|---|
| x 120–170 | Blue's battalion HQ in a walled yard, with its supply dump (a depot at the HQ, two carrying parties) |
| x 1000 | Blue's tank platoon, three tanks in reserve, **3% fuel** (about 5 km of driving) |
| x 1215–1285 | Blue's A Company on a low ridge behind a hedge: company HQ, three squads |
| x 1585 | A copse beside the track back to the HQ, joined by a strip of trees to a long wood to the south-east |
| x 1760 | Blue's **Outpost** squad on a knoll, 500 m in front of the line |
| x 2400–2480 | Red's company on the reverse slope of a ridge: company HQ, three squads; two **Raider** squads in the long wood |
| x 2560 | Red's tank section, two tanks, **4% fuel** |
| x 2830–2880 | Red's battalion HQ in a walled farm, with its supply dump |

What each side's HQ sends, by the clock:

| Time | Order |
|---|---|
| 0:00 | Everyone holds where they are. Nothing else happens for an hour and a half |
| 1:30 | Red's two Raider squads go down the long wood into the copse behind the Outpost, across its supply line, and hold there |
| 3:00 | Red's company (three squads and the tank section) attacks Blue's line |
| 4:00 | Time up. The scenario has `"endWhenQuiet": false`, so a quiet spell doesn't end the battle |

Two small scenario options were added for it, and any scenario can use them:
- `"endWhenQuiet": false` (default true): run to the time limit even when nobody is fighting. Ordinary battles end
  once the shooting has died down and nobody is attacking (`Battle.CheckEnd`).
- `"fuel": 0.03` on a vehicle group (default 1): its tanks start with that share of a full tank. It only matters on a
  side with a depot (a side without one never uses fuel).

## Expected outcomes
What a believable four hours looks like, and how to see each in the timeline:

| When | What should happen | Look for |
|---|---|---|
| 0:00–2:00 | Every squad digs in; its holes get deeper. Men work in shifts, resting when tired | `holes N (M deep)` rises; deep at about 2:00 |
| 0:20–0:45 | The low-fuel tanks drive back to their dump, fill up and come back | "low on fuel, going back ...", "filled up and rearmed" |
| 2:00–3:00 | Squads dug in deep lay a wire belt, then join neighbouring holes with trenches | "starts laying wire", "has finished its wire", trench metres rise |
| from about 1:05 | Carrying parties walk building supplies and rations out to the squads using them; the further out, the longer the trip (about 15 minutes each way to the line) | party lines, "hands over ... stores and rations" |
| all along | Building supplies run down where squads keep up holes and works, and come back up when a party arrives; no squad that is supplied runs dry for long | `stores N%` |
| 1:30–1:45 | The Raiders reach the copse: the Outpost's supply line is cut | "Outpost is cut off from supply" |
| after that | The Outpost either falls back or breaks under fire from behind (a squad with the enemy at its back), or, if left alone for ten minutes, makes for friendly lines | "the enemy is behind us", "is breaking", or "has been cut off for 10 min: making for friendly lines" |
| once it is gone | Its empty holes lose their depth and cave in; its wire falls apart over two hours | `holes caved in`, its `wire N%` falling |
| 3:00 | Red's company is given the attack. Its commander may judge it too costly and refuse (that is his right), or go in | "Capt. Brandt plans ..." or "the attack has stalled" |
| if it goes in | Attackers reach the wire, cut gaps and go through under fire; the wired, dug-in line holds. The attackers are not worn out before they start (men rest between shifts) | "has cut a way through the enemy's wire", `wire gaps` |
| 4:00 | Time up: Blue held on. Few men hit overall (a quiet front, one failed attack) | `Result:` and `men hit` |

These are working expectations, not pass marks. Like the realism report, the drill shows where we are.

## The timeline
```
dotnet run -c Release --project sim/GroundWar.Runner -- --scenario scenarios/long_hold.json --battles 1 --timeline 1200
```
Every 1,200 battle-seconds (20 minutes) it prints a block:

```
--- 1:40  holes 82 (72 deep), trench cells 27, wire belts 11, shots so far 356, men hit 0
    Blue 1st Squad        10/10 holes 10 (10 deep)  stores  64%  rations  92%  ammo 100%  supplied wire 100% trenches 6
    Blue Outpost          10/10 holes 10 ( 0 deep)  stores   0%  rations  58%  ammo  77%  supplied wire 96% trenches 5
    Blue party 1: Loading up for Outpost (6 men, trips 1)
    Blue tank 42 (1st Tank Platoon): fuel 158.0 km, 60 rounds
```
and between blocks the key log lines (supply, carrying parties, wire, trenches, tanks filling up, attacks), each with
its time as h:mm:ss. After every battle it prints one summary line:

```
  seed 1: wire belts 9, trench 326 m, holes caved in 15, squads cut off 1, headed home 0, broke 3, hand-overs 29, ...
```
`--timeline` works on any scenario. With `--battles 8` the full timeline is the first battle's and every battle gets a
summary line, which is the quickest way to see how the drill varies from seed to seed.

The timeline only reads the battle: the same seed gives the same battle with or without it (there is a test).

## Results at the start (8 seeds)
On main before any fixes (seeds 1 to 8, four hours each):

| Measure | Seeds 1–8 |
|---|---|
| Blue held on | 8 of 8 |
| Wire belts finished | 9 every time: Blue's three line squads and the Outpost, Red's three squads, and both battalion HQs' staff (the two-man company HQs start a belt but don't finish it in four hours) |
| Trench dug | 240–326 m |
| Outpost cut off | 7 of 8 |
| Squads that headed home after ten minutes cut off | 1 (seed 2); in the others the Outpost fell back or broke under fire from behind first (in seed 1 the Raiders were seen coming and shot at, both sides were flanked, and the Outpost broke) |
| Carrying party hand-overs | 25–29 |
| Parties that turned back | 0–3 |
| Red's attack reached the wire and cut gaps | 4 of 8 (1–7 gaps); in the others the commander refused it or the men were spent before they got there |
| Tank fill-ups | 4 every time: all three Blue tanks, but only one of Red's two |
| Men hit | 5–14 |
| Speed | 77–300 times real time |

## What the drill found
Four problems that no short battle could show. The first two each have their own pull request and the last two share
one. The results above are from before the fixes; see [After the fixes](#after-the-fixes).

1. **A tank can't find its way back to a far depot.** The tank path search on the 1 m grid gives up after 40,000
   steps, which is a few hundred metres round a walled yard. One of Red's tanks sat for over an hour with "Can't find a
   way back to the depot", burning its last fuel. On a 20 km map no tank could ever get back.
   **Fixed:** when the 1 m search fails on a long drive, the way is planned on the map bake's 64 m sectors first and
   found on the 1 m grid a leg at a time ([Vehicle fuel and ammunition](vehicle-supply.md#how-it-works)). Over seeds
   1 to 8 every low-fuel tank now fills up (5 of 5 each time), and Red's two tanks join the 3 h attack, so more men
   are hit (19 to 44, against 5 to 14). Tank platoons and tank support (60 battles each) are the same battles as
   before, shot for shot; the realism suite has no tanks.
2. **Men dig for three hours without a rest and are spent before the attack.** Digging tires a man (+0.03 a second)
   and nothing stops him once he is dug in deep: he goes straight on to wire and trenches. After three hours of works
   every man of Red's company was at tiredness 100, and in several seeds the attack stopped "the men are spent" a few
   minutes after it started, without a shot fired.
   **Fixed:** men work in shifts. A man in a hole stops deepening it or working on the works at tiredness 50 and
   rests until he is down to 25 ([Tiredness: working in shifts](tiredness.md)). No attack stops "spent" now, and Red's
   attack reaches the wire and cuts gaps in 5 of 8 seeds (was 4). Holes take about two hours by the clock to get deep,
   so there is less wire and trench at the end (6 to 8 belts and 18 to 96 m of trench, against 9 belts and 230 to
   330 m), and the 1:00 to 1:30 rows of the expected outcomes now happen at about 2:00 to 2:30.
3. **Trench upkeep grows out of all proportion.** Each finished trench adds a quarter to a squad's upkeep of building
   supplies, but a squad of ten joins its holes with 10 to 17 short trenches of 2 to 5 m. That made a full load last
   half an hour instead of two hours: squads ran out between carrying-party trips again and again, and their deep
   holes wore away while the parties were still on the road.
   **Fixed:** trench upkeep goes by the metre, a tenth per 10 m ([Trenches and wire](trenches-and-wire.md)). Supplied
   squads out of building supplies, sampled every 20 minutes on seeds 1, 3, 5 and 7: 3 of 407 (was 9 of 400 with men
   working in shifts, and 13 of 110 in the drill's first runs).
4. **Trenches between holes that already touch.** Two holes 2 to 2.5 m apart were "joined" by a trench of no cells
   at all, logged as dug at once and counted towards upkeep.
   **Fixed:** holes closer than a trench cell plus a metre (2.5 m) count as joined already, so no empty trench is
   started, logged or counted.

## After the fixes
Seeds 1 to 8 with all four fixes:

| Measure | Seeds 1–8 |
|---|---|
| Blue held on | 8 of 8 |
| Wire belts finished | 6 to 8 |
| Trench dug | 22–108 m (men work in shifts, so holes are deep at about 2:00 and works start later) |
| Outpost cut off | 7 of 8 (one cut-off squad on Red's side too in some seeds) |
| Squads that headed home after ten minutes cut off | 2 (seeds 7 and 8) |
| Carrying party hand-overs | 18–25 |
| Supplied squads out of building supplies (seeds 1, 3, 5, 7, every 20 min) | 3 of 407 samples |
| Red's attack reached the wire and cut gaps | 4 of 8 (2 to 4 gaps); no attack stopped "spent" before it began |
| Tank fill-ups | 5 every time (all five low-fuel tanks) |
| Men hit | 15–62 (Red's tanks now join the attack) |

## Where in the code
| File | What |
|---|---|
| `data/scenarios/long_hold.json`, `data/maps/long_hold.json`, `tools/make_long_hold_map.py` | The drill and its map |
| `sim/GroundWar.Sim/Timeline.cs` | `Timeline.Block` (one block), `Timeline.Run` (runs a battle printing blocks and key log lines), `Timeline.Squads`, `Timeline.Holes`, `Timeline.Summarise` |
| `sim/GroundWar.Runner/Program.cs` | `--timeline N` |
| `sim/GroundWar.Sim/Data/ScenarioDef.cs` | `ScenarioDef.EndWhenQuiet`, `GroupDef.Fuel` |
| `sim/GroundWar.Sim/Battle.cs` | `CheckEnd` honours `EndWhenQuiet`; vehicle groups start with their `Fuel` |
| `game/Main.cs` | Speeds 7 (30×) and 8 (120×); the drill in the Tab list |

## How to tune
It is a scenario: change the orders' times, the forces or the fuel in `data/scenarios/long_hold.json`, or the ground
in `tools/make_long_hold_map.py` (then run it to remake the map). The rules it exercises are tuned in their own
sections of `data/rules.json` (`positions`, `works`, `supply`, `vehicleSupply`, `fatigue`).

## How to test
`dotnet test sim/GroundWar.Sim.Tests --filter LongHoldTests`:
- the drill is a 3 km map with a depot on each side, an Outpost, Raiders and tanks;
- tanks start with the fuel the scenario gives them, and full without it;
- a quiet front ends after a minute of quiet in an ordinary battle, but runs to the time limit with
  `endWhenQuiet: false`;
- the timeline prints a block every interval and once at the end, shows every squad and the tanks, leaves out squad
  tactic changes, and doesn't change the battle;
- the summary counts what the drill looks for.

The four-hour battle itself is not run in the tests (a minute or more). Run it with the runner, as above.

## Not done yet
- **Not in the realism suite.** Its measures are for firefights; four quiet hours and one attack would only dilute
  them. The drill has its own expected outcomes above instead.
- **Day and night.** Four hours of daylight; raids like the Raiders' were mostly made at night.
- **The battalion commanders.** The drill uses scripted orders, so no commander decides to cut the Outpost off or to
  attack the wire. Running it with battalion commanders on the 20 km maps comes later.
- **Artillery on the wire.** Red attacks without shelling the wire first.
