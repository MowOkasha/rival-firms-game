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
- **Status:** Open
- **Milestone / System:** Milestone 2 — Stock Market & Insider Email System (`MarketManager`)
- **Blocking:** No (`MarketManager` currently delivers each scheduled real insider tip to both Firm A and Firm B so both teams have active trading opportunities and solo-host testing always sees live tips)
- **Question:** Should real scheduled Insider Market Tips be delivered to **both firms** simultaneously (making speed + execution + fake-email disruption the differentiator), or should some/all real tips go to **only one firm** (creating stronger incentive for IT/Hackers to breach the rival inbox to steal tips)?
- **Context / Doc Reference:** `unity/Assets/Scripts/Market/MarketManager.cs`, `docs/05-market-and-intel.md`.
- **Proposed Default:** Deliver tips to both firms during Milestone 2 (trading MVP), then consider making a percentage of tips firm-exclusive once IT Hacking / Rival Inbox Breach is implemented in Milestone 3.
- **Owner Decision:**
