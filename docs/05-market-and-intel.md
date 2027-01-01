# 05 — Market, Emails & Hacking

> **Current rules:** [12 — The Whole Game on a Few Pages](12-game-summary.md) is checked against the code and wins if this page says something different.

## 1. The Stock Market

### The 5 Absurd Stocks
Each match uses **5 memorable, comedic tickers** so players can easily yell them over proximity chat without squinting at a spreadsheet:
- **BeanCorp (`BEAN`)** — Industrial coffee & questionable legumes
- **AsbestosOS (`ASBS`)** — Retro enterprise operating systems
- **ClownCoin (`HONK`)** — Highly volatile circus cryptocurrency
- **SynthMeat (`MEAT`)** — Lab-grown mystery protein
- **NapalmToys (`BOOM`)** — Slightly hazardous children's entertainment

### Tip-Driven Price Movement
- Every **60–80 seconds** during a workday, a scheduled market event is set up. Prices jump or crash by **12% to 50%**, so even a true tip can be too small to win a bet.
- **Real Insider Tips** arrive in the firm's email system **50–65 seconds beforehand**, warning which stock is about to spike or tank.
- **Fake Emails** planted by a Saboteur or Double Agent lie—steering the rival firm to buy a stock right before it crashes (or sell right before a surge).

### Calls & Puts (`Bets.exe`)
Bets made with **borrowed money**. Nothing is paid until they close, so a firm can lose money it doesn't have.
- **Call:** the price will go up. **Put:** it will go down.
- Result = stake × 5 × the price move, minus the stake. It has to move more than **20%** the right way to make money. The most you can lose is the stake.
- Closes after **90 seconds**, at the end of the day, or earlier with **Cash out** if it's worth anything.
- **Only the Boss** can place them: up to **\$25k** each, two at a time, **\$40k** in total. It's the only trading the Boss's computer does. The most a bet can win is 1.5 times the stake.
- The bank stops lending when losing everything would leave the firm more than **\$30k** in debt. In debt, a firm can't buy shares or shop items.
- Results of \$10k or more are announced to both firms. Bets show on the Performance Board and count towards Trades of the Day.
- Code: `MarketManager.Options.cs`.

### Who Trades What
- **Analysts (Active Day-Trading):** Execute regular Buy/Sell orders at their desks (up to `\$5k` per trade) so they stay busy on their terminals.
- **The Boss (Big Capital Calls):** Stays mobile on the floor watching employees, slapping slackers, and managing sabotage—only stepping to the Boss's office terminal when an Analyst convinces them to authorize a **Mega-Investment (`\$25k+`)**.

---

## 2. The Email & Fake-Email System

> **Fair play rule:** Each firm's inbox is private. The host keeps secret facts (which emails are forged, who holds the kit, who is a spy) and only sends players what they are allowed to see.

### Two Types of Emails in the Inbox
1. **Insider Market Tips:** External tips predicting upcoming stock swings (can be **Real** or **Forged**).
2. **Internal Daily Digest (HR Newsletter):** Arrives every morning recapping yesterday's drama (*"Dave was demoted to Intern, breaker was cut twice, 1 suspicious trade receipt printed"*), fueling office gossip and social deduction.

### Two-Step Forgery Detection (Human + IT)
- **Layer 1 — Human Check:** Forged emails contain subtle tells (typo domains like `@beanc0rp.biz`, odd sender names, weird timestamps, or slightly off phrasing). Any Analyst who spots something fishy can click **"Flag for IT."**
- **Layer 2 — IT Verification:** Only the **IT / Hacker** can run a deep **Header Scan** on flagged emails to confirm with 100% certainty whether an email is **Legit** or **Forged**.

---

## 3. IT Hacking & Auditing Minigame
- From the **Server & Mail Room**, IT can choose to defend their own network *or* hack into the rival firm to:
  1. **Read Rival Inbox:** Peek at their insider tips and internal Daily Digest.
  2. **Audit Books:** Scan for **Cooked Books** (fake trades printed by rival Analysts/Double Agents) and leak them to trigger a **Market Scandal** that crashes the rival's stock.
- **Active Minigame + Alert Risk:** Hacking uses a quick interactive terminal puzzle alongside a **timed progress bar**. Making a mistake—or staying connected too long—triggers an **Intrusion Alert** on the rival IT player's screen, allowing them to trace and kick the hacker out.
- **Where it works:** Hacks start at the Server Room terminal and are run by the host, so they can't be faked. Walking away ends the hack and closes the rival inbox. An audit needs a successful breach first.
