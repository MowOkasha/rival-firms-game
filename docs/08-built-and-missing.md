# 08 — What's Built & What's Missing

One place to see where the game stands. Last updated: 31 December 2026.

---

## 1. Built Beyond the Original Plan

| # | Feature | What it is | Details |
| :-- | :--- | :--- | :--- |
| 1 | **Branding** | **STOCK & AWE** by **OKSH studios**, with **JK Morgan** vs **Coldman Snacks** | [README](../README.md) |
| 2 | **Spy Camera & evidence photos** | The Boss hands out a camera. Photos of sabotage are raised in the stand-up for a \$7,500 fine. | [03](03-roles-and-abilities.md) |
| 3 | **Hand signs & pointing** | Hold **T** for a wheel of 9 signs. Hold **Middle Mouse** to point at something. | [03](03-roles-and-abilities.md) |
| 4 | **Conference rooms** | A real room per firm for the end-of-day stand-up, with a live strategy screen | [04](04-office-layout.md) |
| 5 | **Two secretaries & elevators** | **Pam** (JK Morgan), **Linda** (Coldman Snacks) and 2 steel elevators in the lobby | [04](04-office-layout.md) |
| 6 | **STARDOLLARS COFFEE** | Barista bar, fridges, pastry case, menu board and 7 animated `(npc)` characters | [04](04-office-layout.md) |
| 7 | **Real computer screens** | Retro desktops drawn on the monitor itself. You lean in, click the screen, and hold Right-Click to look around. | [04](04-office-layout.md) |
| 8 | **Windows & ceiling** | Skyline of 26 towers and a 2.95 m dark-grid ceiling with warm glowing panels | [04](04-office-layout.md) |
| 9 | **Audio & intro** | Unity's logo, an animated OKSH studios splash, a home screen over a live 3D office scene, 3 music themes, footsteps per surface, ambience and sound effects | — |
| 10 | **Playtest & reliability** | "Who Was the Mole?" reveal, a new Boss is picked if the Boss disconnects, late joiners arrive in the Boardroom, Tab cheat sheet, Steam build helper, and `TestingPlayground.unity` with 3 dummies and an F2 role switcher | — |
| 11 | **Private information** | Forged emails, spies, kits and rival mail stay on the host. Hacks are run by the host. | [05](05-market-and-intel.md) |
| 12 | **Pay & Employee of the Day** | \$1,000 a day, plus \$1,500 for the top trader | [06](06-economy-and-rules.md) |
| 13 | **Intern ID checks** | Interns can catch intruders to earn their job back | [03](03-roles-and-abilities.md) |
| 14 | **Café poaching** | Bosses can recruit rival Interns in the lobby café | [06](06-economy-and-rules.md) |
| 15 | **New look** | New characters, two-tone doors, wall signs, name tags, a tug-of-war score bar and film-style lighting effects | [Art Bible](ART_BIBLE.md) |
| 16 | **Handheld item models** | All 13 items have their own 3D model, in the hand and on the floor | [Art Bible](ART_BIBLE.md) |
| 17 | **Steam friends & dev mode** | Host, invite, friends list, short join codes, a waiting room, and testing tools that disappear from the public release | [09](09-steam-and-testing.md) |

---

## 2. Missing or Optional

| Item | Now | What it needs |
| :--- | :--- | :--- |
| **Live voice chat (Vivox)** | The code is in place, but voice stays off | A Unity Cloud organization linked to the project, with Vivox switched on in its dashboard ([Q-001](../OPEN_QUESTIONS.md)). **Owner task.** |
| **Test over Steam** | Hosting through Steam works with one account. Nobody has joined through an invite yet. | Two computers with two Steam accounts, on the 0.3.0 build |
| **Own Steam page (App ID)** | Uses Valve's shared test game, so Steam shows "Spacewar" | A Steamworks account and App ID, then the release steps in [09](09-steam-and-testing.md). **Owner task.** |
| **Full-lobby test** | Not done | 6 to 12 real players, mainly to tune prices, timers and pay |
| **Mixamo skeletal animations** *(optional)* | Characters are animated by code: walking, sitting, pointing, holding, being knocked out | A rigged character, then clips from Mixamo |
| **Spending personal pay** *(optional)* | Pay is a score only | A decision on [Q-004](../OPEN_QUESTIONS.md) |

### Decisions Still Open
[OPEN_QUESTIONS.md](../OPEN_QUESTIONS.md) has six: voice account (Q-001), re-locking the back door (Q-002), shared or exclusive tips (Q-003), pay (Q-004), Intern catches (Q-005) and one-day kits (Q-006). Each has a working default, so none of them blocks playing.
