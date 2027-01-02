# Open Questions & Decisions Log

Developer agents log any ambiguities, design questions, balance decisions, or technical trade-offs here for review by the project owner. **Never silently ignore a requirement—log questions here instead.**

## How to Add an Entry

```markdown
### [Q-###] Short Title
- **Status:** Open | Answered
- **Milestone / System:** e.g., Milestone 1 — Office Graybox
- **Blocking:** Yes | No (if No, state the temporary default used)
- **Question:** Clear statement of what needs a decision.
- **Context / Doc Reference:** Link to relevant `docs/*.md` or script.
- **Proposed Default:** What the agent recommends or temporarily implemented.
- **Owner Decision:** *(Leave blank for the user to fill in)*
```

---

## Open Questions

### [Q-001] Link Unity Cloud Organization & Enable Vivox Voice Credentials
- **Status:** Open
- **Milestone / System:** Milestone 1 — Vivox 3D Proximity Voice Chat
- **Blocking:** No (`VivoxProximityVoiceManager` catches unlinked Unity Cloud / Vivox initialization failures gracefully, sets `IsVoiceReady = false`, and lets gameplay continue without errors)
- **Question:** Which Unity Cloud Organization / Project should `unity/` be linked to, and has Vivox been enabled in the Unity Gaming Services (UGS) Dashboard for live 3D proximity voice testing?
- **Context / Doc Reference:** `unity/ProjectSettings/ProjectSettings.asset` (`cloudProjectId` and `organizationId` are currently empty), `unity/Assets/Scripts/Voice/VivoxProximityVoiceManager.cs`, `docs/07-tech-stack-and-mvp.md`.
- **Proposed Default:** Link the project via **Edit → Project Settings → Services** in the Unity Editor, enable **Authentication** and **Vivox** in the Unity Dashboard, and use the default UGS-backed automatic token flow (no embedded client secrets). Until linked, voice remains cleanly offline while all other Milestone 1 systems run normally.
- **Owner Decision:**

### [Q-002] Maintenance Corridor Backdoor Re-Locking Input
- **Status:** Open
- **Milestone / System:** Milestone 1 — World Interactables (`OfficeDoor`)
- **Blocking:** No (`OfficeDoor` supports unlocking/opening from the local `+Z` inside side when `isLocked` is true and exposes `[Server] SetLocked(bool)` for scripted/role locking)
- **Question:** Should any player standing on the inside of a Maintenance Corridor backdoor be able to *re-lock* it manually (e.g., via a secondary key like `F` or hold `E`), or should re-locking be restricted to specific roles (e.g., Boss / IT) or match events?
- **Context / Doc Reference:** `unity/Assets/Scripts/World/OfficeDoor.cs`, `docs/04-office-layout.md`.
- **Proposed Default:** Pressing `E` from the inside unlocks and opens a locked backdoor, and normal `E` toggles open/closed when unlocked; keep manual re-locking behind `[Server] SetLocked(bool)` until Milestone 2/3 role abilities define who can lock doors.
- **Owner Decision:**

### [Q-003] Real Insider Tip Delivery: Shared vs. Firm-Exclusive Intel
- **Status:** Answered
- **Milestone / System:** Milestone 2 — Stock Market & Insider Email System (`MarketManager`)
- **Blocking:** No (`MarketManager` currently delivers each scheduled real insider tip to both Firm A and Firm B so both teams have active trading opportunities and solo-host testing always sees live tips)
- **Question:** Should real scheduled Insider Market Tips be delivered to **both firms** simultaneously (making speed + execution + fake-email disruption the differentiator), or should some/all real tips go to **only one firm** (creating stronger incentive for IT/Hackers to breach the rival inbox to steal tips)?
- **Context / Doc Reference:** `unity/Assets/Scripts/Market/MarketManager.cs`, `docs/05-market-and-intel.md`.
- **Proposed Default:** Deliver tips to both firms during Milestone 2 (trading MVP), then consider making a percentage of tips firm-exclusive once IT Hacking / Rival Inbox Breach is implemented in Milestone 3.
- **Owner Decision:** Firm-exclusive. Each tip or report goes to one firm. Only news goes to both (1 January 2027).

### [Q-004] Personal Pay: Salary & Employee of the Day
- **Status:** Open
- **Milestone / System:** Milestone 4 — Demotion & Cooked Books (`MarketManager.ServerRunPayroll`)
- **Blocking:** No
- **Question:** The docs mention salary and an "Employee of the Day" bonus but give no amounts. What should they be, and should personal pay be spendable?
- **Context / Doc Reference:** `docs/03-roles-and-abilities.md`, `docs/06-economy-and-rules.md`.
- **Proposed Default:** $1,000 per day for everyone except Interns, and $1,500 for each firm's top reported trader (forged receipts count until exposed; Bosses are not eligible). It is paid by corporate, so firm Net Worth does not change. It is shown on the HUD and as "Top Earner" at the end, and cannot be spent yet.
- **Owner Decision:**

### [Q-005] How Interns Catch a Saboteur
- **Status:** Open
- **Milestone / System:** Milestone 4 — Redemption (`BonkIdentityController`)
- **Blocking:** No
- **Question:** The docs say Interns can earn their job back by catching a rival Saboteur, but not how.
- **Context / Doc Reference:** `docs/06-economy-and-rules.md`.
- **Proposed Default:** Inside their own office, Interns can press `E` on anyone to check their ID (8 second cooldown). It works on rivals wearing a stolen or fake identity, or openly holding sabotage gear. The intruder drops the gear, loses the disguise and is sent back to their own office. The prompt looks the same for everyone so it never reveals a disguise.
- **Owner Decision:**

### [Q-006] Saboteur Kit Lasts One Day
- **Status:** Answered
- **Milestone / System:** Milestone 3 — Boardroom Shop (`FirmSystemsManager`)
- **Blocking:** No
- **Question:** Should the $5k Saboteur Kit be bought again every day?
- **Context / Doc Reference:** `docs/06-economy-and-rules.md` ("the Saboteur for the day").
- **Proposed Default:** Yes. It expires when the workday ends, and one bought in the Boardroom is for the next day. It is always collected from the Boss Office locker.
- **Owner Decision:** Replaced by the tool closet: the role lasts one day, and tools are bought one by one (1 January 2027).

### [Q-007] Voting for the Saboteur
- **Status:** Open
- **Milestone / System:** Daily Meeting (`MeetingManager`)
- **Blocking:** No
- **Question:** Should the vote decide the Saboteur, or only advise the Boss?
- **Context / Doc Reference:** `docs/02-core-loop.md`, `docs/03-roles-and-abilities.md` (the Boss assigns the Saboteur).
- **Proposed Default:** The vote decides and the firm pays the $5,000 by itself. The Boss's vote counts twice and settles ties, and the Boss can still change the pick in the staff panel afterwards.
- **Owner Decision:** The vote decides, it's free, and the Boss can't change it afterwards. The staff panel is gone (0.16.0).

### [Q-008] Daily Task Pay
- **Status:** Open
- **Milestone / System:** Daily Tasks (`PlayerTasks`)
- **Blocking:** No
- **Question:** What should tasks pay, and should they help the firm too?
- **Context / Doc Reference:** `docs/06-economy-and-rules.md`.
- **Proposed Default:** $250 each and $500 for all, as personal pay only, so nobody has to do them to win.
- **Owner Decision:**

### [Q-009] Throwing at Your Own Team
- **Status:** Open
- **Milestone / System:** Throwing (`ThrowController`)
- **Blocking:** No
- **Question:** Should heavy throws knock out teammates as well?
- **Context / Doc Reference:** `docs/03-roles-and-abilities.md`.
- **Proposed Default:** Yes, for the comedy. Four safe seconds after waking up stop anyone being kept on the floor.
- **Owner Decision:**

### [Q-010] Bots and Secret Roles
- **Status:** Open
- **Milestone / System:** Bots (`BotManager`, `SecretRoleManager`)
- **Blocking:** No
- **Question:** Should a bot be allowed to be the Double Agent when people are playing?
- **Context / Doc Reference:** `docs/10-bots.md`, `docs/03-roles-and-abilities.md`.
- **Proposed Default:** Yes, with the same odds as anyone. A bot can also be voted Saboteur.
- **Owner Decision:**

### [Q-011] Which Side a Double Agent Wins With
- **Status:** Answered
- **Milestone / System:** Results stage (`VictoryStage`)
- **Blocking:** No
- **Question:** Does a Double Agent win with the firm they secretly worked for?
- **Context / Doc Reference:** `docs/03-roles-and-abilities.md` (their objective is helping the other firm win).
- **Proposed Default:** Yes. They stand on that firm's side, still in their cover firm's clothes.
- **Owner Decision:** Yes, if they were never caught. A mole who ends the match as an Intern stays with the firm that caught them. Uncaught moles have their name in red, everybody else in blue (1 January 2027).

### [Q-012] How Risky Calls & Puts Should Be
- **Status:** Open
- **Milestone / System:** Market (`MarketManager.Options`)
- **Blocking:** No
- **Question:** Are the stakes and the 5x payout right with real players?
- **Context / Doc Reference:** `docs/12-game-summary.md`.
- **Proposed Default:** Boss only, up to \$25,000 each and \$40,000 in total, 90 seconds, winning at most 1.5 times the stake.
- **Owner Decision:** Boss only (1 January 2027). Amounts still open.

### [Q-013] Who May Hold Tools From the Closet
- **Status:** Open
- **Milestone / System:** Tool closet (`ToolShelfItem`, `BonkIdentityController`)
- **Blocking:** No
- **Question:** Should the spy camera also go only to the Saboteur?
- **Context / Doc Reference:** `docs/12-game-summary.md`.
- **Proposed Default:** Sabotage tools go to the Saboteur only. The camera can go to anyone, because it is for guarding your own office.
- **Owner Decision:**

### [Q-014] What "Remove the Electricity Cut Game" Covers
- **Status:** Open
- **Milestone / System:** Daily events (`DayEventManager`), power room (`BreakerPanelInteractable`)
- **Blocking:** No
- **Question:** Does it mean only the day when both offices lose power by themselves, or cutting the rivals' power as well?
- **Context / Doc Reference:** `docs/12-game-summary.md`. The owner called it "more of a hassle than a nice day", and had asked for the shared power room one version earlier.
- **Proposed Default:** Only the daily event is gone. Saboteurs can still cut the power.
- **Owner Decision:**

### [Q-015] When the Boss Never Starts the Meeting
- **Status:** Open
- **Milestone / System:** Daily Meeting (`MeetingManager`, `MeetingSeat`)
- **Blocking:** No
- **Question:** What should happen if the Boss doesn't come?
- **Context / Doc Reference:** `docs/02-core-loop.md`. The owner decided that only the Boss can start it (1 January 2027). Without a limit, one missing Boss would freeze the match for everybody.
- **Proposed Default:** After 90 seconds that firm's meeting is cancelled, with no votes and no Saboteur. Staff can also replace the Boss with **O** while they wait.
- **Owner Decision:**

### [Q-016] How Long a Tased or Bonked Player Sits Out
- **Status:** Open
- **Milestone / System:** Taser (`TaserController`, `BonkIdentityController`)
- **Blocking:** No
- **Question:** Should the bonk mallet also keep people down until a friend comes, like the taser?
- **Context / Doc Reference:** `docs/12-game-summary.md`. The owner asked that somebody who is tased sits out until a friend revives them (2 January 2027).
- **Proposed Default:** Only the taser. The mallet stays at 60 seconds. Tased players get up after 30 seconds if nobody at their firm is left standing, and always at the closing bell. The taser only works in your own office, so it can't be used to attack.
- **Owner Decision:**

### [Q-017] What a Robbery Is Worth
- **Status:** Open
- **Milestone / System:** Safe (`OfficeSafe`)
- **Blocking:** No
- **Question:** Is \$15,000 per safe the right amount?
- **Context / Doc Reference:** `docs/06-economy-and-rules.md`. The owner wants breaking in to pay far more than hacking (2 January 2027).
- **Proposed Default:** \$15,000 moves from one firm to the other, once a day, and only when the bag gets home. \$1,500 for the thief.
- **Owner Decision:**
