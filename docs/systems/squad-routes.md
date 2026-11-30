# Squad routes: the squad leader plans a way, out of the enemy's sight

## What it is
Level 2 of the [Core AI spec](../design/core-ai-spec.md)'s route planning, now used in battle. For any move longer
than 100 m, the squad leader plans a route on the [map bake](map-bake.md)'s 64 m sectors. If he knows where the
enemy is, the ground the enemy can see costs more, so the route bends into dead ground, woods and behind walls by
itself. The squad then moves from waypoint to waypoint using its normal tactics (travel, bounding overwatch), and
the men find their own way along each short leg on the 1 m grid, as before.

Code: `sim/GroundWar.Sim/AI/SquadBrain.Routes.cs` (`Steer`, `AskForRoute`), `sim/GroundWar.Sim/Combat/Battle.Routes.cs`
(the battle's bake, the route queue, `WatchedGroundFor`), and two calls in `SquadBrain.cs` (`MoveTowards` and the
attack's approach). The route search itself is `Map/Bake/SquadRouter.cs` and `WatchedGround.cs`, described in
[Huge maps: bake and routes](map-bake.md). Tuning: `data/rules.json` → `routes`.

## Why
The spec's Default: squad leaders plan on a coarse grid with routes costing more through ground the enemy is known
to watch, so covered approaches come naturally; soldiers path on the fine grid only near them. The map bake and the
route search were built for the 20 km maps but nothing called them. Until now a squad leader always headed straight
for his goal and only the next bound was nudged towards cover (`NextBound`). A squad would walk across an open field
in full view of a known machine gun when a hedge line 100 m to the side led to the same place.

It is also the first step to big maps: on a 20 km map the men can't find a path across the map on the 1 m grid,
but each leg of a squad route is only a sector or two long.

## How it works

### Getting the bake
When a battle starts it builds the bake for its map (`Battle.SetUpRoutes`). The maps in the repo are a few hundred
metres across and bake in well under a tenth of a second. Every battle on the same map and terrain rules in one run
shares one bake, so the realism suite and the tests only bake each map once. (Big maps will load the saved bake
file instead, through `BakeCache`; that comes with the first big scenario.)

### Asking for a route (`Steer`)
Each time the squad leader moves his squad towards a goal, he asks `Steer` where to head:

- **A short move** (under 100 m, `routes.planBeyond`): straight at the goal, no route.
- **No route for this goal yet**: he asks for one and heads straight for the goal while it is worked out (usually
  the next tick).
- **A route**: he heads for the current waypoint. A waypoint counts as passed once the squad's middle is within
  15 m of it (`routes.waypointReach`), or once the squad is nearer the waypoint after it, so he cuts corners and
  looks ahead along the route. But he only skips ahead to a waypoint his men could walk to in a straight line
  (`NavGrid.StraightLineClear`): on a long route the waypoints lead round walls and through gaps.
  (Until 30 Nov 2026 he skipped ahead even through walls. On the small maps that hardly showed, because their routes
  are short; on the 8 km [rail battalion](rail-battalion.md) map whole companies headed for the end of a route that
  ran along the railway embankment to a gap, walked straight into the embankment and stood there for an hour. Test:
  `RailBattalionTests.ASquadFollowsItsRouteThroughTheEmbankmentGap`.)

He asks again when:
- the goal moves. A goal that has only shifted a little keeps the old route (less than 15% of the distance, or under
  10 m). That matters when the goal is his estimate of where the enemy is, which moves as reports come in;
- he learns of an enemy he didn't know about when he planned;
- every 30 s (`routes.replanInterval`) while he knows of the enemy, because what they can see changes as they move
  and as more of them are seen.

Requests go into the battle's `RouteQueue`, which searches at most 4,000 pockets per tick (`routes.budgetPerTick`)
across every squad and carries a half-finished search over to the next tick. A whole battalion re-planning at once
just waits a few ticks. An answer that comes back after he has already asked again is thrown away.

### Ground the enemy watches (`WatchedGroundFor`)
The route's extra cost comes only from **what the squad knows**, never the truth, so fog of war holds:

- enemy positions in the squad's picture seen in the last 2 minutes (`routes.contactMemory`), including heard
  positions (see [Hearing](hearing-and-holding-fire.md)) and those shared by neighbouring squads;
- nearest first, one per 64 m sector (several men in one place watch the same ground), at most 16
  (`routes.maxWatchers`);
- each one makes every sector within 800 m whose middle he can see cost up to 4 times as much
  (`1 + 3 x (1 - cover) x (1 - distance / 800)`, `routes.watchRange`, `routes.watchWeight`). Close, open ground is
  worst; woods and walls soften it; ground behind a crest or a wood costs nothing extra.

With no known enemy the route is simply the quickest one: around walls, through gaps, avoiding slow woods.

The log notes each plan ("Blue 1st Squad: route planned, 2 waypoints, keeping out of the enemy's sight").

### Where routes are used
| When | Route? |
|---|---|
| Advancing, or attacking with no enemy known yet (`MoveTowards`, travel or bounding overwatch) | Yes |
| Attacking, enemy known but more than 140 m away (closing in by bounds) | Yes, towards where the enemy seems to be |
| Moving to a support position, or back to a post | Yes (they use `MoveTowards`) |
| Fire and movement, flanking, the assault | No: those are close-range moves with their own planning (the flank already scores its route for cover and the enemy's view) |
| Falling back, a broken squad running, a single man's dash for cover | No |
| Tanks | No (they have their own brain and grid) |

## What it did to the battles
100 battles of each scenario in the realism suite, before (main after the standing orders PR) and after.
A `*` marks a value outside its target. Only the farmhouse and squad attack changed; the meeting engagement and the
three drills came out identical (their moves are short or start in contact, so no route is planned).

| Measure | Target | Farmhouse | Squad attack |
|---|---|---|---|
| Men out of the fight who ran rather than were hit | 30–75% | 40% → 40% | 39% → 38% |
| Beaten side: men hit by the end | 10–40% | 41%* → 40%* | 38% → 39% |
| A squad breaks after losing | 15–45% | 36% → 36% | 38% → 40% |
| Squads shot down to half strength or less | 0–15% | 18%* → 18%* | 27%* → 28%* |
| Time under fire spent pinned down | 30–70% | 35% → 35% | 32% → 31% |
| Moving men bunched up | 0–15% | 29%* → 29%* | 35%* → 36%* |
| Rounds fired per man hit | 150–2,000 | 90* → 90* | 107* → 96* |
| **In range** | | **6 → 6** | **7 → 7** |

**Overall: 36 of 60 before, 36 of 60 after.** (The farmhouse's 40% still has a `*`: it is just over 40% and rounds down.)

Winners (Blue / Red / draw), before → after: Farmhouse 50/45/5 → 50/45/5, Squad attack 29/69/2 → 32/66/2.
The squad attack's endings: the defender held to the time limit 35 → 27 times, the attack failed 10 → 14, the
objective was taken 11 → 13.

What it says, in plain words:
- **On today's maps routes change little,** as expected. The maps are a few hundred metres across, about six
  sectors wide, so most routes are one or two legs. The scenario where it shows is the squad attack: the attacking
  squad now closes in along a route that keeps out of the defenders' view where it can, and the fight is decided
  sooner (8.0 minutes of fighting on average, was 8.9).
- **Nothing got worse.** The changes are all inside what 100 battles move by chance.
- **Speed:** the stress test (1,000 a side) runs at about 13 times real time (was 12).

## Tuning
| You want | Change |
|---|---|
| Routes for shorter moves too | Lower `routes.planBeyond` |
| Squads to go further out of their way to stay out of sight | Raise `routes.watchWeight` |
| Known enemies to shape routes from further off | Raise `routes.watchRange` |
| Re-planning more or less often in a fight | `routes.replanInterval` |
| Routes served faster when many squads ask at once | Raise `routes.budgetPerTick` (costs more time per tick) |

## Tests
`sim/GroundWar.Sim.Tests/SquadRoutePlanningTests.cs`:
- a squad on a long move plans a route that ends at its goal and heads along it;
- a short move goes straight;
- watched ground comes only from enemies the squad knows about, and old sightings are forgotten;
- a route is re-planned once an enemy is known, keeping out of his sight;
- battles on the same map share one bake.

The route search itself is tested in `SquadRouterTests.cs` (see [Huge maps](map-bake.md)).

On a long move, the company commander's march route (level 1) gives the places to pass through, and the squad
plans each leg to the next one ([Commander routes](commander-routes.md)).

## What it doesn't do yet
- **The squad doesn't move as a block along its route** when far from the enemy; that is the spec's "Moving"
  level of detail, a later step.
- A squad whose route keeps failing doesn't yet skip ahead or report its route blocked (spec, Senses at scale).
  With today's maps a route only fails when the goal is walled off.
- The route budget is shared first come, first served, not split between the two sides as the spec asks.
- Watched ground counts every known enemy alike (a machine gun and a rifleman), and only checks the middle of each
  sector.
- On today's small maps a sector is a large share of the battlefield, so routes are coarse. They come into their
  own on big maps.
