# 10 — Bots

> **Current rules:** [12 — The Whole Game on a Few Pages](12-game-summary.md) is checked against the code and wins if this page says something different.

Bots fill empty seats so a match can start with any number of people. They run on the host's computer, and there is **no AI service or language model**: it is ordinary game code doing arithmetic.

## For players
- The host sets **team size** (off, or 3 v 3 up to 6 v 6) and **skill** in the waiting room.
- Bots are labelled in the waiting room only. During the match, nothing tells you who is real.
- A bot is only Boss if that firm has no person in it.
- Somebody joining a running match **takes over a bot**: its job, pay, items and secrets.
- Bots talk in speech bubbles and can't hear voice chat, but they do react when you **point** at someone.

## How they decide
Twice a second each bot scores everything it could do and picks the highest. A new idea has to win by 10 points.

| Situation | Points |
| :--- | :--- |
| A rival is watching a crime | −50 (−20 in a stolen suit) |
| A teammate is watching something shady | −30 |
| It failed at this in the last 30 seconds | −25 |
| Far away | up to −15 |
| Somebody already bonked today | −60 |
| Work and coffee while carrying sabotage gear | −28 |
| Personality (Steady, Sneaky, Coward, Hothead, Lazy) | up to ±15 |

### Main actions
| Who | Action (points) |
| :--- | :--- |
| **Everyone** | Tase an intruder (94), get our stolen money back (92), rescue (85), fetch a tased friend (84), chase a thief (78), put out fires (80), run from danger (80), fix the power (75), throw at intruders (62), daily task (45), warn people (47), coffee (20), wander (14) |
| **Boss** | Hostile takeover (always), slap an intruder (90), mega-bet on a scanned tip (75), trade on a tip (60), hand out the camera (55), trade (35), text the mole (34). In meetings: upgrades and photos. They fire and pick the Saboteur by voting, like everybody else |
| **Analyst** | Trade on a tip (70), read email (50), trade (40), cook the books on a bad day (55) |
| **IT** | Kick out a hacker (95), fix the power (90), scan emails (65), hack (60), cameras (40), trade (30) |
| **Intern** | Fix power or fires (95), check IDs (55, or 85 if shady), patrol (40), answer poach offers |
| **Saboteur** | Run home with the money (140), escape when seen (95), rob the safe (74, or 62 for a sneaky Analyst), bonk someone alone (85), collect the kit (80), trade as the victim (80), cut power (75), frame the victim (74), plant an email (70), hunt (67), get in by bribe (65), fire (60), spike coffee (55) |
| **Double Agent** | Act normal when suspected (90), turn the kit on its own firm, text the rival Boss (60), unlock the back door (57), bad trade (55), blame somebody (38, or 65 when hot). One move a minute at most |

### Going to meetings
- Staff walk to a free chair and sit down. A bot Boss walks to the podium and starts once everybody is sitting, or after about 40 seconds.
- Bots never start a meeting for a missing Boss. They only join a call for a new Boss (**O**) after somebody else has made it.

### Breaking in
- Each bot likes either the **window** or the **ceiling**, drawn again every day. They walk there over the fire escape like anybody else, and use a door instead if one is open to them.
- They don't type arrows. A breaker takes them 10 seconds (4 for IT), a safe 12.
- At most two tries at the safe and two rescues each per day, and fewer volunteers when two friends are already down. Otherwise one taser could catch a whole firm.
- A bot Boss sometimes buys a **taser** and hands it to somebody they trust. Bots don't fire through a teammate.

### Hitting people
- Bots **never** slap, bonk or throw at their own colleagues, and what they throw flies past a colleague in the way.
- On Slap Day and Dodgeball Day, everyone but the Boss goes to the lobby to **look for a fight** with the rivals.

## What they know
Only what they have seen or heard, or what any player could look up.
- **Sight:** 15 m, in front of them, not through walls. 7 m in a power cut. Never through extinguisher smoke, and nobody in an unpowered office unless they carry a light.
- **Faces:** they remember the face they saw. A stolen suit gets the wrong person blamed, until they see two people with one name.
- **Suspicion:** 0 to 100 per colleague. It rises from what they witness and from accusations, and fades over time. Accusations from somebody they distrust count less.

## Skill
| | Easy | Normal | Hard |
| :--- | :--- | :--- | :--- |
| Reaction | 1.5 s | 0.8 s | 0.35 s |
| Memory | 20 s | 60 s | The whole day |
| Picks a worse idea | 30% | 12% | 3% |
| Times crimes with teammates | No | Sometimes | Yes |
| Spots a fake email | 25% | 60% | 90% |

Skill never changes the rules, and never shows a bot something hidden.

## Code map
`Assets/Scripts/Bots`: `BotManager` (seats), `BotConnection` (lets a bot hold a seat like a player), `BotNav` (where they can walk), `BotBody` (moving), `BotSenses` (seeing, memory, suspicion), `BotWitness` (reports deeds to whoever saw them), `BotBrain` with `.Work`, `.Crime` and `.Social`, `BotLines` (what they say).

`BotManager.Diary` keeps the last few hundred things bots said and did, for tuning.
