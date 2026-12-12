# Ground War: Commanders and Messages Design

> Repo copy of the Claude Doc "Ground War: Commanders and Messages Design" (https://claude.ai/artifact/8DsaiMU1yy9Y5Ms4zUaDSD), 12 December 2026. If the two differ, the Claude Doc wins and this
> file should be updated to match. Nothing in it is built yet. Part of the AI rewrite: see also
> [soldier brain](soldier-brain.md), [commanders and messages](commanders-and-messages.md), [vehicles](vehicles.md),
> [logistics and works](logistics-and-works.md) and the [Core AI Spec](core-ai-spec.md).

## Purpose, rules and what this replaces

This doc designs, from scratch, everything above the squad: the company and battalion commanders, the orders they give, the messages that carry orders and reports, the fire support they call, and how the player fits in. It is the second design of the AI rewrite, after [Ground War: Soldier Brain Design](soldier-brain.md). Nothing here is built yet.

**Agreed (Jimmy, 12 December 2026):** "Anything that touched the AI or was touched by the AI needs to be redone," and "we may need to rethink parts of the game with the new system." The commanders, messages, fire calls, the commanders' picture of the enemy and the battlefield grid's control layer are all redone. No code is carried over.

### Requirements this design must meet

These are Jimmy's decisions from the design docs and the Core AI Spec. They are not up for change here.

- The player **never controls units directly**. He is the battalion commander and gives orders to AI company commanders, who make plans and carry them out with AI soldiers.
- **Every order is delayed**, halt and fall back included. Where HQ sits and how messages travel matters.
- **Commanders can refuse** an order that is a death trap, and say why.
- **Brief-back:** a company commander tells the player his plan before acting on it; it goes ahead by itself after 10 s unless rejected (low micro).
- **Own troops are always shown live; fog hides only the enemy.** What the player knows about the enemy is only what reports have brought in.
- **The front forms organically.** Nobody draws it or splits it into sectors: not the player, not a commander, not the game.
- **The rail hub is the HQ.** Losing it ends the battle.
- **The enemy battalion is run by an AI battalion commander** with the same brain as the player's AI second in command.
- **Readiness, not only odds:** commanders weigh rest, nerve and ammunition, and preparation, before attacking (Agreed 29 Nov).

### Rules for this design

- **No commander reads the truth.** Every commander, and the player, knows only what messages have brought in and what he and his HQ men have seen themselves.
- **Commanders are men.** A company commander is a soldier with the soldier brain, plus a commander's job. He can be pinned, hit, captured, or simply out of touch.
- **Ideas in our own words and numbers**, tuned with our realism suite. Determinism stays.
- Everything below is **Default** unless marked.

## The chain

Three levels think, and each speaks only to the one next to it. Orders go down as **intent** (what to achieve and why), never as moves; each level below decides how. Reports go up as **belief** (what that level thinks is true), never as truth, and always late.

```
Battalion commander (player or AI)
   |  orders down: intent, place, when, ROE, limit      ^ reports up: belief, always late
   v                                                     |
Company commander (a soldier + HQ: radio, runners, medics)
   |  orders down: squad tasks                           ^ reports up: contacts, strength, needs
   v                                                     |
Squad leader -> his squad's plan steps (soldier brain design)
```

- The **battalion commander** is the player, or the AI: the enemy's commander, or the player's own second in command when the player hands over (both use the same brain). He orders companies and assigns support. He never orders a squad.
- A **company commander** turns a battalion order into a plan, briefs it back, and runs it by giving his squads their orders. He is a soldier with the soldier brain plus this job, standing with his HQ: himself, a radio operator, two runners and two medics.
- A **squad leader** runs his squad's plan steps (see the soldier brain design).
- **Support** belongs to the battalion: mortar sections, off-map guns, machine-gun sections and tanks. The battalion commander attaches them to a company for a task, or keeps them under his own hand.

## A commander's picture of the battle

Each commander keeps a **picture**: his own map of what he believes. It is built only from reports that have reached him and from what he and his HQ men see and hear themselves. It is the commander-sized version of a soldier's memory, and like it, it fades and can be wrong.

### What is on it

| Layer | Holds | Comes from |
| --- | --- | --- |
| **Enemy groups** | A centre, a rough size (men, machine guns, anti-tank guns, tanks), whether dug in, when last reported, how sure, confirmed or suspected | Contact and situation reports; his own eyes and ears |
| **Own units** | Where each of his units is, its fit men, nerve, ammunition, tiredness, plan step, last report | Situation reports, and live positions (Agreed: own troops always shown live) |
| **Ground** | Places that matter: towns, woods, crests, crossings, the rail hub; which ground his side has looked at recently | The map (the ground is known), and reports of what was seen |
| **Control** | For each patch of ground: ours, theirs, contested, or unknown | Worked out from the two layers above, never from where men really are |
| **Events** | Recent things that change plans: a unit broke, an attack failed, a runner lost, guns firing from somewhere | Reports and his own senses |

Own units' positions are live because the design says the player always sees his own troops. Their **state** (nerve, ammunition, what they intend) is only as fresh as their last report, so a squad that broke two minutes ago can still show as steady until word arrives.

### Enemy groups

- Sightings in reports within 80 m of each other are joined into one group. A group keeps the highest strength any report gave it unless a later report says it shrank.
- **Fading:** a group's sureness halves every 5 minutes with no new report; it is dropped under 0.1 (about 17 minutes). Dug-in groups never fade; they are dropped only when a report says the spot was seen empty (as the soldier rule).
- **Suspected** groups (only heard, or reported second hand) count for half their size and never draw artillery (Agreed).
- **Moving groups** have an error circle that grows with time since the last report at walking speed, so a commander knows he does not know where they are now.
- **Each commander has his own picture.** A company commander's picture is fed by his squads directly, so it is fresher and more local. The battalion commander's is fed by company reports, so it is older and broader. They can disagree, and that is meant.

### Control without the truth

Today's battlefield grid works out who controls each patch of ground from where men really are. The new control layer is worked out per side, from that side's own picture: ground near own units is **ours**, ground near believed enemy groups is **theirs**, ground near both is **contested**, and ground nobody has looked at for 10 minutes is **unknown**. The front a commander sees is simply where his ours meets his theirs. It is never drawn, never stored as a line, and the two sides' pictures of it differ.

### Looking for what he does not know

A commander who has unknown ground near his units, or suspected groups he cannot place, sends someone to look: a patrol from a quiet squad, or the next moving unit told to watch that way. Patrols are men with the soldier brain on a short order (go there, look, come back, report).

## Orders

An order says what to achieve, not how. Every order, at every level, has the same parts, so a company commander can read the player's order the same way a squad leader reads his.

| Part | What it says | Example |
| --- | --- | --- |
| **Task** | One of the order kinds below | Take |
| **Place** | Where: a place on the map, an area, or a route | The farm at the crossroads |
| **Intent** | Why, in one of a few set purposes | So the battalion can move up the road |
| **When** | Not before, not after, or now | Not before 06:40 |
| **Rules of engagement** | Fire at will, return fire only, or hold fire | Fire at will |
| **Given** | Support attached for this order | One MG section, mortars on call |
| **Limit** | How much loss is acceptable before calling it off: light, normal, or at any cost | Normal |

### Order kinds

Fewer, broader kinds than today, because the units below now decide much more for themselves.

| Kind | For a company | For a squad |
| --- | --- | --- |
| **Take** | Seize a place and hold it | Attack plan steps, then Defend |
| **Hold** | Keep a place; dig in | Occupy, Defend or Ambush |
| **Screen** | Watch ground and delay an enemy coming through it, giving ground rather than dying for it | Ambush, then Break contact to the next cover |
| **Pin** | Keep an enemy busy with fire so it can't move or help elsewhere | Suppress |
| **Move** | Go somewhere, by a route if given, ready to fight | Approach |
| **Withdraw** | Pull back to a place, keeping contact broken | Break contact, peel, Approach to the rear |
| **Patrol** | Look at a place and report | A small party goes, looks, comes back |

### Intent

The intent tells the unit what matters when the plan goes wrong. It is one of: **to let others pass** (keep the place open), **to deny it** (the enemy must not have it), **to draw them** (make the enemy commit here), **to learn** (find out what is there), or **to gain time** (delay). A company commander whose attack stalls with intent "to draw them" may be doing his job; with intent "to let others pass" he is failing and must try another way or report.

### Not micro: what the player does not do

The player never picks squads, routes, formations or targets. He picks a company, a task, a place, and optionally the rest. Anything he leaves out, the company commander fills from his personality and the situation (a careful captain picks a light limit; a bold one picks at any cost).

### Orders change as they go down

A company commander turns one battalion order into several squad orders. A squad leader turns his order into plan steps. Each level keeps the intent of the order above it and passes it down in its own words, so a squad knows why it is attacking.

## Messages

Every order and every report is a **message** that has to travel. Delay is a core rule (Agreed), and in the new design the reasons for delay are things you can watch: a runner crawling along a ditch, a radio operator who has been hit, a line cut by a shell.

### The ways a message travels

| Way | Who can use it | How long | What can go wrong |
| --- | --- | --- | --- |
| **Voice** | Two men within 40 m, or 15 m under heavy fire | 2 to 5 s | Nothing, but it only reaches as far as a shout |
| **Runner** | Always | His walk or run along the route he picks, at his own pace | He is a real man: he can be pinned, hit, captured, lost, or take the long way round fire |
| **Field telephone** | Two ends joined by a laid line | 10 to 20 s | A shell bursting within 3 m of the cable cuts it; a cut line is found only when a message fails |
| **Radio** | Both ends have a set and a working operator | 20 to 40 s (coding, sending, decoding) | 15% of messages must be sent again; the operator can be hit; the set is lost with him |
| **Flare** | Halt and withdraw only, receiver can see the sender within 1.5 km | 6 s | Can be missed by a unit with no man looking that way |

The sender picks the fastest way that works right now. A message has a **priority** (routine, urgent, flash): urgent and flash messages are sent by two ways at once when two are possible, and only the first to arrive counts.

### Runners are men

Today a runner is a moving dot with a chance per second of being shot. In the new design he is a soldier with the soldier brain and one order: get this message to that man.

- He plans his route like a squad leader, preferring cover and ground his side holds, from his own picture (what his HQ told him and what he sees).
- He has his own danger and tolerance. Under fire he goes to ground, crawls, waits. A pinned runner is a late message.
- If he is hit, the message is lost. If he is captured, the message is lost and the enemy may learn from it: the enemy commander gets the order's place and task as a suspected report, 30 s later.
- If the receiver has moved, the runner goes to where he was last told the receiver is, then asks: men of his side within shouting range tell him where the unit went (from their own memory).
- A message that has not arrived in twice the expected time is **overdue**. The sender knows only that he has heard nothing back. A careful commander sends it again another way; a bold one assumes it got there.
- Each company HQ has two runners; battalion HQ has four. A runner who delivers comes back. With none left, a commander must send someone else (a man taken from a squad, which costs that squad a rifle).

### Acknowledgement

Orders are acknowledged: the receiver sends back "received" by the same way (voice and flare need none). Until the acknowledgement arrives the sender does not know the order got through, and his picture shows the order as sent, not received. This is what makes a lost runner matter.

### Reports

| Report | Sent when | Carries |
| --- | --- | --- |
| **Contact** | First sight of an enemy group, or a new one | Where, how many, what weapons, dug in or not, confirmed or suspected |
| **Situation** | Every 3 minutes in contact, 10 minutes otherwise, or when the commander asks | Fit men, nerve, ammunition, plan step, the enemy he believes is near |
| **Done** | Task achieved | What was done, losses |
| **Can't** | The plan can't work, or the limit of loss is reached | Why, and what he will do instead (hold, withdraw) |
| **Need help** | Hard pressed: pinned, outnumbered, cut off | What he needs: fire, men, ammunition |
| **Commander down** | The commander is hit or missing | Who has taken over |

Reports carry the sender's belief, which can be wrong, and are old when they arrive. A squad that reports "enemy gone quiet, about 10 men" may be about to be hit by 30.

## The company commander

The company commander is where the player's order becomes action. He is the most visible thinker in the game: the player reads his brief-backs, his refusals and his reports. He must reason in a way a person can follow.

### Who he is

He is a soldier with the full soldier brain (he takes cover, he can be pinned, he can break), plus a commander's job, and a **personality** of five traits from 1 to 5 (3 is ordinary):

| Trait | What it changes |
| --- | --- |
| **Aggression** | Values speed and success over safety; accepts higher expected loss; picks bolder plan shapes |
| **Caution** | Assumes more enemy where he doesn't know; wants better odds; keeps a bigger reserve; asks for smoke |
| **Initiative** | How readily he changes a failing plan himself, sends patrols unasked, switches fire onto a new threat; low initiative waits for orders |
| **Competence** | How good his estimates are: a low-competence commander misjudges strength and distance (random error on his estimates), picks worse routes |
| **Composure** | His own nerve as a commander: a composed man keeps planning under fire; a nervy one freezes his plan or calls it off early |

### When he thinks

Every 10 s while any of his squads is in contact, every 30 s otherwise, and at once when an order or report reaches him. He thinks only from his picture. While he himself is pinned he does not think; his plan runs on without him.

### Making a plan

1. **Appreciate.** From his picture: what enemy is believed at and around the place, how sure, dug in or not; the ground (covered approaches, crests, open fields the enemy can see); his own squads' readiness (fit men, nerve, ammunition, tiredness); what support he was given; the intent and the limit of loss.
2. **Draw up shapes.** Each is a known way to do the task, fitted to the ground:

| Shape | For | How |
| --- | --- | --- |
| Fire base and frontal | Take | One or two squads pin, the rest go straight in by the best covered approach |
| Flank | Take | One squad pins, the rest go round by a covered route to one side |
| Pincer | Take, against a weak or spread enemy | Two groups come in from two sides at the same time |
| Infiltrate | Take, with a covered route through or round | Squads move by covered ground into the enemy's flank or rear without a fire base |
| Shell then assault | Take, with fire support | Mortars or guns fire, the assault goes in as the fire lifts |
| Wait and wear down | Take, odds too poor now | Pin and shell, look for a better chance; report |
| Two up, one back | Hold | Two squads forward in the best ground, one back as a reserve |
| Ambush line | Hold or Screen | Squads hidden on the approaches, holding fire |
| Bounds back | Screen, Withdraw | Squads fall back in turn, each covering the next |

3. **Score each shape.** For each: chance of success (from local odds: his strength against the believed enemy, with cover and dug-in counted, and fire support), expected loss (from how much open ground under enemy view the plan crosses, and for how long), time, and how well it serves the intent. Personality weighs these: aggression weighs success and speed, caution weighs loss. Competence adds error to the estimates.
4. **Death trap check.** If every shape's expected loss is over 1.5 times the order's limit of loss, or no shape has better than a 25% chance, the order is a death trap and he **refuses** (below).
5. **Pick the best**, split it into **phases** (move up, form up, fire, assault, consolidate), each with squads, places, a start trigger (a time, or the phase before it done) and what support fires when.

### Brief-back

He sends the plan to the battalion commander in plain words, with arrows on the map: "Captain Hale: I'll pin the farm with 2nd Squad from the hedge, take 1st and 3rd round the left by the sunken lane, assault when the mortars lift. About 20 minutes. Expect four or five casualties." The player can approve, reject (he then makes the next-best plan, or refuses if none), or do nothing: after 10 s it goes ahead (Agreed). The AI battalion commander approves unless the plan's expected loss is over his own limit.

### Refusing

A refusal is a report with a reason and an offer: "Captain Hale: can't take the farm as ordered. Two MGs cover every way in and I have 22 men. I can pin it from the hedge, or take it with tank support." The battalion commander can insist (then the company tries its best shape, and the captain's nerve takes a hit), change the order, or give support.

### Running the plan

- He gives each squad its order for the phase (task, place, intent, when, rules of engagement).
- He watches reports and his own eyes for each phase's trigger, then starts the next phase. Squads that have not reported get a runner asking.
- **When it goes wrong** (a squad reports can't, a squad breaks, the enemy turns out much stronger, the limit of loss is reached): with initiative 3 or more he re-plans from where things stand; with less he holds and reports can't. Each re-plan is told to battalion.
- **Done:** he consolidates (squads to Defend in the taken place, one back as reserve), reports done, and asks for what he needs.

### In defence

- He places squads by the Hold shapes, on the best ground around the place, facing the believed threat; squads already in good positions stay put.
- He keeps one squad back. The reserve goes up behind a squad that reports need help with an enemy close (not one pinned from far off), and counterattacks a lost post only when the odds are at least 1.5 to 1 there. It is never fed into a line that has already broken.
- He orders digging (see the logistics and works design) and sends patrols to ground nobody has looked at.
- With five or more full squads and a place to keep behind him, he leaves his weakest full squad there as a garrison.

## The battalion commander

The AI battalion commander runs the enemy battalion, and the player's own battalion when the player hands it to his second in command. He is coarse on purpose: he moves companies and support around places, and never touches a squad.

### His mission and his places

The scenario gives each side a **mission**: take the enemy's rail hub, hold your own for a set time, or both. The battalion commander does not get a list of key points. Instead he reads **places that matter** off the map himself: towns, woods, crests with a view, river crossings, road junctions, and the two rail hubs. Each place gets a value on each look:

- how much it moves him towards the mission (a town on the road to the enemy hub is worth more than one off to the side);
- how much it protects his own hub (anything on a road into it);
- the view it gives (a crest that sees a lot of ground);
- what his picture says is there (believed enemy, own units, unknown).

This replaces today's hand-placed key points (a rethink item for Jimmy, open question 1).

### When he thinks

Every 30 s, and at once when a done, can't, need help or commander down report reaches him, or when a believed enemy group appears within 1 km of his hub.

### Posture: chosen, not scripted

On each look he chooses his posture from his picture, not from the scenario:

| Posture | When | What it means |
| --- | --- | --- |
| **Attack** | Somewhere worth having, his odds there reach his threshold, and the companies he would send are ready | He gives Take orders and keeps a reserve |
| **Hold** | Nowhere worth attacking at good odds, or his companies are spent | He gives Hold and Screen orders, digs in, patrols, and waits for a chance |
| **Recover** | He has lost a third of his battalion or a company has broken | He pulls back to good ground near his hub, holds, and rebuilds readiness |

A side whose mission is to attack can still go to Hold when it has no good chance, and a defender can go to Attack when the attacker has worn himself out. That is how a battle turns.

### Odds and readiness

- **Local odds** at a place: his strength there (the fit men of the companies he would send, plus support: guns count as 12 men, mortars as 6, a tank as 8, an MG as 3) against the believed enemy (suspected groups at half; at a place he believes the enemy holds but has seen little of, assume at least a garrison of 20).
- **Threshold:** 2 to 1 for an ordinary commander, set by personality, raised by a quarter at a place after each failed attack there, with a longer wait before trying it again.
- **Readiness** (Agreed): a company counts only if it is ready: at least 60% fit men, average nerve over 45, ammunition steady or better, rested. A spent company is never sent.
- **Call off:** two minutes into an attack, if the odds have fallen under 0.8 to 1 from fresh reports, he orders the companies to withdraw.

### Giving out tasks

1. Sort the places by value.
2. For the best place he can attack at his threshold, send the nearest ready companies (by marching time along routes), adding companies until the threshold is met. Two or more companies sent together get a shared **not before** time, so they arrive together (H-hour: the longest march time plus 5 minutes).
3. Give each company sent a Take order with an intent, a limit of loss from his personality, and support: free MG sections and tanks to attacks first.
4. Keep **a reserve**: at least one company, or a third of what he has, out of contact and ready.
5. **Guard the hub:** if a believed enemy group is within 1 km of his hub and nobody is there, the nearest company is told to Hold it. Losing the hub ends the battle (Agreed).
6. **Answer need-help reports:** fire on the threat first, then the reserve if the company is holding something worth holding.
7. Everyone else Holds or Screens where they are, and quiet companies patrol unknown ground.

### Personality

The battalion commander has the same five traits as a company commander, plus a **style** that colours every choice:

| Style | Plays like |
| --- | --- |
| **Balanced** | The defaults above |
| **Bold** | Threshold 1.5 to 1, small reserve, attacks the place nearest the enemy hub first |
| **Careful** | Threshold 2.5 to 1, reserve of a third, shells before every attack, recovers early |
| **Cunning** | Prefers places on the enemy's flank and roads behind them; uses Pin orders to hold attention while another company goes round |

The enemy's style is set in the scenario or drawn at random; the player's second in command uses the player's chosen style.

## Commanders under fire

A commander is a man in the battle, not a voice from above. Three things follow.

### His own nerve

A company commander has the soldier brain's morale. While he is **pinned**, he does not think: no new orders, no re-plans, no reports; the plan already given runs on. While he is **shaken**, his estimates get worse (as if his competence were 1 lower) and he leans to the safest shape. A commander who **breaks** is out of action until he rallies, and his second in command acts for him. Composure (his trait) adds to his tolerance.

A company's failures also wear on him: each failed phase, each squad that breaks and each refusal overruled by battalion adds 15 stress for two minutes. A captain who has been made to throw squads at a strongpoint is shakier for the next order.

### Where HQ stands

- A company HQ moves with its company, staying 100 to 200 m behind the lead squads, in cover, where the commander can see the ground of the current phase if possible. Close enough to give orders by voice and runner, far enough not to be in the firefight.
- The battalion HQ is at the rail hub (Agreed: the hub is the HQ). Its staff (clerks, signallers, runners) defend it if the enemy gets there.
- The further a unit is from its HQ, the slower its messages, which is why HQ placement matters (Agreed).

### If the commander falls

- **Company:** if the captain is killed, badly wounded or captured, the company has no commander for 2 minutes (no new orders, squads finish their current orders and then Hold; every man in it has the no-leader stress term). Then the company's second in command takes over; if there is none, the steadiest squad leader (highest nerve, veterans first). He sends a commander-down report.
- **The new commander starts from his own picture**, which may be thinner than the old one's. He keeps the old plan if he knows it (he was in the HQ) and it still makes sense; a squad leader promoted from the line does not know it, and makes his own.
- **Battalion:** the battalion commander is at the hub; if the hub falls the battle is over, so no successor is needed. The player cannot be killed.
- **Radio operator down:** the company loses its radio until a man of the HQ picks up the set (30 s if one is near; the set is lost if he is too).

## Fire support calls

Mortars and guns are the commanders' hammer, and the way the player feels the weight of command. In the new design every fire mission is a decision someone makes from what he believes, sent as a message, and fired by crews who are men.

### Who can call what

| Caller | Can call | On |
| --- | --- | --- |
| Squad leader | Nothing directly; asks his company commander in a need-help report | — |
| Company commander | Mortars attached to his company, or on call to it; battalion's guns by request through battalion | A target in his picture, or a spot one of his men can see |
| Battalion commander | All battalion mortars and guns | Any target in his picture |
| The player | The same as the battalion commander (Y for HE, U for smoke, then click) | Anywhere, but only what his picture shows is worth hitting |

### A fire mission

1. **Call:** caller, kind (HE or smoke), target (a place, and what he believes is there), how many rounds, when (now, at a time, or on a signal such as "when the assault starts").
2. **Message:** the call travels to the mortar section or the battalion's fire desk like any other message, with its delay.
3. **Accept or decline:** the battery declines if it has no rounds, is already firing, or the target is within 150 m of own troops it knows of (danger close needs the caller to say so).
4. **Fire:** rounds are fired by the crews (men with the soldier brain, who can be shelled back), land with their spread, and frighten and kill as the soldier design says.
5. **Lift:** on-call fire stops on a signal (the assault reaching 150 m from the target) or after its rounds.

### When commanders use it

- **On call for an assault,** booked when the plan is made and fired as the assault goes in, because fire before the assault is wasted once the fear wears off.
- **On a machine gun pinning his men:** a company commander with initiative 3 or more calls fire on it (smoke if he is careful, to cover the move instead).
- **On believed enemy groups** a battalion commander can't yet attack at good odds: to wear them down while he waits.
- **Never on suspected groups** (Agreed) and never on a spot his picture marks as own troops.

### Counter-battery

Guns and mortars firing are heard (the soldier design's hearing) and reported as suspected groups. A commander who gets two or more reports on the same battery position promotes it to confirmed and may fire back at it.

## How the front forms with no lines drawn

The front is the heart of the spectacle (Agreed: the player should feel he is watching frontlines form), and it must form by itself (Agreed: never drawn or split into sectors). In this design no code anywhere holds a front line. The front is what you see where these rules meet the ground:

1. **Soldiers stay alive.** Each man takes the best cover he can find near his place, facing where he believes the enemy is (soldier design).
2. **Squads hold ground they chose.** A holding squad moves to better cover within 60 m, never forward, and digs in after a while.
3. **Companies place squads on good ground** around the places they were told to take or hold, two up and one back, facing the threat they believe in.
4. **Battalions send companies to places that matter** and hold where attacking would cost too much.
5. **Contact spreads sideways.** A squad that meets the enemy reports it; its company turns its other squads to face it; neighbouring companies hear of it and close up. Gaps get noticed when patrols find unknown ground, and filled when a commander decides they matter.
6. **Where two sides' held ground meets, a front exists.** Nobody declared it. It bends where one side is stronger, breaks where a squad breaks, and reforms where reserves arrive.

A commander's picture shows him his ours meeting his theirs, which is his idea of the front, and his idea can be wrong. The player sees the same: a front made of his own units (live) and the enemy he believes in (late), never a line the game drew.

**What is never in the code:** a front-line object, sectors, frontages assigned to companies, or a rule that keeps units in line with each other. If the front looks like a line, it is because each man took the best cover on the same hedge.

## What the player sees and does

The player is the battalion commander. He works through the same picture and the same messages as the AI battalion commander, so everything he knows came the same way theirs did.

### What he sees

- **His own men live,** always (Agreed), each with his activity and thought line when clicked.
- **His own units' state as last reported,** marked with its age ("B Company: 3 min ago, 61 fit, steady, assaulting").
- **The enemy as he believes it:** groups from reports, drawn as markers that fade with sureness, a ring for the error, confirmed solid and suspected hollow. Never the true enemy (except the debug view).
- **Messages in flight:** each runner on the map with what he carries; radio and phone messages as a queue with time to arrival; overdue messages flagged.
- **Brief-backs and refusals** as cards with the plan drawn on the map, approving themselves after 10 s.
- **His control picture:** ours, theirs, contested and unknown ground, shaded softly, never as a line.

### What he does

- Picks a company, picks a task, clicks a place. Optionally sets intent, timing, rules of engagement, limit of loss and support. The order goes as a message.
- Approves or rejects brief-backs; answers refusals (insist, change the order, or give support).
- Calls fire.
- Hands the battle to his second in command (K) and takes it back, at any moment.
- Never picks a squad, a route, a formation or a target.

### What he should feel

That he is commanding men who think: that an order can be late, lost or refused for reasons he can see; that a captain's brief-back is worth reading; that the enemy he is planning against might not be where he thinks. And that when it works, it worked because he set it up, not because he moved the pieces.

## How we know it works, and build order

### Build order

Jimmy (12 December 2026): "We are going to build slowly up from the AI." This layer starts only when the soldier and squad layer works on its own (soldier brain design, step 10). Each step comes with its docs page, tests and a drill.

1. **Messages.** Voice, runners as men, radio, phone, flares, acknowledgements, reports. Tested with squads on the test field getting hand-written orders by runner instead of by magic.
2. **The company commander's picture.** Built from squad reports; fading; suspected and confirmed; control from belief.
3. **The company commander in attack.** Appreciate, shapes, scoring, death-trap check, phases, running the plan. Brief-back and refusal, approved by a script standing in for the battalion.
4. **The company commander in defence,** patrols, garrisons.
5. **Commanders under fire,** HQ placement, successors.
6. **Fire support** with mortar and gun crews as men.
7. **The battalion commander:** places that matter, posture, odds and readiness, tasks, reserve, hub guard, styles. Battalion against battalion.
8. **The player:** order screen, picture, message views, brief-back cards, hand-over.

### Tests

| Test | Passes when |
| --- | --- |
| No truth | No commander's decision changes if the true enemy positions are shuffled while every report is kept the same |
| Runner | A runner sent across ground an enemy MG watches goes round by cover or goes to ground; a runner who is hit loses his message |
| Lost order | An order whose runner is killed never arrives; the sender sees it overdue; a careful commander resends |
| Captured order | The enemy commander gets a suspected report of the captured order's place |
| Picture fades | A battalion commander's group with no reports drops after about 17 minutes; a dug-in one never |
| Death trap | Two dug-in MGs covering all approaches against 20 men gives a refusal with a reason and an offer |
| Brief-back | The plan text names the squads, the route and the expected loss, and goes ahead after 10 s |
| Pinned captain | A pinned company commander gives no orders until his danger drops |
| Successor | A company that loses its captain takes no new orders for 2 minutes, then follows its new commander |
| Posture turns | A defender whose attacker has spent two companies goes over to the attack |
| No front object | Nothing in the code stores a line, sector or frontage (a code check) |

### Realism measures

| Measure | Target |
| --- | --- |
| Orders lost to dead or captured runners, share of runner messages | 2 to 10% |
| Time from player order to the first squad moving | 1 to 6 minutes, depending on distance and way |
| Refusals, share of company orders from the AI battalion | 5 to 15% |
| Attacks called off by battalion | 10 to 30% of attacks |
| Battles where posture changes at least once | at least 30% |

## Open questions for Jimmy

All open questions of the rewrite are also gathered in one place: [Open questions for the rewrite](open-questions.md). Until answered, the Default in brackets is what the design does.

1. **Key points.** Should battalion commanders read the places that matter off the map themselves, from the mission, instead of fighting over hand-placed key points? (Default: yes, read them off the map.)
2. **Order kinds.** Take, Hold, Screen, Pin, Move, Withdraw and Patrol, each with an intent and a limit of loss, instead of today's Attack, Advance, Hold, Suppress, Halt and Fall back? (Default: yes.)
3. **Captured orders.** Should the enemy learn from a captured runner's message? (Default: yes, as a suspected report.)
4. **Posture changes.** Should a side whose mission is to attack be allowed to go over to Hold, and a defender to attack, when the odds turn? (Default: yes.)
5. **Battalion styles.** Balanced, bold, careful and cunning, set in the scenario or random for the enemy, and chosen by the player for his own second in command? (Default: yes.)
6. **Rules of engagement for the player** (Core AI Spec question 13, still open). The new order parts have room for them on any order. Should the player set them, or only the AI commanders? (Default: only the AI commanders, as the spec says until you decide.)
7. **Acknowledgements.** Should every order need a "received" sent back, so the sender knows it arrived? (Default: yes, except voice and flare.)
