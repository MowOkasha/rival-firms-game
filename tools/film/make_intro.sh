#!/bin/zsh
# Films the "How to play" video again and puts it in the game.
# Needs: the Unity editor open on this project, the `unity` command line tool, and ffmpeg.
# Usage: tools/film/make_intro.sh            films everything (about 5 minutes)
set -e
here=${0:A:h}; project=$here/../../unity; film=$(mktemp -d)/film
cd $project
# Prints only the answer, whether or not the tool labels it "result:".
say() { unity command script eval "$1" 2>/dev/null | sed 's/^result: //' | grep -v '^$' | head -1; }
unity command editor.playmode stop >/dev/null 2>&1 || true
until unity command editor status | grep -q 'playMode: stopped'; do sleep 1; done
unity command editor.playmode start >/dev/null
until unity command editor status | grep -q 'playMode: playing'; do sleep 1; done
say 'var n=(RivalFirms.RivalFirmsNetworkManager)Mirror.NetworkManager.singleton; n.UseLocalTransport(); n.StartHost(); return "hosting";'
sleep 3
say "RivalFirms.Film.IntroFilm.Begin(\"$film\", \"\", false); return \"filming\";"
for i in {1..90}; do now=$(say 'return RivalFirms.Film.IntroFilm.Progress;'); echo "$now"; [[ "$now" == done ]] && break; sleep 5; done
[[ "$now" == done ]] || { echo "Filming didn't finish. The pictures so far are in $film"; exit 1; }
unity command editor.playmode stop >/dev/null
mkdir -p Assets/Resources/Video
python3 $here/assemble.py $film Assets/Resources/Video/Intro.mp4
rm -r $film
