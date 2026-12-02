# Presentation: making battles readable

> Design doc, written 2 December 2026 after Jimmy agreed (Core AI Spec open question 12: "Yea") that making battles
> readable gets its own doc. The living copy is the Claude Doc
> ["Ground War: Presentation"](https://claude.ai/artifact/RXV4URWvqQn6bEeTyXTf4f); if the two differ, the Claude Doc wins. Same marks as the [Core AI spec](core-ai-spec.md): **Agreed**
> (decided by Jimmy), **Default** (proposed by Claude, build it this way until Jimmy says otherwise), **Open question**.
> What is built today is in [Spectacle](../systems/spectacle.md) and [Drawing the battle](../systems/rendering.md).

## The one rule: presentation only reads the simulation

**Agreed.** Everything in this doc reads the simulation and never changes it. A battle plays out exactly the same
whether the fight tracker is on, which voice line plays, where the camera is, or whether anyone is watching at all.

**Default.** That rule has three practical parts:

- **One direction.** Presentation code reads battle state and events; it never writes to soldiers, squads, orders or
  the map. The simulation does not know presentation exists.
- **Its own random numbers.** Any random choice made only for show (which voice line, which animation, where a puff
  of dust lands) uses its own random stream, never the battle's. A replay of the same seed is the same battle whatever
  was shown.
- **Fog of war holds.** With fog of war on, presentation only shows the player what his side knows: his own men live,
  and the enemy only as reports have reached HQ. A voice call or alert never gives away an enemy the side hasn't
  found.

## Why it is needed

**Agreed (core theme).** The player watches a war and watches fronts form. With a thousand men a side on a map
kilometres across, the interesting moments are spread out and short. Without help the player sees a carpet of dots
and misses the squad that broke, the machine gun that held a hedge for twenty minutes, or the counterattack that took
the farm back. Presentation is how the AI's good behaviour gets noticed.

## The fight tracker

**Default.** A tracker watches the battle and turns shooting into named fights the player can follow.

| Step | What it does |
| --- | --- |
| **Notices a fight start** | Shots fired and men hit close together in place and time start a fight. Shooting that keeps going nearby joins the same fight instead of starting new ones. |
| **Names it** | After the nearest place on the map ("the fight at the farmhouse", "the north hedge") so the player can say where it is in words. |
| **Follows it** | Keeps the squads on each side, losses, who is pinned, and whether ground changed hands. Fights that run into each other merge. |
| **Decides how it ended** | When it goes quiet for a while: who held the ground, who fell back, who broke or surrendered, what it cost. That becomes one line ("2nd Squad held the farmhouse; Red lost 6, 3 surrendered"). |

It works from what happened, never from what the AI intended, so it can't be wrong about the result. Ended fights
feed the after-action report and the map table, and "the fiercest fight right now" is what the battle cam should pick
(today it picks the busiest few metres round one man).

## Voice calls

**Default.** Short spoken calls driven by soldier and squad state, so the player hears the AI's decisions:

| State change in the simulation | Call (examples) |
| --- | --- |
| Man pinned (danger past his tolerance) | "Pinned!", "Can't move!" |
| Man hit nearby | "Man down!", "Medic!" |
| Fire from a new direction | "Contact left!", "They're behind us!" |
| Squad opens fire from an ambush | "Fire!" |
| Squad leader killed, next man takes over | "Sarge is down, I've got it!" |
| Man runs to the rear or breaks | "Fall back!", "Run!" |
| Men surrender | "Don't shoot!" |
| Low on ammunition, holding fire to save it | "Last mag!", "Save your rounds!" |
| Order arrives / plan impossible | "Moving!", "We can't get through, falling back!" |

- A call is only ever triggered by something that already happened in the simulation.
- Only calls near the camera are heard, a few at a time, and the same call is not repeated by the same squad within a
  short spell, so a big fight is a murmur of calls, not a wall of noise.
- Text versions can show as small floating words over the man when sound is off.

## Alerts that merge by place

**Default.** Things the player should know about raise an alert on the screen edge and the map table: a squad
broken, a position lost, a tank knocked out, an order refused, a plan reported impossible, men surrendering.

- Alerts in the same place within a short time **merge** into one ("North hedge: 2 squads pinned, 1 broken") instead
  of stacking up.
- Each alert has a place; clicking it flies the camera there.
- Alerts about the player's own side are as fast as the event; alerts about the enemy only arrive as reports reach
  HQ (fog of war and order delay hold).
- Importance decides how loud an alert is: a broken company is louder than a pinned squad.

## The zoom ladder

**Agreed, tentatively** (Core AI Spec open question 11, "i think"). Four rungs: individual soldiers, squad markers,
company counters, the war-room map table. Markers grow with camera height so they stay readable, and each swap is
hidden in a short fade. Each rung shows the tracker's fights and the merged alerts at its own scale: single calls
and tracers close in, fights as marked areas further out, and only big results on the map table.

**Agreed (29 Nov 2026).** The game stays 2D (top-down map views) while the AI is worked out, so the soldier rung is the
current top-down view for now.

## Speed

**Agreed** (Core AI Spec open question 10). Real distances and speeds with a game-speed control and fast-forward. The
tracker and alerts are what make fast-forward usable: at high speed the player watches fights start and end, and drops
back to normal speed when an alert he cares about comes in.

## What exists today

| Piece | Built | Gap |
| --- | --- | --- |
| Read-only rule | The Godot game only reads the battle; sounds and effects use Godot's own random numbers | None |
| Fight tracker | Battle cam picks the busiest spot round one man; after-action report lists key events | No named fights with a start, an end and a result |
| Voice calls | Shots, bursts and a radio squelch; each man's thought line as text (T) | No spoken calls from soldier state |
| Alerts | Key events in the battle log; radio squelch when a report reaches HQ | No on-screen alerts, no merging by place |
| Zoom ladder | Battlefield view and one map-table zoom switch | Squad marker and company counter rungs |
| Speed | ¼× to 8×, plus 30× and 120× fast-forward | No automatic slow-down on important alerts |

## Open questions

None yet. Ask Jimmy before building anything that would change what the player is told about the enemy.
