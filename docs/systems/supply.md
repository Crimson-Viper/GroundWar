# Supply: depots, carrying parties, supply lines and upkeep

## What it is
The first piece of logistics. Each side has supply depots, and each depot has **carrying parties**: small groups of
real men who load up ammunition, building supplies (wire, timber, sandbags) and rations (food and water) and walk them
out to squads that are running short, as long as the way from the depot to the squad is open. They can be seen, shot
at and killed on the way. A squad whose line is cut lives on what it has. Keeping dug positions up uses building supplies, so a cut-off
squad's holes slowly wear back to scrapes. Rations run down all the time, and a company short of them can't get back
to full readiness, however long it rests.

This is the Core AI Spec's "Fortifications need supply" and "Supply caps readiness" (both Agreed 29 November 2026),
its "Ammunition" default (resupply belongs to logistics), and the "Upkeep" and carrying-party rules in the Logistics
and Fortification design doc.

## Why
Without supply, a dug-in line was a fortress for ever, and the only way to beat it was to attack it. The spec wants a
second way: get across its supply and it wears down on its own, before any attack. It also wants a front held far
from its supply to be weaker than one held close to it.

Before the carrying parties, supply was a flow along a straight line and men started with all the ammunition they
would ever get. Now a squad that has shot off its ammunition can get more, but only by someone walking it up from the
rear. That walk takes time, uses men, and can be ambushed, so supply has a place on the battlefield that both sides
can see and fight over.

The front is still never drawn. Nobody marks where "our side" ends. A line is cut only where enemy men are actually
standing across it, so a cut happens wherever a fight, a flanking move or an infiltration puts them.

## How it works

**Depots** (`Depot`, set up in `Battle.SetUpSupply`). A scenario can list depots for each side (`"depots"` in the side,
each a name and a position). A side whose map gives it a main base gets a depot there too, the **railhead**, the
top of its supply chain (see [Main bases, towns and roads](rail-hubs-and-towns.md)). With no depots listed and no
main base, a side with a battalion HQ gets one depot at its HQ. A side with
neither (the older small scenarios) is never short of anything, so those battles are fought exactly as before. A depot
is fed from the rear without limit for now. It is **taken** when enemy fighting men are within 25 m of it and none of
its own side are (`depotTakenRadius`); a taken depot supplies nobody.

**Is a squad supplied?** (`Battle.UpdateSupply`, every 10 s per squad, `checkInterval`). For each of its side's depots
within 4 km (`maxReach`), nearest first, the straight line from the depot to the middle of the squad is checked. The
line is **cut** if any enemy fighting man is within 60 m of it (`cutRadius`). The last 80 m next to the squad is left
out (`frontGap`): the enemy a squad is fighting in front of it doesn't cut its supply, enemy men behind it do. The
squad is supplied from the nearest depot with an open line. If every depot in reach is cut off, it is "cut off"; if
none is in reach, "no depot in reach". The log says when a squad is cut off and when it has supply again. The middle
of the squad is where its fit men stand at the check (worked out there and then, so the very first check, made
before anything else has moved, is right too: it used to take every squad to be at the map's top-left corner, so on a
map with the sides west and east the east side started "cut off" for 10 s).

**What it holds.** Each squad has two stocks, from 0 to 1 of a full load (`Group.Stores`, `Group.Rations`). Both start
full.

- **Building supplies** are used only while some of its men are in foxholes, keeping them up: a full load lasts two
  hours (`storesLastFor`).
- **Rations** are used all the time: a full load lasts four hours (`rationsLastFor`).
- **Ammunition** is each man's own magazines (or belts), as before. It goes down only by shooting. The squad's
  ammunition is the average share of a full load its fit men have left (`Battle.SquadAmmo`).

Nothing comes in on its own any more: everything a squad gets, a carrying party brings.

**Carrying parties** (`CarryingParty`, `sim/GroundWar.Sim/Combat/Battle.Carriers.cs`). Each depot has two parties
(`partiesPerDepot`) of six men with rifles (`partySize`), waiting beside it. They are real soldiers in a group of their
own (`Group.IsCarriers`): they are drawn on the map, can be spotted, shot and hit, and get tired. They are not a
fighting force: they only return fire (shot at, or an enemy within self-defence range), they don't fight as a squad
(no squad nerve), don't send reports or build works, a party walking about doesn't keep a battle from ending, and they
don't count as a side's fighting men when the battle checks whether a side can still fight. Each supply check, each party moves on to its next job:

1. **Waiting at the depot.** It looks for the squad that needs it most among those supplied from its depot (open
   line): a squad whose ammunition is under 60% (`sendWhenAmmoBelow`) or whose building supplies or rations are under
   half (`sendWhenBelow`). Ammunition comes first; on a tie, the nearest. A squad another party is already seeing to
   is skipped.
2. **Loading up**, five minutes (`loadTime`). If the squad no longer needs it (or its line is cut, or the depot is
   taken) when it is done, it stays.
3. **Out.** Each man carries his share: four men's full loads of ammunition (`ammoPerCarrier`) and half a squad's
   load each of building supplies and rations (`storesPerCarrier`, `rationsPerCarrier`). The sergeant takes the party
   out like any squad on a move order, by the squad routes, following the squad if it moves. On the way:
   - a man hit drops what he was carrying: the load shrinks with the party;
   - if half the men who set out are hit, it turns back with what it has left;
   - if enemy fighting men turn up across the way between it and the squad (the same test as a cut line, from the
     party instead of the depot), it turns back rather than walk into them;
   - if the squad is gone, it turns back.
4. **Handing over**, once within 30 m of the squad (`handOverRadius`). Machine gunners get their belts first, then the
   men with least left, magazine by magazine; then building supplies and rations. Whatever is left goes to any other
   squads of its side within 120 m of the drop (`dropRadius`), nearest first. A minute later (`handOverTime`) it walks
   back.
5. **Back** at the depot, it waits for the next job. A party with every man hit is gone for good, with its load.

So **the further from the depot, the longer a squad waits**, and a depot with many squads far out can't keep up with
all of them: two parties of six can only be in two places at once. Losing carriers on the way thins the supply
further.

**Cut-off squads head home** (`Battle.MaybeHeadHome`, `sim/GroundWar.Sim/Combat/Battle.HeadingHome.cs`). The spec
says squads cut off from their side try to get back to friendly lines. After each supply check, a squad that is
cut off (a depot in reach, but enemy across every line to it) starts a clock. Once it has been cut off for ten minutes
without a break (`headHomeAfter`), its sergeant gives up the post and makes for friendly lines, if:
- it is holding ground (a squad on the attack carries on; its company commander decides about that);
- it is a squad of men that hasn't broken or started to waver (one that has is already running its own way);
- it hasn't seen enemy within 60 m in the last ten seconds (`headHomeNotWithin`): getting up and leaving under the
  enemy's nose is worse than staying put.

**Friendly lines** are never drawn. Home is simply 30 m behind the nearest squad of its side that still has supply
(`homeBehind`), or its nearest depot if none has. It goes there on a move order by the squad routes, which keep out
of the enemy's sight where they can. It tells its commander ("cut off, making our way back to our lines"), and the log
says so. When it gets there the sergeant settles it, and once it has supply again it is an ordinary squad, free to be
given a new post. Ten minutes means a patrol slipping across the line for a moment doesn't empty a position, but a
squad really surrounded doesn't sit until it starves.

**Upkeep** (`Battle.UpdatePositions`, see [Positions](positions.md)). A foxhole someone is in is kept up as long as his
squad has building supplies. Once his squad has none:
- he can't deepen his hole any more (the dig option is not offered, and work stops);
- the hole wears back to a scrape over two hours (`unsuppliedDecayTime`). It doesn't cave in while he is in it: he
  keeps the scrape open, but all the depth dug over the hours is lost.

An empty hole decays as before, supplied or not. Wire belts and trenches add to a squad's upkeep and decay without building supplies too: see
[Trenches and wire](trenches-and-wire.md).

**Supply caps readiness** (`Battle.RationCap`, used by `Battle.Readiness`). A company's readiness (see
[Readiness](readiness.md)) can't go above a cap set by its squads' rations: no cap while they average half or more
(`hungryBelow`), falling in a straight line to 0.5 (`starvedReadiness`) when they are gone. A hungry company is
refused for attacks by its own commander and by battalion, as a tired or shaken one is.

**In the game**, the details panel (I) for a selected man shows his squad's supply: "Supply: CUT OFF HEADING HOME stores 40%,
rations 70%, ammo 35% (cut off: enemy across the line to the depot)". For a carrier it shows what his party is doing:
"Carrying party: Carrying supplies to 2nd Squad (loads handed over: 3)". The log says when a party sets out, hands
over, turns back or is wiped out.

## Where in the code
- `sim/GroundWar.Sim/Combat/Battle.Supply.cs`: `Depot`, `SetUpSupply`, `UpdateSupply`, `SupplyGroup`, `LineCut`,
  `RationCap`, `HasStores`.
- `sim/GroundWar.Sim/Combat/Battle.HeadingHome.cs`: `MaybeHeadHome`, `HomeFor`.
- `sim/GroundWar.Sim/Combat/Battle.Carriers.cs`: `CarryingParty`, `SetUpParties`, `UpdateParty` (the jobs above),
  `NeediestSquad`, `HandOver`, `SquadAmmo`.
- `sim/GroundWar.Sim/Combat/Battle.Positions.cs`: manned holes wear down without stores; no deepening without stores.
- `sim/GroundWar.Sim/AI/SoldierBrain.cs`: the "deepen his foxhole" option needs stores.
- `sim/GroundWar.Sim/Combat/Battle.Readiness.cs`: the ration cap.
- `Group.Stores`, `Group.Rations`, `Group.Supplied`, `Group.SupplyDepot`, `Group.SupplyNote`, `Group.IsCarriers`, `Group.CutSince`, `Group.HeadingHome`
  (`Units/Group.cs`); `SupplyRules` in
  `Data/Rules.cs`; `DepotDef` and `SideDef.Depots` in `Data/ScenarioDef.cs`.
- `game/Hud.cs`: the supply line (and a carrier's party line) in the details panel.
- Carriers are left out of squad nerve (`Group.HasCohesion`), reports (`Battle.WriteReports`), works
  (`Battle.PlanWorks`), the realism report's squads, and the end checks (`Battle.CheckEnd`, `TimeLimitResult`).

## How to tune
`data/rules.json`, `"supply"`:

| Number | Default | What it does |
|---|---|---|
| `enabled` | true | false: nobody is ever short (the old behaviour) |
| `checkInterval` | 10 s | how often each squad's supply is worked out |
| `maxReach` | 4000 m | a depot further than this can't supply a squad |
| `cutRadius` | 60 m | an enemy fighting man this close to the line cuts it |
| `frontGap` | 80 m | the last stretch next to the squad that the enemy in front doesn't cut |
| `partiesPerDepot`, `partySize` | 2, 6 | carrying parties at each depot, and men in each |
| `loadTime` | 300 s | loading up at the depot before setting out |
| `ammoPerCarrier` | 4 | ammunition each carrier brings, in men's full loads |
| `storesPerCarrier`, `rationsPerCarrier` | 0.5, 0.5 | building supplies and rations each carrier brings, in squad loads |
| `sendWhenAmmoBelow` | 0.6 | a squad whose ammunition is under this share is sent a party... |
| `sendWhenBelow` | 0.5 | ...or whose building supplies or rations are under this |
| `handOverRadius` | 30 m | a party this close to its squad hands over |
| `dropRadius` | 120 m | what is left goes to other squads this close to the drop |
| `handOverTime` | 60 s | handing over before walking back |
| `headHomeAfter` | 600 s | a squad holding ground cut off this long makes for friendly lines (0: never) |
| `headHomeNotWithin` | 60 m | ...but not while it has just seen enemy this close |
| `homeBehind` | 30 m | it makes for a spot this far behind the nearest squad of its side still supplied |
| `storesLastFor` | 7200 s | a full load of building supplies, keeping holes up |
| `rationsLastFor` | 14400 s | a full load of rations |
| `unsuppliedDecayTime` | 7200 s | a manned hole of a squad with no stores wears back to a scrape over this long |
| `hungryBelow`, `starvedReadiness` | 0.5, 0.5 | rations below this start to cap readiness, down to this cap |
| `depotTakenRadius` | 25 m | enemy this close to a depot, with none of its own side, take it |

To add depots to a scenario, give a side `"depots": [ { "name": "Forward dump", "position": [x, y] } ]`.

## How to test
`dotnet test sim/GroundWar.Sim.Tests --filter SupplyTests`:
- a side with an HQ gets a depot there, and a scenario with no HQ never runs short;
- each depot has its carrying parties, real men beside it, and scenarios with no depot have none;
- a squad out of ammunition is sent a party that loads, walks out, hands over (its ammunition goes up) and walks back;
- a squad further from the depot waits longer for its load;
- a hand-over tops up other squads near the drop with what is left;
- a carrier hit loses his share, and a party turns back when the enemy turns up across the way ahead;
- a party wiped out is gone with its load;
- a squad cut off for ten minutes makes for a spot behind the nearest supplied squad of its side, but not sooner;
- a cut-off squad in a close fight, on the attack, or with heading home turned off stays put;
- a squad that gets back and has supply again is an ordinary squad again;
- an enemy man half way to the depot cuts the line, but one 40 m in front of the squad doesn't;
- a cut-off squad uses up its building supplies, then its manned hole wears back to a scrape without caving in;
- a company short of rations can't reach full readiness;
- a depot is taken when the enemy is on it and none of its own side;
- turned off, nobody is ever short.

`RailBattalionTests.BothSidesAreSuppliedFromTheFirstCheck`: on the rail battalion map every squad of both sides is
supplied from the very first check, and nobody "has supply again" at the start.

## Results
Before is the trenches-and-wire build (straight-line flow, no ammunition resupply); after is with carrying parties.

| | Before | After |
|---|---|---|
| Realism suite (100 battles each) | 51 of 60 | 51 of 60 |
| Farmhouse attack (100 battles): Blue wins | 64 | 53 |
| 1,000-a-side stress test | 11x real time | 11x real time, the same battle (no depots) |
| Battalion battle, seeds 1 to 6: Blue wins | 2 | 3 |

**Farmhouse.** This scenario has a battalion HQ for each side, so it now has a depot and two carrying parties
behind each side. Red's HQ is only about 95 m behind the farm, so Blue's attack meets twelve more Red men at the dump
by the end. With the carriers fighting like riflemen it swung to Red 63 of 100; making them only return fire (and not
counting them as a side's fighting men at the end) brought it back to 53. Ammunition resupply itself made no
difference here: with the parties sent nowhere it came out the same. The realism measures stay at 51 of 60; the
farmhouse column moved by a few points, all inside their targets.

**Battalion battle.** Parties go out from about 12 minutes in, mostly with ammunition. In seed 1, for example, Blue's
two parties each hand over 400 or so magazines and belts to the squads round the drop, and one of Red's parties is
wiped out on its way to the Yard Squad. Blue won 3 of 6 against 2 of 6 before, which is within the usual spread of
these six seeds.

The other realism scenarios have no HQ, so they have no supply and are fought exactly as before.

**Cut-off squads heading home** changed nothing in today's battles, shot for shot: realism suite 51 of 60 with the
same results, battalion seeds 1 to 6 the same six battles (Blue 3, Red 3), stress test the same. In battles of an
hour or less no squad holding ground stays cut off for ten minutes. Like the rest of supply, it is meant for the long
holds on big maps; to see it in a short battle, lower `headHomeAfter`.

## Not done yet
- **Medical and mechanical supplies, grenades, mortar bombs.** Carrying parties bring small-arms ammunition,
  building supplies and rations. Grenades, mortar bombs and anti-tank rounds are not resupplied yet, and there are no
  medics or stretcher parties.
- **Convoys and the player's supply orders.** Squads more than 500 m from their depot are now sent a supply truck
  ([Supply trucks](trucks.md)); nearer ones are walked to. Convoys, escorts and the player choosing where supplies go
  are later logistics work.
- **Depot stock.** A depot never runs dry; nothing feeds it from the rear yet.
- **Sending parties on what HQ knows.** A party won't set out along a line the enemy actually stands across, and
  turns back from enemy actually across its way, whether or not anyone on its side has seen them. Basing that on
  sightings instead, so a party can walk into an ambush nobody knew about, is a later step.
- **Heading home on what the squad knows.** A squad counts as cut off when enemy actually stand across its line,
  as for the carrying parties; it doesn't yet have to see them. Squads that have no depot in reach (and the older
  scenarios with no depots at all) never head home.
- **Commanders weighing supply.** Supply is not in the strength map yet, and commanders don't yet aim to cut the
  enemy's supply on purpose.
