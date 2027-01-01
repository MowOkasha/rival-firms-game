# 09 — Steam, Testing & Release

How players get into a game, how to test with friends now, and what changes when the game is published.

---

## 1. From Opening the Game to Playing
1. **Splash:** Unity's logo (builds only), then OKSH studios. Any key skips the second one.
2. **Home screen:** Host a game, Join a game, How to play, Settings, Dev mode, Quit. Behind it, both Bosses argue over a desk in a live 3D scene.
3. **Waiting room:** Hosting opens an office and a waiting room with both teams, a firm switch, the join code and an **Invite** button next to each online Steam friend. The host starts the first day.
4. **Esc menu:** The same screen during a match, so friends can be invited late.

Leaving a game reloads the office, so the next match always starts fresh.

### Rejoining
| What happened | What the game does |
| :--- | :--- |
| **Internet dropped** | Keeps trying to get back in for 90 seconds, by itself |
| **Left by accident, or the game closed or crashed** | The home screen shows **Rejoin game** at the top |
| **The host closed the office** | Says so, and doesn't try again |

- The host keeps the seat until the match ends. Job, firm, pay, held item, hidden pocket and secret role all stay the same. While away, the character is hidden and can't be slapped, bonked or photographed.
- If a **Boss** is gone for 30 seconds, a coworker takes over and the two swap jobs.
- On Steam the seat belongs to the Steam account, so an invite, a code or the friends list also leads back to it. On Wi-Fi, use Rejoin game.
- Leaving takes two presses, so it's harder to do by accident.
- **The host can't rejoin.** The game runs on their computer, so it ends when they leave. If only the host's internet drops, players can get back in once it returns within the 90 seconds.

### Ways to Join
| Way | How it works |
| :--- | :--- |
| **Invite** | The host presses Invite. A card pops up in the friend's game, and Steam sends them a chat message. |
| **Friends list** | Join a game shows friends who are in an office, with a Join button. |
| **Code** | A 7-character code such as `3F7-K2QX`. The host sees it in the Esc menu. |

Offices use Steam's **friends-only** setting and hold up to 12 players, so everyone should be Steam friends with the host. Both players need the same game version, and get a clear message if they don't match.

---

## 2. Testing With Friends Now
The game doesn't have its own Steam page yet, so it borrows **Valve's test game (App ID 480)**. Steam shows it as "Spacewar". Each tester needs:
- the **same build** as the host, unzipped and **already open** (an invite can't start the game for them yet)
- Steam open and signed in, and to be Steam friends with the host

Each zip includes a `READ ME FIRST.txt` with these steps, and Dev mode has a button that copies them.

---

## 3. Dev Mode
On by default in test builds. It can be switched off in Settings.

| Tool | Use |
| :--- | :--- |
| **Host and invite friends** | The Steam test above |
| **Same Wi-Fi, no Steam** | Host or join by address, for two computers in one house |
| **Solo test** | Walk around the office alone |
| **Esc menu: Test Double Agent, Skip to next phase** | Host only |
| **Terminal: `-host`, `-join ADDRESS` or `-rejoin`** | Starts, joins or goes back to a local game straight away |

---

## 4. Making a Build
In Unity: **Rival Firms → Build**. Each option sets the name, icon and splash, builds the game, and makes a zip to send.

| Platform | Output |
| :--- | :--- |
| macOS (Apple silicon and Intel) | `Builds/StockAndAwe-macOS-<version>.zip` |
| Windows 64-bit (Intel and AMD PCs) | `Builds/StockAndAwe-Windows-<version>.zip` |

The Windows option checks that the game really is for ordinary PCs. On an Apple silicon Mac, Unity picks ARM by default, which they can't run.

Raise the version in `unity/Assets/Editor/QuickBuildMenu.cs` for each build you send out, so old and new copies can't join each other.

---

## 5. What Players Need

| | Windows | Mac |
| :--- | :--- | :--- |
| **System** | Windows 10 (21H1) or newer, 64-bit | macOS 12 Monterey or newer |
| **Processor** | Any 64-bit Intel or AMD | Apple silicon or Intel |
| **Graphics** | DirectX 11 or 12 | Metal |

System versions and graphics are Unity 6.7's official minimums. Memory and speed targets still need testing on real PCs. Everyone also needs Steam and an internet connection.

---

## 6. Before Publishing on Steam
1. Create a Steamworks account and get the game's own **App ID**.
2. Put that ID in `unity/steam_appid.txt`, and in `SteamManager.cs` in place of `AppId_t.Invalid`.
3. Add `RF_PUBLIC_BUILD` to the scripting defines. Dev mode, the test App ID and the TEST BUILD label all disappear.
4. Leave `steam_appid.txt` out of the files uploaded to Steam.
5. Sign and notarize the Mac app with an Apple Developer account, so Macs open it without a warning.

After that, accepting an invite also starts the game for friends who don't have it open.

## Testing alone with bots
Host a game, press **Esc**, and set the team size and skill under the rosters. Bots walk in straight away. Set it to **off** to test with only real players.
