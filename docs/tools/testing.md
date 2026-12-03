# Testing and tuning

How the game is checked between playtests, and how to try changes.

## Automated tests
`sim/GroundWar.Sim.Tests/` (xUnit). Run with:

```
dotnet test sim/GroundWar.Sim.Tests
```

| File | Checks |
|---|---|
| `MapTests.cs` | Sight lines, wall and crater protection, cover point generation, path finding, the grid |
| `HugeMapTests.cs` | The fine-level world fits a 20 x 20 km map: the nav grid's memory and build time, path finding in the far corner and across many tiles, tank woods blocking, a 20 km battle map that makes no trees or cover up front, cover that comes out the same whichever chunk is made first, a 20 km battle grid that costs nothing until read and keeps control only round the soldiers, and a small nearby-soldiers lookup (prints the measured numbers to the test log) |
| `BattleTests.cs` | Same seed = same battle, battles end on time, cover use, suppression fading, broken men flee, sergeants replaced |
| `SquadTests.cs` | Teams, sight lines, each squad's own picture of the enemy, flanking, suppress order, digging in |
| `FairnessTests.cs` | Every meeting map is the same from both ends |
| `TankTests.cs` | Armour, anti-tank weapons, the tank driving and fighting |
| `CommsTests.cs` | Order delay by phone and runner, cut lines, flares, reports reaching HQ |
| `BattalionTests.cs` | Your second in command waits until you hand over; an attacking battalion sends two companies together at one key point and keeps its reserve; a defender holds its key points and counterattacks one that falls; artillery timing and spread; overrunning an HQ wins |
| `SupportTests.cs` | Smoke blocks sight but not bullets and drifts; fire missions take time and land round the target; commanders plan and ask for mortar fire; attaching an MG section; defensive fire; ammunition running out |
| `ReplayTests.cs` | Same seed and same player commands give the same battle; the after-action report adds up |
| `CompanyTests.cs` | The company commander: brief-back, choosing the covered flank, approve and reject, refusing and being overruled, traits, company messages |
| `ActivityLodTests.cs` | Activity LOD: quiet squads look less often, enemy known makes them Alert or Contact, a shot or a new order wakes them at once, the quiet spell, Contact always on time while quiet men take turns under the budget, switching it off, same seed same battle |
| `StrengthMapTests.cs` | The battalion commander's strength map: sightings grouped, machine guns weighted, groups remembered then fading, a garrison assumed at enemy-held places (not for a counterattack), thresholds raised by failures, waiting on short odds, calling off an attack whose odds turn |
| `MarchRouteTests.cs` | Commander-level routes in use: a long move comes with a march route along the road, squads make for the road and march faster on it, short moves get none, march cost counts the road |
| `CompanyDefenceTests.cs` | The company on the defence: which squad is the reserve, two up and one back on new ground, keeping posts already held, backing up a pressed post, counterattacking a lost one only with the men for it, keeping the reserve back once the line has gone, the "falling back" report |
| `HugeMapScaleTests.cs` | The route planning holds on a generated 20 km map: bake time and size, squad and commander route times, a battalion re-planning at once through the budget |
| `MapBakeTests.cs` | The map bake for huge maps: pockets, crossings, islands, ground numbers, saving/loading, stale-bake refusal, repeatability, a 5 km bake |
| `CommanderRouteTests.cs` | Commander routes on ~1 km areas and roads: roads in map files, taking the road, road vs track, junctions, bridges, agreement with squad routes, save/load |
| `SquadRouterTests.cs` | Squad routes on the bake: straight over open ground, through the only gap, none into walled-off areas, around woods, away from a known enemy's view; the per-tick route budget |
| `TerrainTests.cs` | The ground: crests, woods, hedgerows and crops hide and protect as they should; flat maps behave as before |
| `CohesionTests.cs` | The squad's nerve: losses, surprise and flank fire shake it; squads go to ground, give up, break and rally together |
| `PatrolTests.cs` | Suspected vs confirmed groups, a spot seen empty cleared, patrols from a quiet company that come back, no artillery on a guess, ground round his men counted as seen, patrols to ground nobody has seen |
| `SupplyTests.cs` | Supply: depots at the HQ, carrying parties of real men that walk ammunition, stores and rations out and back (slower further out, topping up squads near the drop, losing a hit man's share, turning back from the enemy ahead, wiped out with their load), cut-off squads making for friendly lines after ten minutes (not in a close fight or on the attack), a line cut by an enemy man across it but not by the enemy in front, holes wearing back to scrapes without stores, rations capping readiness, depots taken |
| `RailHubTests.cs` | Main bases and towns: a railhead depot at a side's main base instead of the HQ dump, forward depots kept, one base per side, towns as key points, maps without bases unchanged, a generated battle map with both bases and one road net joining every town; trains (`TrainTests`): groups waiting at the hub until the train is in, a lost hub's train never coming, broken men leaving from the hub, the rail hubs scenario |
| `RoadsForVehiclesTests.cs` | Vehicles on roads: faster than men on a road, long drives along the road (none for short drives, no roads, or a detour), a tank getting there sooner by road, roads joining at shared points |
| `WorksTests.cs` | Wire and trenches: a squad dug in deep lays wire then digs trenches, wire slows men crossing it, attackers stop and cut gaps through it (not its own men or men not attacking), shells cut it, it falls apart when left, trenches protect all along and decay when empty |
| `RealismTests.cs` | The realism report measures properly and doesn't change the battle it watches; each drill is a fight that ends |

GitHub runs these on every pull request (`.github/workflows/ci.yml`), plus 10 headless battles and a build of the
Godot code. A pull request with a red cross has a failing check.

## The headless battle runner
`sim/GroundWar.Runner`. Runs battles with no screen, thousands of times faster than real time, and prints a table:
winner, time, losses, how many broke, shots, hits and time in cover for each battle, then a summary.

```
dotnet run -c Release --project sim/GroundWar.Runner -- --battles 200                                   # firefight, 200 seeds
dotnet run -c Release --project sim/GroundWar.Runner -- --scenario scenarios/town_attack.json --battles 200
dotnet run -c Release --project sim/GroundWar.Runner -- --battles 1 --seed 4 --log                      # every decision in one battle
dotnet run -c Release --project sim/GroundWar.Runner -- --scenario scenarios/meeting.json --map maps/meeting_field_c.json --battles 300
dotnet run -c Release --project sim/GroundWar.Runner -- --scenario scenarios/stress_1000.json --battles 1 --profile   # timing
```

| Option | Does |
|---|---|
| `--scenario <path>` | Which scenario (relative to `data/`); default the firefight |
| `--battles <n>` | How many battles, default 20 (seeds 1..n, or counting up from `--seed`) |
| `--seed <n>` | First seed |
| `--log` | Print every log line (decisions, thoughts, casualties) of the first battle |
| `--report` | Print the after-action report of the first battle |
| `--map <path>` | Fight the scenario on a different map |
| `--profile` | Print where the time goes each tick |
| `--perf n [--until t]` | Play one battle and every n battle-seconds print its speed, where the tick time went, path searches and a state fingerprint (to prove a speed-up changed nothing); stop at battle-second t. See [Performance](../systems/performance.md) |
| `--realism` | After the table, print the [realism report](../systems/realism-report.md) for the scenario: how the battles were fought, against the targets in `data/realism.json` |
| `--bake` | Bake every map in `data/maps` (writes `NAME.bake` beside each; skips ones already up to date). See [Huge maps](../systems/map-bake.md) |
| `--bake-generated <metres>` | Make a square test map that many metres across (e.g. 20000), time its bake, 200 random squad routes and 200 commander routes; `--seed` picks the map |
| `--bench-paths [sizes]` | The huge-map path benchmark: bake, squad routes, commander routes and the route budget at each map size (default 2, 5, 10 and 20 km). Results in [Huge maps](../systems/map-bake.md#benchmark-does-it-hold-at-huge-sizes) |
| `--realism-suite` | Play every scenario listed in `data/realism.json` (30 battles each, or `--battles n`) and print one realism table for all of them |
| `--write-map <metres> <file>` | Write a made-up square battle map that many metres across, with named towns, a joined-up road net and each side's main base (rail hub) and railway, as a map file; `--seed` picks the map. Draw it with `python3 tools/render_map.py <file> <png>`. See [Main bases, towns and roads](../systems/rail-hubs-and-towns.md) |
| `--timeline n` | Print the first battle as a timeline: every n battle-seconds each squad's holes, supply and works, the carrying parties and the tanks, with the key log lines in between; and one summary line per battle. For the [long-hold drill](../systems/long-hold.md) |
| `--watch n` | Print the first battle as a battalion-sized timeline: every n battle-seconds one short block (men fit per side, tanks, trucks, supply, who stands in each town, the front in 1 km bands, the battalion commanders' tasks, groups that look stuck), with the battalion commanders', trains' and trucks' log lines in between. For the [rail battalion battle](../systems/rail-battalion.md) |
| `--snapshots t1,t2,... prefix` | With `--watch`: at each of those battle-seconds, write where every man, tank and truck stands to `prefix_t.json`, for `tools/render_map.py --units` (top-down pictures of the battle). See the [rail battalion battle](../systems/rail-battalion.md) |

There is no player in the runner, so in a scenario with battalion commanders the player's battalion is handed over to
his second in command at the start, and both sides are run by the computer. A battalion battle takes about a
minute of computer time each (an hour of battle with some 250 men); run several runners at once for big batches.

**Current results** (200 battles each, 1 Nov 2026, after milestone 8):

| Scenario | Blue | Red | Draws |
|---|---|---|---|
| Squad attack | 127 | 73 | 0 |
| Firefight at the wall | 31 | 169 | 0 |
| Meeting engagement | 94 | 95 | 11 |
| Town attack | 27 | 153 | 20 |
| Tank support | 168 | 32 | 0 |
| Orders under fire | 117 | 83 | 0 |
| Farmhouse with support (mortars, smoke, MG section) | 99 | 77 | 24 |
| Battalion battle (12 battles, seeds 1–12, both battalions run by the computer; November 2026, with the company defender brain) | 5 | 7 | 0 |
| Farmhouse (company attack) | 94 | 99 | 7 |

**After the ground was added** (100 battles each, 12 Nov 2026; only scenarios on the farmhouse and valley maps
changed, see [The ground](../systems/terrain.md#what-it-did-to-the-battles) for why the attacker now does so well):

| Scenario | Blue | Red | Draws |
|---|---|---|---|
| Farmhouse (company attack) | 80 | 18 | 2 |
| Farmhouse with support | 97 | 1 | 2 |
| Tank platoons | 85 | 14 | 1 |
| Battalion battle (15 battles; it was 51 / 49 of 100 before) | 6 | 9 | 0 |
| Tank platoons (milestone 8) | 124 | 74 | 2 |

**How the battles are fought** (not just who wins) is measured by the realism report: see
[The realism report and the drills](../systems/realism-report.md). 17 of 60 measures were in range before the core AI rework and 37 of 60 after squad cohesion (12 Nov 2026); win/loss after that step is in [Morale and suppression](../systems/morale-and-suppression.md#what-it-did-to-the-battles).

## Screenshot mode
The game can render a frame with no window and save it, which is how screenshots for pull requests are made:

```
godot --path . --rendering-driver vulkan -- --screenshot=out.png --scenario=0 --seconds=120 \
      --camera=210,100,30,-60,-40 --overlays=gclp --select=12 --seed=1
```

`--camera=x,y,distance,yaw,pitch`; `--overlays=` letters are the overlay keys (g grid, c cover, l lines, p plans, t thoughts,
b bars, f = fog off, j = battle cam, r = show the after-action report); `--select=` a soldier id; `--handover` (after
`--seed` and `--scenario`) hands your battalion to your second in command, as the runner does; `--details` turns details on (I), `--help` shows the key
list (H), `--clear` hides the whole HUD (F1). It prints draw calls, node count and soldier-update time.
On a headless Linux machine wrap it in `xvfb-run`.

## Scenarios
`data/scenarios/*.json`: map, time limit, and for each side its squads, with order, objective, starting area,
facing and weapons. Tab in the game cycles through them in the order listed in `game/Main.cs`.

| Scenario | Purpose |
|---|---|
| `squad_attack` | Two Blue squads (one suppressing, one attacking) against a Red squad and a hidden MG post |
| `firefight` | One Blue squad attacks alone; should usually fail |
| `meeting` | Two equal squads advance into each other on a fair map; should be about even |
| `town_attack` | Street fighting in dense cover; the defender usually holds |
| `tank_support` | The firefight with a Blue tank; Red has an anti-tank rifle and bazookas |
| `orders_under_fire` | The squad attack with an HQ: orders by phone and runner, late reports |
| `farmhouse` | A Company (Capt. Hale, four squads) attacks a farmhouse held by a Red company; brief-back and phased plans |
| `battalion` | Milestone 7, part 2: three companies a side on the 1 km valley map (`tools/make_valley_map.py`). Red holds a village and a farm with a reserve at the churchyard; Blue attacks; won by overrunning the enemy HQ. Both battalions have a commander (in the runner both are run by the computer) |
| `farmhouse_support` | The farmhouse with battalion support: Blue mortars (HE and smoke) and an MG section attached to A Company; Red mortars |
| `tank_platoons` | Milestone 8: the farmhouse with a Blue platoon of four tanks attached to A Company. Red has an anti-tank rifle, a bazooka team and two tanks of its own |
| `stress_1000` | 1,000 a side, to check speed |
| `drill_mg`, `drill_flanked`, `drill_ambush` | The three drills on the small drill field: a squad meets a machine gun, a squad is flanked, an ambush. See [The realism report and the drills](../systems/realism-report.md) |
| `drill_defence` | The farmhouse attack against a Red company with a fourth squad kept back: the company defender brain (reserve, back-up, counterattack). See [Company defence](../systems/company-defence.md) |

## Maps
Hand-written JSON (see [Map and cover](../systems/map-and-cover.md)). `tools/make_town_map.py` generates `town.json`
from a fixed seed (`python3 tools/make_town_map.py`).

## Tuning workflow
1. Change a number in `data/*.json`.
2. Press R in the game to watch, or run 200 battles in the runner to see what it does to results.
3. If a change is kept, update the results table above and the relevant system page.
