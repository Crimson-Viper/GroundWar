# Spotting and shooting

## What it is
How a soldier sees enemies, how likely a shot is to hit, how near misses frighten men, and what a hit does.
Code: `sim/GroundWar.Sim/Combat/Battle.Perception.cs` (seeing) and `Battle.Combat.cs` (shooting).

## Seeing (`Battle.Perceive`)
Every 0.5 s (`perception.interval`) each soldier looks at the nearest enemies within 400 m (`viewRange`), up to 12
at a time (`maxTracked`):

- Closer than 25 m (`autoSpotRange`): always seen.
- A mate saw him in the last 2 s (`sharedContactWindow`): 90% chance (someone shouted it out).
- Otherwise a dice roll: 50% close, falling to 4% at 400 m (`baseSpotChance`, `farSpotChance`), then
  ×4 while the enemy is **marked** for firing (see "Firing gives you away" below), ×1.5 while he's up on his weapon
  aiming between shots (`aimingMultiplier`), ×1.5 if he's moving (not crawling), ×0.5 if he's lying down.
- A high wall in the way: never seen. Nor through the thick middle of a smoke screen, unless the two men are within
  12 m of each other (see [Battalion support](support-fire.md)). Smoke hides men but doesn't stop bullets or blasts:
  cover and blast protection only count walls (`BattleMap.WallBlocked`).
- An enemy in good cover is a further coin flip to pick out (`coverMultiplier`).
- **Lying still in woods, a hedge or crops.** A man lying flat in concealment, not moving (or only crawling), not
  marked for firing and not just dropped after a run (1.5 s, `runExposure`), can't be picked out at all from beyond 60 m (`stillHiddenRange`), and closer in his chance is a further ×0.2
  (`stillHiddenMultiplier`). Without this, every look was a fresh dice roll, and with ten men each looking at eight
  hidden men twice a second, a hidden squad was always found within a second of coming into view, even at 90 m.
  Nothing moves to catch the eye, so in real life it wasn't. It is what lets an ambush party stay hidden until it opens
  fire ([Squad drill](squad-drill.md)).

### Firing gives you away
Core AI Spec, Agreed 29 November 2026: "After he fires, the enemy can mark where he is for a short while. Heavier
weapons are seen and heard from further off and stay marked longer." This is the price of opening fire, and the
reason a hidden squad holds it.

Every weapon in `data/weapons.json` has a **signature** (how noticeable firing it is) and a **marked time** (seconds
the shooter stays marked after each shot):

| Weapon | Signature | Marked for |
|---|---|---|
| Rifle, SMG | 1 | 3 s |
| Anti-tank rifle | 1.5 | 6 s |
| Light MG, tank MG | 2 | 8 s |
| Heavy MG | 2.5 | 10 s |
| Bazooka, tank gun | 3 | 10 s |
| Mortar (every man of the section at the tubes) | 3 | 12 s |

While marked (`Battle.Expose`, `Soldier.ExposedUntil`), a man's spot chance is ×4 and is worked out as if he were
closer by his signature (a machine gunner 400 m away is picked out like a rifleman at 200 m), and he can't lie hidden
in woods, a hedge or crops. Throwing a grenade marks a man for 3 s (`throwExposure`). A man who has just been running
can't vanish the moment he drops: he can't lie hidden for 1.5 s (`runExposure`). The muzzle-flash chance below is
also multiplied by the signature (a rifle 35%, a light MG 70%, a bazooka always). A silenced weapon would simply get a
low signature; there are none yet.

What he sees goes into his squad's and side's knowledge (see [Fog of war](fog-of-war.md)).

**Ground.** A crest, a wood (after 30 m of trees) or a hedgerow blocks the view; woods, hedgerows and crops also
make a man harder to pick out (`Map.Concealment`); and a man lying flat in crops sees only 12 m. All of it is
on [The ground](terrain.md) page.

## Shooting (`Battle.UpdateWeapon`, `FireRound`)
A man set to "Engage" fires when his weapon is ready: rifles every ~4 s, machine guns in bursts (`data/weapons.json`).
He counts rounds, changes magazines, and eventually runs out. Frightened men fire more slowly (up to twice as slow at
full suppression) and stop firing altogether above 80 suppression (`morale.suppressionNoFire`).

### Chance to hit (`Battle.HitChance`)
Start from the weapon's accuracy table at that range (for an average shooter at a standing man in the open),
then multiply by:

| Factor | Value | Tuning |
|---|---|---|
| Shooter's skill | 0.8–1.2 | `soldier.skillMin/Max` |
| Target standing / crouched / prone | 1.0 / 0.6 / 0.35 | `combat.*HitFactor` |
| Target moving | 0.5 | `combat.movingTargetFactor` |
| Shooter shaken or worse | 0.8 | `combat.shakenAccuracy` |
| Shooter's suppression | down to 0.25 at full fear | `combat.suppressionAccuracyLoss` |
| Target's cover | × (1 − protection) | see [Map and cover](map-and-cover.md) |

Capped at 95%.

**Covering fire** at a spot (not a man) can still hit anyone within 3 m of it, at 30% of the normal chance
(`squad.areaFireAccuracy`).

### Near misses
Every round that misses lands somewhere near the aim point (spread by the weapon's `spread`). Everyone on the
target's side within the weapon's `suppressionRadius` of where it landed gains suppression (rifle 10, machine gun more),
less for men in cover (`combat.coverSuppressionShield`). The man aimed at always feels it. A muzzle flash has a 35%
chance (`perception.muzzleFlashRevealChance`, times the weapon's signature) to give the shooter's rough position away
to the men being shot at.

### Hits (`Battle.ApplyHit`)
45% of hits kill (`soldier.killChanceOnHit`), the rest wound. Either way the man is out of the fight. A wounded man
crawls to cover within a few metres if there is some ([Standing orders](standing-orders.md)). Friends within
25 m lose morale (more if killed, more the closer they are); if he was a sergeant, his whole squad takes a morale
blow (once per 30 s, `morale.leaderShockWindow`, so losing two sergeants in quick succession isn't double-counted);
the shooter's squad gets a small lift. See [Morale and suppression](morale-and-suppression.md).

## Seeing it in the game
Yellow tracers are rifle shots, longer orange ones machine-gun bursts; small puffs show where rounds land. **L** draws
each man's aim line. The log lists every casualty with range, stance and how much cover he had.

## Tests
`BattleTests.cs` (same seed gives the same battle, firefights happen, suppression fades), `SquadTests.cs`.
`FiringRevealsTests.cs`: weapons load their signature and marked time; a machine gunner stays marked longer than a
rifleman; a heavy weapon is picked out from further off; a man who fired can't lie hidden until his mark fades, nor
straight after a run; every shot marks the shooter for his weapon's time.

## Effect on the realism suite (firing gives you away)
50 battles of each scenario (squad attack 100), before and after:

| Measure (target) | Before | After |
|---|---|---|
| Measures inside their target (of 60) | 50 | 49 |
| Drill MG: men hit who are killed outright (20-35%) | 31% | 37%\* (chance; this is one dice roll per hit) |
| Squad attack: squads shot down to half (0-15%) | 15% | 12% |
| Meeting: squads shot down to half (0-15%) | 3% | 0% |
| Farmhouse: Blue / Red | 29 / 20 | 28 / 21 |
| Squad attack, seeds 1-100: Blue wins | 27 | 22 |
| Meeting: Blue / Red | 24 / 22 | 25 / 21 |
| 1,000-a-side stress test | 10x real time | 9x real time |

The attacker in the squad attack does a little worse, as you would expect when the defender's fire marks the attackers'
machine guns for longer and a hidden defender can hold his fire. The one measure that slipped out of range is set by
a single dice roll per hit and moved by chance.
