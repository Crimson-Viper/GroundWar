# Saving ammunition: holding fire when rounds run low

## What it is
A man who is running low on rounds holds his fire for shots worth taking, on his own judgement, without waiting for
his sergeant to say so. The less he has left, the closer the enemy must be before he fires.

This is the Core AI Spec's answer to open question 3 (Jimmy, 2 December 2026: "hold for ammo"). It adds to the
other reasons men hold fire: the ambush and the rules of engagement in
[Hearing and holding fire](hearing-and-holding-fire.md).

## How it works

### The furthest he will fire
| Rounds left (share of a full load) | Furthest he fires at a man |
|---|---|
| More than half (`fireDiscipline.saveAmmoShare` = 0.5) | His weapon's full range (rifle 450 m, light MG 600 m) |
| Between half and none | Shrinks in step with his rounds: a rifleman with a quarter left fires out to about 265 m |
| Nearly none | 80 m (`fireDiscipline.saveAmmoRange`) |

Enemies he can see beyond that are let go. The thought line says so: "Saving ammo: letting a shot at 310 m go (22%
left)".

### Who he always answers
- **The man firing at him.** If an enemy he can see has him in his sights and fired in the last 3 seconds, range and
  ammunition don't matter: self-preservation comes first (spec: "the man trying to kill you is the one you deal with
  first"). This also lifts the old "good shots only" rule for that man.
- **Point-blank.** An enemy within point-blank range (8 m) is inside 80 m anyway.

### On top of the older low-ammunition rules
These were already built and are unchanged (spec Default on ammunition, agreed 2 December 2026, open question 6):
- Under 30% (`fireDiscipline.lowAmmoShare`) he fires only at shots with a fair chance of hitting
  (`lowAmmoMinHitChance`), fires 1.5 times slower (`lowAmmoSlowdown`) and gives no area (covering) fire.
- Out of ammunition his tolerance drops (see [Risk tolerance](risk-tolerance.md)).
- A squad under 60% is sent a carrying party ([Supply](supply.md)).

So a man with plenty fires at anything in range; at half his load he starts letting long, poor shots go; nearly out,
he waits for the enemy to come close.

## Why
Rounds were being spent at long range, where a rifle hits about one shot in 400, and squads then ran dry just when
the enemy closed. Real soldiers short of ammunition wait for targets they can hit. It also makes resupply matter:
a squad that is low fights at shorter range until its carrying party arrives.

## Code
- `sim/GroundWar.Sim/Combat/Battle.Hearing.cs` → `SavingAmmoRange(s)`: the furthest he will fire.
- `sim/GroundWar.Sim/AI/SoldierBrain.cs` → `PickTarget`: enemies beyond that range are skipped unless they are
  firing at him; the nearest one let go is kept in `LetGoForAmmo` for the thought line.
- `Battle.AmmoShare(s)` (in `Battle.Readiness.cs`): rounds left over a full load.

## Tuning
`data/rules.json` → `fireDiscipline`:

| You want | Change |
|---|---|
| Men to start saving earlier | Raise `saveAmmoShare` (0 turns saving off) |
| Men nearly out to wait for closer targets | Lower `saveAmmoRange` |

## What it did to the battles
Realism suite, 50 battles of each scenario, before (with veterans) and after (`--realism-suite --battles 50`):
**49 of 60 measures in range before, 50 of 60 after.** Farmhouse squads shot to half came back from 16% to 13%;
everything else moved by a point or two. Rounds fired per man hit barely changed (Farmhouse 163 → 161, Squad attack
150 → 153), because in these short fights (1 to 12 minutes) few men get below half their load.

Winners (Blue / Red / draw), before → after: Farmhouse 30/20/0 → 26/24/0, Squad attack 18/31/1 → 16/34/0, Meeting
24/24/2 → 23/24/3, MG drill 40/10/0 → 40/10/0, Flanked and Ambush drills unchanged.

In plain words: the rule matters in long fights, where squads run low before resupply comes (the
[long-hold drill](long-hold.md) and battalion battles), and hardly at all in the short drills.

## Tests
`sim/GroundWar.Sim.Tests/SavingAmmoTests.cs`:
- the furthest he fires is full range above half his load and shrinks to 80 m as he runs out;
- low on rounds he lets a 300 m shot go, but fires at the same man if that man is shooting at him, and at an enemy
  60 m away.

## What it doesn't do yet
- The squad doesn't share rounds out between men; one man can be nearly out while his neighbour has plenty.
- Machine guns save belts the same way as rifles save clips; a gun team doesn't yet switch to short bursts.
