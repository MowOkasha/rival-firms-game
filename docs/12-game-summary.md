# 12 — The Whole Game on a Few Pages

What the game does **today** (version 0.18.0), checked against the code. The last part, [Gaps to talk about](#gaps-to-talk-about), is opinion.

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
3. Hacking is safe but only shows you things. **Breaking in** is hard, and there is **\$15,000** in their safe.
4. Because names don't show teams, people have to **ask who you are**.
5. Crimes leave **clues**, and the meeting **votes** on who to fire.
6. Fire the wrong person and the mole is still there, with one less honest colleague.

## How a match runs

| Part | Length | What happens |
| :--- | :--- | :--- |
| **Workday** | 5 minutes | A **silly event** is announced, then trade, spy, sabotage, catch people |
| **Meeting** | About 2 to 3 minutes | Everybody walks in, staff pick a chair, and **the Boss starts it**. Slides run by the Boss, a vote on the **Double Agent**, a vote for tomorrow's **Saboteur**, payday |
| Repeat | 4 days | Day 4 goes straight to the results |

**Before you start,** a screen shows who you are, what you can do, and your own character with your name over it. A Double Agent's secret is on it too, so mind who is looking. It stays up for 8 seconds or until you press a key, and comes back on any morning your job has changed.

**Everyone starts each day at their own place:** the Boss in their office, IT in the server room, Analysts by the computers, Interns in the breakroom.

**What changes every day:** the event, where loose tools are hidden, everyone's 3 tasks, who the Saboteur is, and which emails arrive. Shelves are restocked each morning.

---

## Today in the office
Every day has one event. It's announced on a big card in the morning. The game shuffles all 13 and goes through them before starting over, also across matches.

| Event | What happens |
| :--- | :--- |
| **Bonk Day** | No work at all. Two teams fight in the lobby. See below. |
| **Slap Day** | Everybody can slap, and slaps send people flying |
| **Dodgeball Day** | 18 extra wrenches on the floor |
| **Dance or Drop** | When the alarm goes you have 6 seconds to dance. Anyone who doesn't hits the floor. |
| **Hot Desk Day** | Now and then, every chair throws out whoever is in it |
| **Everyone Is Dave** | Same clothes, same face, same name. Nobody knows who anybody is. |
| **Tiny Boss Day** | Bosses are half size. Slaps hit twice as hard. |
| **Big Head Day** | Exactly that |
| **Wet Floor Day** | You slide everywhere |
| **Coffee Leak** | Everybody is 60% faster |
| **Market Madness** | Prices swing more than twice as hard, and emails come faster |
| **Free Stuff Day** | The vending machines are free and have four times the stock |
| **Open Day** | Every door is open all day, and nobody can be thrown out |

### Bonk Day
1. Both firms line up on their own side of the lobby, in **blue** and **red** shirts. The office doors stay shut.
2. Everybody has a mallet and nothing else. No tools, no throwing, no slaps. You get your own things back afterwards.
3. One hit and you're out. **Bonk everybody on the other team** to win the round. After 60 seconds, the firm with more people standing wins it.
4. The first firm to win **two rounds** gets **\$10,000**. Each bonk pays you \$250.
5. Then the day is over and everybody walks to the meeting.

It only comes up when both firms have somebody in them.

---

## Who's who
Each firm has 3 to 6 people. Bots can fill empty seats.

| Job | How many | Only they can | Can't |
| :--- | :--- | :--- | :--- |
| **Boss** | 1 | Place **calls and puts**, buy from the **tool closet** and the shop, hand tools over, slap, hire Interns, give a fired colleague their job back, run the slides, buy out the rivals | **Buy or sell shares**, be fired by vote, or be the Double Agent |
| **IT Hacker** | 1, or **2** in a firm of five or more | **Hack** the rivals and restart computers with a virus. Types fewer arrows to fix the power. | Place calls and puts |
| **Analyst** | 1 to 3 | Nothing is locked to them, but they have the time to trade the candles, read the emails and bring the Boss tips | Place calls and puts |
| **Intern** | Anyone who was fired | Check IDs for free, and more often | Trade, or be Saboteur |

**Helping IT:** the Boss can also scan emails and defend against hacks. Only IT can attack or clear a virus. If a firm has nobody in IT, its Boss can do all of it.

| Extra role | Who | How |
| :--- | :--- | :--- |
| **Saboteur** | One per firm, each day | Voted for in the meeting, and only there. Free, but the tools cost money. |
| **Double Agent** | One non-Boss per firm. Certain with 7 or more players, a 50% chance with 6 or fewer. | Picked in secret at the start. Has a burner phone and a **secret mission** each day, and wins if the **other** firm wins. |

An Intern gets their job back by putting out a fire, fixing the power, freeing a knocked-out colleague, catching or tasing an intruder, saving the firm's stolen money, or the Boss's mercy: the Boss walks up to them and presses **E**. Or they change firms.

### Changing firms
1. **Get in.** The rivals' receptionist gives Interns a free visitor pass for 90 seconds: *"I'm here for a job interview."*
2. **Ask.** Walk up to the rival Boss and press **E**. The Boss gets a card: **Y** hires, **U** refuses. No answer within 20 seconds counts as no.
3. **Hired.** You're an Analyst at the new firm, and really work for them.
4. **Go back to your old Boss,** if you like, and offer to be their Double Agent. They say yes or no too. Your old receptionist lets you in (*"I left my jacket here"*).
5. **Deal.** You get a burner phone, and you win with your **old** firm again, unless the new one catches you.

You can ask again after 25 seconds. A Boss can also make the offer themselves, face to face in the lobby or café. Bot Interns and bot Bosses do all of this as well.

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

### What's in it for the mole
- **Never caught:** you stand with the firm you secretly worked for. If they win, **you win**, even though the firm you sat in loses.
- **Caught:** if you end the match as an Intern, you stay with the firm that caught you and share its result.
- On the results stage everybody's name is **blue**. A mole who got away with it is in **red**.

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

**A hack pays nothing by itself.** It only shows you things. The money is in their [safe](#breaking-in).

---

## Breaking in

### The safe
Each firm has one, in its **Archive**, with **\$15,000** in it. Anyone from the other firm can rob it, once a day.
1. **Crack it.** Press **E** and [type the arrows](#typing-arrows): 4 rows of 5.
2. **You're holding the bag.** It can't go in your pocket, and you walk 15% slower. An alarm rings, unless their power is out.
3. **They can see the bag on their map,** wherever it goes.
4. **Carry it into your own office.** Your firm gets **\$15,000**, theirs loses it, you get **\$1,500** of your own, and your whole firm sees their money for **2 minutes**.

If the thief drops it, anybody can pick it up. When the owners do, it's safe again and the finder gets \$500. If the day ends first, the money goes back. On Open Day the safe is bolted shut.

| | Hacking | Robbing the safe |
| :--- | :--- | :--- |
| Money for your firm | Nothing | **+\$15,000**, and -\$15,000 for them |
| For you | Nothing | **\$1,500** |
| You see their money for | 60 seconds | 120 seconds |
| If it goes wrong | \$5,000 fine | You may lie in their office until a friend comes |

### Ways in

| Way | How | Time | The catch |
| :--- | :--- | :--- | :--- |
| **Ceiling and zip line** | Get to the empty floor upstairs, hold **E** at the hatch to lift out the panels, then **zip down** into Storage | 5 seconds, then 1 | A long walk. The cable stays there for everybody to see. |
| **Fire escape window** | Out of the end of the back corridor, hold **E** to force the window into Files | 4 seconds | It screeches, and sets off the back door alarm if they bought one |
| **Front door** | Bribe the receptionist (\$2,000 for 60 seconds), a stolen suit or a fake badge | | People see your face |
| **Back door** | Wire cutters, or a mole who unlocks it | | You need the tool, or the mole |

**Getting upstairs:** hold **E** at the **elevators** in the lobby, where everybody can see you, or walk up the **fire escape** behind the back corridor.

**Getting out:** anybody can leave by the front door, climb out of the window, or climb back up the cable. Staff can pull the cable down, which shuts the ceiling again. Hatches are shut every morning.

### The taser
The Boss buys it from the tool closet for **\$1,500** and can hand it to anyone. Left click, up to 8 metres, then it recharges for 12 seconds. **It only works inside your own office.**
- **An intruder** drops what they hold, loses any disguise, and is **out of the game until a friend wakes them up** with **E**. Their friends see them on the map, and have to get into your office to do it.
- **If nobody at their firm is left standing,** they get up after 30 seconds. Everybody gets up at the closing bell.
- **A colleague, or a rival with a paid pass,** is only down for 5 seconds, and you pay them \$250.

### Typing arrows
Fixing the power and cracking a safe both show a row of arrows. Type them in order with the **arrow keys** or **WASD**. The faster you type, the sooner you're done.
- **Wrong key:** start that row again.
- **Too slow:** you get a new row.
- **E** or **Esc** stops. Walking is off while you type.

---

## Tools

**The tool closet** in the Boss's office. The Boss buys with **company money** and hands it over with **E**. Sabotage tools only go to the **Saboteur**; anything harmless can go to anyone, and colleagues can hand those to each other too. One of each per day.

| Tool | Cost | What it does |
| :--- | :--- | :--- |
| Spy camera | \$1,500 | Photograph a crime, then show it in the meeting. A rival's costs their firm **\$7,500**. Press **R** while holding it to look through your firm's photos. |
| Fake email stick | \$1,500 | Plugged into a rival computer, sends them a fake tip |
| Coffee spiker | \$500 | The next coffee makes somebody slow and dizzy |
| Wire cutters | \$2,000 | Cut the power, pick the back door, jam the printer |
| Bonk mallet | \$2,500 | Knocks a rival out for 60 seconds. You get their suit, name and key card. Then [hide them](#hiding-a-body). |
| Night vision goggles | \$1,200 | See in an office without power. Left click or **N** puts them on your face, which leaves your hands free. In a lit room, or with a flashlight on, all you see is bright green. |
| Taser | \$1,500 | Puts an intruder down until a friend comes. [Only in your own office](#the-taser). |
| Flashlight | \$200 | Lights up the dark, but then **bots can see you** |
| Lighter | \$300 | See below |

**The vending machines** in the lobby. Anyone, with **their own pay**, two of each per day.

| Item | Cost | | Item | Cost |
| :--- | :--- | :--- | :--- | :--- |
| Cigarettes | \$250 | | Coffee spiker | \$1,000 |
| Lighter | \$300 | | Fake badge (looks like a rival for 20 seconds) | \$1,500 |
| Wrench | \$500 | | Wire cutters | \$2,000 |

**Lying around, in new places every day:** a lighter, cigarettes, a flashlight and one random tool in each office, and two things in the lobby. Wrenches also lie in the back rooms, and each breakroom has a fire extinguisher.

**Lighters and cigarettes.** Keep one in your hand and one in your pocket, then press **R** to smoke: you're 12% faster for 20 seconds. So a lighter proves nothing. Left click turns the flame on and off. In your hand or your pocket, it also lights **bins**, the kitchen and the printer. A lit lighter can be seen in the dark.

**Bins.** There are nine in each office and three in the lobby, always in the corner of a room. Throw something away in one and it's gone for good, which is handy for evidence.

**The fire extinguisher.** Hold left click to spray, fire or no fire. It empties in 10 seconds and fills up again by itself in 20.
- It puts out anything burning in about a second.
- The cloud hangs in the air for 5 seconds, and **bots can't see through it**.
- A bot sprayed in the face is blind for 2 seconds.

**Coffee** takes a moment to drink. If somebody slaps the cup away first, you get nothing.

### Hiding a body
1. Stand next to anybody who is knocked out and press **V** to drag them. You walk at about half speed, and **V** again lets go.
2. Drag them to a **supply cupboard** and press **E**. Each side has four, in Accounts, Files, the back room and the corridor, and there's one in the power room. One person fits in each.
3. They sleep **30 seconds longer**, and nobody can wake them without opening the cupboard.
4. Anyone can hold **E** to look inside. A colleague who finds them wakes them up, which blows your disguise and costs your firm the usual fine.

They fall out on their own when they wake up, or when the day ends. Being seen dragging somebody is a clue, and a photo of it counts as a crime.

**The company shop** is a counter in each meeting room, next to the podium, with a **SHOP** sign hanging over it. Look at something on it and press **E**. It's open all day, only the Boss can buy, and everything lasts all match. Bought things say **INSTALLED**.

| On the counter | Cost | What it does |
| :--- | :--- | :--- |
| Firewall | \$4,000 | Rival hackers start further behind |
| Back door alarm | \$3,000 | Warns you when your back door opens |
| Espresso machine | \$2,000 | Breakroom coffee makes people 35% faster |

There's no staff panel. **Firing and choosing the Saboteur only happen by vote**, the day's numbers are on the slides, and photos go up with **P**.

---

## What sabotage costs you

| Problem | How it's fixed | If you ignore it |
| :--- | :--- | :--- |
| **No power** | [Type arrows](#typing-arrows): 3 rows of 6, or 2 rows of 4 for IT | No trading, no cameras, no defence against hacks |
| **Virus** | IT holds **E** for 8 seconds | One computer fewer |
| **Fire** | Spray it for a second, or hold **E** for 2 | After 30 seconds the **sprinklers** come on |

**Fire and water.** A fire smokes, rings an alarm and turns a red light on, so everyone nearby knows where it is. The firm sees a countdown. If nobody puts it out:
- The sprinklers run for 9 seconds and put out every fire in that office.
- Everybody at a computer is thrown off it, and the floor is slippery.
- The firm pays **\$6,000** for new computers.

A fire in the lobby sets off the lobby's sprinklers, and costs nobody anything.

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

**Starting the meeting.** When the bell rings, computers close and everybody has **90 seconds** to get to their meeting room.
- **Your own doors let you in,** also the back door from the corridor. They stay locked for the rivals.
- **Staff** pick any free chair and press **E** to sit. All the hand signs work while sitting (**T**). Walking stands you up.
- **The Boss** goes to the podium and presses **Space**. The screen says how many people are sitting, but the Boss can start without the rest.
- **Nobody else can start it.** If the Boss never does, that firm's meeting is cancelled: no votes and no Saboteur for tomorrow.
- Each firm starts its own. The next day begins when both are done.

**Showing a photo.** In the meeting, press **P** to put your photo on the TV for 7 seconds. Everybody at the table sees the real picture. You can show your own photos, and the Boss can also show any that were handed over. Up to six per meeting, before the vote for tomorrow's Saboteur.
- **A rival's crime:** their firm pays **\$7,500**.
- **A colleague's crime:** no fine, but it becomes evidence in the mole vote.
- **Somebody doing nothing:** you wasted everyone's time.

**Overthrowing the Boss.** In the meeting, staff press **O**. When more than half of them have, whoever earned the most takes the chair, and the old Boss gets their job. This also works while you wait for a Boss who never turns up. A new Boss gets at least 40 seconds to reach the podium.

**Ways into the rival office** are listed under [Breaking in](#breaking-in). Front and back doors close behind you.

---

## The map
The two offices mirror each other, with the lobby between them. Each is a small maze: short hallways, no two openings in line, and most rooms have two ways in.

| Room | What's there |
| :--- | :--- |
| **Lobby** (shared) | **Elevators** to the empty floor, the café **Liquid Assets**, two receptionists, five regulars, two vending machines |
| **Entry hall** | A wall behind each front door, so nobody sees in |
| **Trading floor** | **2 computers**, screens to crouch behind, trade board, ticker |
| **Research** | **1 computer**, bookshelves |
| **Accounts** | **1 computer**, filing cabinets, a **supply cupboard** |
| **Archive** | Tall shelves you have to snake round, and the **safe** |
| **Storage** | More shelves, under the **ceiling hatch** |
| **Lounge** and **Files** | The long way round, from the back room to the printer. A **supply cupboard**, and in Files the **fire escape window**. |
| **Boss's office** | At the far end. Boss's computer, **tool closet**, security cameras, blinds |
| **Printer room** | The printer, for faking receipts |
| **Breakroom** | Coffee, fire extinguisher |
| **Server room** | IT's computer |
| **Back room** | The back door, and a **supply cupboard** |
| **Meeting room** | Table, TV, the **company shop**, and a podium with **its own small screen** |
| **Maintenance corridor** (shared) | Joins the two back doors. Two **supply cupboards**, and a **fire escape** at each end. |
| **Empty floor** (shared) | Upstairs, over everything. Building rubbish, and a **hatch** above each office. |
| **Power room** (shared) | Off the corridor. **Both firms' breakers**, facing each other, and a **supply cupboard**. |

The two offices don't look alike. **JK Morgan** is a tired old bank: maroon carpet, stained ceiling tiles, and paper on everything. **Coldman Snacks** is a loft: wooden boards, open ducts, plants and a ping pong table. So one look tells you whose office you're in.

### The power room
- Each firm uses its own back door to get here, so you can cut the rivals' power **without going into their office**.
- To get it back, they have to come here too. Bots take about 10 to 20 seconds.
- **In an office without power, bots can't see anybody**, however close, unless they carry a light. Their security cameras are dead as well. The corridor and the power room stay lit.

### People in the lobby
Tap **E** for their offer, or hold it for the wheel: small talk, or whether any rivals are in the lobby right now. Only you hear the answer. Everyone but the barista has one offer a day.

| Who | What you get | Cost (your own pay) |
| :--- | :--- | :--- |
| **Barista Greg** | A coffee | Free |
| **Karen from HR** | The clues against one of your colleagues | \$300 |
| **Brenda** | Roughly what the rivals are worth, to the nearest \$20,000 | \$400 |
| **Finance Bro Kyle** | The next price move. Right about 70% of the time. | Free |
| **Intern Timmy** | A lighter, cigarettes or a wrench | Free |
| **Your own receptionist** | Whether a rival paid to get in recently, but not who | Free |
| **The other receptionist** | A visitor pass. Free for Interns and for people who used to work there. | \$2,000 of company money |

## On your screen
- **Bottom left: you.** A live close-up with your name and job. You smile when you earn money or something works, look sad when you lose money, get knocked out, or your office is on fire, dark or being hacked, and otherwise look around. Interns look sad most of the time. Only you see it.
- **Bottom middle:** what's in your hand and your pocket.
- **Bottom right: the map.** The green arrow is you. Gold labels are your **Boss's office**, **meeting room** and **front door**, and they stay on the edge of the map when they're far away. The rivals' rooms are labelled in red. A fire in your office blinks. Other people are never on it, except a friend who got tased. Your stolen money is on it too.

## Who hits whom
- **Bots never hit their own colleagues.** They don't slap them, bonk them or throw at them, and things they throw fly past a colleague in the way.
- On Slap Day and Dodgeball Day, bots head for the lobby to look for rivals.
- **Real players can hit anybody**, their own side too.

## Controls

| Key | Does |
| :--- | :--- |
| **E** | Use things and people. **Hold** it for repairs, or for the **wheel** when there's more than one thing to do: move the mouse, let go. |
| **Left click** | Use what you hold: swing, zap, spray, light, take a photo |
| **Arrow keys** or **WASD** | Type the arrows at a breaker or a safe |
| **F** | Slap (Boss) |
| **N** | Night vision goggles on or off |
| **Right click** | Throw what you hold |
| **R**, **Q**, **G** | Drink, smoke or see photos; swap with your pocket; drop |
| **Space**, **X** | Start the meeting, next slide, back (Boss at the podium) |
| **Number keys** | Vote |
| **Enter** | Talk. People within 15 metres read it over your head, rivals too. |
| **V** | Drag somebody who is knocked out, or let go |
| **P** | Show a photo on the TV (in the meeting) |
| **O** | Call for a new Boss (in the meeting) |
| **T**, **middle mouse** | Hand signs, pointing |
| **B**, **Tab** | Burner phone, controls list |
| **Y**, **U** | Yes or no, when somebody asks you for a job or a deal (Boss) |

**Field of view:** in Settings, from 60° to 100°. It starts at 70°.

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
| Days felt the same | 13 events |
| Clothes gave you away | Everybody dresses alike |
| No way to talk online | Typed speech bubbles |
| The intro video showed old rules | Filmed again for 0.10.1 |
| Only the Boss could use photos | Anybody can show theirs on the TV, and everyone sees the picture |
| A knocked-out rival just lay there | Drag them away and hide them |
| One big open office | A maze of rooms, with the computers spread out |
| Cutting the power meant breaking in | One shared power room behind both offices |
| Nobody told you your job | A "You are..." screen before you start |
| Small text on sharp screens | The bar, the phone, the controls page and the prompts grow with the screen |
| Fires were easy to miss | Smoke, an alarm, a countdown and sprinklers |
| One key did too many things | A wheel when there's a choice |
| A mole couldn't see that they won | Red names on the results stage, and a line that says so |
| Interns had to wait for an offer | They can walk up and ask |
| Nobody found the shop | A counter with a big sign, and it's on the map |
| Easy to get lost in the maze | A map in the corner of the screen |
| Moles started with the burner phone in their hand | It's in their pocket |
| The Boss could fire people without the vote | Only the vote fires people |
| Bots hit their own colleagues | They only hit rivals |
| Messages only showed at a computer | One line above the item bar, wherever you are |
| Breaking in paid no better than hacking | \$15,000 in a safe, which you have to carry home |
| Fixing the power was just holding a key | A row of arrows to type |

**Still open**
1. **The intro video** still shows the old, smaller office, the old look and the old Bonk Day.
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
- Is \$15,000 too much for a safe? Two good raids are worth more than most days of trading.
- Is lying tased boring, or do friends come quickly?
- Does anyone use the ceiling, or only the window?
- Is Bonk Day long enough, and is \$10,000 too much for it?
- Do people use smoke to get away?
- Which events made people laugh, and which only got in the way?
- Can people follow everything on their first day?
