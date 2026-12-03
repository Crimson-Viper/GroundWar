# Company defence: the defender brain

## What it is
Until now a company on the defence only did two things: its squads held where they were put, and its commander asked
for mortar fire on attackers he could see. Nobody above the squads did anything as the fight went on. Now the
company commander **runs his defence**:

- **Two up, one back.** He keeps one rifle squad behind the others as his **reserve**.
- **He backs up a post that is pressed.** When one of his posts has more enemy close to it than it has men, the
  reserve moves up and goes to ground behind it. Once things have been quiet there for a while, it goes back.
- **He retakes a lost post.** When a squad's post is lost (enemy on it, and the squad has broken, fallen back or is
  nearly gone), he sends the reserve to counterattack it, but only if the reserve has enough men for the enemy he
  knows are there. If it retakes the post, it holds it from then on.
- **He doesn't throw good men after bad.** If most of the line has already gone, the reserve stays where it is, and
  that becomes the line.
- **He tells battalion.** A lost post he can't retake, a failed counterattack, or "hard pressed, no reserve left".

Everything he decides comes from what he knows: his squads' reports (pinned, losses, broken, and now "can't hold,
falling back") and the enemy his squads have reported. He never looks at the real battle.

## Why
The core AI review (November 2026) found that "the defender never acts". Real defences were not a line of squads
each fighting its own fight. A company commander kept something back, and the local counterattack, made at once
before the attackers could settle on the ground they had just taken, was the standard answer to losing a post. The
spec asks for squads that "help a neighbouring squad that is under pressure"; at company level that is the reserve.

The opposite mistake matters just as much. The first version of this sent the reserve forward too readily: to
squads that were pinned by fire from 200 m, and into posts that had been given up under fire. The reserve was shot
up on the way or cut off, and the defence did *worse* than a reserve that just sat behind the farm (the attacker won
36 of 100 instead of 21). The rules below are the ones that survived: the reserve only moves for enemy that are
close, it is never fed into a line that has already collapsed, and a careful commander only counterattacks with
clear odds.

## How it works
Code: `sim/GroundWar.Sim/AI/CompanyCommander.Defence.cs` (the commander's side), `Units/Company.cs`
(`CompanyDefence`: posts, reserve, what the reserve is doing; new fields on `SquadReport`), and the "can't hold,
falling back" report in `Combat/Battle.Comms.cs` (`WriteReports`). Numbers: `"defence"` in `data/rules.json`
(`DefenceRules` in `Data/Rules.cs`).

### When he is defending
- **A defence plan** (battalion told him to hold a place; `DefendPlan` in `CompanyCommander.cs`):
  - If his squads are **already round the place** (every squad within `inPlaceRange`, 80 m, of its edge), he keeps
    the posts they have (`DefendInPlace`). The scenario designer or the attack that took the place put them there,
    and pulling everyone into a fresh straight line under the enemy's eyes would be silly. A squad already well
    behind the rest (`reserveDepth`, 40 m, further back along his facing) is his reserve.
  - Otherwise he forms a line facing the enemy and, if he has `reserveMinSquads` (3) rifle squads, keeps one
    `reserveBehind` (60 m) behind its middle, at the spot nearby with the best cover and the least view of the enemy
    side (`ReserveSpot`). The reserve is the rifle squad with the fewest machine guns (the biggest if tied).
- **No plan, squads holding** (the scenario placed them, or an attack is done and the company is holding what it
  took): the same as "already in place" (`TakeUpDefence`).
- A rifle squad is one with five riflemen or more. A gun team or an attached MG section is never the reserve.
- Any new order or attack plan ends the defence.

### Each time he takes stock (every 5 to 13 s, by competence)
1. **The line has gone?** If more than half of the forward posts have squads that broke or are down to 40% or
   less, the reserve stays put (or is called back) and he says so. From then on he only reports.
2. **A post lost?** Enemy known within `lostRange` (40 m) of it, and its squad has said it broke (in the last
   3 minutes), said it fell back (in the last 2), or is down to `lostStrength` (40%) of its men. He counts the
   enemy within `enemyOnPostRange` (60 m) of the post. He counterattacks if the reserve, as last reported, isn't
   pinned or broken and has `counterattackRatio` (1.5) fit men for each of them, needing 15% more for each point
   his caution is above his aggression (15% less the other way, down to half). If not, he reports the post lost,
   once.
3. **A post pressed?** At least `pressedMin` (3) enemy, and at least `pressedRatio` (1) per fit man holding it,
   known within `pressedRange` (120 m); or any enemy that close while its squad says it is pinned. The reserve
   (if it is waiting) moves to cover `reinforceBehind` (30 m) behind that post, on the side away from the enemy.
   After `standDownTime` (90 s) with no enemy known near that post, it goes back to its own spot.
4. **No reserve left and posts going:** "hard pressed, no reserve left" to battalion, at most every
   `helpInterval` (180 s).

### The counterattack
The reserve gets an ordinary Attack order on the lost post, so the squad attacks it the way any squad attacks
(fire and movement, grenades, the assault; see [Squad drill](squad-drill.md)). If it reports the objective taken,
it is told to hold the post, and the post is its own from then on (he has no reserve left). If it reports the
attack failed, breaks, falls back, or hasn't got there in `counterattackTime` (240 s), the counterattack has failed:
what is left of the reserve holds where it is, and he tells battalion.

## How to tune it
All in `"defence"` in `data/rules.json`:

| Number | Default | Raise it to | Lower it to |
|---|---|---|---|
| `reserveMinSquads` | 3 | keep everyone in the line more often | keep a reserve even in small companies |
| `reserveBehind` | 60 m | keep the reserve safer but slower to arrive | keep it close behind the line |
| `pressedRange`, `pressedRatio`, `pressedMin` | 120 m, 1, 3 | send the reserve up earlier | keep it back until the enemy is right on a post |
| `standDownTime` | 90 s | leave the reserve up front longer | bring it back sooner |
| `lostRange`, `lostStrength` | 40 m, 0.4 | call posts lost sooner | only when the enemy is right on them |
| `counterattackRatio` | 1.5 | counterattack only with big odds | counterattack readily |
| `counterattackTime` | 240 s | give a counterattack longer | call it off sooner |

A commander's caution and aggression scale the counterattack odds (above); nothing else about his personality
changes this.

## How to test it
- `sim/GroundWar.Sim.Tests/CompanyDefenceTests.cs`: a squad placed behind the others is the reserve; a company with
  no squad to spare has none; a defence plan on new ground keeps two up and one back, with the reserve behind the
  line; told to hold where they already are, squads keep their posts; a pressed post is backed up from behind; a
  lost post is counterattacked when the reserve has the men, and only reported when it doesn't; when most of the
  line has gone the reserve stays put; a holding squad that falls back says so.
- **The company defence drill** (`scenarios/drill_defence.json`, last in the game's Tab list): the farmhouse attack,
  but Red's company has a fourth squad (Orchard Squad) behind the farm. Run
  `dotnet run -c Release --project sim/GroundWar.Runner -- --scenario scenarios/drill_defence.json --battles 100 --realism`,
  or one battle with `--seed N --log` and look for Capt. Brandt's lines.

## Results
**The company defence drill**, 100 battles, before (main: Orchard Squad just holds behind the farm) and after:

| Measure | Before | After |
|---|---|---|
| Blue (attacker) wins | 21 | 25 |
| Red wins | 78 | 74 |
| Men out of the fight who ran rather than were hit | 37% | 38% |
| Beaten side: men hit by the end | 31% | 32% |
| Winning side: men hit by the end | 18% | 20% |
| A squad breaks after losing | 30% | 30% |
| Squads shot down to half strength or less | 12% | 15% |
| Time under fire spent pinned down | 39% | 39% |
| Rounds fired per man hit (rifles and MGs) | 161 | 159 |
| Length of the fight, first shot to the end | 13.6 min | 13.1 min |
| Realism measures in range | 10 of 10 | 10 of 10 |

The attacker does a little better (25 against 21, within the spread you get from 100 battles). The reserve is now used: it backs up pressed posts and counterattacks, and when it counterattacks into a post the enemy holds, it sometimes loses. Before, it never fought until the enemy came to it behind the farm. How the fights are fought stays inside every target.

**The battalion battle**, seeds 1 to 12: Blue won 6 before and 5 after. Red's companies there are already in place
round the village and the farm, so they keep their posts; the 3rd Company (Red's battalion reserve, at the
churchyard) and Blue companies holding a place they have taken use the reserve, back-up and counterattack rules.

**The realism suite** (100 battles a scenario) is unchanged at 50 of 60 measures in range. None of its scenarios
has a company with a squad to spare (the farmhouse company has two rifle squads and a gun team).

## Not done yet
- He doesn't pull the whole company back to a second position; only the battalion commander moves companies.
- The reserve is one squad. He doesn't make a new one (by thinning the line) once it has been used.
- He doesn't use a quiet squad from another part of the line to help a pressed one.
- Battalion now answers "hard pressed, no reserve left" with the guns and, when it has one free, a company
  ([Battalion answers a company that is hard pressed](helping-a-pressed-company.md)). It never orders a withdrawal.
