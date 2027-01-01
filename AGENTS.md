# Developer Agent Ground Rules — Rival Firms

Every AI developer agent working on **Rival Firms** MUST read and obey this file before writing code, modifying scenes, or proposing plans.

---

## 1. Non-Negotiable Rule: Zero Silent Omissions

- **Build everything stated.** You may **not** silently ignore, skip, simplify away, or stub out any requirement stated in the user's prompt, the active milestone, or the design docs (`docs/01`–`docs/07`).
- **No "TODO later" without explicit approval.** Placeholder *art* (graybox primitives) is expected during Phase 1 MVP, but placeholder *missing mechanics* for the active milestone are **not** allowed.
- **Explicit traceability.** Before finishing any task or milestone, verify every bullet point of the assigned requirement against what is actually implemented and tested in Unity.

---

## 2. Shared Questions & Review Log (`OPEN_QUESTIONS.md`)

- Whenever you encounter an ambiguity, underspecified mechanic, missing asset decision, balance number, or technical trade-off:
  1. **Do NOT silently skip the feature or quietly invent a permanent rule.**
  2. Append a structured entry to [`OPEN_QUESTIONS.md`](./OPEN_QUESTIONS.md) using the template in that file (Question, Context/File, Proposed Default, Blocking? Yes/No).
  3. If **non-blocking**, proceed using your clearly documented *Proposed Default* so development keeps moving, and flag it in your summary for the user to review.
  4. If **blocking** (e.g., license/auth gate, destructive change, or contradictory requirements), pause and surface it to the user immediately.

---

## 3. Source of Truth (Design Docs)

Always read the relevant doc before implementing a system:
- `docs/01-research-and-references.md` — Tone, visual/gameplay references (*Dale & Dawson*)
- `docs/02-core-loop.md` — Workday / Boardroom match loop & win conditions
- `docs/03-roles-and-abilities.md` — Boss, Analyst, IT/Hacker, Double Agent, Boss-assigned Saboteur
- `docs/04-office-layout.md` — *Across the Hall* mirrored offices, Neutral Café, Maintenance Corridor
- `docs/05-market-and-intel.md` — Live stocks, emails, fake tips, hacking, audits
- `docs/06-economy-and-rules.md` — Demotion/Redemption/Poaching, economy, 6–12 player scaling, 3D voice, 2-slot inventory
- `docs/07-tech-stack-and-mvp.md` — Locked free-tier tech stack & 4-Milestone Phase 1 MVP roadmap
- `docs/08-built-and-missing.md` — What is built beyond the plan and what is still missing (keep it current)
- `docs/09-steam-and-testing.md` — Menus, Steam invites, dev mode, builds and the steps for public release
- `docs/10-bots.md` — How bots decide, their points, skill levels and code map
- `docs/11-intro-video.md` — The "How to play" video: script, how it is filmed and how to film it again
- `docs/12-game-summary.md` — Every rule, role, tool and cost as the game works today, and where the concept is weak

---

## 4. Locked Tech Stack & Architecture Rules

- **Engine:** Unity 6 (Personal, URP, 3D)
- **Networking:** **Mirror Networking** + **Steamworks.NET** + **FizzySteamworks** (`AppID 480` for dev testing).
  - *Local solo testing:* `KcpTransport` on `localhost` (via Unity 6 Multiplayer Play Mode or ParrelSync) is allowed for fast iteration, while keeping `FizzySteamworks` wired for Steam P2P playtests.
  - *Do NOT replace Mirror with Unity Netcode (NGO) or paid relay services.*
- **3D Proximity Voice:** **Unity Vivox** (3D positional audio with wall/door muffling).
- **Hidden-State Security:** Secret roles (Double Agent), Hidden Pocket contents, and Burner Phone messages must **never** be exposed in public `[SyncVar]`s. Keep them server-authoritative and deliver only via `[TargetRpc]` or `SyncMode.Owner`.
- **Data-Driven Content:** Use `ScriptableObject` assets for stocks, items, email templates, roles, and Boardroom shop items.
- **Version Control:** Git + Git LFS for binary assets (`.fbx`, `.blend`, `.png`, `.wav`, `.mp3`). Never commit `Library/`, `Temp/`, `Obj/`, `Build/`, or secrets.

---

## 5. Required Skills & Verification

Use the installed global skills when working on their domains:
- **Unity Plugin (`using-unity`)**: `new-unity-project`, `craft-game-floors`, `setup-vivox-voice-chat`, `create-ui`, `optimize-text-mesh-pro`, `fix-3d-physics-collisions`, `unity-cli`, `unity-pipeline`, `unity-package-management`
- **Mirror + Steam**: `mirror-steam-multiplayer`
- **Unity Gameplay & Design**: `unity-csharp-scripting`, `unity-input-system`, `unity-scriptableobjects`, `level-design`, `game-feel`

Every milestone must end with:
1. Zero Unity console compile/runtime errors.
2. Verified Play Mode test (and multiplayer host + client verification once networking is in place).
3. Updated checklist of completed requirements + any new items logged in `OPEN_QUESTIONS.md`.
