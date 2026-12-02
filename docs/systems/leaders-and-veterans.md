# Leaders and veterans: who steadies a man

## What it is
A man holds on longer when someone steady is close by. In his [risk tolerance](risk-tolerance.md) this is the
**leader nearby** bonus: +8 to his tolerance, and his nerve recovers faster while it lasts. This page says who counts
as that leader.

Since 2 December 2026 three kinds of men count (Core AI Spec, open question 5, Jimmy: "yes"):

| Who | Counts within | Notes |
|---|---|---|
| **His own sergeant** (squad leader) | 30 m (`risk.leaderRadius`) | As before |
| **Any officer of his side** (a company HQ's leader) | 30 m (`risk.leaderRadius`) | Before, only his own company's officer counted |
| **Any veteran of his side** | 20 m (`risk.veteranRadius`) | New |

The leader has to be unhurt and not broken. A veteran or sergeant does not steady himself.

## Veterans
A **veteran** is a soldier with a simple veteran trait (the spec Default under open question 5). There are no named
soldiers; it is just a flag on the man (`Soldier.IsVeteran`).

- **How many:** about one man in ten (`soldier.veteranShare` = 0.1), picked when the battle is set up, in every
  infantry squad, MG team and carrying party. Tank crews and truck drivers are never veterans for now.
- **Braver:** +8 bravery (`soldier.veteranBraveryBonus`), never above the bravery ceiling (`soldier.braveryMax`, 95).
- **Steadying:** men of his side within 20 m of him get the leader-nearby bonus, the way a sergeant gives it. The
  radius is smaller than a sergeant's because a veteran leads by example to the men beside him, not by giving orders
  across the squad.

Click a soldier: the panel shows **VETERAN** after his bravery, and **(leader near)** when a sergeant, officer or
veteran is steadying him.

## Why
Jimmy wanted officers and veterans to steady men too, not only the squad leader. It makes a squad with a veteran or
two a little harder to break, and an officer walking the line props up every squad he passes, not just his own
company's.

The spec's other answer on soldiers (open question 4, "most should be average") is unchanged: bravery stays on a bell
curve with most men near average. Veterans add a small, clearly braver group on top.

## How it works (code)
- `sim/GroundWar.Sim/Battle.cs` → `AddSoldier`: picks veterans and adds their bravery. Veterans are drawn from a
  **random stream of their own** (`_traitRng`, seeded from the battle seed), so turning veterans on or off never moves
  any other random draw in a battle. Positions, skill and bravery rolls are the same as without them.
- `sim/GroundWar.Sim/AI/SoldierBrain.cs` → `LeaderNearby`: the check, run in each man's think. Own sergeant and own
  officer first (cheap), then the men of his side within 30 m through the soldier grid for another company's officer
  or a veteran within 20 m.
- The bonus itself is applied in `Battle.Morale.cs` (`ToleranceOf`, and faster nerve recovery), unchanged.

## Tuning
All in `data/rules.json`. Change a number, save, press R in the game.

| You want | Change |
|---|---|
| More or fewer veterans | `soldier.veteranShare` (0 turns veterans off) |
| Veterans braver themselves | `soldier.veteranBraveryBonus` |
| Veterans to steady men further off | `risk.veteranRadius` |
| Every leader to matter more | `risk.leaderNearby` |

## What it did to the battles
Realism suite, 50 battles of each scenario, main before this change against after (`--realism-suite --battles 50`):
**50 of 60 measures in range before, 49 of 60 after.** The only measure that moved across its line is Farmhouse
"squads shot down to half strength or less", 14% to 16% (target 0 to 15%), which is inside the noise of 50 battles.
Everything else moved by a point or two either way.

Winners (Blue / Red / draw), before → after: Farmhouse 26/24/0 → 30/20/0, Squad attack 19/29/2 → 18/31/1, Meeting
25/25/0 → 24/24/2, MG drill 41/9/0 → 40/10/0, Flanked drill 50/0/0 → 50/0/0, Ambush drill 0/50/0 → 0/50/0.

In plain words: a veteran or two per squad and officers steadying any squad they pass make men hold on a little
longer, but they don't change who wins. That is the intent: it is a texture on morale, not a balance change.

## Tests
`sim/GroundWar.Sim.Tests/LeadersAndVeteransTests.cs`:
- about one man in ten is a veteran, and veterans are braver than the rest by about the bonus;
- veterans come from their own random stream, so the battle's other draws don't change;
- a veteran within 20 m counts as a leader nearby, one further off, wounded or broken does not;
- another company's officer counts too.

## What it doesn't do yet
- Veterans are not better shots and don't spot better; only their nerve and their effect on others differ.
- No veteran tank crews.
- A veteran doesn't take over a squad before the next man in line when the sergeant falls.
