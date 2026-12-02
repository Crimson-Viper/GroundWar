# Digging in: on orders, and on their own

## What it is
Men holding ground dig foxholes, deepen them, and then add wire and trenches ([Positions](positions.md),
[Trenches and wire](trenches-and-wire.md)). This page is about **when they start**.

On 2 December 2026 Jimmy answered the Core AI Spec's open question 7: soldiers also dig in **on their own** after a
while with no orders, not only when a field commander tells them to. Before that the spec said only the field
commander decides.

| The squad is... | Digs after | Why |
|---|---|---|
| **Ordered to hold** by a field commander (a Hold order, the scenario's hold, or holding the objective at the end of an advance or attack it was ordered on) | 10 s with no fire on the man (`ai.digQuietTime`) | The commander decided to hold and dig in |
| **Holding where it ended up by itself**: attack called off or given up, halted, fallen back, rallied after breaking, out of an ambush, its support task over | 3 minutes (`ai.unorderedDigTime`) since its order last changed, and 3 minutes with no fire on the man | Nobody ordered it, so men only start once it is clear they are staying |
| **Sitting in a support position** (a Suppress order) with nothing to shoot at | Same 3 minutes | A quiet support position is ground they are holding too |
| Moving, attacking, assaulting, lying in wait in an ambush | Never | Digging is noisy and keeps men off their weapons |

The other conditions are unchanged: he is in his place, steady or only shaken, not heavily suppressed, and has
nothing better to do (no one to shoot, no better cover to move to). Fire on him stops the digging, and an order to
move takes the squad away.

The thought line says when a man is digging in on his own: "Digging a foxhole (40%), on his own: no orders".

## Why
Jimmy wanted men left on a piece of ground to dig in by themselves, the way soldiers do, so a front forms even where
no commander thought to order it (the core theme: the front forms by itself). Waiting a few minutes first stops
squads digging in at every pause in an attack.

Before this change the prototype already dug in whenever a squad was holding, after 10 s of quiet, whoever decided
it. So in practice this change does two things: squads that fell into a hold by themselves now wait 3 minutes before
digging, and quiet support positions now dig in too.

## How it works (code)
- `Group.HoldOrdered` says whether the squad's hold was ordered. It is set to true by a Hold order arriving
  (`Battle.Comms.cs`, `ApplyOrder`), by the scenario's hold, and when a squad reaches or takes the objective it was
  sent to (`SquadBrain.cs`). It is set to false by Halt and Fall back orders and wherever the squad leader switches
  to holding on his own: attack called off, given up or spent (`SquadBrain.cs`), out of an ambush
  (`SquadBrain.Ambush.cs`), rallied (`Battle.Cohesion.cs`), ceasing support fire.
- `Group.OrderSince` is when the squad's order last changed (or a new order arrived). The squad leader updates it
  in `SquadBrain.Think`.
- `SoldierBrain.DigWait` gives the quiet spell a man needs (or none if his squad isn't holding), and the dig option
  (step 5 in `SoldierBrain.Think`) uses it.

## Tuning
`data/rules.json` → `ai`:

| You want | Change |
|---|---|
| Men to dig in on their own sooner | Lower `unorderedDigTime` |
| Men never to dig in without an order | `unorderedDigTime: -1` |
| Ordered holds to start digging sooner or later | `digQuietTime` |

## What it did to the battles
Realism suite, 50 battles of each scenario, before (with surrender) and after (`--realism-suite --battles 50`):
**49 of 60 measures in range before, 50 of 60 after**; every measure moved by a point or less. The short drills and
small battles are over long before a squad has sat 3 minutes in a hold nobody ordered, so they hardly change.

Battalion battle (`scenarios/battalion.json`, 6 seeds): Blue 3, Red 3, at 45 times real time; within the range seen
before this change. The rule shows in long fights: squads that halted, fell back or rallied now dig in where they
are after a few quiet minutes, so the line they end up on gets foxholes without a commander ordering it.

## Tests
`sim/GroundWar.Sim.Tests/DiggingInTests.cs`:
- a squad ordered to hold is digging within a minute;
- a squad holding with no orders is not digging after 108 s but is after 4 minutes, and says it is on its own;
- with `unorderedDigTime` at -1 it never digs.

## What it doesn't do yet
- A squad doesn't pick better ground to dig on before it starts; it digs where it is holding.
- Field commanders don't yet weigh "dig in here" against contested ground on their strength map; their hold orders
  come from their plans as before.
