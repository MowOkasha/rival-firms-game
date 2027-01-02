"""
STOCK & AWE "lived in" pass: clutter, cafe, plant room and the street behind the building.

Run:  blender -b --factory-startup -P tools/blender/lived_in/generate_lived_in_assets.py

Same rules as the style pass: metres, Z up, front faces -Y, colours come from Unity (Editor/StylePalette.cs).
"""
import math
import os
import random
import sys
import bpy
from mathutils import Vector

sys.path.insert(0, os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "style_pass")))
from generate_style_pass_assets import Part, export  # noqa: E402

R = random.Random(13)
STA, LIV, JMK, CSN, SHD = "MAT_STA_", "MAT_LIV_", "MAT_JMK_", "MAT_CSN_", "MAT_SHD_"
BOOKS = [LIV + "BookRed", LIV + "BookBlue", LIV + "BookGreen", LIV + "BookTan", STA + "Paper", LIV + "BookDark"]
MODELS = {}


def model(folder):
    def keep(build):
        MODELS[build.__name__] = (folder, build)
        return build
    return keep


def pipe(p, points, r, mat, sides=8):
    """A bent pipe with fat joints at the corners."""
    points = [Vector(v) for v in points]
    for a, b in zip(points, points[1:]):
        d = b - a
        tilt = math.degrees(math.acos(max(-1, min(1, d.z / d.length))))
        p.cyl(r, d.length, (a + b) / 2, mat, sides, rot=(0, 0, 0)) if tilt < 0.1 or tilt > 179.9 else \
            p.cyl(r, d.length, (a + b) / 2, mat, sides, rot=(0, tilt, 0) if abs(d.y) < 1e-4 and d.x > 0 else (0, -tilt, 0) if abs(d.y) < 1e-4 else (-tilt if d.y > 0 else tilt, 0, 0))
    for v in points[1:-1]:
        p.box((r * 2.35, r * 2.35, r * 2.35), v, mat, bevel=r * 0.5)
    return p


def leaf(p, root, direction, reach, rise, width, mat, droop=2.2, rows=6):
    d = Vector((math.cos(direction), math.sin(direction), 0))
    side = Vector((-d.y, d.x, 0))
    grid = []
    for k in range(rows):
        t = k / (rows - 1)
        w = width * math.sin(math.pi * min(1, 0.10 + t * 0.90)) + 0.004
        mid = Vector(root) + d * (reach * t) + Vector((0, 0, rise * math.sin(t * droop)))
        grid.append([tuple(mid - side * w + Vector((0, 0, w * 0.25))), tuple(mid), tuple(mid + side * w + Vector((0, 0, w * 0.25)))])
    p.sheet(grid, mat, thickness=0.006)


def book_row(p, x0, x1, y, z, tall, deep, rng):
    x = x0
    while x < x1 - 0.03:
        w = min(rng.uniform(0.025, 0.065), x1 - x)
        h = tall * rng.uniform(0.72, 1.0)
        if rng.random() < 0.09:
            x += rng.uniform(0.05, 0.12)
            continue
        p.box((w - 0.004, deep * rng.uniform(0.8, 1), h), (x + w / 2, y, z + h / 2), rng.choice(BOOKS), rot=(0, 7 if rng.random() < 0.08 else 0, 0))
        x += w


# ----------------------------------------------------------------------
# JK Morgan: an office nobody has tidied since 1997
# ----------------------------------------------------------------------

@model("Office")
def LIV_PaperStack():
    p = Part("LIV_PaperStack")
    for i in range(9):
        p.box((0.22, 0.30, 0.018), (R.uniform(-.012, .012), R.uniform(-.014, .014), 0.009 + i * 0.019), STA + "Paper" if i % 4 else LIV + "Manila", rot=(0, 0, R.uniform(-7, 7)))
    return p


@model("Office")
def LIV_PaperMess():
    """Loose sheets on the floor."""
    p = Part("LIV_PaperMess")
    for i in range(9):
        a, d = R.uniform(0, 6.3), R.uniform(0.05, 0.55)
        p.box((0.21, 0.297, 0.004), (math.cos(a) * d, math.sin(a) * d, 0.004 + i * 0.0022), STA + "Paper" if i % 3 else LIV + "Manila", rot=(R.uniform(-1.2, 1.2), 0, R.uniform(0, 180)))
    for i in range(3):
        a = R.uniform(0, 6.3)
        p.loft([(0.0, math.cos(a) * .42, math.sin(a) * .42, .02, .02), (.03, math.cos(a) * .42, math.sin(a) * .42, .045, .04), (.07, math.cos(a) * .42, math.sin(a) * .42, .015, .02)], STA + "Paper", sides=6)
    return p


def bankers_box(p, at, yaw, open_top=False):
    x, y, z = at
    p.box((0.40, 0.31, 0.26), (x, y, z + 0.13), LIV + "Cardboard", rot=(0, 0, yaw))
    p.box((0.10, 0.316, 0.035), (x, y, z + 0.19), LIV + "CardboardDark", rot=(0, 0, yaw))
    if open_top:
        for i in range(7):
            p.box((0.012, 0.26, 0.24), (x - 0.13 + i * 0.045, y, z + 0.20), LIV + "Manila" if i % 2 else STA + "Paper", rot=(0, R.uniform(-4, 4), yaw))
    else:
        p.box((0.425, 0.335, 0.055), (x, y, z + 0.262), LIV + "CardboardDark", rot=(0, 0, yaw))


@model("Office")
def LIV_BankersBoxes():
    p = Part("LIV_BankersBoxes")
    bankers_box(p, (-0.22, 0, 0), 2)
    bankers_box(p, (0.23, 0.02, 0), -4)
    bankers_box(p, (-0.19, 0, 0.29), -3)
    bankers_box(p, (0.21, 0.01, 0.29), 6, True)
    bankers_box(p, (-0.21, 0.01, 0.58), 9)
    return p


@model("Office")
def LIV_BigCopier():
    p = Part("LIV_BigCopier")
    b, d = JMK + "PlasticBeige", JMK + "TrimDark"
    p.box((1.05, 0.66, 0.10), (0, 0, 0.05), d)
    p.box((1.00, 0.64, 0.72), (0, 0, 0.46), b, bevel=0.02)
    for i in range(3):
        p.box((0.60, 0.03, 0.17), (-0.15, -0.325, 0.22 + i * 0.20), LIV + "BeigeDark", bevel=0.008)
        p.box((0.22, 0.03, 0.03), (-0.15, -0.345, 0.25 + i * 0.20), d)
    p.box((1.04, 0.66, 0.06), (0, 0, 0.85), LIV + "BeigeDark")
    p.box((0.72, 0.56, 0.09), (-0.12, 0.02, 0.925), b, bevel=0.02)
    p.box((0.50, 0.36, 0.06), (-0.12, 0.05, 0.995), d, bevel=0.015)
    p.box((0.26, 0.20, 0.05), (0.36, -0.20, 0.90), d, rot=(20, 0, 0))
    p.box((0.12, 0.08, 0.02), (0.33, -0.21, 0.935), JMK + "EmissiveGreen", rot=(20, 0, 0))
    p.box((0.34, 0.44, 0.02), (0.64, 0, 0.62), LIV + "BeigeDark", rot=(0, -14, 0))
    for i in range(4):
        p.box((0.21, 0.29, 0.004), (0.64, 0.0, 0.64 + i * 0.006), STA + "Paper", rot=(0, -14, i * 5 - 6))
    p.box((0.21, 0.003, 0.15), (-0.30, -0.345, 0.66), LIV + "StickyYellow", rot=(0, 3, 0))
    return p


@model("Office")
def LIV_DeskPrinter():
    p = Part("LIV_DeskPrinter")
    p.box((0.44, 0.38, 0.20), (0, 0, 0.10), JMK + "PlasticBeige", bevel=0.02)
    p.box((0.36, 0.22, 0.05), (0, 0.03, 0.22), LIV + "BeigeDark", bevel=0.01)
    p.box((0.24, 0.02, 0.24), (0, 0.13, 0.30), STA + "Paper", rot=(-18, 0, 0))
    p.box((0.28, 0.16, 0.012), (0, -0.24, 0.07), LIV + "BeigeDark", rot=(6, 0, 0))
    p.box((0.21, 0.20, 0.006), (0.01, -0.22, 0.085), STA + "Paper", rot=(6, 0, 4))
    p.box((0.03, 0.01, 0.02), (0.17, -0.192, 0.15), JMK + "EmissiveAmber")
    return p


@model("Office")
def LIV_LongBookcase():
    """Waist-high double-length case stuffed with binders, with things piled on top."""
    p = Part("LIV_LongBookcase")
    rng = random.Random(4)
    w, h, d = 2.4, 1.24, 0.34
    c = JMK + "PlasticBeige"
    p.box((w, 0.02, h), (0, d / 2 - 0.01, h / 2), LIV + "BeigeDark")
    for z in (0.05, 0.44, 0.83, h):
        p.box((w, d, 0.03), (0, 0, z), c)
    for x in (-w / 2, -w / 6, w / 6, w / 2):
        p.box((0.03, d, h), (x, 0, h / 2), c)
    for z in (0.065, 0.455, 0.845):
        for k in range(3):
            book_row(p, -w / 2 + k * w / 3 + 0.03, -w / 2 + (k + 1) * w / 3 - 0.03, 0.0, z, 0.33, 0.22, rng)
    for i in range(5):
        p.box((0.23, 0.30, 0.03), (-0.85 + R.uniform(-.02, .02), 0, h + 0.03 + i * 0.031), rng.choice(BOOKS), rot=(0, 0, R.uniform(-12, 12)))
    bankers_box(p, (0.25, 0, h + 0.015), 5)
    p.cyl(0.045, 0.11, (0.72, -0.05, h + 0.07), LIV + "MugRed", 10)
    p.box((0.16, 0.14, 0.17), (0.98, 0.02, h + 0.10), LIV + "BookDark", bevel=0.02)
    return p


@model("Office")
def LIV_CorkBoard():
    """Back at Y=0."""
    p = Part("LIV_CorkBoard")
    p.box((1.50, 0.03, 0.95), (0, -0.015, 0), LIV + "Cork")
    for x in (-0.76, 0.76):
        p.box((0.05, 0.045, 1.03), (x, -0.022, 0), JMK + "WoodHoney")
    for z in (-0.49, 0.49):
        p.box((1.57, 0.045, 0.05), (0, -0.022, z), JMK + "WoodHoney")
    mats = [STA + "Paper", LIV + "StickyYellow", LIV + "StickyPink", LIV + "Manila", STA + "Paper", LIV + "StickyBlue"]
    for i in range(19):
        w = R.choice([0.10, 0.10, 0.20])
        x, z = R.uniform(-0.6, 0.6), R.uniform(-0.34, 0.34)
        p.box((w, 0.004, w * R.choice([1.0, 1.35])), (x, -0.033 - i * 0.0012, z), R.choice(mats), rot=(0, R.uniform(-9, 9), 0))
        p.box((0.014, 0.014, 0.014), (x, -0.045 - i * 0.0012, z + w * 0.42), STA + "Red" if i % 2 else STA + "PosterBlue")
    return p


@model("Office")
def LIV_Blinds():
    """A window that only looks at more wall, with half-broken blinds. Back at Y=0."""
    p = Part("LIV_Blinds")
    w, h = 1.9, 1.3
    p.box((w, 0.02, h), (0, -0.01, 0), LIV + "WindowDusk")
    for x in (-w / 2, 0, w / 2):
        p.box((0.07, 0.07, h + 0.07), (x, -0.035, 0), STA + "Trim")
    for z in (-h / 2, h / 2):
        p.box((w + 0.07, 0.07, 0.07), (0, -0.035, z), STA + "Trim")
    p.box((w, 0.07, 0.06), (0, -0.09, h / 2 - 0.02), LIV + "BlindGrey")
    for i in range(20):
        z = h / 2 - 0.08 - i * 0.058
        bad = i in (11, 12)
        p.box((w - 0.06, 0.05, 0.006), (0, -0.09, z - (0.05 if bad else 0)), LIV + "BlindGrey", rot=(28, 5 if bad else 0, 0))
    p.cyl(0.006, 0.8, (w / 2 - 0.12, -0.13, 0.1), STA + "Paper", 5)
    return p


@model("Office")
def LIV_CoatRack():
    p = Part("LIV_CoatRack")
    for a in range(4):
        p.box((0.05, 0.46, 0.05), (0, 0, 0.03), JMK + "WoodMahogany", rot=(0, 0, a * 45))
    p.cyl(0.028, 1.75, (0, 0, 0.90), JMK + "WoodMahogany", 8)
    for a in range(5):
        r = a * math.tau / 5
        p.box((0.16, 0.03, 0.03), (math.cos(r) * 0.07, math.sin(r) * 0.07, 1.68), JMK + "WoodMahogany", rot=(0, -28, math.degrees(r)))
    p.loft([(0.72, 0.13, -0.05, 0.17, 0.10), (1.25, 0.12, -0.05, 0.19, 0.10), (1.56, 0.10, -0.04, 0.16, 0.08), (1.66, 0.08, -0.03, 0.05, 0.04)], LIV + "CoatTan", sides=10)
    p.loft([(0.95, -0.14, 0.03, 0.14, 0.08), (1.45, -0.12, 0.03, 0.15, 0.08), (1.62, -0.09, 0.02, 0.05, 0.04)], LIV + "BookDark", sides=10)
    p.cyl(0.15, 0.025, (0, 0, 1.80), LIV + "BookDark", 12)
    p.cyl(0.085, 0.10, (0, 0, 1.85), LIV + "BookDark", 12)
    return p


@model("Office")
def LIV_StandFan():
    p = Part("LIV_StandFan")
    p.cyl(0.21, 0.04, (0, 0, 0.02), JMK + "PlasticBeige", 14)
    p.cyl(0.02, 1.1, (0, 0, 0.58), JMK + "SteelGray", 8)
    p.cyl(0.07, 0.17, (0, 0.05, 1.18), JMK + "PlasticBeige", 10, rot=(90, 0, 0))
    for r in (0.24, 0.15):
        for i in range(16):
            a, b = i * math.tau / 16, (i + 1) * math.tau / 16
            c = ((math.cos(a) + math.cos(b)) * r / 2, -0.07, 1.18 + (math.sin(a) + math.sin(b)) * r / 2)
            p.box((0.012, 0.012, r * 0.42), c, JMK + "SteelGray", rot=(0, -math.degrees((a + b) / 2), 0))
    for i in range(8):
        a = i * math.tau / 8
        p.box((0.23, 0.008, 0.008), (math.cos(a) * 0.12, -0.085, 1.18 + math.sin(a) * 0.12), JMK + "SteelGray", rot=(0, -math.degrees(a), 0))
    for i in range(3):
        a = i * math.tau / 3
        p.box((0.17, 0.01, 0.10), (math.cos(a) * 0.10, -0.05, 1.18 + math.sin(a) * 0.10), LIV + "BookBlue", rot=(18, -math.degrees(a), 0))
    return p


@model("Office")
def LIV_DeadPlant():
    p = Part("LIV_DeadPlant")
    p.cyl(0.13, 0.25, (0, 0, 0.125), LIV + "Terracotta", 10, r2=0.17)
    p.cyl(0.155, 0.02, (0, 0, 0.245), STA + "Soil", 10)
    for i in range(6):
        leaf(p, (0, 0, 0.24), i * 1.1, 0.30, 0.26, 0.035, LIV + "LeafDead", droop=3.5)
    p.box((0.16, 0.16, 0.003), (0.24, 0.1, 0.004), LIV + "LeafDead", rot=(0, 0, 30))
    p.box((0.11, 0.004, 0.08), (0, -0.165, 0.16), STA + "Paper", rot=(-8, 0, 3))
    return p


@model("Office")
def LIV_DeskLamp():
    """Green banker's lamp."""
    p = Part("LIV_DeskLamp")
    p.box((0.20, 0.13, 0.025), (0, 0, 0.0125), SHD + "Brass", bevel=0.008)
    p.cyl(0.011, 0.30, (0, 0, 0.17), SHD + "Brass", 8)
    p.box((0.27, 0.12, 0.085), (0, -0.02, 0.335), LIV + "LampGreen", bevel=0.03, taper=0.7)
    p.box((0.22, 0.08, 0.008), (0, -0.02, 0.290), LIV + "BulbWarm")
    return p


@model("Office")
def LIV_DeskJunk():
    """Everything that collects beside a keyboard."""
    p = Part("LIV_DeskJunk")
    for i, (x, y, m) in enumerate([(-0.10, 0.05, "MugRed"), (0.02, 0.10, "MugWhite"), (-0.02, -0.06, "MugBlue")]):
        p.cyl(0.040, 0.095, (x, y, 0.048), LIV + m, 10)
        p.cyl(0.034, 0.004, (x, y, 0.094), LIV + "Coffee", 10)
        p.box((0.030, 0.012, 0.05), (x + 0.05, y, 0.05), LIV + m)
    p.cyl(0.040, 0.10, (0.14, 0.08, 0.05), JMK + "TrimDark", 8)
    for i in range(5):
        p.cyl(0.005, 0.15, (0.13 + i * 0.007, 0.07 + (i % 3) * 0.012, 0.13), [STA + "Gold", STA + "Red", STA + "PosterBlue"][i % 3], 5, rot=(i * 5 - 10, i * 4 - 8, 0))
    p.box((0.17, 0.12, 0.05), (0.14, -0.08, 0.025), LIV + "CardboardDark", rot=(0, 0, 14))
    p.box((0.07, 0.07, 0.012), (-0.14, -0.08, 0.006), LIV + "StickyYellow", rot=(0, 0, 20))
    return p


@model("Office")
def LIV_PizzaBoxes():
    p = Part("LIV_PizzaBoxes")
    for i in range(3):
        p.box((0.36, 0.36, 0.045), (R.uniform(-.02, .02), R.uniform(-.02, .02), 0.023 + i * 0.047), LIV + "Cardboard", rot=(0, 0, R.uniform(-9, 9)))
    p.box((0.18, 0.18, 0.002), (0, 0, 0.141), STA + "Red", rot=(0, 0, 45))
    return p


@model("Office")
def LIV_MagazineTable():
    p = Part("LIV_MagazineTable")
    p.box((0.95, 0.55, 0.04), (0, 0, 0.40), SHD + "DarkWood", bevel=0.01)
    for x in (-0.42, 0.42):
        for y in (-0.22, 0.22):
            p.box((0.05, 0.05, 0.39), (x, y, 0.195), SHD + "DarkWood")
    for i, m in enumerate([STA + "Red", STA + "PosterBlue", LIV + "BookGreen", STA + "Gold", STA + "Paper"]):
        p.box((0.20, 0.27, 0.008), (-0.28 + i * 0.14, R.uniform(-.05, .05), 0.426 + i * 0.004), m, rot=(0, 0, R.uniform(-25, 25)))
    return p


# ----------------------------------------------------------------------
# Coldman Snacks: a loft with money
# ----------------------------------------------------------------------

@model("Loft")
def LIV_PendantLamp():
    """Hangs from Z=0 downwards."""
    p = Part("LIV_PendantLamp")
    p.cyl(0.05, 0.03, (0, 0, -0.015), LIV + "LampBlack", 10)
    p.cyl(0.007, 0.55, (0, 0, -0.29), LIV + "LampBlack", 5)
    p.cyl(0.055, 0.16, (0, 0, -0.62), LIV + "LampBlack", 10)
    p.loft([(-1.00, 0, 0, 0.30, 0.30), (-0.97, 0, 0, 0.295, 0.295), (-0.86, 0, 0, 0.25, 0.25), (-0.76, 0, 0, 0.15, 0.15), (-0.70, 0, 0, 0.06, 0.06)], LIV + "LampBlack", sides=16, square=2, cap=False)
    p.cyl(0.24, 0.02, (0, 0, -0.93), LIV + "BulbWarm", 16)
    for i in range(6):
        p.box((0.56, 0.010, 0.010), (0, 0, -1.02), LIV + "LampBlack", rot=(0, 0, i * 30))
    return p


@model("Loft")
def LIV_DuctStraight():
    """Two metres of spiral duct along X, centred."""
    p = Part("LIV_DuctStraight")
    p.cyl(0.27, 2.0, (0, 0, 0), LIV + "Duct", 16, rot=(0, 90, 0))
    for i in range(7):
        p.cyl(0.282, 0.022, (-0.9 + i * 0.3, 0, 0), LIV + "DuctDark", 16, rot=(0, 90, 0))
    p.box((0.03, 0.60, 0.03), (0.55, 0, -0.29), LIV + "LampBlack")
    for y in (-0.29, 0.29):
        p.cyl(0.008, 0.58, (0.55, y, 0.0), LIV + "LampBlack", 5)
    return p


@model("Loft")
def LIV_DuctVent():
    p = Part("LIV_DuctVent")
    p.cyl(0.13, 0.30, (0, 0, -0.33), LIV + "Duct", 12)
    p.box((0.44, 0.44, 0.08), (0, 0, -0.50), LIV + "Duct", bevel=0.02)
    for i in range(6):
        p.box((0.38, 0.015, 0.02), (0, -0.16 + i * 0.064, -0.545), LIV + "DuctDark", rot=(30, 0, 0))
    return p


def leafy(name, pot, stems, height, size, seed):
    p = Part(name)
    rng = random.Random(seed)
    if pot == "white":
        p.cyl(0.19, 0.42, (0, 0, 0.21), CSN + "DeskWhite", 14, r2=0.24)
    else:
        p.box((0.44, 0.44, 0.44), (0, 0, 0.22), pot, bevel=0.02)
    p.cyl(0.19, 0.03, (0, 0, 0.425), STA + "Soil", 12)
    for i in range(stems):
        a = i * 2.4 + rng.uniform(-.3, .3)
        lean = rng.uniform(0.05, 0.22)
        top = (math.cos(a) * lean, math.sin(a) * lean, height * rng.uniform(0.62, 1.0))
        p.cyl(0.011, top[2] - 0.40, (top[0] * 0.6, top[1] * 0.6, (top[2] + 0.42) / 2), STA + "Stem", 5, rot=(-math.degrees(lean * math.sin(a) * 0.6), math.degrees(lean * math.cos(a) * 0.6), 0))
        for k in range(3):
            leaf(p, (top[0] * (1 - k * .15), top[1] * (1 - k * .15), top[2] - k * 0.16), a + k * 2.2, size, size * 0.42, size * 0.30, [STA + "Leaf", STA + "LeafDark", LIV + "LeafLight"][(i + k) % 3], droop=2.6, rows=5)
    return p


@model("Loft")
def LIV_Monstera():
    return leafy("LIV_Monstera", "white", 7, 1.55, 0.46, 3)


@model("Loft")
def LIV_TallPlant():
    return leafy("LIV_TallPlant", STA + "Pot", 9, 2.15, 0.34, 8)


@model("Loft")
def LIV_PlanterBox():
    p = Part("LIV_PlanterBox")
    p.box((1.6, 0.36, 0.52), (0, 0, 0.26), LIV + "LampBlack", bevel=0.01)
    p.box((1.52, 0.30, 0.02), (0, 0, 0.515), STA + "Soil")
    rng = random.Random(5)
    for i in range(22):
        leaf(p, (-0.70 + i * 0.066, rng.uniform(-.08, .08), 0.50), rng.uniform(0, 6.3), rng.uniform(.16, .30), rng.uniform(.25, .55), 0.05, [STA + "Leaf", STA + "LeafDark", LIV + "LeafLight"][i % 3], droop=1.9, rows=4)
    return p


@model("Loft")
def LIV_PingPong():
    p = Part("LIV_PingPong")
    p.box((2.1, 1.2, 0.04), (0, 0, 0.76), LIV + "TableTeal", bevel=0.005)
    for y in (-0.585, 0, 0.585):
        p.box((2.1, 0.02, 0.003), (0, y, 0.782), STA + "White")
    for x in (-1.04, 1.04):
        p.box((0.02, 1.2, 0.003), (x, 0, 0.782), STA + "White")
    p.box((0.01, 1.30, 0.14), (0, 0, 0.85), LIV + "DuctDark")
    p.box((0.014, 1.30, 0.015), (0, 0, 0.92), STA + "White")
    for x in (-0.8, 0.8):
        p.box((0.05, 1.0, 0.05), (x, 0, 0.10), LIV + "LampBlack")
        for y in (-0.42, 0.42):
            p.box((0.05, 0.05, 0.74), (x, y, 0.37), LIV + "LampBlack")
    for x, y, m in ((-0.55, 0.25, STA + "Red"), (0.6, -0.3, STA + "Black")):
        p.cyl(0.08, 0.014, (x, y, 0.79), m, 12)
        p.box((0.03, 0.11, 0.02), (x, y - 0.12, 0.79), CSN + "PaleOak")
    p.cyl(0.02, 0.035, (-0.3, -0.2, 0.80), STA + "White", 8)
    return p


@model("Loft")
def LIV_Beanbag():
    p = Part("LIV_Beanbag")
    p.loft([(0, 0, 0, 0.36, 0.36), (0.14, 0, 0, 0.47, 0.46), (0.32, 0, 0.02, 0.43, 0.41), (0.50, 0, 0.12, 0.30, 0.24), (0.68, 0, 0.20, 0.16, 0.11), (0.72, 0, 0.21, 0.05, 0.04)], LIV + "Beanbag", sides=12, square=2.2)
    return p


@model("Loft")
def LIV_Scooter():
    p = Part("LIV_Scooter")
    p.box((0.62, 0.15, 0.035), (0, 0, 0.11), LIV + "LampBlack", bevel=0.01)
    p.box((0.50, 0.11, 0.004), (0, 0, 0.13), LIV + "TableTeal")
    for x in (-0.37, 0.40):
        p.cyl(0.085, 0.045, (x, 0, 0.085), STA + "Black", 14, rot=(90, 0, 0))
    p.cyl(0.02, 0.95, (0.36, 0, 0.60), CSN + "Aluminum", 8, rot=(0, -5, 0))
    p.cyl(0.016, 0.42, (0.318, 0, 1.06), LIV + "LampBlack", 8, rot=(90, 0, 0))
    return p


@model("Loft")
def LIV_KombuchaBar():
    """Three taps nobody asked for."""
    p = Part("LIV_KombuchaBar")
    p.box((1.3, 0.55, 0.90), (0, 0, 0.45), CSN + "BlackSteel", bevel=0.01)
    p.box((1.4, 0.62, 0.05), (0, 0, 0.925), CSN + "PaleOak", bevel=0.008)
    p.cyl(0.05, 0.36, (0, 0.05, 1.12), CSN + "Aluminum", 10)
    p.box((0.72, 0.09, 0.09), (0, 0.05, 1.32), CSN + "Aluminum", bevel=0.02)
    for x, m in ((-0.26, STA + "Gold"), (0, LIV + "StickyPink"), (0.26, STA + "Leaf")):
        p.cyl(0.014, 0.10, (x, -0.02, 1.28), CSN + "Aluminum", 6)
        p.box((0.05, 0.035, 0.17), (x, 0.0, 1.45), m, bevel=0.012)
    p.box((0.72, 0.20, 0.012), (0, -0.12, 0.956), CSN + "Aluminum")
    for i in range(6):
        p.cyl(0.034, 0.11, (0.46 + (i % 2) * 0.08, -0.12 + (i // 2) * 0.09, 1.005), CSN + "Glass", 8)
    for x in (-0.33, 0.33):
        p.box((0.58, 0.012, 0.74), (x, -0.281, 0.46), LIV + "DuctDark")
    return p


@model("Loft")
def LIV_WireShelf():
    p = Part("LIV_WireShelf")
    w, d, h = 1.3, 0.42, 1.9
    for x in (-w / 2, w / 2):
        for y in (-d / 2, d / 2):
            p.cyl(0.016, h, (x, y, h / 2), LIV + "LampBlack", 6)
    rng = random.Random(6)
    for z in (0.16, 0.62, 1.08, 1.54):
        p.box((w, d, 0.03), (0, 0, z), CSN + "PaleOak")
    book_row(p, -0.6, 0.05, 0, 1.095, 0.30, 0.22, rng)
    book_row(p, -0.1, 0.58, 0, 0.635, 0.30, 0.22, rng)
    p.box((0.42, 0.32, 0.24), (-0.36, 0, 0.755), LIV + "Cardboard")
    p.box((0.42, 0.32, 0.26), (0.34, 0, 0.305), LIV + "TableTeal", bevel=0.01)
    p.box((0.42, 0.32, 0.26), (-0.2, 0, 0.305), CSN + "DeskWhite", bevel=0.01)
    p.cyl(0.07, 0.13, (0.33, 0, 1.16), CSN + "DeskWhite", 10)
    for i in range(6):
        leaf(p, (0.33, 0, 1.20), i * 1.05, 0.17, 0.10, 0.035, LIV + "LeafLight", droop=3.3, rows=4)
    p.cyl(0.10, 0.24, (-0.35, 0, 1.68), SHD + "Brass", 8, r2=0.03)
    p.box((0.30, 0.03, 0.22), (0.22, 0.05, 1.67), STA + "Black", rot=(-8, 0, 0))
    return p


@model("Loft")
def LIV_Skateboard():
    p = Part("LIV_Skateboard")
    p.box((0.20, 0.018, 0.62), (0, 0, 0.40), LIV + "Beanbag", rot=(10, 0, 0), bevel=0.006)
    for z in (0.20, 0.60):
        for x in (-0.07, 0.07):
            p.cyl(0.026, 0.035, (x, -0.05 - (0.4 - z) * 0.17, z), STA + "White", 8, rot=(0, 90, 0))
    return p


# ----------------------------------------------------------------------
# Lobby and cafe
# ----------------------------------------------------------------------

@model("Cafe")
def LIV_BirdcageLamp():
    """Hangs from Z=0 downwards, as in the lobby photo."""
    p = Part("LIV_BirdcageLamp")
    w = LIV + "CageBronze"
    p.cyl(0.06, 0.05, (0, 0, -0.025), w, 10)
    p.cyl(0.010, 0.16, (0, 0, -0.12), w, 6)
    shape = [(-0.18, 0.07), (-0.25, 0.28), (-0.38, 0.45), (-0.56, 0.55), (-0.80, 0.60)]
    for i in range(28):
        a = i * math.tau / 28
        for (z0, r0), (z1, r1) in zip(shape, shape[1:]):
            m = ((r0 + r1) / 2, (z0 + z1) / 2)
            length = math.hypot(r1 - r0, z1 - z0)
            p.box((0.009, 0.009, length + 0.006), (math.cos(a) * m[0], math.sin(a) * m[0], m[1]), w, rot=(0, 0, math.degrees(a)) if False else (0, -math.degrees(math.atan2(r1 - r0, z0 - z1)) * math.cos(a), 0) if abs(math.sin(a)) < 0.01 else (math.degrees(math.atan2(r1 - r0, z0 - z1)) * math.sin(a), -math.degrees(math.atan2(r1 - r0, z0 - z1)) * math.cos(a), 0))
        p.cyl(0.013, 0.02, (math.cos(a) * 0.60, math.sin(a) * 0.60, -0.81), SHD + "Brass", 5)
    for z, r in ((-0.38, 0.45), (-0.80, 0.60)):
        for i in range(28):
            a = (i + 0.5) * math.tau / 28
            p.box((0.012, r * math.tau / 28 + 0.004, 0.012), (math.cos(a) * r, math.sin(a) * r, z), w, rot=(0, 0, math.degrees(a)))
    p.loft([(-0.62, 0, 0, 0.05, 0.05), (-0.58, 0, 0, 0.14, 0.14), (-0.48, 0, 0, 0.19, 0.19), (-0.38, 0, 0, 0.14, 0.14), (-0.34, 0, 0, 0.05, 0.05)], LIV + "GlobeGlow", sides=14, square=2)
    return p


@model("Cafe")
def LIV_EspressoMachine():
    p = Part("LIV_EspressoMachine")
    s, d = SHD + "BrushedSteel", STA + "Black"
    for x in (-0.44, 0.44):
        for y in (-0.2, 0.2):
            p.cyl(0.025, 0.07, (x, y, 0.035), d, 8)
    p.box((1.05, 0.56, 0.07), (0, 0, 0.10), d, bevel=0.01)
    p.box((1.02, 0.34, 0.26), (0, 0.09, 0.27), s, bevel=0.015)
    p.box((1.08, 0.56, 0.14), (0, 0, 0.45), s, bevel=0.03)
    p.box((0.96, 0.18, 0.012), (0, -0.18, 0.142), LIV + "DuctDark")
    for x in (-0.28, 0.0, 0.28):
        p.cyl(0.045, 0.07, (x, -0.17, 0.35), s, 10)
        p.box((0.035, 0.17, 0.025), (x, -0.28, 0.32), d, rot=(8, 0, 0))
    for x in (-0.47, 0.47):
        p.cyl(0.009, 0.24, (x, -0.24, 0.27), s, 6, rot=(-12, 0, 0))
    for i in range(9):
        p.cyl(0.040, 0.055, (-0.40 + i * 0.10, 0.08, 0.55), [LIV + "MugWhite", LIV + "MugRed", STA + "Black"][i % 3], 10)
    p.box((0.30, 0.006, 0.05), (0, -0.283, 0.46), STA + "Red")
    p.cyl(0.03, 0.01, (0.36, -0.285, 0.46), STA + "White", 10, rot=(90, 0, 0))
    return p


@model("Cafe")
def LIV_PastryCase():
    p = Part("LIV_PastryCase")
    w, d = 1.5, 0.60
    p.box((w, d, 0.05), (0, 0, 0.025), SHD + "BrushedSteel")
    p.box((w, d, 0.03), (0, 0, 0.545), SHD + "BrushedSteel")
    for x in (-w / 2 + 0.015, w / 2 - 0.015):
        p.box((0.02, d, 0.50), (x, 0, 0.29), CSN + "Glass")
    p.box((w - 0.04, 0.015, 0.50), (0, -d / 2 + 0.01, 0.29), CSN + "Glass")
    p.box((w - 0.06, d - 0.1, 0.015), (0, 0.02, 0.30), SHD + "WarmWood")
    rng = random.Random(9)
    for z in (0.055, 0.31):
        x = -0.64
        k = 0
        while x < 0.62:
            kind = (k + (z > 0.2) * 2) % 4
            for y in (-0.13, 0.08):
                if kind == 0:
                    p.loft([(z, x, y, .035, .035), (z + .05, x, y, .05, .05), (z + .08, x, y, .052, .052), (z + .11, x, y, .02, .02)], LIV + "Pastry", sides=8, square=2)
                elif kind == 1:
                    for q in range(3):
                        p.box((0.045, 0.06 + 0.02 * (q == 1), 0.05), (x - 0.04 + q * 0.04, y, z + 0.03), LIV + "Pastry", rot=(0, 0, (q - 1) * 24), bevel=0.014)
                elif kind == 2:
                    p.box((0.11, 0.09, 0.045), (x, y, z + 0.024), LIV + "Coffee", bevel=0.006)
                    p.box((0.11, 0.09, 0.012), (x, y, z + 0.052), LIV + "StickyPink")
                else:
                    p.cyl(0.055, 0.035, (x, y, z + 0.02), LIV + "Pastry", 10)
                    p.cyl(0.050, 0.012, (x, y, z + 0.042), rng.choice([LIV + "StickyPink", LIV + "Coffee", STA + "White"]), 10)
                    p.cyl(0.016, 0.016, (x, y, z + 0.044), LIV + "Cardboard", 6)
            x += 0.155
            k += 1
    return p


@model("Cafe")
def LIV_CounterClutter():
    """Cups, straws, syrups, milk and a tip jar. 1.3 m wide."""
    p = Part("LIV_CounterClutter")
    for i, n in enumerate((6, 4, 7)):
        for k in range(n):
            p.cyl(0.036, 0.05, (-0.58 + i * 0.10, 0.06, 0.03 + k * 0.024), LIV + "MugWhite" if i != 1 else LIV + "Cardboard", 10, r2=0.044)
    p.cyl(0.05, 0.15, (-0.22, 0.02, 0.075), LIV + "Cardboard", 10)
    for i in range(8):
        a = i * 0.8
        p.cyl(0.005, 0.24, (-0.22 + math.cos(a) * 0.025, 0.02 + math.sin(a) * 0.025, 0.17), STA + "Red" if i % 2 else STA + "White", 5, rot=(math.sin(a) * 9, math.cos(a) * 9, 0))
    for i, m in enumerate((LIV + "Coffee", STA + "Gold", STA + "Red", LIV + "BookGreen")):
        x = -0.04 + i * 0.09
        p.cyl(0.034, 0.20, (x, 0.08, 0.10), m, 8)
        p.cyl(0.012, 0.07, (x, 0.08, 0.235), STA + "Black", 6)
        p.box((0.05, 0.012, 0.012), (x + 0.02, 0.08, 0.27), STA + "Black")
    for x in (0.34, 0.44):
        p.box((0.085, 0.085, 0.22), (x, 0.06, 0.11), LIV + "MugWhite", taper=0.7, bevel=0.012)
        p.cyl(0.022, 0.03, (x, 0.06, 0.235), STA + "PosterBlue", 8)
    p.cyl(0.06, 0.16, (0.58, -0.04, 0.08), CSN + "Glass", 12)
    for i in range(6):
        p.box((0.05, 0.03, 0.008), (0.58, -0.04, 0.02 + i * 0.012), STA + "Gold" if i % 2 else LIV + "BankNote", rot=(0, 0, i * 40))
    return p


@model("Cafe")
def LIV_LetterBoard():
    """Empty black felt board in an oak frame. Words are added in Unity. Back at Y=0."""
    p = Part("LIV_LetterBoard")
    p.box((0.80, 0.03, 1.10), (0, -0.015, 0), LIV + "FeltBlack")
    for i in range(18):
        p.box((0.78, 0.004, 0.006), (0, -0.031, -0.50 + i * 0.059), STA + "Black")
    for x in (-0.41, 0.41):
        p.box((0.04, 0.05, 1.18), (x, -0.025, 0), CSN + "PaleOak")
    for z in (-0.57, 0.57):
        p.box((0.86, 0.05, 0.04), (0, -0.025, z), CSN + "PaleOak")
    return p


@model("Cafe")
def LIV_StoneColumn():
    p = Part("LIV_StoneColumn")
    p.box((0.62, 0.62, 0.30), (0, 0, 0.15), LIV + "GraniteDark", bevel=0.01)
    for i in range(3):
        p.box((0.52, 0.52, 0.86), (0, 0, 0.74 + i * 0.88), LIV + "Sandstone", bevel=0.012)
    p.box((0.62, 0.62, 0.10), (0, 0, 2.90), LIV + "CageBronze", bevel=0.01)
    return p


@model("Cafe")
def LIV_Banquette():
    p = Part("LIV_Banquette")
    p.box((2.4, 0.60, 0.34), (0, 0, 0.17), SHD + "DarkWood")
    for i in range(3):
        p.box((0.78, 0.58, 0.12), (-0.8 + i * 0.8, -0.01, 0.40), LIV + "LeatherOlive", bevel=0.03)
        p.box((0.78, 0.12, 0.44), (-0.8 + i * 0.8, 0.25, 0.68), LIV + "LeatherOlive", rot=(-8, 0, 0), bevel=0.03)
    for x, m, a in ((-0.95, LIV + "CoatTan", 12), (-0.66, LIV + "Terracotta", -14), (0.9, LIV + "LeafLight", 10)):
        p.box((0.36, 0.11, 0.34), (x, 0.10, 0.63), m, rot=(-18, a, 0), bevel=0.05)
    return p


@model("Cafe")
def LIV_FoldingChair():
    p = Part("LIV_FoldingChair")
    for x in (-0.19, 0.19):
        p.box((0.025, 0.025, 0.98), (x, 0.04, 0.45), LIV + "LampBlack", rot=(-18, 0, 0))
        p.box((0.025, 0.025, 0.58), (x * 0.9, 0.02, 0.24), LIV + "LampBlack", rot=(38, 0, 0))
    for i in range(5):
        p.box((0.40, 0.062, 0.018), (0, -0.16 + i * 0.075, 0.46), CSN + "PaleOak")
    for i in range(2):
        p.box((0.40, 0.018, 0.07), (0, 0.17 + i * 0.03, 0.76 + i * 0.10), CSN + "PaleOak", rot=(-18, 0, 0))
    return p


@model("Cafe")
def LIV_CupBasket():
    p = Part("LIV_CupBasket")
    p.box((0.46, 0.36, 0.40), (0, 0, 0.20), LIV + "FeltBlack", bevel=0.02, taper=1.12)
    for i in range(5):
        p.box((0.47 + i * 0.011, 0.37 + i * 0.009, 0.012), (0, 0, 0.06 + i * 0.075), STA + "Black")
    rng = random.Random(2)
    for i in range(10):
        p.cyl(0.034, 0.10, (rng.uniform(-.15, .15), rng.uniform(-.1, .1), 0.41), LIV + "MugWhite" if i % 3 else LIV + "Cardboard", 8, rot=(rng.uniform(-70, 70), rng.uniform(-70, 70), 0), r2=0.042)
    return p


@model("Cafe")
def LIV_NewspaperRack():
    p = Part("LIV_NewspaperRack")
    for x in (-0.28, 0.28):
        p.box((0.03, 0.34, 0.03), (x, 0, 0.02), LIV + "LampBlack")
        p.box((0.03, 0.03, 1.15), (x, 0.06, 0.58), LIV + "LampBlack", rot=(-7, 0, 0))
    for i in range(4):
        z = 0.20 + i * 0.27
        p.box((0.56, 0.14, 0.015), (0, -0.02 + i * 0.02, z), LIV + "LampBlack", rot=(20, 0, 0))
        for k in range(3):
            p.box((0.50, 0.012, 0.24), (0, -0.05 + i * 0.02 + k * 0.022, z + 0.12), STA + "Paper" if k else LIV + "Newsprint", rot=(-14, 0, 0))
        p.box((0.42, 0.004, 0.06), (0, -0.088 + i * 0.02, z + 0.17), STA + "Ink", rot=(-14, 0, 0))
    return p


@model("Cafe")
def LIV_RopePosts():
    p = Part("LIV_RopePosts")
    for x in (-0.75, 0.75):
        p.cyl(0.15, 0.03, (x, 0, 0.015), SHD + "Brass", 14)
        p.cyl(0.022, 0.92, (x, 0, 0.47), SHD + "Brass", 8)
        p.cyl(0.04, 0.05, (x, 0, 0.94), SHD + "Brass", 10)
    for i in range(10):
        a, b = -0.73 + i * 0.146, -0.73 + (i + 1) * 0.146
        za, zb = 0.86 - 0.24 * (1 - (a / 0.73) ** 2), 0.86 - 0.24 * (1 - (b / 0.73) ** 2)
        p.box((math.hypot(b - a, zb - za) + 0.015, 0.035, 0.035), ((a + b) / 2, 0, (za + zb) / 2), STA + "Red", rot=(0, -math.degrees(math.atan2(zb - za, b - a)), 0))
    return p


@model("Cafe")
def LIV_Luggage():
    p = Part("LIV_Luggage")
    p.box((0.40, 0.24, 0.58), (-0.15, 0, 0.34), LIV + "TableTeal", bevel=0.03)
    for i in range(4):
        p.box((0.012, 0.25, 0.54), (-0.27 + i * 0.08, 0, 0.34), LIV + "DuctDark")
    p.box((0.22, 0.02, 0.22), (-0.15, 0.10, 0.72), LIV + "LampBlack")
    p.loft([(0, 0.24, 0, 0.17, 0.12), (0.22, 0.24, 0, 0.18, 0.13), (0.40, 0.24, 0.02, 0.14, 0.09), (0.45, 0.24, 0.02, 0.05, 0.03)], LIV + "CoatTan", sides=10)
    return p


# ----------------------------------------------------------------------
# Plant room and corridor
# ----------------------------------------------------------------------

@model("Plant")
def LIV_Boiler():
    p = Part("LIV_Boiler")
    p.box((0.62, 0.62, 1.20), (0, 0, 0.62), LIV + "BoilerTaupe", bevel=0.02)
    p.box((0.64, 0.64, 0.05), (0, 0, 0.025), STA + "Black")
    p.box((0.40, 0.16, 0.06), (0, -0.26, 1.24), STA + "Black", rot=(25, 0, 0), bevel=0.01)
    p.box((0.14, 0.06, 0.015), (0, -0.27, 1.275), JMK + "EmissiveGreen", rot=(25, 0, 0))
    p.box((0.18, 0.006, 0.05), (0, -0.312, 0.92), STA + "White")
    pipe(p, [(0.31, 0.1, 0.55), (0.48, 0.1, 0.55), (0.48, 0.1, 1.4), (0.48, 0.1, 3.0)], 0.06, LIV + "PipeGrey")
    pipe(p, [(-0.1, 0.22, 1.2), (-0.1, 0.22, 3.0)], 0.06, LIV + "PipeGrey")
    return p


@model("Plant")
def LIV_GreenTank():
    p = Part("LIV_GreenTank")
    p.cyl(0.24, 0.10, (0, 0, 0.05), LIV + "TankGreen", 16)
    p.loft([(0.10, 0, 0, .18, .18), (0.18, 0, 0, .29, .29), (0.30, 0, 0, .31, .31), (1.02, 0, 0, .31, .31), (1.14, 0, 0, .28, .28), (1.22, 0, 0, .16, .16), (1.25, 0, 0, .05, .05)], LIV + "TankGreen", sides=16, square=2)
    p.box((0.12, 0.006, 0.16), (0, -0.312, 0.72), STA + "White")
    pipe(p, [(0, 0, 1.22), (0, 0, 1.50), (0.5, 0, 1.50)], 0.03, LIV + "PipeCopper")
    return p


@model("Plant")
def LIV_WaterHeater():
    p = Part("LIV_WaterHeater")
    p.cyl(0.42, 0.06, (0, 0, 0.03), STA + "Black", 18)
    p.cyl(0.40, 1.90, (0, 0, 1.01), LIV + "HeaterCream", 18)
    p.cyl(0.41, 0.06, (0, 0, 1.97), STA + "Black", 18)
    p.box((0.30, 0.02, 0.15), (0, -0.405, 1.62), STA + "Black", bevel=0.005)
    p.box((0.20, 0.006, 0.045), (0, -0.418, 1.62), STA + "White")
    p.box((0.12, 0.02, 0.30), (0.12, -0.392, 1.1), STA + "White")
    for z in (0.45, 1.25):
        p.cyl(0.055, 0.16, (-0.28, -0.36, z), LIV + "PipeWhite", 10, rot=(90, 0, 0))
    pipe(p, [(-0.28, -0.46, 0.45), (-0.28, -0.46, 1.25), (-0.28, -0.46, 2.2), (-0.28, 0.1, 2.2), (-0.28, 0.1, 3.0)], 0.055, LIV + "PipeWhite")
    for z in (0.8, 1.8):
        p.box((0.10, 0.05, 0.05), (-0.28, -0.53, z), STA + "Red")
    pipe(p, [(0.15, 0, 1.95), (0.15, 0, 3.0)], 0.06, LIV + "PipeWhite")
    return p


@model("Plant")
def LIV_PipeManifold():
    """The wall of white pipes. Back at Y=0, 2.6 m wide, stands on the floor."""
    p = Part("LIV_PipeManifold")
    w = LIV + "PipeWhite"
    pipe(p, [(-1.25, -0.16, 1.95), (1.25, -0.16, 1.95)], 0.055, w)
    pipe(p, [(-1.25, -0.16, 1.05), (1.25, -0.16, 1.05)], 0.055, w)
    for i in range(9):
        x = -1.1 + i * 0.275
        pipe(p, [(x, -0.16, 1.05), (x, -0.16, 1.55)], 0.036, w)
        pipe(p, [(x, -0.16, 1.95), (x, -0.16, 3.0)], 0.036, w)
        p.box((0.085, 0.13, 0.13), (x, -0.19, 2.22), STA + "Red" if i % 3 else LIV + "TankGreen", bevel=0.015)
        p.cyl(0.022, 0.07, (x, -0.27, 2.22), STA + "Black", 8, rot=(90, 0, 0))
        p.box((0.05, 0.02, 0.015), (x, -0.21, 1.72), STA + "PosterBlue")
        p.box((0.07, 0.008, 0.05), (x + 0.07, -0.205, 1.32), STA + "Paper")
        p.cyl(0.02, 0.32, (x, -0.16, 1.72), LIV + "PipeCopper", 6)
    for z in (0.35, 0.50):
        pipe(p, [(-1.3, -0.14, z), (1.3, -0.14, z)], 0.05, w)
    pipe(p, [(-1.25, -0.16, 1.05), (-1.25, -0.16, 0.50)], 0.05, w)
    return p


@model("Plant")
def LIV_AirHandler():
    p = Part("LIV_AirHandler")
    p.box((1.0, 0.85, 0.45), (0, 0, 0.225), LIV + "Duct", bevel=0.01)
    p.box((1.0, 0.85, 1.35), (0, 0, 1.13), LIV + "HeaterCream", bevel=0.015)
    for z in (0.95, 1.48):
        p.box((0.96, 0.01, 0.012), (0, -0.43, z), LIV + "DuctDark")
    for x in (-0.24, -0.08):
        p.box((0.14, 0.006, 0.20), (x, -0.43, 1.66), STA + "Paper")
    p.box((0.98, 0.83, 0.02), (0, 0, 1.82), LIV + "DuctDark")
    p.box((0.80, 0.70, 1.15), (0, 0.02, 2.4), LIV + "Foil", bevel=0.05)
    for z in (2.1, 2.5, 2.8):
        p.box((0.83, 0.73, 0.03), (0, 0.02, z), LIV + "Duct")
    pipe(p, [(0.40, -0.47, 2.9), (0.40, -0.47, 0.75), (-0.30, -0.47, 0.75), (-0.30, -0.47, 0.30)], 0.035, STA + "Black")
    pipe(p, [(0.33, -0.46, 2.9), (0.33, -0.46, 0.83), (-0.22, -0.46, 0.83)], 0.012, LIV + "PipeCopper", 5)
    return p


@model("Plant")
def LIV_UtilitySink():
    p = Part("LIV_UtilitySink")
    s = SHD + "BrushedSteel"
    for x in (-0.38, 0.38):
        for y in (-0.22, 0.22):
            p.cyl(0.02, 0.60, (x, y, 0.30), s, 6)
    p.box((0.90, 0.58, 0.03), (0, 0, 0.60), s)
    for x in (-0.44, 0.44):
        p.box((0.025, 0.58, 0.34), (x, 0, 0.77), s)
    for y in (-0.28, 0.28):
        p.box((0.90, 0.025, 0.34), (0, y, 0.77), s)
    p.box((0.90, 0.03, 0.20), (0, 0.29, 1.02), s)
    pipe(p, [(0, 0.25, 1.05), (0, 0.25, 1.28), (0, 0.02, 1.28), (0, 0.02, 1.18)], 0.016, s, 6)
    for x, m in ((-0.10, STA + "PosterBlue"), (0.10, STA + "Red")):
        p.cyl(0.03, 0.03, (x, 0.24, 1.10), m, 8, rot=(90, 0, 0))
    return p


@model("Plant")
def LIV_ControlBoxes():
    """Green zone controllers and a red alarm. Back at Y=0."""
    p = Part("LIV_ControlBoxes")
    for i in range(3):
        z = 0.42 - i * 0.42
        p.box((0.34, 0.08, 0.24), (0, -0.04, z), LIV + "TankGreen", bevel=0.01)
        p.box((0.20, 0.01, 0.09), (0.03, -0.085, z + 0.03), STA + "Paper")
        p.box((0.02, 0.01, 0.02), (-0.12, -0.085, z + 0.05), JMK + "EmissiveGreen")
        p.box((0.10, 0.06, 0.17), (0, -0.03, z - 0.21), LIV + "PipeGrey")
    p.box((0.22, 0.07, 0.28), (-0.42, -0.035, 0.40), STA + "Red", bevel=0.01)
    p.box((0.13, 0.01, 0.07), (-0.42, -0.072, 0.46), JMK + "EmissiveAmber")
    p.box((0.30, 0.08, 0.22), (-0.42, -0.04, 0.0), STA + "PosterBlue", bevel=0.01)
    return p


@model("Plant")
def LIV_MopBucket():
    p = Part("LIV_MopBucket")
    p.box((0.44, 0.30, 0.28), (0, 0, 0.20), STA + "Gold", taper=1.15, bevel=0.015)
    for x in (-0.17, 0.17):
        for y in (-0.11, 0.11):
            p.cyl(0.035, 0.03, (x, y, 0.035), STA + "Black", 8, rot=(90, 0, 0))
    p.box((0.18, 0.26, 0.14), (-0.13, 0, 0.40), STA + "Gold", bevel=0.01)
    p.cyl(0.013, 1.25, (0.09, 0, 0.82), SHD + "WarmWood", 6, rot=(0, 9, 0))
    p.loft([(0.16, 0.0, 0, 0.09, 0.07), (0.30, 0.01, 0, 0.05, 0.04)], STA + "Paper", sides=8)
    return p


@model("Plant")
def LIV_StepLadder():
    p = Part("LIV_StepLadder")
    for s, lean in ((-1, 14), (1, -14)):
        for x in (-0.22, 0.22):
            p.box((0.04, 0.035, 1.78), (x, s * 0.21, 0.87), STA + "Gold" if s < 0 else CSN + "Aluminum", rot=(-lean, 0, 0))
    for i in range(6):
        p.box((0.42, 0.08, 0.025), (0, -0.37 + i * 0.066, 0.25 + i * 0.265), CSN + "Aluminum")
    p.box((0.46, 0.14, 0.05), (0, 0, 1.75), STA + "Gold")
    return p


@model("Plant")
def LIV_HandTruck():
    p = Part("LIV_HandTruck")
    for x in (-0.16, 0.16):
        p.box((0.035, 0.035, 1.25), (x, 0.06, 0.70), STA + "Red", rot=(-8, 0, 0))
        p.cyl(0.11, 0.05, (x * 1.3, 0.10, 0.11), STA + "Black", 12, rot=(0, 90, 0))
    for z in (0.45, 0.85, 1.28):
        p.box((0.34, 0.03, 0.035), (0, 0.06 + (z - 0.7) * 0.14, z), STA + "Red")
    p.box((0.38, 0.24, 0.02), (0, -0.14, 0.03), CSN + "Aluminum")
    bankers_box(p, (0, -0.15, 0.04), 3)
    bankers_box(p, (0.01, -0.13, 0.33), -4)
    return p


@model("Plant")
def LIV_TrashBags():
    p = Part("LIV_TrashBags")
    for x, y, s in ((0, 0, 1), (0.42, 0.08, 0.85), (0.18, -0.30, 0.75)):
        p.loft([(0, x, y, .24 * s, .22 * s), (.16 * s, x, y, .30 * s, .28 * s), (.36 * s, x, y, .24 * s, .23 * s), (.48 * s, x, y, .07 * s, .07 * s), (.56 * s, x, y, .10 * s, .09 * s)], LIV + "FeltBlack", sides=10, square=2.1)
    return p


@model("Plant")
def LIV_FireHose():
    """Back at Y=0."""
    p = Part("LIV_FireHose")
    p.box((0.72, 0.20, 0.82), (0, -0.10, 0), STA + "Red", bevel=0.01)
    p.box((0.60, 0.01, 0.68), (0, -0.203, 0), CSN + "Glass")
    for r in (0.24, 0.18, 0.12):
        p.cyl(r, 0.05, (0, -0.17, 0), LIV + "HoseWhite" if r != 0.18 else STA + "Paper", 16, rot=(90, 0, 0))
    p.cyl(0.05, 0.07, (0, -0.175, 0), SHD + "Brass", 8, rot=(90, 0, 0))
    return p


@model("Plant")
def LIV_CableReel():
    p = Part("LIV_CableReel")
    for x in (-0.24, 0.24):
        p.cyl(0.40, 0.04, (x, 0, 0.40), SHD + "WarmWood", 16, rot=(0, 90, 0))
    p.cyl(0.27, 0.44, (0, 0, 0.40), STA + "Black", 14, rot=(0, 90, 0))
    return p


# ----------------------------------------------------------------------
# The street behind the building
# ----------------------------------------------------------------------

def facade(name, wide, floors, wall, trim, seed, shop=True, escape=True):
    """Front of a building: a wall with real window holes drawn as frames, sills and glass. 3.2 m floors, ground at Z=0."""
    p = Part(name)
    rng = random.Random(seed)
    fh, deep = 3.2, 9.0
    h = floors * fh + 0.6
    p.box((wide, deep, h), (0, deep / 2, h / 2), wall)
    p.box((wide + 0.5, 0.6, 0.35), (0, -0.1, h - 0.1), trim)
    p.box((wide + 0.25, 0.4, 0.18), (0, -0.08, h - 0.55), trim)
    for x in (-wide / 2 + 0.25, wide / 2 - 0.25):
        p.box((0.5, 0.16, h - 0.6), (x, -0.06, h / 2), trim)
    n = int((wide - 1.0) // 2.0)
    for f in range(1 if shop else 0, floors):
        z = f * fh + 1.75
        p.box((wide - 1, 0.10, 0.12), (0, -0.04, f * fh + 0.45), trim)
        for i in range(n):
            x = (i - (n - 1) / 2) * 2.0
            glass = rng.choice([LIV + "WinDark", LIV + "WinDark", LIV + "WinBlue", LIV + "WinLit", LIV + "WinLit2"])
            p.box((1.05, 0.05, 1.65), (x, -0.01, z), glass)
            for dx in (-0.56, 0.56):
                p.box((0.09, 0.12, 1.75), (x + dx, -0.05, z), trim)
            p.box((1.21, 0.12, 0.10), (x, -0.05, z + 0.86), trim)
            p.box((1.05, 0.07, 0.06), (x, -0.04, z), trim)
            p.box((1.35, 0.26, 0.10), (x, -0.10, z - 0.88), trim)
            r = rng.random()
            if r < 0.16:
                p.box((0.72, 0.52, 0.44), (x, -0.24, z - 0.58), LIV + "ACUnit", bevel=0.02)
                p.box((0.62, 0.01, 0.30), (x, -0.505, z - 0.58), LIV + "DuctDark")
            elif r < 0.30:
                p.box((1.0, 0.02, rng.uniform(0.3, 1.1)), (x, -0.045, z + 0.45), LIV + "BlindGrey")
            elif r < 0.40:
                p.box((1.0, 0.22, 0.18), (x, -0.20, z - 0.74), LIV + "Terracotta")
                for k in range(4):
                    leaf(p, (x - 0.35 + k * 0.23, -0.20, z - 0.66), k * 1.9, 0.16, 0.20, 0.07, STA + "Leaf", rows=3)
    if shop:
        p.box((wide - 1.2, 0.06, 2.2), (0, -0.03, 1.35), LIV + "WinLit")
        for i in range(5):
            p.box((0.10, 0.12, 2.3), ((i - 2) * (wide - 1.2) / 4, -0.07, 1.35), trim)
        p.box((wide - 0.6, 0.30, 0.55), (0, -0.14, 2.85), LIV + "FeltBlack")
        for i in range(8):
            w = (wide - 1.0) / 8
            p.box((w, 1.1, 0.05), ((i - 3.5) * w, -0.65, 2.35), LIV + "Terracotta" if i % 2 else STA + "White", rot=(24, 0, 0))
    if escape:
        ex = (n // 2 - (n - 1) / 2) * 2.0
        for f in range(1, floors):
            z = f * fh + 0.55
            p.box((3.4, 1.0, 0.06), (ex, -0.55, z), STA + "Black")
            for y, s in ((-1.03, 3.4),):
                for dz in (0.5, 0.95):
                    p.box((s, 0.04, 0.04), (ex, y, z + dz), STA + "Black")
            for k in range(8):
                p.box((0.03, 0.03, 0.95), (ex - 1.7 + k * 0.486, -1.03, z + 0.48), STA + "Black")
            if f < floors - 1:
                p.box((0.06, 0.45, math.hypot(fh, 2.2)), (ex, -0.60, z + fh / 2), STA + "Black", rot=(0, 34.5 if f % 2 else -34.5, 0))
    return p


@model("Street")
def OUT_BrickBlock():
    return facade("OUT_BrickBlock", 14, 12, LIV + "BrickRed", LIV + "Limestone", 21)


@model("Street")
def OUT_TanBlock():
    return facade("OUT_TanBlock", 12, 9, LIV + "BrickTan", LIV + "CageBronze", 33)


@model("Street")
def OUT_GreyBlock():
    return facade("OUT_GreyBlock", 16, 15, LIV + "Limestone", LIV + "BlindGrey", 44, escape=False)


@model("Street")
def OUT_BrownBlock():
    return facade("OUT_BrownBlock", 11, 11, LIV + "BrickBrown", LIV + "Sandstone", 55)


@model("Street")
def OUT_GlassBlock():
    p = Part("OUT_GlassBlock")
    w, d, n = 18, 14, 19
    h = n * 3.4
    p.box((w, d, h), (0, d / 2, h / 2), LIV + "WinBlue")
    for f in range(n + 1):
        p.box((w + 0.3, d + 0.3, 0.55), (0, d / 2, f * 3.4 + 0.1), LIV + "ACUnit")
    for i in range(13):
        p.box((0.14, 0.2, h), (-w / 2 + i * w / 12, -0.05, h / 2), LIV + "DuctDark")
    rng = random.Random(7)
    for f in range(1, n):
        for i in range(12):
            if rng.random() < 0.28:
                p.box((w / 12 - 0.2, 0.05, 2.6), (-w / 2 + (i + 0.5) * w / 12, -0.02, f * 3.4 + 1.9), LIV + ("WinLit" if rng.random() < .6 else "WinLit2"))
    return p


@model("Street")
def OUT_WaterTower():
    p = Part("OUT_WaterTower")
    for x in (-0.9, 0.9):
        for y in (-0.9, 0.9):
            p.box((0.12, 0.12, 2.4), (x, y, 1.2), STA + "Black", rot=(y * 3, -x * 3, 0))
    for z in (0.7, 1.7):
        for y in (-0.92, 0.92):
            p.box((1.9, 0.07, 0.07), (0, y, z), STA + "Black")
            p.box((0.07, 1.9, 0.07), (y, 0, z), STA + "Black")
    p.cyl(1.35, 0.12, (0, 0, 2.44), SHD + "DarkWood", 14)
    p.cyl(1.25, 2.5, (0, 0, 3.72), LIV + "TankWood", 14)
    for z in (2.9, 3.6, 4.4):
        p.cyl(1.28, 0.06, (0, 0, z), STA + "Black", 14)
    p.cyl(1.40, 0.95, (0, 0, 5.42), SHD + "DarkWood", 14, r2=0.05)
    return p


@model("Street")
def OUT_RoofStuff():
    p = Part("OUT_RoofStuff")
    p.box((2.6, 2.2, 2.4), (-2.6, 0, 1.2), LIV + "BrickTan")
    p.box((2.9, 2.5, 0.16), (-2.6, 0, 2.46), LIV + "CageBronze")
    p.box((0.9, 0.06, 1.9), (-2.6, -1.12, 0.98), LIV + "TankGreen")
    for x in (0.3, 2.1):
        p.box((1.5, 1.3, 1.1), (x, 0.2, 0.65), LIV + "ACUnit", bevel=0.03)
        p.cyl(0.5, 0.10, (x, 0.2, 1.23), LIV + "DuctDark", 14)
    p.cyl(0.03, 3.6, (3.4, 0.6, 1.8), STA + "Black", 5)
    for z, w in ((2.6, 1.0), (3.0, 0.8), (3.4, 0.6)):
        p.box((w, 0.03, 0.03), (3.4, 0.6, z), STA + "Black")
    p.cyl(0.42, 0.10, (3.4, -0.9, 0.95), STA + "White", 12, rot=(60, 0, 0), r2=0.1)
    p.cyl(0.04, 0.9, (3.4, -0.8, 0.45), STA + "Black", 6)
    return p


@model("Street")
def OUT_Billboard():
    """Blank board on a roof frame. 9 x 4 m. The advert is added in Unity."""
    p = Part("OUT_Billboard")
    for x in (-3.6, -1.2, 1.2, 3.6):
        p.box((0.16, 0.16, 6.2), (x, 0.3, 3.1), STA + "Black")
        p.box((0.12, 0.12, 3.6), (x, 1.2, 1.55), STA + "Black", rot=(28, 0, 0))
    p.box((9.3, 0.24, 4.3), (0, 0, 4.4), STA + "Black")
    p.box((9.0, 0.02, 4.0), (0, -0.13, 4.4), STA + "Paper")
    p.box((9.3, 0.7, 0.06), (0, -0.45, 2.2), STA + "Black")
    for x in (-3, 0, 3):
        p.box((0.05, 0.9, 0.05), (x, -0.6, 6.75), STA + "Black")
        p.box((0.5, 0.2, 0.12), (x, -1.05, 6.7), LIV + "BulbWarm")
    return p


def car(name, paint, taxi=False, van=False):
    p = Part(name)
    long, tall = (4.9, 1.0) if van else (4.4, 0.62)
    p.box((1.78, long, 0.55), (0, 0, 0.58), paint, bevel=0.08)
    p.box((1.62, long * (0.72 if van else 0.52), tall), (0, long * (0.10 if van else 0.06), 0.84 + tall / 2), LIV + "WinDark", taper=0.94 if van else 0.80, bevel=0.05)
    p.box((1.48 if van else 1.34, long * (0.68 if van else 0.38), 0.05), (0, long * (0.10 if van else 0.06), 0.85 + tall), paint)
    if van:
        p.box((1.66, long * 0.50, 0.92), (0, long * 0.22, 1.30), paint)
    for x in (-0.82, 0.82):
        for y in (-long * 0.31, long * 0.31):
            p.cyl(0.33, 0.22, (x, y, 0.33), STA + "Black", 12, rot=(0, 90, 0))
            p.cyl(0.17, 0.24, (x, y, 0.33), CSN + "Aluminum", 8, rot=(0, 90, 0))
    for x in (-0.62, 0.62):
        p.box((0.34, 0.05, 0.14), (x, -long / 2 - 0.01, 0.66), LIV + "BulbWarm")
        p.box((0.34, 0.05, 0.14), (x, long / 2 + 0.01, 0.70), JMK + "EmissiveRed")
    if taxi:
        p.box((0.50, 0.20, 0.17), (0, 0.25, 1.60), LIV + "BulbWarm")
        for x in (-0.895, 0.895):
            for i in range(8):
                p.box((0.01, 0.15, 0.08), (x, -1.2 + i * 0.30, 0.74), STA + "Black")
    return p


@model("Street")
def OUT_Taxi():
    return car("OUT_Taxi", LIV + "TaxiYellow", taxi=True)


@model("Street")
def OUT_CarBlue():
    return car("OUT_CarBlue", LIV + "CarBlue")


@model("Street")
def OUT_CarGrey():
    return car("OUT_CarGrey", LIV + "CarGrey")


@model("Street")
def OUT_Van():
    return car("OUT_Van", STA + "White", van=True)


@model("Street")
def OUT_StreetTree():
    p = Part("OUT_StreetTree")
    p.box((1.3, 1.3, 0.12), (0, 0, 0.06), STA + "Soil")
    p.cyl(0.13, 2.6, (0, 0, 1.3), SHD + "DarkWood", 7, r2=0.09)
    for x, y, z, r, m in ((0, 0, 3.7, 1.35, "Leaf"), (0.7, 0.3, 3.2, 0.95, "LeafDark"), (-0.6, -0.4, 3.3, 1.0, "LeafDark"), (0.1, -0.3, 4.6, 0.9, "Leaf")):
        p.loft([(z - r, x, y, r * .25, r * .25), (z - r * .6, x, y, r * .8, r * .8), (z, x, y, r, r), (z + r * .6, x, y, r * .78, r * .78), (z + r, x, y, r * .2, r * .2)], STA + m, sides=8, square=2)
    return p


@model("Street")
def OUT_StreetLamp():
    p = Part("OUT_StreetLamp")
    p.cyl(0.16, 0.5, (0, 0, 0.25), STA + "Black", 8, r2=0.10)
    p.cyl(0.07, 5.6, (0, 0, 2.9), STA + "Black", 8)
    p.box((0.08, 1.7, 0.08), (0, -0.8, 5.7), STA + "Black")
    p.box((0.28, 0.66, 0.14), (0, -1.6, 5.68), STA + "Black")
    p.box((0.22, 0.54, 0.03), (0, -1.6, 5.60), LIV + "BulbWarm")
    return p


@model("Street")
def OUT_Dumpster():
    p = Part("OUT_Dumpster")
    p.box((2.2, 1.3, 1.1), (0, 0, 0.70), LIV + "TankGreen", bevel=0.02, taper=1.06)
    p.box((1.12, 1.36, 0.06), (-0.58, 0, 1.29), STA + "Black", rot=(-4, 0, 0))
    p.box((1.12, 1.36, 0.06), (0.58, 0.45, 1.68), STA + "Black", rot=(-58, 0, 0))
    for x in (-0.9, 0.9):
        p.cyl(0.10, 0.10, (x, -0.5, 0.10), STA + "Black", 8, rot=(0, 90, 0))
        p.cyl(0.10, 0.10, (x, 0.5, 0.10), STA + "Black", 8, rot=(0, 90, 0))
    return p


@model("Street")
def OUT_Clothesline():
    """Ten metres of somebody's laundry, along X."""
    p = Part("OUT_Clothesline")
    rng = random.Random(3)
    for i in range(10):
        a, b = -5 + i, -4 + i
        za, zb = -0.5 * (1 - (a / 5) ** 2), -0.5 * (1 - (b / 5) ** 2)
        p.box((1.03, 0.025, 0.025), ((a + b) / 2, 0, (za + zb) / 2), STA + "Paper", rot=(0, -math.degrees(math.atan2(zb - za, 1)), 0))
    for i in range(11):
        x = -4.3 + i * 0.82
        z = -0.5 * (1 - (x / 5) ** 2)
        m = rng.choice([STA + "White", LIV + "BookBlue", STA + "Red", STA + "Gold", LIV + "StickyPink"])
        if i % 3 == 0:
            p.box((0.55, 0.03, 0.50), (x, 0, z - 0.27), m)
            p.box((0.86, 0.03, 0.20), (x, 0, z - 0.14), m)
        elif i % 3 == 1:
            for dx in (-0.11, 0.11):
                p.box((0.19, 0.03, 0.78), (x + dx, 0, z - 0.45), m)
            p.box((0.42, 0.03, 0.18), (x, 0, z - 0.10), m)
        else:
            p.box((0.62, 0.02, 0.85), (x, 0, z - 0.44), m)
    return p


@model("Street")
def OUT_Pigeon():
    p = Part("OUT_Pigeon")
    p.loft([(0.07, 0, 0.05, .03, .05), (0.11, 0, 0.02, .065, .10), (0.17, 0, 0, .06, .09), (0.22, 0, -0.05, .035, .04), (0.27, 0, -0.06, .035, .04), (0.30, 0, -0.06, .012, .015)], LIV + "ACUnit", sides=8, square=2)
    p.box((0.07, 0.14, 0.015), (0, 0.14, 0.13), LIV + "DuctDark", rot=(-16, 0, 0))
    p.box((0.015, 0.035, 0.015), (0, -0.11, 0.265), STA + "Gold")
    for x in (-0.022, 0.022):
        p.box((0.01, 0.01, 0.09), (x, 0, 0.045), STA + "Red")
    return p


@model("Street")
def OUT_Cloud():
    p = Part("OUT_Cloud")
    for x, y, z, r in ((0, 0, 0, 5), (5, 1, -.4, 3.6), (-5, -1, -.6, 3.9), (9, 0, -1.2, 2.3), (-9.5, 0, -1.4, 2.4), (2, -2, 1.6, 3.4)):
        p.loft([(z - r * .32, x, y, r * .8, r * .55), (z, x, y, r, r * .7), (z + r * .38, x, y, r * .72, r * .5), (z + r * .55, x, y, r * .25, r * .2)], LIV + "Cloud", sides=10, square=2)
    return p


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    only = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    for name, (folder, build) in MODELS.items():
        if not only or name in only:
            export(os.path.join("LivedIn", folder), name, [build()])


if __name__ == "__main__":
    main()
