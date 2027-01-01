# 11 — The Intro Video

A "How to play" video of a little over two minutes, filmed inside the real game with bots as actors.

## In the game
- Plays by itself the **first time** somebody opens the game, after the OKSH studios splash.
- **Hold any key** to skip it. Watch it again from **How to play > Watch the video**.
- If a computer can't play it, it closes and the home screen appears as usual.
- File: `unity/Assets/Resources/Video/Intro.mp4`. Player: `Scripts/UI/IntroVideo.cs`.

## The script

| Part | Lines on screen |
| :--- | :--- |
| **Welcome** | Welcome to Stock & Awe. Two firms. One hallway. Nobody's honest. |
| **The firms** | JK Morgan: Old money. Older computers. / Coldman Snacks: New money. No morals. |
| **How** | Each firm gets different secrets. Steal theirs. |
| **Goal** | Be worth more than your rival after 4 days. You can't see their money. Or buy them out early. |
| **Boss** | Bet money you don't have... and win 5 times the move. Or lose it all. Slap lazy staff. Buy tools for your Saboteur. Show the clues. Vote out the mole. |
| **Analyst** | Read secret tips. Buy the dip... and sell the top. Careful with links. Some are fake. |
| **IT Hacker** | Fix what breaks. Hack the rivals... before their IT catches you. |
| **Intern** | Nobody wears a team colour. Ask for ID. Put out fires before they spread. |
| **Saboteur** | Cut the rival's power. No lights. No trading. Bonk somebody... and steal their suit. |
| **Double Agent** | Text the rival Boss. Let their people in. Blame somebody else. |
| **Tools** | Take photos as proof. Throw anything you can carry. Take a smoke break... or burn the place down. Press Enter to talk. Hold T for signs. |
| **Events** | And every day, something stupid happens: Bonk Day, Everyone Is Dave, Tiny Boss Day, Dance or Drop. |
| **Ending** | Trust nobody. Not even Dave. Get rich... or get fired. Host a game, invite friends, or play with bots. |

Each character first gets a portrait with a list of what they can do.

**Out of date since 0.12.0:** it shows the smaller office and the old Bonk Day.

## Filming it again
Do this whenever the look or the controls change:
1. Open the project in Unity.
2. Run `tools/film/make_intro.sh`. It takes about five minutes and replaces the video.

The scenes are in `Scripts/Film/IntroFilm.Shots.cs`, in order. Music and sound effects come from the game and are mixed by `tools/film/assemble.py`. None of the filming code is included in the finished game.
