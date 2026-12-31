# 07 — Free-Tier Tech Stack & MVP Roadmap

## 1. 100% Free-Tier Tech Stack
Modeled directly on *Dale & Dawson Stationery Supplies*, keeping all upfront costs at **\$0** while prototyping the concept:

| Layer | Tool | Cost | Why |
| :--- | :--- | :--- | :--- |
| **Game Engine** | **Unity 6 (Personal, URP)** | Free | Ideal for stylized 3D + World-Space UI (in-world PCs, Stock Ticker, Performance Board). |
| **Networking** | **Mirror Networking** | Free (Open Source) | Exact networking layer used by *Dale & Dawson*; huge tutorial library and easy Steam transport. |
| **Lobbies & P2P Relay** | **Steamworks.NET + FizzySteamworks** | Free | Host-client P2P via Steam Relay (`AppID 480 / Spacewar` for free dev testing before paying any Steam Direct fee). **\$0 server hosting.** |
| **3D Proximity Voice** | **Unity Vivox** | Free (up to 5,000 CCU) | Full 3D positional proximity audio + channel support (can later swap to Dissonance if desired). |
| **3D Art & Animations** | **Blender** + **Mixamo** | Free | Stylized low-poly office props, characters, and quick placeholder animations. |
| **IDE / Scripting** | **VS Code** (with C# Dev Kit / Unity extension) | Free | Lightweight C# editing on macOS. |
| **Version Control** | **Git + Git LFS** | Free | Tracks `.fbx`, `.blend`, `.png`, and `.wav` assets cleanly. |

---

## 2. Lean Phase 1 MVP Roadmap (Playtestable Graybox)

Goal: Get a **funny, playable 4–6 player graybox** running with friends as fast as possible—before spending time on polish or final art.

### Milestone 1 — Walking & Talking in the Office
- Graybox the **Across the Hall** map (Firm A, Firm B, Shared Café, Maintenance Corridor) using simple Unity primitives.
- First-person controller + Mirror multiplayer sync (players spawn in Firm A or Firm B).
- **3D Proximity Voice Chat** working (Unity Vivox) + wall/door muffling.

### Milestone 2 — The Market & Email Loop
- 5 absurd stocks (`BEAN`, `ASBS`, `HONK`, `MEAT`, `BOOM`) with a live wall-mounted **Stock Ticker**.
- World-Space desk PCs where **Analysts** read **Insider Tip emails** and place Buy/Sell trades, while **The Boss** can execute Mega-Bets.
- **Workday Timer (3 mins) → Daily Meeting (60s) → 4 Days → Closing Bell / Hostile Takeover**.

### Milestone 3 — Sabotage, Fake Emails & Slapping
- **2-Slot Physical Inventory** (1 Visible Hand + 1 Hidden Pocket).
- **Boss Slap** (knockback + drops Visible Hand item).
- **Boss-Assigned Saboteur Kit:** Wire Cutters (Breaker Closet kills PCs), Fake-Email USB (plants typo-riddled fake tip), Lighter (Breakroom fire).
- **IT / Hacker:** Flagged email Header Scan + rival inbox hacking minigame with Intrusion Alert.

### Milestone 4 — Double Agents, Cooked Books & Poaching
- **Double Agent + Burner Phone** (toggleable vibrate/silent + quick texts to rival Boss).
- **Cook the Books** at the Printer Corner + IT Scandal audit.
- **Demotion → Redemption / Rival Poaching** ("Defect" vs. "Double-Double Agent").
- **Internal Daily Digest** emails summarizing yesterday's chaos.

### Milestone 5 — ID-Locked Access, Secretary Bribe & Saboteur Bonk / Identity Theft
- **ID-Card Front Doors:** Firm A & Firm B lobby entrances require firm ID, stolen identity disguise, or Visitor Pass.
- **Bribeable Lobby Secretary (`\$2k`):** Grants a 60s rival Visitor Pass and adds anonymous gossip to the next Daily Digest.
- **Saboteur Bonk & Identity Theft (Option A):** Bonk Mallet knocks out a rival for 60s (undershirt state), steals their suit/nametag/keycard (letting the Saboteur pass ID doors, make bad Analyst trades, and Cook the Books framed under the victim's name). Disguise stays on after self-wakeup until Boss slap; early colleague rescue frees the victim immediately, blows the disguise, triggers a **\$6,000 Bailout Fine**, and reinstates Intern rescuers.

---

## 3. Status & Extras Beyond the Roadmap
Milestones 1–5 are built, except **live voice chat**, which is waiting on account setup. For the full list, see [08 — What's Built & What's Missing](08-built-and-missing.md).
