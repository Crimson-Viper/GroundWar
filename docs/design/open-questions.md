# Ground War: Open Questions for the Rewrite

> Repo copy of the Claude Doc "Ground War: Open Questions for the Rewrite" (https://claude.ai/artifact/KME3hKrokg3Ky22NWjMpaJ),
> 12 December 2026. If the two differ, the Claude Doc wins and this file should be updated to match.

Every question still waiting on Jimmy from the four rewrite designs, in one place. Answer in a comment beside a question or in the project chat. Until a question is answered, the design does the Default in brackets. Each answer is then written back into its design doc and the Core AI Spec.

The designs: [Soldier brain](soldier-brain.md), [Commanders and messages](commanders-and-messages.md), [Vehicles](vehicles.md), [Logistics and works](logistics-and-works.md). Nothing in them is built yet.


## Building the rewrite

1. **Where to build.** A fresh project for the rebuild, taking over only what proves useful (maybe the map and ballistics), or start inside today's repository and clear it out? (Default: a fresh project, since most of today's build is likely scrapped.) *Spec Q24.*

## Soldiers and squads

2. **Lightly wounded men.** Should a lightly wounded man keep fighting, more frightened and less steady? You agreed on 2 December that any wounded man stops fighting, so this design keeps that. (Default: no, every wound takes him out.) *Spec Q18.*
3. **Treated men.** After a medic treats a man, can he go back to the fight in the same battle? (Default: no, he goes to the aid post and is out.) *Spec Q19.*
4. **Prisoners.** Walk them back to the capturing side's HQ, and let them be freed if their side retakes the ground, or just remove them from the battle as today? (Default: walk them back, and they can be freed.) *Spec Q20.*
5. **Throwing grenades back.** Keep it as a rare reflex of a steady man? (Default: yes, 20% within 2 m, 35% for a veteran.) *Spec Q21.*
6. **Hand to hand.** Should men fight hand to hand within 3 m when a weapon is empty or the enemy is in their trench? (Default: yes.) *Spec Q22.*
7. **Medics.** Two per company, unarmed, treated like any other man by enemy fire? (Default: yes.) *Spec Q23.*

## Commanders and orders

8. **Key points.** Should battalion commanders read the places that matter off the map themselves, from the mission, instead of fighting over hand-placed key points? (Default: yes, read them off the map.)
9. **Order kinds.** Take, Hold, Screen, Pin, Move, Withdraw and Patrol, each with an intent and a limit of loss, instead of today's Attack, Advance, Hold, Suppress, Halt and Fall back? (Default: yes.)
10. **Captured orders.** Should the enemy learn from a captured runner's message? (Default: yes, as a suspected report.)
11. **Posture changes.** Should a side whose mission is to attack be allowed to go over to Hold, and a defender to attack, when the odds turn? (Default: yes.)
12. **Battalion styles.** Balanced, bold, careful and cunning, set in the scenario or random for the enemy, and chosen by the player for his own second in command? (Default: yes.)
13. **Rules of engagement for the player** (Core AI Spec question 13, still open). The new order parts have room for them on any order. Should the player set them, or only the AI commanders? (Default: only the AI commanders, as the spec says until you decide.) *Spec Q13.*
14. **Acknowledgements.** Should every order need a "received" sent back, so the sender knows it arrived? (Default: yes, except voice and flare.)

## Vehicles

15. **Hatch open or shut.** Should tank commanders ride with their heads out and button up under fire, trading sight for safety? (Default: yes.)
16. **Infantry close assault on tanks.** Should steady men be able to place charges or grenade bundles on a tank from its blind side? (Default: yes.)
17. **Smoke dischargers.** Do our medium tanks carry smoke to cover a retreat? (Default: yes, two volleys.)
18. **Crew repair in the field.** Should crews repair tracks and engines themselves out of contact? (Default: yes, 5 to 10 minutes.)
19. **Bailed-out crews manning recovered tanks.** (Default: yes.)
20. **Pointing out targets by voice.** Should squad leaders be able to point targets out to a tank by shouting, only when its commander is riding head out? (Default: yes.)

## Logistics and works

Jimmy (12 Dec 2026): logistics as a whole needs reworking. For now supply is kept simple (ammo and fuel refill slowly near the company HQ, nothing carried), and the real design waits until the new squads are seen fighting. These seven questions are parked with it.

21. **Quartermasters.** A company quartermaster sergeant and a battalion quartermaster as new AI thinkers who decide what goes where? (Default: yes.)
22. **Company supply points** 300 to 800 m behind each company, refilled by truck? (Default: yes.)
23. **Rations.** Should running out of food and water matter within a battle (after a day)? Battles are usually hours long. (Default: yes, but only felt in long battles.)
24. **Player's advanced works.** Trench lines, wire, bunkers, anti-tank ditches, gun positions and supply dumps, built by engineers at building sites? Anything to add or drop? (Default: that list.)
25. **Mines.** Not in any design yet. Add them as a player work later? (Default: no, not for now.)
26. **All hands.** Should quiet squads help build the player's works when he asks? (Default: yes, half their men.)
27. **Night.** Some of this (carrying parties, wire laying) is what armies did at night. Night is listed as later in the design doc; keep it later? (Default: yes.)
