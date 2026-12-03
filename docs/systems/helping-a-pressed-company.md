# Battalion answers a company that is hard pressed

## What it is
A company holding ground that has used up its reserve and is losing its posts radios battalion: "hard pressed, no
reserve left" ([Company defence](company-defence.md)). Battalion used to hear that and do nothing. Now the
battalion commander answers it:

1. **The guns.** He calls the artillery on the biggest enemy group he knows of in front of that company.
2. **A company.** He sends one to hold the place with them: his reserve if it is free, otherwise a company
   holding somewhere quiet (which leaves a garrison behind, see [Garrisons and the HQ guard](garrisons-and-hq-guard.md)).
3. **Or he says there is nobody.** If every company is busy, the log says so and the company is on its own.

Attackers and defenders both do this.

Code:
- `sim/GroundWar.Sim/AI/BattalionCommander.cs`: `Reinforce`.
- `MessageKind.HardPressed` (`Comms/Messages.cs`), sent by `CompanyCommander.AskForHelp`
  (`AI/CompanyCommander.Defence.cs`), heard in `Battle.HearFromCompany` (`Combat/Battle.Battalion.cs`).
- `CompanyNews.HelpAt` and `HelpAnswered` (`Units/Battalion.cs`).
- Numbers: `battalion.helpFresh`, `battalion.helpFireRange` in `data/rules.json`.

## Why
The Core AI Spec's standing rules include "help a neighbour that is under pressure". Inside a company that is the
captain's reserve squad. Between companies it has to be the battalion commander, because company commanders don't
talk to each other (How the AI Works: "Commanders don't coordinate with each other directly"). Without it, a
company being pushed off a town got no help until the town had fallen, and then the answer was a counterattack
against an enemy who had already settled in. Sending help while the company still holds is cheaper.

It also matters for the front forming by itself: a front holds where the side that is losing ground there can
bring up more men faster than the other side can push.

## How it works
Each time the battalion commander looks (every 20 s), after seeing to his own HQ:

- He goes through his companies for a call for help he hasn't answered, no more than 4 minutes old
  (`helpFresh`). The call took the usual time to reach him, and he acts on it as it was when written.
- Only for a company whose job is to **hold** (a key point, or where it is). A company that is attacking and in
  trouble reports "attack failed" instead, and he deals with that as before.
- **The guns:** the strongest enemy group on his strength map that someone has actually seen, in the last 90 s,
  within 300 m (`helpFireRange`) of the place. Not if his own men are within 110 m of it (the usual rule), or
  the guns have no rounds. This call ignores the two-minute gap between fire missions.
- **A company:** none if another company of his is already holding the same place (or is within 200 m, for a
  company holding no named place). Otherwise the fittest free company nearest by march: the reserve first, then
  one holding a quiet place. It must be fresh enough to be sent anywhere (55% of its men, and ready). It gets a
  hold order on the place, and its captain makes his own defence plan there.
- One answer per call. The pressed company calls again every 3 minutes while it is still in trouble
  (`defence.helpInterval`), and each call is weighed afresh.

The log shows it: "Maj. Kessler: 1st Company is hard pressed holding the village: sends 3rd Company to hold it
with them. Artillery on the enemy in front of it." or "... Nobody to send."

If the enemy is also close to his HQ, the HQ comes first: that look he only sends for the HQ guard.

## How to tune it
`data/rules.json` → `battalion`:

| Number | Default | What it does |
|---|---|---|
| `helpFresh` | 240 s | a call for help older than this is not acted on. 0 turns the whole thing off |
| `helpFireRange` | 300 m | how far from the pressed company's place he looks for a target for the guns |

How readily a company calls for help is `defence.helpInterval` and the "pressed" numbers in
[Company defence](company-defence.md).

## How to test it
`dotnet test sim/GroundWar.Sim.Tests --filter HardPressedTests`:
- battalion sends its reserve to hold the village with the company that called, only once the report has
  arrived, and sends nobody else for the same report;
- with every other company committed he sends nobody and says so;
- a call that is too old is not acted on.

In a battle: `--scenario scenarios/battalion.json --seed 6 --log` and look for "is hard pressed holding".

## Results
The small battalion battle (three companies a side), seeds 1 to 6, 3 December 2026:

- Calls for help reached a battalion commander in every battle, 2 to 6 times.
- In seed 6 Red's reserve was sent to the village while 1st Company still held it. In the others the reserve was
  already counterattacking or the HQ was under threat, so the answer was the guns only (five times) or "nobody to
  send".
- Winners: Blue 3, Red 3. Before this change the same battle ran at 5 or 6 Blue wins in 12, so no shift that
  six battles can show.

In the 1,000-a-side battle (four hours, seeds 1 to 3, 3 December 2026, table in
[The rail battalion battle](rail-battalion.md)): a battalion commander heard "hard pressed" in two of the three battles, twice in each. What he
did about it each time was not pulled out of the logs.

## Not done yet
- He never tells a hard-pressed company to **pull back**. A company that can't be helped holds until it breaks.
- The helping company makes its own defence plan on the same ground; the two captains don't share out the posts.
- The player gets the same report in his messages but has to act on it himself; this is the AI battalion
  commander's answer (the enemy's, or your second in command's).
