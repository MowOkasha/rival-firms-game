# 02 — Core Gameplay Loop

> **Current rules:** [12 — The Whole Game on a Few Pages](12-game-summary.md) is checked against the code and wins if this page says something different.

## High-Level Premise
Two rival firms — **JK Morgan** (Firm A) vs. **Coldman Snacks** (Firm B) — operate out of opposing offices across a shared neutral space (lobby/hallway/café). Both firms trade on the **same live market** while trying to sabotage each other from the outside (Hackers, Saboteurs) and the inside (Double Agents).

---

## Match Structure ("Fiscal Quarter")
A match is **4 Workdays** of 5 minutes each, separated by a **Daily Meeting** of about 2 to 3 minutes.

### Phase 1: The Workday (Real-Time, 5 mins)
- **Making Money:** Loyal employees gather real market intel, process trades, and keep office infrastructure running to raise their firm's stock price and cash reserves.
- **Management & Comedy:** Each firm's **Boss** patrols the floor, checks on employees, makes high-stakes buy/sell calls, and can comedically reprimand or slap slacking employees to boost productivity.
- **Information Warfare:**
  - **Hackers** breach rival computers to read emails and steal real market tips.
  - **Burglars** come through the ceiling or a window, rob the safe and run home with the money. Staff stop them with a taser.
  - **Saboteurs** physically infiltrate or hire chaos—planting **fake emails**, cutting electricity at the breaker, or starting office fires.
  - **Double Agents** appear as normal employees on Firm A's payroll while secretly working for Firm B, feeding bad info and stalling trades to make Firm A lose money.

### Phase 2: The Daily Meeting (about 2 to 3 min)
When the bell rings, everybody **walks** to their firm's meeting room. Staff choose a chair and press **E** to sit, and can use hand signs while sitting. **The meeting only starts when the Boss stands at the podium and presses Space.** Staff can't start it. If the Boss hasn't started it within 90 seconds, that firm has no meeting: no votes, and no Saboteur for the next day.

Then a slide deck plays on the big wall TV:

| Slide | What it shows |
| :--- | :--- |
| 1. Title | The firm, the day, and a terrible slogan |
| 2. Money | What the firm made or lost today, next to the rivals |
| 3. Trades of the day | The best trade ("Big Brain") and the worst ("No Brain"), by name |
| 4. Employee of the Day | A photo of the top reported trader |
| 5. Things we failed to stop | Power cuts, fires, hacks, unchecked fake emails, stolen suits, flying wrenches |
| 6. Mole vote | Who is the **Double Agent**? The winner becomes an Intern. Needs two votes and no tie. |
| 7. Saboteur vote | Who goes across the hall tomorrow? |
| 8. Results | Who was fired, **whether they were guilty**, and who the Saboteur is |

- **The Boss runs the slides** at the podium: **Space** for the next one, **X** to go back. They wait for the Boss, but the vote starts by itself after 75 seconds and can't be skipped. If the Boss walks off after starting, the slides turn by themselves.
- The next day starts as soon as both firms have seen their result or missed their meeting.
- **Voting:** press a number key, or 0 for nobody. The Boss's vote counts twice and settles ties. Being Saboteur is free. The Boss buys their tools from the closet.
- Each firm only ever receives its own slides, votes and result. A visitor from the other firm sees "Nothing to see here".
- There is **no staff panel**. Firing and the Saboteur are decided by vote, and the day's numbers are on the slides. Anybody can press **P** to show a photo on the TV. Upgrades are on the **shop** counter by the podium.
- **Payday:** Staff are paid when the day ends (see [06](06-economy-and-rules.md)).

---

## Win Conditions
A match ends in one of two ways:
1. **The Closing Bell (Timed):** After the final workday ends, the firm with the **higher Stock Value / Net Worth** wins.
2. **Hostile Takeover / Bankruptcy (Early Knockout):** If a firm's value crashes to \$0—or the rival firm earns enough cash to buy them out—the match ends immediately.

---

### After the Match
Everyone is moved to the **results stage** and can see themselves there.
- **Winners** stand on gold steps with confetti, smiling. **Losers** stand in the rain next to their packed boxes, looking sad.
- A **Double Agent stands with the firm they really worked for**, so they can win while their office loses.
- The view starts close on your own side with "YOU WIN!" or "YOU LOSE", then pulls back to show both.
- Keys **1 to 5** cheer, clap, dance, cry and facepalm. Every other hand sign and pointing still work, and bots join in.
- The panel shows both firms' final worth, the **"Who was the mole?"** reveal and the top earner.
- **New game** (host only) starts again straight away. **Exit** leaves. The host's Exit closes the office for everyone, so it asks twice when friends are in the game.
- After a tie, both sides stand there with no confetti and no rain.

---

## Key Differentiators (Our Twist)
- **Two-Way Corporate Warfare:** Both teams are simultaneously trying to earn money *and* sabotage each other—no one is stuck doing passive filler chores.
- **Information Warfare:** Misinformation (forged emails, stolen intel, leaked rumors) directly moves the shared stock market and tricks rival Bosses into bad investments.
- **The Boss's Dilemma:** Real power to slap, reprimand, and fire employees, balanced by financial/morale penalties for wrong accusations.

---

## Next Design Steps
1. **Roles & Abilities** — Define the exact roster, abilities, counterplay, and comedic interactions.
2. **Office Layout** — Design the two opposing offices + shared neutral zone + key sabotage points (breaker room, server rack, Boss's office, mail/IT hub).
