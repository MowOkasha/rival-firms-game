# 12 — The Whole Game on a Few Pages

What the game does **today** (version 0.12.0), checked against the code. The last part, [Gaps to talk about](#gaps-to-talk-about), is opinion.

---

## The point
Two trading firms share one office floor: **JK Morgan** and **Coldman Snacks**. Over **4 days**, each tries to become worth more than the other. You make money from **secrets**, and the best ones are in the other office. Somebody in yours may be working for them.

**You win by:**
1. Being worth more when day 4 ends.
2. **Buying out** a rival worth less than \$20,000. Only the Boss can, and only once the firm has found out what they're worth.
3. The rivals going **bankrupt**.

Both firms start at **\$100,000**: \$25,000 cash and \$75,000 in company value.

**You can't see the rivals' money.** The bar at the top shows yours and "???" for theirs.

## How the pieces feed each other

1. Each firm gets **different secrets** by email.
2. So the rivals always know something you don't. You can **hack** them or **walk in**.
3. Walking in takes a **Saboteur** with tools, a bribe or a mole.
4. Because names don't show teams, people have to **ask who you are**.
5. Crimes leave **clues**, and the meeting **votes** on who to fire.
6. Fire the wrong person and the mole is still there, with one less honest colleague.

## How a match runs

| Part | Length | What happens |
| :--- | :--- | :--- |
| **Workday** | 5 minutes | A **silly event** is announced, then trade, spy, sabotage, catch people |
| **Meeting** | About 1 to 2 minutes | Slides run by the Boss, a vote on the **Double Agent**, a vote for tomorrow's **Saboteur**, payday |
| Repeat | 4 days | Day 4 goes straight to the results |

**What changes every day:** the event, where loose tools are hidden, everyone's 3 tasks, who the Saboteur is, and which emails arrive. Shelves are restocked each morning.

---

## Today in the office
Every day has one event. It's announced on a big card in the morning. The game shuffles all 14 and goes through them before starting over, also across matches.

| Event | What happens |
| :--- | :--- |
| **Bonk Day** | Everybody gets a foam mallet. Bonk anyone, even your own Boss. They fly, lie down for 3 seconds and keep their suit. |
| **Slap Day** | Everybody can slap, and slaps send people flying |
| **Dodgeball Day** | 18 extra wrenches on the floor |
| **Dance or Drop** | When the alarm goes you have 6 seconds to dance. Anyone who doesn't hits the floor. |
| **Hot Desk Day** | Now and then, every chair throws out whoever is in it |
| **Everyone Is Dave** | Same clothes, same face, same name. Nobody knows who anybody is. |
| **Tiny Boss Day** | Bosses are half size. Slaps hit twice as hard. |
| **Big Head Day** | Exactly that |
| **Wet Floor Day** | You slide everywhere |
| **Coffee Leak** | Everybody is 60% faster |
| **The Electrician's Nephew** | The power goes in **both** offices about once a minute |
| **Market Madness** | Prices swing more than twice as hard, and emails come faster |
| **Free Stuff Day** | The vending machines are free and have four times the stock |
| **Open Day** | Every door is open all day, and nobody can be thrown out |

---

## Who's who
Each firm has 3 to 6 people. Bots can fill empty seats.

| Job | How many | Only they can | Can't |
| :--- | :--- | :--- | :--- |
| **Boss** | 1 | Place **calls and puts**, buy from the **tool closet** and the shop, hand tools over, slap, hire and fire, run the slides, buy out the rivals | **Buy or sell shares**, be fired by vote, or be the Double Agent |
| **IT Hacker** | 1, or **2** in a firm of five or more | **Hack** the rivals and restart computers with a virus. Fixes the power in 4 seconds instead of 10. | Place calls and puts |
| **Analyst** | 1 to 3 | Nothing is locked to them, but they have the time to trade the candles, read the emails and bring the Boss tips | Place calls and puts |
| **Intern** | Anyone who was fired | Check IDs for free, and more often | Trade, or be Saboteur |

**Helping IT:** the Boss can also scan emails and defend against hacks. Only IT can attack or clear a virus. If a firm has nobody in IT, its Boss can do all of it.

| Extra role | Who | How |
| :--- | :--- | :--- |
| **Saboteur** | One per firm, each day | Voted for in the meeting, or picked by the Boss. Free, but the tools cost money. |
| **Double Agent** | One non-Boss per firm. Certain with 7 or more players, a 50% chance with 6 or fewer. | Picked in secret at the start. Has a burner phone and a **secret mission** each day, and wins if the **other** firm wins. |

An Intern gets their job back by putting out a fire, fixing the power, freeing a knocked-out colleague, catching an intruder, or the Boss's mercy. The rival Boss can also hire them.

---

## The Double Agent's missions
One secret order a day, shown in red on their task list:
- unlock the back door from inside
- burn something in their own office
- open a fake link
- lose \$400 on a trade
- get an **honest** colleague voted out
- text their real Boss

It pays **\$1,500**, and their real firm sees this firm's money for 60 seconds.

---

## Emails

| Kind | Who gets it | What it is | The catch |
| :--- | :--- | :--- | :--- |
| **Insider tip** | One firm | A stock will jump or crash in about a minute | A Saboteur may have planted it |
| **Link** | One firm | Opens a report with a secret tip | Some are fake and give that computer a **virus** |
| **News** | Both firms | True, but everybody reads it at once | You only have about 20 seconds |

- **Spotting a fake:** look at the address. `bean-wire.com` is real. `bean-w1re.com` isn't.
- **Not sure?** Flag it. IT can scan it and always gets the right answer, but that takes time the tip may not have.
- **Bots leave fresh links alone** for 30 seconds if there's a person in the firm. The email says who opened it.
- **A virus** locks that computer until IT walks over and holds **E** for 8 seconds.

Prices move by 12% to 50%, over about 18 seconds, and usually twitch the **wrong way first**.

## Making money

**The candle chart.** Analysts and IT buy and sell shares, up to \$5,000 at a time. Prices swing up and down all day, so there's always a dip to buy and a top to sell, even without a tip.
- A dashed line shows what you paid.
- You keep **10% of your own profit** as personal pay.
- Buy near the bottom or sell near the top of the last 50 seconds and you get **\$100** extra.

**Calls and puts.** This is all the Boss's computer does. Bets with borrowed money: a **call** says up, a **put** says down.
- \$5,000, \$15,000 or \$25,000, two at a time and up to \$40,000 in total. They close after 90 seconds.
- You win 5 times the price move, minus the bet. It has to move more than 20% your way, and the most you can win is 1.5 times the bet.
- The wrong way, or no move, loses all of it, even if that means debt.

**Your own pay.** You start with \$1,000. You get \$1,000 a day, \$1,500 for Employee of the Day, \$250 per task, plus your trading cut. **Spend it at the vending machines in the lobby.**

---

## Finding out what the rivals are worth

| Way | How | Risk |
| :--- | :--- | :--- |
| **Send a spy** | Anyone standing in the rivals' office sees it live. After leaving, they only see how old the number is. Others have to be told. | Getting caught |
| **Hack them** | Win the IT duel. The **whole firm** sees it for 60 seconds, and the hacker reads their email for 30. | See below |

**The IT duel**
1. The moment you start, **every rival is warned**.
2. Their IT or Boss has to reach the server room and press **Defend**.
3. Both play the same game: click the code that matches. Right answers push the bar towards the other side. A wrong click costs a second.
4. **Attacker wins:** you see their money and email, and can look for fake trades.
5. **Defender wins:** the attackers pay **\$5,000**, are offline for 45 seconds, and the defenders see **their** money.
6. **Nobody defends:** the attacker just has to finish in time.

Cutting their power first means nobody can defend.

---

## Tools

**The tool closet** in the Boss's office. The Boss buys with **company money** and hands it over with **E**. Sabotage tools only go to the **Saboteur**; the camera can go to anyone. One of each per day.

| Tool | Cost | What it does |
| :--- | :--- | :--- |
| Spy camera | \$1,500 | Photograph a crime, then show it in the meeting. A rival's costs their firm **\$7,500**. |
| Fake email stick | \$1,500 | Plugged into a rival computer, sends them a fake tip |
| Coffee spiker | \$500 | The next coffee makes somebody slow and dizzy |
| Wire cutters | \$2,000 | Cut the power, pick the back door, jam the printer |
| Bonk mallet | \$2,500 | Knocks a rival out for 60 seconds. You get their suit, name and key card. Then [hide them](#hiding-a-body). |
| Lighter | \$300 | See below |

**The vending machines** in the lobby. Anyone, with **their own pay**, two of each per day.

| Item | Cost | | Item | Cost |
| :--- | :--- | :--- | :--- | :--- |
| Cigarettes | \$250 | | Coffee spiker | \$1,000 |
| Lighter | \$300 | | Fake badge (looks like a rival for 20 seconds) | \$1,500 |
| Wrench | \$500 | | Wire cutters | \$2,000 |

**Lying around, in new places every day:** a lighter, cigarettes and one random tool in each office, and two things in the lobby. Wrenches also lie in the back rooms, and each breakroom has a fire extinguisher.

**Lighters and cigarettes.** Keep one in your hand and one in your pocket, then press **R** to smoke: you're 12% faster for 20 seconds. So a lighter proves nothing. It also lights **bins**, the breakroom and the printer.

### Hiding a body
1. Stand next to anybody who is knocked out and press **V** to drag them. You walk at about half speed, and **V** again lets go.
2. Drag them to a **supply cupboard** and press **E**. Each side has four, in Accounts, Files, the back room and the corridor, and there's one in the power room. One person fits in each.
3. They sleep **30 seconds longer**, and nobody can wake them without opening the cupboard.
4. Anyone can hold **E** to look inside. A colleague who finds them wakes them up, which blows your disguise and costs your firm the usual fine.

They fall out on their own when they wake up, or when the meeting starts. Being seen dragging somebody is a clue, and a photo of it counts as a crime.

**The shop,** on the panel under the meeting room TV (Boss only, open all day, lasts all match): firewall \$4,000 (hackers start further behind), back door alarm \$3,000, premium espresso \$2,000.

---

## What sabotage costs you

| Problem | How it's fixed | If you ignore it |
| :--- | :--- | :--- |
| **No power** | Hold **E**: 10 seconds, or 4 for IT | No trading, no cameras, no defence against hacks |
| **Virus** | IT holds **E** for 8 seconds | One computer fewer |
| **Fire** | Extinguisher, hold **E** for 2 seconds | Every 25 seconds it burns another **desk computer** |
| **Burnt computer** | Anyone holds **E** for 6 seconds, **\$1,000** | One computer fewer |

**Fines:** loyal person fired \$3,000. Saboteur exposed \$6,000. Caught hacking \$5,000. Caught on camera \$7,500. Fake receipts exposed \$20,000.

---

## Catching people
- **You can't tell by looking.** Names are one colour and both firms wear the same clothes.
- **Anyone can ask for ID** with **E**, inside their own office.
  - Intruder: they're thrown out, and lose any disguise and the tool they're holding.
  - Rival with a paid visitor pass: they may stay, but now you know.
  - Your own colleague: you pay them **\$250**. Free for Interns.
- **Clues.** The game notes what really happened: who was near the breaker when the power went, whose phone buzzed, who opened a fake link, who lost money, who was alone at the printer. Every clue is true, and most are innocent.
- **The mole vote.** The clues are shown next to each name.
  - Somebody with **no clue can't be fired**. If nobody has one, there's no vote.
  - The winner becomes an Intern, and the slide then says whether they were guilty.
  - It takes at least two votes and no tie. The Boss counts twice.

**Showing a photo.** In the meeting, press **P** to put your photo on the TV for 7 seconds. Everybody at the table sees the real picture. You can show your own photos, and the Boss can also show any that were handed over. Up to six per meeting, before the vote for tomorrow's Saboteur.
- **A rival's crime:** their firm pays **\$7,500**.
- **A colleague's crime:** no fine, but it becomes evidence in the mole vote.
- **Somebody doing nothing:** you wasted everyone's time.

**Overthrowing the Boss.** In the meeting, staff press **O**. When more than half of them have, whoever earned the most takes the chair, and the old Boss gets their job. This also solves a Boss who wandered off.

**Ways into the rival office:** bribe the receptionist (\$2,000 for 60 seconds), wear a stolen suit, use a fake badge, pick the back door, or have a mole open it. **Front and back doors now close behind you.** Anybody can leave through the front.

---

## The map
The two offices mirror each other, with the lobby between them. Each is a small maze: short hallways, no two openings in line, and most rooms have two ways in.

| Room | What's there |
| :--- | :--- |
| **Lobby** (shared) | Café, two receptionists, five regulars, two vending machines |
| **Entry hall** | A wall behind each front door, so nobody sees in |
| **Trading floor** | **2 computers**, screens to crouch behind, trade board, ticker |
| **Research** | **1 computer**, bookshelves |
| **Accounts** | **1 computer**, filing cabinets, a **supply cupboard** |
| **Archive** and **Storage** | Tall shelves you have to snake round |
| **Lounge** and **Files** | The long way round, from the back room to the printer. A **supply cupboard**. |
| **Boss's office** | At the far end. Boss's computer, **tool closet**, security cameras, blinds |
| **Printer room** | The printer, for faking receipts |
| **Breakroom** | Coffee, fire extinguisher |
| **Server room** | IT's computer |
| **Back room** | The back door, and a **supply cupboard** |
| **Meeting room** | Table, TV, shop panel, and a podium with **its own small screen** |
| **Maintenance corridor** (shared) | Joins the two back doors. Two **supply cupboards**. |
| **Power room** (shared) | Off the corridor. **Both firms' breakers**, facing each other, and a **supply cupboard**. |

### The power room
- Each firm uses its own back door to get here, so you can cut the rivals' power **without going into their office**.
- To get it back, they have to come here too. Bots take about 10 to 20 seconds.
- **In an office without power, bots can't see anybody**, however close. Their security cameras are dead as well. The corridor and the power room stay lit.

### People in the lobby
Press **E**. Only you hear the answer. Everyone but the barista has one offer a day.

| Who | What you get | Cost (your own pay) |
| :--- | :--- | :--- |
| **Barista Greg** | A coffee | Free |
| **Karen from HR** | The clues against one of your colleagues | \$300 |
| **Brenda** | Roughly what the rivals are worth, to the nearest \$20,000 | \$400 |
| **Finance Bro Kyle** | The next price move. Right about 70% of the time. | Free |
| **Intern Timmy** | A lighter, cigarettes or a wrench | Free |
| **Your own receptionist** | Whether a rival paid to get in recently, but not who | Free |

## Controls

| Key | Does |
| :--- | :--- |
| **E** | Use things and people. **Hold** it for repairs. |
| **F** or left click | Slap (Boss), swing the mallet, take a photo |
| **Right click** | Throw what you hold |
| **R**, **Q**, **G** | Use, swap with your pocket, drop |
| **Space**, **X** | Next slide, back (Boss at the podium) |
| **Number keys** | Vote |
| **Enter** | Talk. People within 15 metres read it over your head, rivals too. |
| **V** | Drag somebody who is knocked out, or let go |
| **P** | Show a photo on the TV (in the meeting) |
| **O** | Call for a new Boss (in the meeting) |
| **T**, **middle mouse** | Hand signs, pointing |
| **B**, **Tab** | Burner phone, controls list |

## Daily tasks
Three small jobs a day, drawn from a shuffled deck for your role. One comes back only after the whole deck has been used, and the deck carries on into the next match. Only you can see yours. A Double Agent's mission is a fourth.

---

## Gaps to talk about

**Closed since 0.9.0**

| Gap | Now |
| :--- | :--- |
| The mole was weak | Daily secret missions that pay, and leak the firm's money |
| Votes were a guess | No evidence, no firing |
| IT did everything | A second IT in bigger firms, and the Boss can help |
| The Boss held every lever | Staff can overthrow them |
| Days felt the same | 14 events |
| Clothes gave you away | Everybody dresses alike |
| No way to talk online | Typed speech bubbles |
| The intro video showed old rules | Filmed again for 0.10.1 |
| Only the Boss could use photos | Anybody can show theirs on the TV, and everyone sees the picture |
| A knocked-out rival just lay there | Drag them away and hide them |
| One big open office | A maze of rooms, with the computers spread out |
| Cutting the power meant breaking in | One shared power room behind both offices |

**Still open**
1. **The intro video** still shows the old, smaller office.
2. **Real voice chat.** The code is there, but it needs your Unity account to switch it on ([Q-001](../OPEN_QUESTIONS.md)). Typing isn't the same as shouting.
3. **Balance.** The prices, fines and bets have only been tried by bots. One big bet can still swing a day.
4. **It's a lot to learn.** Emails, candles, hacks, tools, votes and events all start on day 1. *Idea: a short practice day, or hold back hacking and the closet until day 2.*
5. **Small games.** With 3 people per firm there's one Analyst, and a vote needs two people to agree.

### What to watch in your next playtest
- Do Analysts shout tips at the Boss, or quietly trade alone?
- Does anyone ever ask for ID, or does \$250 scare them off?
- Do people hack for the money view, or is the fine too much?
- Does the first wrong vote make the meeting funnier or angrier?
- Does anyone check the cupboards?
- Which events made people laugh, and which only got in the way?
- Can people follow everything on their first day?
