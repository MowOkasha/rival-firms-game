#!/usr/bin/env python3
"""Turns the pictures filmed by IntroFilm into the intro video, with the game's own music and sounds.

Usage: assemble.py <film folder> <output.mp4>
"""
import os
import subprocess
import sys

FPS = 30
MUSIC = [  # (first shot it plays from, sound file, loudness)
    ("01_welcome", "titleClip", 0.85),
    ("10_boss", "workdayClip", 0.75),
    ("50_saboteur", "boardroomClip", 0.7),
    ("70_tool_camera", "workdayClip", 0.8),
    ("75_event_bonk", "titleClip", 0.8),
    ("79_trust", "boardroomClip", 0.6),
    ("80_win", "titleClip", 0.7),
]


def main(folder, output):
    shots, sounds, clock = [], [], 0.0
    for line in open(os.path.join(folder, "sheet.tsv"), encoding="utf-8"):
        kind, *rest = line.rstrip("\n").split("\t")
        if kind == "shot":
            frames = len([f for f in os.listdir(os.path.join(folder, rest[0])) if f.endswith(".jpg")])
            expected = round(float(rest[1]) * FPS)
            if abs(frames - expected) > 1:
                sys.exit(f"{rest[0]} has {frames} pictures, expected {expected}. Film it again.")
            shots.append((rest[0], clock, frames))
            clock += frames / FPS
        else:
            sounds.append((shots[-1][1] + float(rest[0]), rest[1], float(rest[2])))

    listing = os.path.join(folder, "frames.txt")
    with open(listing, "w", encoding="utf-8") as out:
        for name, _, _ in shots:
            for picture in sorted(os.listdir(os.path.join(folder, name))):
                out.write(f"file '{os.path.join(folder, name, picture)}'\nduration {1 / FPS:.6f}\n")

    starts = {name: at for name, at, _ in shots}
    inputs = ["-f", "concat", "-safe", "0", "-i", listing]
    filters, mix, index = [], [], 1
    for i, (shot, clip, level) in enumerate(MUSIC):
        begin = starts[shot]
        end = starts[MUSIC[i + 1][0]] if i + 1 < len(MUSIC) else clock
        length = end - begin
        inputs += ["-stream_loop", "-1", "-i", os.path.join(folder, "sounds", clip + ".wav")]
        filters.append(f"[{index}:a]aresample=48000,atrim=0:{length:.3f},volume={level},afade=t=in:d=0.15,"
                       f"afade=t=out:st={max(0, length - 0.5):.3f}:d=0.5,adelay={begin * 1000:.0f}:all=1[a{index}]")
        mix.append(f"[a{index}]")
        index += 1
    for at, clip, level in sounds:
        inputs += ["-i", os.path.join(folder, "sounds", clip + ".wav")]
        filters.append(f"[{index}:a]aresample=48000,volume={level * 0.9},adelay={at * 1000:.0f}:all=1[a{index}]")
        mix.append(f"[a{index}]")
        index += 1
    filters.append("".join(mix) + f"amix=inputs={len(mix)}:normalize=0:duration=longest,atrim=0:{clock:.3f},"
                   "loudnorm=I=-17:TP=-1.5:LRA=11,aresample=48000,aformat=channel_layouts=stereo[sound]")
    subprocess.run(["ffmpeg", "-v", "error", "-y", *inputs, "-filter_complex", ";".join(filters), "-map", "0:v", "-map", "[sound]",
                    "-r", str(FPS), "-c:v", "libx264", "-preset", "slow", "-crf", "22", "-pix_fmt", "yuv420p", "-color_range", "tv",
                    "-vf", "scale=1920:1080:in_range=pc:out_range=tv:in_color_matrix=bt601:out_color_matrix=bt709,setparams=color_primaries=bt709:color_trc=bt709:colorspace=bt709:range=tv",
                    "-colorspace", "bt709", "-color_primaries", "bt709", "-color_trc", "bt709",
                    "-g", "60", "-c:a", "aac", "-b:a", "160k", "-movflags", "+faststart", output], check=True)
    print(f"{output}: {clock:.1f} s, {os.path.getsize(output) / 1e6:.1f} MB, {len(shots)} shots")


main(sys.argv[1], sys.argv[2])
