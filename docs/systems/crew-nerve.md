# Crew nerve: when a tank crew backs off

## What it is
The soldier's baseline rule, read through a tank's crew: **staying alive comes first**. Every time the tank commander
thinks (every 0.4 s) he weighs the **danger** the tank is in against the crew's **tolerance**. While danger stays
under it, the tank does what its platoon and order want. When danger goes past it, the crew stop following orders and
**back out of the threat's sight**, reversing so the thick front armour stays towards the danger. Once the danger has
dropped and they have had a moment to steady, they carry on with the same order from where they are.

Design: the Core AI Spec, section **Vehicles** (Jimmy, 29 November 2026: "apply what we have to vehicles"). Before
this, a tank's nerve was a fixed 100 and it never backed off, whatever hit it.

Code: `sim/GroundWar.Sim/AI/TankBrain.Nerve.cs` (`CrewNerve`, `Threats`, `BackOff`, `HiddenSpot`),
hits in `Combat/Battle.Tanks.cs` (`CrewShaken`), reversing in `Battle.MoveTank` / `SetTankMove(..., reverse)`.
Tuning: `data/rules.json` → `crewRisk`. Tests: `sim/GroundWar.Sim.Tests/CrewNerveTests.cs`.

## Why
The spec says a vehicle thinks the way a man does, because it is men. A crew that has just had a round come through
the hull, from a gun nobody saw, does not sit still in the open waiting for the next one: it gets out of sight and
works out where that came from. But a crew is not frightened by rifle fire ringing off its armour, so only threats
that can actually hurt the tank count. This gives tank fights the same rhythm as infantry fights: pressure makes
units give ground, and they come back when it eases.

## How it works

### The crew's nerve
A tank's **bravery** is the average bravery of its five crewmen (drawn like any soldier's, on the same bell curve)
**plus 12 for being inside the armour** (`insideArmour`). Core AI Spec, Agreed 30 Nov 2026 (open question 14): "in
a tank, yes. out of a tank, no." Crews are braver than infantry while inside their tank. Each crewman keeps his own
infantry bravery, and that is what he has once he bails out or abandons the tank: no armour bonus on foot. The
platoon leader's tank gets the same +10 a sergeant does, on top. **Nerve** starts at bravery and drops:

| What happens | Nerve lost |
|---|---|
| A round comes through the armour | 15 (`penetratedNerve`), double from a gun nobody had seen |
| An anti-tank round bounces off | 4 (`struckNerve`), double if by surprise |
| A friendly tank brews up within 60 m | as for men nearby (`morale.friendKilled`) |

It comes back at 1 a second (`recoverPerSecond`) once nothing has hit the tank for 15 s (`quietTime`).

### Tolerance
`tolerance = nerve − 30 × share of the crew hit + 8 if the platoon leader's tank is within 80 m`

(`crewLosses`, `leaderNearby`, `leaderRadius`.) A crew with two of five men down is 12 points shakier.

### Danger: only what can hurt it
| Part | Amount | Rule |
|---|---|---|
| A round came through | 45, fading to 0 over 25 s; double if by surprise | `penetratedDanger`, `penetratedTime`, `surpriseFactor` |
| A round bounced off | 20, fading over 10 s; double if by surprise | `struckDanger`, `struckTime` |
| A known enemy tank that can get through the armour this tank shows it | up to 30, less at long range (half at the gun's full range) | `gunThreat`. Uses the enemy's AP round if it has any left, the armour facing that enemy, and penetration falling with range |
| A known bazooka (or other infantry anti-tank weapon) that could get through, within its range + 40 m | 25 | `closeAtThreat`, `closeAtMargin` |
| Each threat after the worst one | half | `extraThreatShare` |
| Enemy infantry inside the stand-off distance and none of ours near | 15 | `hunterDanger` |
| Nobody friendly (tank or infantry) within 100 m | 8 | `aloneDanger`, `aloneRadius` |

Threats come from what the platoon knows (sightings up to 20 s old, `threatMemory`), never from the true enemy
positions. An anti-tank rifle that can't get through the medium tank's armour adds nothing, nor do rifles and machine
guns. A hit also tells the crew where the shot came from, so they can shoot back.

### Backing off
Past tolerance (and if the tank can move), the crew:
1. **Reverse out of sight**: look back from the worst threat, 20 to 90 m (`backOffMin`, `backOffMax`), straight back
   and to either side, for the nearest spot no known threat can see (a crest, a building, a wood). Reverse to it at
   half speed (`reverseSpeed`), front armour towards the danger. A tank already showing the threat its rear just
   drives away.
2. If there is nowhere hidden, **pull back to our own infantry** behind it (within 150 m).
3. Failing both, back straight off 45 m.

While backing off the tank doesn't stop to fire its main gun; once there it fights from where it is (it is still
facing the threat). If the spot turns out to be seen, it looks again. The log says
"B60: crew backing out of sight (danger 73 > nerve 62)", and the tank's thought line shows the two numbers.

An **immobilised** tank, or one with nobody left to drive, can't back off: it fights where it stands (the existing
stuck-tank rule), and its crew may abandon it as before.

### Carrying on
The crew take up their order again when danger falls under 0.8 × tolerance (`resumeRatio`) and they have been backed
off at least 12 s (`minBackOffTime`). The order was never dropped (the spec's goal tiers): the platoon leader's wedge,
bounds and line take over again from where the tank now is. "B60: crew steadier, carrying on".

## Results
60 battles each (seeds 1-60), before → after:

| Scenario | Result | Tanks knocked out | Crews backed out of sight |
|---|---|---|---|
| Tank platoons | Blue 57 / Red 3 → Blue 56 / Red 4 | 204 → 191 of 360 | 93 (about 1.5 a battle) |
| Tank support | Blue 52 / Red 8 → Blue 51 / Red 9 | 12 → 9 of 60 | 5 |

Fewer tanks are lost: crews that would have sat in the open after a first hit now get out of sight and come back.
Most back-offs follow a round through the armour or a friendly tank brewing up next to them; a duel the crew can see
coming doesn't by itself shake them. The runner's tank summary now counts the back-offs. Battles without tanks are
unchanged (the realism suite has no tanks: still 51 of 60; the 1,000-a-side stress test still runs about 10 times
real time).

**Braver inside the tank (30 November 2026).** Adding `insideArmour` (+12) on main at the time, 60 battles each:

| Scenario | Result | Tanks knocked out | Crews backed out of sight |
|---|---|---|---|
| Tank platoons | Blue 37 / Red 23 → Blue 39 / Red 20 / 1 draw | 231 → 231 of 360 | 69 → 60 |
| Tank support | Blue 51 / Red 9 → Blue 52 / Red 8 | 9 → 8 of 60 | 5 → 5 |

Crews hold on a little longer before backing off; nothing else moves much. In the long-hold drill (seeds 1 to 8) one
seed changes: Red's braver tanks push its 3:00 attack onto the objective in seed 5 (Blue held on in 3 of 8 before, 2
of 8 after). The realism suite has no tanks and is unchanged.

## How to test it
- `dotnet test sim/GroundWar.Sim.Tests --filter CrewNerve`: a tank's nerve is its crew's; a round through the armour
  makes a shaken crew reverse away front first, then carry on once steady; an immobilised tank doesn't back off.
- `dotnet run -c Release --project sim/GroundWar.Runner -- --scenario scenarios/tank_platoons.json --battles 1 --log`
  and look for "crew backing out of sight".
- In the game, click a tank: its thought line shows "Backing off: danger X > nerve Y" while it does.

## Not done yet
- Being unseen in a wood's edge or smoke doesn't yet lower how frightening threats are (hull-down does: see
  [Hull-down](hull-down.md)).
- Crews don't report backing off to their company commander.
- Crew tiredness.
