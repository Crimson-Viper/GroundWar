# Ground War: how the game works

These pages explain every system in the prototype in plain words: what it does, how it works, why it was
built that way, where the code lives, how to tune it and how to test it. They are kept up to date with the
code. **Every pull request that adds or changes a system updates its page here in the same pull request.**

The design (what the game should become) lives in the design docs. These pages describe what is actually built.

## Design specs

| Page | What it covers |
|---|---|
| [Core AI spec](design/core-ai-spec.md) | The soldier's brain as the game should work (redefined November 2026): self-preservation, risk tolerance, orders as objectives, squad leaders, how frontlines form, open questions, and a gap list against the prototype |
| [Soldier brain design](design/soldier-brain.md) | The from-scratch rewrite of the soldier and squad AI (12 December 2026, not built yet): look/decide/act clocks, reflexes, parts, each man's fading memory, stress/support/resolve morale, surrounded and cut off, ammo states, wounded and prisoners, squad plans that stick |
| [Commanders and messages design](design/commanders-and-messages.md) | Rewrite of everything above the squad (12 December 2026, not built yet): commanders as men, orders as intent, reports as belief, runners and radios, fire support, the player's place |
| [Vehicles design](design/vehicles.md) | Rewrite of tank and truck AI (12 December 2026, not built yet): the crew is the brain, tanks with infantry, fuel and ammo, trucks with drivers |
| [Logistics and works design](design/logistics-and-works.md) | Rewrite of supply, casualties, cut-off units, digging and field works (12 December 2026, not built yet): quartermasters and carrying parties as men, works that decay |
| [Open questions for the rewrite](design/open-questions.md) | Every question still waiting on Jimmy from the four rewrite designs, in one list with its Default |
| [Presentation](design/presentation.md) | Making battles readable without touching the sim: fight tracker, voice calls from soldier state, alerts merged by place, zoom ladder (agreed 2 December 2026) |

## Systems

| Page | What it covers |
|---|---|
| [Architecture](systems/architecture.md) | How the code is split (simulation vs Godot), the battle loop, data files, determinism |
| [Map and cover](systems/map-and-cover.md) | Walls, craters, cover points, protection, foxholes, the battlefield grid, path finding, and how each is built only where needed so it fits a 20 km map |
| [Huge maps: bake and routes](systems/map-bake.md) | R.U.S.E.-sized maps: the map bake (64 m sectors, walkable pockets, crossings, saved beside the map) and the three-level route planning built on it |
| [The ground](systems/terrain.md) | Hills and dead ground, woods, hedgerows, crops: what hides, what protects, what slows, and how the AI uses it |
| [Soldier AI](systems/soldier-ai.md) | How each man decides what to do: utility scoring, cover, shooting, digging in, fleeing |
| [Spotting and shooting](systems/spotting-and-shooting.md) | Who sees whom, hit chances, suppression from near misses, wounds and deaths |
| [Close quarters](systems/close-quarters.md) | Cover is worth less the closer the shooter is; an enemy a few metres away is shot first |
| [Morale and suppression](systems/morale-and-suppression.md) | Steady, shaken, pinned, broken; what raises and lowers a man's nerve; squad cohesion; rallying |
| [Risk tolerance](systems/risk-tolerance.md) | Bravery, tolerance and danger: when staying alive beats orders, and how a man chooses between going to ground, crawling, falling back or freezing |
| [Surrender and running to the rear](systems/surrender.md) | A cornered man with no way out gives himself up (and cornered men near him with him); far past his tolerance with no cover, he runs for the rear without breaking |
| [Leaders and veterans](systems/leaders-and-veterans.md) | Who counts as a leader nearby: his sergeant, any officer of his side, and veterans (about one man in ten, braver, steadying the men beside them) |
| [Tiredness](systems/tiredness.md) | Men tire marching, running, assaulting and taking ground; tired men shoot worse and give up sooner; worn-out squads stop their attack |
| [Digging in](systems/digging-in.md) | When men start digging: at once on a commander's hold, on their own after 3 quiet minutes when nobody ordered it (spec Q7) |
| [Positions](systems/positions.md) | Foxholes deepen while held (more protection the longer a man works on his hole) and decay when left, in the end caving in |
| [Supply](systems/supply.md) | Depots, supply lines cut by enemy men standing across them, building supplies keeping holes up, rations capping readiness |
| [The rail hub is the HQ](systems/hub-is-the-hq.md) | Each side's HQ is its rail hub: orders and reports run from it, it never moves, and taking it wins the battle and cuts the side's supply and trains |
| [Main bases, towns and roads](systems/rail-hubs-and-towns.md) | Each side's main base is a rail hub where everything enters and leaves the battlefield (the top of the supply chain, trains bringing reinforcements and tanks, broken men leaving); named towns joined by roads; the rail hubs scenario; generated battle maps up to 20 km and the top-down map drawing tool |
| [Roads for vehicles](systems/roads-for-vehicles.md) | Vehicles drive twice as fast on roads; long drives are planned along the road net (`Battle.DrivingRoute`) when that is quicker |
| [Trenches and wire](systems/trenches-and-wire.md) | Squads dug in deep lay a wire belt in front and join their holes with trenches; shells cut wire; works need building supplies and decay when left |
| [Squad AI](systems/squad-ai.md) | Orders, teams and tactics: travel, bounding, fire and movement, flank, assault, suppress, defend, fall back |
| [Squad drill](systems/squad-drill.md) | Men keep their spacing: places 5 m apart in the open, not the cover next to a squad mate, keeping the interval on the move; a squad ambushed on the move assaults through or breaks contact, and an ambush party lies still and lets the enemy walk in; machine guns do the heavy work and rifles hit little at range; grenades within 30 m and an SMG for the squad leader |
| [Squad routes](systems/squad-routes.md) | The squad leader plans long moves on the map bake, with ground known enemies can see costing more |
| [Standing orders](systems/standing-orders.md) | With no new orders: contest the ground from the best cover, go back to the post after a fight; wounded men crawl to cover |
| [Hearing and holding fire](systems/hearing-and-holding-fire.md) | Gunfire and movement heard as rough positions; ambushes by hidden squads; rules of engagement; saving the last rounds |
| [Saving ammunition](systems/saving-ammunition.md) | Men low on rounds hold fire for closer, better shots on their own (spec Q3), but always answer the man firing at them |
| [Fog of war](systems/fog-of-war.md) | What each side knows, sightings, sharing between squads, what the player sees |
| [Messages and delay](systems/messages-and-delay.md) | HQ, telephone, radio, runners and flares; orders and reports that take time; the order panel |
| [Company commander](systems/company-commander.md) | Companies: the commander's personality, how he plans, the brief-back, phases, re-planning, refusing death traps |
| [Activity LOD](systems/activity-lod.md) | How much each squad thinks: Contact, Alert or Quiet, chosen from the battle never the camera; squads in a fight always think on time |
| [Strength map](systems/strength-map.md) | The battalion commander groups sightings, weighs the odds at each key point, attacks only above his threshold and calls off attacks whose odds turn |
| [Patrols](systems/patrols.md) | Suspected (heard) vs confirmed (seen) enemy on the battalion map; patrols sent to go and look; spots seen empty are cleared |
| [Readiness](systems/readiness.md) | Readiness (rested, steady, ammunition) and preparation in the company and battalion attack decisions; spent companies aren't sent in |
| [Commander routes](systems/commander-routes.md) | March routes on the area-and-road graph given with long-move orders; men faster on roads |
| [Company defence](systems/company-defence.md) | The defender brain: the reserve, backing up a pressed post, counterattacking a lost one |
| [Battalion support](systems/support-fire.md) | Mortar sections and fire missions, smoke screens that block sight, commanders calling for fire, MG sections you attach to a company |
| [Attacks after a long march](systems/long-marches.md) | Company commanders allow time for the march, go on once two thirds of their squads are in place, and battalion ignores reports about orders it has replaced |
| [Battalion answers a company that is hard pressed](systems/helping-a-pressed-company.md) | A company that calls "hard pressed, no reserve left" gets the artillery on the enemy in front of it and, if one is free, a company to hold with it |
| [Successor](systems/successor.md) | When a company commander is down, a squad leader takes over after two minutes: a little worse, and without the company radio |
| [H-hour](systems/h-hour.md) | Companies sent against a place together are given a time, and none assaults before it: the one that arrives first waits for the other |
| [The battalion commander gives out his machine guns and tanks](systems/attaching-support.md) | An attacker gives a machine-gun section to each attack, a defender to the companies holding his key points; a captain sent one mid-plan gives it a job at once |
| [Garrisons and the HQ guard](systems/garrisons-and-hq-guard.md) | A company taken off a town leaves a squad to hold it; every battalion commander, attacking or defending, brings a company back when enemy are near his HQ |
| [The battalion battle](systems/battalion-commander.md) | Battalion commanders (the enemy's, and your second in command), key points, artillery, HQs that can be overrun |
| [Who wins](systems/battle-results.md) | How a battle ends and who is given the win |
| [Spectacle](systems/spectacle.md) | Sounds, lingering smoke and burning wrecks, the map table, the battle cam and slow motion |
| [Replays and reports](systems/replays-and-reports.md) | Replays from the seed and your orders, rewinding, the after-action report |
| [Performance](systems/performance.md) | Measuring the simulation's speed (`--perf`, the state fingerprint) and every speed-up, each one checked to leave battles exactly the same |
| [Drawing the battle](systems/rendering.md) | The Godot side: batched drawing, overlays, the HUD and log |
| [Tanks](systems/tanks.md) | Armour, guns (HE and AP), anti-tank weapons, crews and bailing out, the tank commander AI, platoons, tanks in company plans |
| [Crew nerve](systems/crew-nerve.md) | A tank crew's danger (only what can get through the armour) against their nerve; past it they reverse out of the threat's sight, front first, then carry on |
| [Hull-down](systems/hull-down.md) | A halted tank moves to a spot where a crest hides its hull and its turret sees over: harder to see and hit, only the turret front shows |
| [Vehicle supply](systems/vehicle-supply.md) | Tanks burn fuel and count rounds; low on rounds they save them, out of rounds or low on fuel they drive back to a depot to fill up |
| [Supply trucks](systems/trucks.md) | The first soft vehicle: each depot's truck drives supplies and fuel to far squads and stranded tanks, keeps away from the enemy, turns back under fire and can be wrecked with its load |
| [Tanks and infantry](systems/vehicle-support.md) | Attached tanks wait for their company's infantry instead of racing ahead; men fear enemy tanks less with their own tank close by |
| [Models](models.md) | The soldier, tank and truck models, and how to swap in your own from Blender |

## Tools

| Page | What it covers |
|---|---|
| [Testing and tuning](tools/testing.md) | Automated tests, the headless battle runner, screenshots, scenarios and maps |
| [The realism report and the drills](systems/realism-report.md) | The yardstick for the core AI: how battles are fought (men who break vs men hit, losses before a side gives up, pinned time, bunching, rounds per hit) against target ranges, the three drill scenarios and the company defence drill |
| [The long-hold drill](systems/long-hold.md) | Four hours on a quiet front on a 3 km map: digging in, wire and trenches, carrying parties, raiders cutting an outpost off, tanks going back to fill up, then an attack on the wire; the `--timeline` runner option and the expected outcomes |
| [The rail battalion battle](systems/rail-battalion.md) | A full battalion a side (about 1,000 men each, 16 tanks) meeting on a mirrored 8 km rail-hub map with ten towns, run for four hours: the scenario, the mirrored map tool, the `--watch` runner option, what to expect and what the runs found |
