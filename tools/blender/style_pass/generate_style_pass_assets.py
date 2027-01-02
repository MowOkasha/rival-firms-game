"""
STOCK & AWE style pass: characters with separate limbs, doors, plant, wall decor and handheld items.

Run:  blender -b --factory-startup -P tools/blender/style_pass/generate_style_pass_assets.py

Conventions (docs/ART_BIBLE.md): metres, Z up, front faces -Y. Every limb is its own object whose origin is the
joint, so Unity can rotate it directly. Colours come from Unity (Editor/StylePalette.cs), which matches these
material names; the colours here are only for previewing.
"""
import math
import os
import sys
import bpy
import bmesh
from mathutils import Matrix, Vector

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", "..", "unity", "Assets", "Models"))
PREVIEW = {}


def material(name):
    if name not in PREVIEW:
        PREVIEW[name] = bpy.data.materials.new(name)
    return PREVIEW[name]


class Part:
    """One mesh object built from simple solids."""

    def __init__(self, name, pivot=(0, 0, 0)):
        self.name, self.pivot = name, Vector(pivot)
        self.bm, self.mats = bmesh.new(), []

    def _mat(self, name):
        if name not in self.mats:
            self.mats.append(name)
        return self.mats.index(name)

    def _finish(self, faces, mat):
        idx = self._mat(mat)
        for f in faces:
            f.material_index = idx

    def box(self, size, at, mat, rot=(0, 0, 0), bevel=0.0, taper=1.0):
        before = set(self.bm.faces)
        verts = bmesh.ops.create_cube(self.bm, size=1.0)["verts"]
        for v in verts:
            if v.co.z > 0 and taper != 1.0:
                v.co.x *= taper
                v.co.y *= taper
        bmesh.ops.scale(self.bm, vec=size, verts=verts)
        if bevel > 0:
            edges = list({e for v in verts for e in v.link_edges})
            bmesh.ops.bevel(self.bm, geom=edges, offset=min(bevel, min(size) * 0.45), segments=1, affect="EDGES")
        faces = [f for f in self.bm.faces if f not in before]
        verts = list({v for f in faces for v in f.verts})
        m = Matrix.Translation(Vector(at))
        for i, axis in enumerate("XYZ"):
            m = m @ Matrix.Rotation(math.radians(rot[i]), 4, axis)
        bmesh.ops.transform(self.bm, matrix=m, verts=verts)
        self._finish(faces, mat)
        return self

    def cyl(self, r, depth, at, mat, sides=10, rot=(0, 0, 0), r2=None):
        before = set(self.bm.faces)
        m = Matrix.Translation(Vector(at))
        for i, axis in enumerate("XYZ"):
            m = m @ Matrix.Rotation(math.radians(rot[i]), 4, axis)
        bmesh.ops.create_cone(self.bm, cap_ends=True, segments=sides, radius1=r, radius2=r if r2 is None else r2, depth=depth, matrix=m)
        self._finish([f for f in self.bm.faces if f not in before], mat)
        return self

    def loft(self, rings, mat, sides=12, square=2.5, cap=True):
        """rings: (z, cx, cy, rx, ry). A flat side always faces the front."""
        loops = []
        for z, cx, cy, rx, ry in rings:
            loop = []
            for i in range(sides):
                a = (i + 0.5) / sides * math.tau - math.pi / 2
                c, s = math.cos(a), math.sin(a)
                loop.append(self.bm.verts.new((
                    cx + math.copysign(abs(c) ** (2 / square), c) * rx,
                    cy + math.copysign(abs(s) ** (2 / square), s) * ry, z)))
            loops.append(loop)
        faces = []
        for a, b in zip(loops, loops[1:]):
            for i in range(sides):
                j = (i + 1) % sides
                faces.append(self.bm.faces.new((a[i], a[j], b[j], b[i])))
        if cap:
            faces.append(self.bm.faces.new(list(reversed(loops[0]))))
            faces.append(self.bm.faces.new(loops[-1]))
        self._finish(faces, mat)
        return self

    def sheet(self, rows, mat, thickness=0.0):
        """rows: grid of points, given a little thickness so it is visible from both sides."""
        grid = [[self.bm.verts.new(p) for p in row] for row in rows]
        faces = []
        for a, b in zip(grid, grid[1:]):
            for i in range(len(a) - 1):
                faces.append(self.bm.faces.new((a[i], a[i + 1], b[i + 1], b[i])))
        self._finish(faces, mat)
        if thickness:
            before = set(self.bm.faces)
            bmesh.ops.recalc_face_normals(self.bm, faces=faces)
            bmesh.ops.solidify(self.bm, geom=faces, thickness=thickness)
            self._finish([f for f in self.bm.faces if f not in before], mat)
        return self

    def build(self):
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)
        bmesh.ops.triangulate(self.bm, faces=[f for f in self.bm.faces if len(f.verts) > 4])
        bmesh.ops.translate(self.bm, vec=-self.pivot, verts=self.bm.verts)
        mesh = bpy.data.meshes.new(self.name)
        self.bm.to_mesh(mesh)
        self.bm.free()
        for m in self.mats:
            mesh.materials.append(material(m))
        obj = bpy.data.objects.new(self.name, mesh)
        obj.location = self.pivot
        bpy.context.collection.objects.link(obj)
        return obj


def export(folder, file_name, parts, keep_axes=False):
    # Parts are exported side by side: nesting them breaks with baked axes. Unity links the limbs up (StylePassBuilder).
    objs = {p.name: p.build() for p in parts}
    bpy.context.view_layer.update()
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs.values():
        o.select_set(True)
    path = os.path.join(ROOT, folder, file_name + ".fbx")
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z", axis_up="Y", mesh_smooth_type="FACE", bake_space_transform=not keep_axes, bake_anim=False)
    tris = sum(len(f.vertices) - 2 for o in objs.values() for f in o.data.polygons)
    print(f"[STYLE] {file_name}: {tris} tris, {len(objs)} parts")
    for o in objs.values():
        bpy.data.objects.remove(o)


# ---------------------------------------------------------------- characters

HEAD = [(1.385, 0.085, 0.085), (1.41, 0.125, 0.120), (1.47, 0.178, 0.165), (1.56, 0.205, 0.187),
        (1.66, 0.208, 0.190), (1.74, 0.180, 0.168), (1.79, 0.110, 0.105)]


def head_radius(z):
    for (z0, x0, y0), (z1, x1, y1) in zip(HEAD, HEAD[1:]):
        if z <= z1:
            t = max(0.0, (z - z0) / (z1 - z0))
            return x0 + (x1 - x0) * t, y0 + (y1 - y0) * t
    return HEAD[-1][1:]


def hair(name, low, top, grow=0.024, lift=0.0, fringe_push=0.0, sides=16, rows=5):
    """Shell around the skull. low(front) gives the hairline height; front is 1 at the face and -1 at the back."""
    p = Part(name, (0, 0, 1.36))
    loops = []
    for r in range(rows + 1):
        t = r / rows
        loop = []
        for i in range(sides):
            a = (i + 0.5) / sides * math.tau - math.pi / 2
            c, s = math.cos(a), math.sin(a)
            front = -s
            z0 = low(front)
            crown = top + lift * max(0.0, front)
            z = z0 + (crown - z0) * math.sin(t * math.pi / 2)
            rx, ry = head_radius(min(z, 1.735))
            shrink = 1.0 if t < 0.6 else math.cos((t - 0.6) / 0.4 * math.pi / 2 * 0.80)
            out = grow if r else (0.009 if front > 0.3 else 0.020)  # the fringe hugs the skull
            rx, ry = (rx + out) * shrink, (ry + out) * shrink
            push = fringe_push * max(0.0, front) * math.sin(t * math.pi)
            loop.append(p.bm.verts.new((
                math.copysign(abs(c) ** 0.8, c) * rx, math.copysign(abs(s) ** 0.8, s) * ry - push, z)))
        loops.append(loop)
    faces = []
    for a, b in zip(loops, loops[1:]):
        for i in range(sides):
            j = (i + 1) % sides
            faces.append(p.bm.faces.new((a[i], a[j], b[j], b[i])))
    faces.append(p.bm.faces.new(loops[-1]))
    # Close the underside with a lip tucked into the skull, so no gap shows below the fringe.
    lip = []
    for v in loops[0]:
        x, y = head_radius(v.co.z)
        k = 0.90 * min(x / max(abs(v.co.x), 1e-4), y / max(abs(v.co.y), 1e-4), 1.0)
        lip.append(p.bm.verts.new((v.co.x * k, v.co.y * k, v.co.z + 0.004)))
    for i in range(sides):
        j = (i + 1) % sides
        faces.append(p.bm.faces.new((loops[0][j], loops[0][i], lip[i], lip[j])))
    p._finish(faces, "MAT_CHR_Hair")
    return p


TORSO = [(0.86, 0.176, 0.122), (0.95, 0.186, 0.136), (1.06, 0.180, 0.134), (1.18, 0.190, 0.130),
         (1.27, 0.182, 0.116), (1.33, 0.120, 0.090)]


def coat(name, mat, opening, grow, bottom):
    """Jacket or vest: the torso shape, slightly bigger, open at the front."""
    p = Part(name, (0, 0, 0.86))
    rows, steps = [], 14
    for z, rx, ry in [(bottom, 0.196, 0.142)] + TORSO[1:]:
        half = math.radians(opening(z))
        row = []
        for i in range(steps + 1):
            a = -math.pi / 2 + half + (math.tau - 2 * half) * i / steps
            c, s = math.cos(a), math.sin(a)
            row.append((math.copysign(abs(c) ** 0.8, c) * (rx + grow), math.copysign(abs(s) ** 0.8, s) * (ry + grow), z))
        rows.append(row)
    p.sheet(rows, mat, thickness=0.012)
    return p


def limb(name, pivot, length, top, mid, end, mat):
    x, y, z = pivot
    p = Part(name, pivot)
    p.loft([(z + top * 0.75, x, y, top * 0.55, top * 0.55), (z + top * 0.2, x, y, top, top), (z - length * 0.5, x, y, mid, mid),
            (z - length - end * 0.25, x, y, end, end)], mat, sides=8, square=2.3)
    return p


def faces():
    """Three expressions over the same head. Unity shows one at a time."""
    neutral, happy, sad = (Part(f"Face_{n}", (0, 0, 1.36)) for n in ("Neutral", "Happy", "Sad"))
    for s in (-1, 1):
        neutral.box((0.034, 0.012, 0.030), (s * 0.078, -0.188, 1.570), "MAT_CHR_Eye")
        neutral.box((0.092, 0.026, 0.026), (s * 0.084, -0.190, 1.622), "MAT_CHR_Hair", rot=(0, s * -9, 0), bevel=0.004)

        # Happy: wide open eyes, raised brows that bend upwards.
        happy.box((0.036, 0.012, 0.042), (s * 0.078, -0.188, 1.570), "MAT_CHR_Eye")
        happy.box((0.050, 0.026, 0.022), (s * 0.060, -0.190, 1.640), "MAT_CHR_Hair", rot=(0, s * -16, 0), bevel=0.004)
        happy.box((0.050, 0.026, 0.022), (s * 0.104, -0.186, 1.640), "MAT_CHR_Hair", rot=(0, s * 16, 0), bevel=0.004)

        # Sad: half closed eyes, brows up in the middle, a tear.
        sad.box((0.036, 0.012, 0.020), (s * 0.078, -0.188, 1.562), "MAT_CHR_Eye")
        sad.box((0.092, 0.026, 0.026), (s * 0.082, -0.190, 1.622), "MAT_CHR_Hair", rot=(0, s * 20, 0), bevel=0.004)
        sad.box((0.016, 0.012, 0.050), (s * 0.090, -0.188, 1.515), "MAT_CHR_Tear", bevel=0.004)

    def mouth(part, half, drop, middle, thick, mat, y=-0.184):
        """A curve of short bars. Positive drop puts the middle below the corners: a smile."""
        steps = 6
        points = []
        for i in range(steps + 1):
            t = i / steps * 2 - 1
            points.append((t * half, middle - drop * (1 - t * t)))
        for (x0, z0), (x1, z1) in zip(points, points[1:]):
            length = math.hypot(x1 - x0, z1 - z0) + 0.006
            part.box((length, 0.014, thick), ((x0 + x1) / 2, y, (z0 + z1) / 2), mat, rot=(0, -math.degrees(math.atan2(z1 - z0, x1 - x0)), 0))

    # An open grin: dark mouth with a row of teeth under the upper lip.
    for i in range(5):
        t = 0.9 - i * 0.16
        happy.box((0.136 * t, 0.014, 0.013), (0, -0.180, 1.492 - i * 0.011), "MAT_CHR_Eye")
    happy.box((0.108, 0.010, 0.014), (0, -0.188, 1.489), "MAT_STA_White")
    mouth(sad, 0.046, -0.026, 1.462, 0.014, "MAT_CHR_Eye")
    return [neutral, happy, sad]


def worker():
    parts = []
    body = Part("Torso", (0, 0, 0.86))
    body.loft([(z, 0, 0, rx, ry) for z, rx, ry in TORSO], "MAT_CHR_Shirt")
    body.loft([(0.835, 0, 0, 0.176, 0.128), (0.880, 0, 0, 0.187, 0.136)], "MAT_CHR_Belt")
    body.loft([(0.76, 0, 0, 0.150, 0.110), (0.838, 0, 0, 0.174, 0.125)], "MAT_CHR_Pants")
    body.box((0.050, 0.014, 0.036), (0, -0.139, 0.858), "MAT_CHR_Buckle")
    body.loft([(1.315, 0, 0, 0.108, 0.094), (1.375, 0, 0.004, 0.088, 0.082)], "MAT_CHR_Shirt", sides=10)
    for s in (-1, 1):
        body.box((0.085, 0.018, 0.050), (s * 0.052, -0.100, 1.335), "MAT_CHR_Shirt", rot=(-18, s * 26, s * -14))
    parts.append(body)

    tie = Part("Tie", (0, 0, 0.86))
    tie.box((0.050, 0.034, 0.046), (0, -0.110, 1.322), "MAT_CHR_Tie", taper=1.25)
    front = [(1.300, 0.020, -0.122), (1.20, 0.030, -0.142), (1.08, 0.040, -0.147), (0.985, 0.047, -0.150), (0.925, 0.002, -0.150)]
    tie.sheet([[(-w, y, z), (0, y - 0.006, z), (w, y, z)] for z, w, y in front], "MAT_CHR_Tie", thickness=0.010)
    parts.append(tie)

    parts.append(coat("Jacket", "MAT_CHR_Jacket", lambda z: 9 + max(0, z - 0.95) * 78, 0.020, 0.80))
    parts.append(coat("Vest", "MAT_CHR_Jacket", lambda z: 1.5 + max(0, z - 1.12) * 165, 0.018, 0.86))

    head = Part("Head", (0, 0, 1.36))
    head.loft([(1.32, 0, 0.004, 0.066, 0.066), (1.40, 0, 0.004, 0.068, 0.068)], "MAT_CHR_Skin", sides=10)
    head.loft([(z, 0, 0, rx, ry) for z, rx, ry in HEAD], "MAT_CHR_Skin", sides=12, square=2.7)
    for s in (-1, 1):
        head.box((0.026, 0.050, 0.070), (s * 0.208, 0.010, 1.565), "MAT_CHR_Skin", bevel=0.010)
    parts.append(head)
    parts.extend(faces())

    parts.append(hair("Hair_Bowl", lambda f: 1.668 if f > 0.45 else (1.570 if f > -0.3 else 1.49), 1.850))
    parts.append(hair("Hair_Swept", lambda f: 1.690 if f > 0.45 else (1.590 if f > -0.3 else 1.51), 1.845, lift=0.055, fringe_push=0.045))
    parts.append(hair("Hair_Bob", lambda f: 1.676 if f > 0.62 else 1.405, 1.855, grow=0.032))

    for side, s in (("L", 1), ("R", -1)):
        # Blender front is -Y, so the character's left is +X.
        sh = (s * 0.190, 0, 1.265)
        el = (sh[0], 0, sh[2] - 0.245)
        wr = (sh[0], 0, el[2] - 0.225)
        parts.append(limb(f"ArmUpper_{side}", sh, 0.245, 0.072, 0.062, 0.054, "MAT_CHR_Sleeve"))
        parts.append(limb(f"ArmLower_{side}", el, 0.225, 0.054, 0.052, 0.047, "MAT_CHR_Sleeve"))
        hand = Part(f"Hand_{side}", wr)
        hand.loft([(wr[2] + 0.02, wr[0], 0, 0.030, 0.030), (wr[2] - 0.03, wr[0], 0, 0.034, 0.044),
                   (wr[2] - 0.085, wr[0], -0.002, 0.026, 0.040), (wr[2] - 0.115, wr[0], -0.004, 0.018, 0.026)], "MAT_CHR_Skin", sides=8)
        hand.box((0.022, 0.024, 0.060), (wr[0] - s * 0.012, -0.046, wr[2] - 0.045), "MAT_CHR_Skin", rot=(-24, 0, 0), bevel=0.006)
        parts.append(hand)
        point = Part(f"PointHand_{side}", wr)
        point.loft([(wr[2] + 0.02, wr[0], 0, 0.030, 0.030), (wr[2] - 0.03, wr[0], 0, 0.036, 0.042),
                    (wr[2] - 0.072, wr[0], 0, 0.032, 0.038)], "MAT_CHR_Skin", sides=8)
        point.box((0.021, 0.021, 0.095), (wr[0], -0.022, wr[2] - 0.112), "MAT_CHR_Skin", bevel=0.005)
        point.box((0.020, 0.052, 0.024), (wr[0] - s * 0.024, -0.016, wr[2] - 0.040), "MAT_CHR_Skin", bevel=0.005)
        parts.append(point)

        hip = (s * 0.092, 0, 0.82)
        kn = (hip[0], 0, 0.45)
        parts.append(limb(f"LegUpper_{side}", hip, 0.37, 0.092, 0.084, 0.074, "MAT_CHR_Pants"))
        shin = limb(f"LegLower_{side}", kn, 0.355, 0.074, 0.072, 0.076, "MAT_CHR_Pants")
        shin.box((0.110, 0.225, 0.075), (kn[0], -0.040, 0.0375), "MAT_CHR_Shoe", bevel=0.020)
        shin.box((0.104, 0.110, 0.050), (kn[0], 0.012, 0.085), "MAT_CHR_Shoe", bevel=0.014)
        parts.append(shin)
    return parts


# ---------------------------------------------------------------- office props

def door():
    # Same size and centred origin as the old door. The hinge is on +X here, which is -X in Unity.
    p = Part("SHD_DoorStandard")
    p.box((2.14, 0.080, 2.66), (0, 0, 0), "MAT_STA_DoorWood", bevel=0.010)
    p.box((2.145, 0.096, 0.46), (0, 0, -1.10), "MAT_STA_DoorKick")
    for x in (-1.040, 1.040):
        p.box((0.060, 0.092, 2.66), (x, 0, 0), "MAT_STA_Trim")
    p.box((2.14, 0.092, 0.060), (0, 0, 1.30), "MAT_STA_Trim")
    p.box((0.40, 0.110, 1.56), (0.55, 0, 0.22), "MAT_STA_Trim", bevel=0.030)
    p.box((0.25, 0.116, 1.38), (0.55, 0, 0.22), "MAT_STA_DoorGlass", bevel=0.020)
    for y in (-1, 1):
        p.box((0.060, 0.030, 0.060), (-0.83, y * 0.055, -0.25), "MAT_STA_Trim")
        p.box((0.230, 0.028, 0.034), (-0.74, y * 0.086, -0.25), "MAT_STA_Trim", bevel=0.008)
        p.cyl(0.018, 0.02, (-0.83, y * 0.050, -0.35), "MAT_STA_Trim", 8, rot=(90, 0, 0))
    return p


def plant():
    p = Part("JMK_PottedPlant")
    p.box((0.42, 0.42, 0.50), (0, 0, 0.25), "MAT_STA_Pot", bevel=0.020, taper=1.12)
    p.box((0.40, 0.40, 0.03), (0, 0, 0.485), "MAT_STA_Soil")
    p.cyl(0.032, 0.80, (0, 0, 0.88), "MAT_STA_Stem", 7, r2=0.022)
    for i in range(11):
        a = i * 2.399
        base = 0.92 + (i % 4) * 0.12
        reach, rise = 0.42 + (i % 3) * 0.06, 0.40 - (i % 4) * 0.05
        d = Vector((math.cos(a), math.sin(a), 0))
        side = Vector((-d.y, d.x, 0))
        rows = []
        for k in range(6):
            t = k / 5
            w = 0.115 * math.sin(math.pi * min(1, 0.12 + t * 0.88)) + 0.006
            mid = d * (reach * t) + Vector((0, 0, base + rise * math.sin(t * 2.2)))
            rows.append([tuple(mid - side * w + Vector((0, 0, 0.022))), tuple(mid), tuple(mid + side * w + Vector((0, 0, 0.022)))])
        p.sheet(rows, "MAT_STA_Leaf" if i % 3 else "MAT_STA_LeafDark", thickness=0.006)
    return p


def single(name, build):
    p = Part(name)
    build(p)
    return p


def props():
    def cooler(p):
        p.box((0.34, 0.34, 0.98), (0, 0, 0.49), "MAT_STA_White", bevel=0.025)
        p.box((0.16, 0.02, 0.22), (0, -0.168, 0.74), "MAT_STA_Black", bevel=0.008)
        for x in (-0.035, 0.035):
            p.box((0.030, 0.050, 0.040), (x, -0.185, 0.80), "MAT_STA_White", bevel=0.006)
        p.cyl(0.07, 0.07, (0, 0, 1.01), "MAT_STA_Jug", 12)
        for i in range(4):
            p.cyl(0.150, 0.075, (0, 0, 1.085 + i * 0.090), "MAT_STA_Jug", 12)
            p.cyl(0.138, 0.018, (0, 0, 1.130 + i * 0.090), "MAT_STA_Jug", 12)

    def bin_(p):
        p.box((0.36, 0.28, 0.44), (0, 0, 0.22), "MAT_STA_Black", bevel=0.020, taper=1.16)
        p.box((0.45, 0.36, 0.075), (0, 0, 0.435), "MAT_STA_White", bevel=0.020)

    def certificate(p):
        p.box((0.46, 0.030, 0.60), (0, -0.015, 0), "MAT_STA_Black", bevel=0.008)
        p.box((0.385, 0.006, 0.525), (0, -0.031, 0), "MAT_STA_Paper")
        p.box((0.335, 0.004, 0.475), (0, -0.034, 0), "MAT_STA_Gold")
        p.box((0.322, 0.004, 0.462), (0, -0.036, 0), "MAT_STA_Paper")
        for z, w in ((0.155, 0.20), (0.110, 0.24), (0.040, 0.16), (0.010, 0.20), (-0.020, 0.13)):
            p.box((w, 0.003, 0.014), (0, -0.039, z), "MAT_STA_Ink")
        p.cyl(0.042, 0.006, (0, -0.040, -0.135), "MAT_STA_Gold", 10, rot=(90, 0, 0))

    def poster(p):
        p.box((0.62, 0.030, 0.84), (0, -0.015, 0), "MAT_STA_Black", bevel=0.008)
        p.box((0.56, 0.006, 0.78), (0, -0.031, 0), "MAT_STA_PosterBlue")
        for i, h in enumerate((0.10, 0.17, 0.14, 0.26, 0.36)):
            p.box((0.066, 0.004, h), (-0.19 + i * 0.095, -0.036, -0.23 + h / 2), "MAT_STA_Gold")
        p.box((0.44, 0.004, 0.040), (0, -0.036, 0.29), "MAT_STA_Paper")
        p.box((0.30, 0.004, 0.022), (0, -0.036, 0.235), "MAT_STA_Paper")

    def trays(p):
        for i in range(3):
            z = 0.012 + i * 0.075
            p.box((0.25, 0.32, 0.008), (0, 0, z), "MAT_STA_Black")
            p.box((0.21, 0.29, 0.014 if i != 1 else 0.030), (0, 0, z + (0.011 if i != 1 else 0.019)), "MAT_STA_Paper")
        for x in (-0.121, 0.121):
            for y in (-0.15, 0, 0.15):
                p.box((0.008, 0.012, 0.215), (x, y, 0.107), "MAT_STA_Black")

    def phone(p):
        p.box((0.21, 0.23, 0.045), (0, 0, 0.0225), "MAT_STA_Beige", bevel=0.012, taper=0.94)
        for r in range(4):
            for c in range(3):
                p.box((0.020, 0.018, 0.010), (0.022 + c * 0.028, -0.060 + r * 0.026, 0.048), "MAT_STA_Black")
        p.box((0.050, 0.215, 0.026), (-0.068, 0, 0.082), "MAT_STA_Beige", bevel=0.010)
        for y in (-0.082, 0.082):
            p.box((0.054, 0.056, 0.036), (-0.068, y, 0.062), "MAT_STA_Beige", bevel=0.010)

    def smoke(p):
        p.cyl(0.075, 0.022, (0, 0, -0.011), "MAT_STA_White", 12)
        p.cyl(0.052, 0.030, (0, 0, -0.036), "MAT_STA_White", 12, r2=0.062)
        p.cyl(0.020, 0.008, (0, 0, -0.054), "MAT_STA_Black", 8)

    def clock(p):
        p.cyl(0.17, 0.035, (0, -0.0175, 0), "MAT_STA_Black", 16, rot=(90, 0, 0))
        p.cyl(0.150, 0.006, (0, -0.036, 0), "MAT_STA_Paper", 16, rot=(90, 0, 0))
        p.box((0.012, 0.004, 0.085), (0.022, -0.041, 0.030), "MAT_STA_Ink", rot=(0, 35, 0))
        p.box((0.009, 0.004, 0.120), (-0.030, -0.042, 0.045), "MAT_STA_Ink", rot=(0, -32, 0))

    # Handheld items: held upright, front facing -Y, centred on the grip.
    def wire_cutters(p):
        for s in (-1, 1):
            p.box((0.026, 0.022, 0.150), (s * 0.028, 0, -0.050), "MAT_STA_Red", rot=(0, s * -11, 0), bevel=0.007)
            p.box((0.024, 0.016, 0.075), (s * 0.011, 0, 0.060), "MAT_STA_Steel", rot=(0, s * 9, 0), bevel=0.004)
        p.cyl(0.016, 0.028, (0, 0, 0.024), "MAT_STA_Steel", 8, rot=(90, 0, 0))

    def usb(p):
        p.box((0.030, 0.014, 0.060), (0, 0, 0), "MAT_STA_Purple", bevel=0.005)
        p.box((0.020, 0.008, 0.026), (0, 0, 0.042), "MAT_STA_Steel")
        p.box((0.012, 0.003, 0.012), (0, -0.008, 0.008), "MAT_STA_Paper")

    def lighter(p):
        p.box((0.034, 0.018, 0.070), (0, 0, 0), "MAT_STA_Red", bevel=0.006)
        p.box((0.032, 0.017, 0.018), (0, 0, 0.044), "MAT_STA_Steel")
        p.cyl(0.008, 0.016, (0.009, 0, 0.058), "MAT_STA_Black", 8, rot=(90, 0, 0))

    def badge(p):
        p.box((0.085, 0.006, 0.120), (0, 0, -0.010), "MAT_STA_Paper", bevel=0.004)
        p.box((0.085, 0.008, 0.028), (0, 0, 0.036), "MAT_STA_Teal")
        p.box((0.034, 0.008, 0.040), (-0.018, 0, -0.006), "MAT_STA_Ink")
        p.box((0.022, 0.010, 0.022), (0, 0, 0.060), "MAT_STA_Steel")

    def visitor(p):
        p.box((0.110, 0.006, 0.072), (0, 0, 0), "MAT_STA_Gold", bevel=0.004)
        p.box((0.080, 0.008, 0.012), (0, 0, 0.014), "MAT_STA_Ink")
        p.box((0.052, 0.008, 0.008), (-0.012, 0, -0.006), "MAT_STA_Ink")

    def extinguisher(p):
        p.cyl(0.072, 0.330, (0, 0, -0.020), "MAT_STA_Red", 12)
        p.cyl(0.072, 0.045, (0, 0, 0.167), "MAT_STA_Red", 12, r2=0.030)
        p.box((0.045, 0.045, 0.040), (0, 0, 0.205), "MAT_STA_Black", bevel=0.006)
        p.box((0.026, 0.125, 0.016), (0, -0.030, 0.232), "MAT_STA_Black", rot=(10, 0, 0))
        p.box((0.022, 0.022, 0.200), (0.082, 0, 0.080), "MAT_STA_Black", rot=(0, 8, 0))
        p.box((0.090, 0.004, 0.110), (0, -0.071, 0.000), "MAT_STA_Paper")

    def receipt(p):
        p.sheet([[(-0.045, 0.006, 0.105), (0.045, 0.006, 0.105)], [(-0.045, 0, 0.03), (0.045, 0, 0.03)],
                 [(-0.045, 0.004, -0.05), (0.045, 0.004, -0.05)], [(-0.045, -0.010, -0.115), (0.045, -0.010, -0.115)]], "MAT_STA_Paper", 0.002)
        for i in range(5):
            p.box((0.060 - (i % 2) * 0.020, 0.003, 0.006), (0, -0.004, 0.068 - i * 0.022), "MAT_STA_Ink")

    def burner(p):
        p.box((0.050, 0.020, 0.125), (0, 0, 0), "MAT_STA_Black", bevel=0.008)
        p.box((0.036, 0.004, 0.034), (0, -0.011, 0.032), "MAT_STA_PhoneScreen")
        for r in range(4):
            for c in range(3):
                p.box((0.009, 0.004, 0.007), (-0.012 + c * 0.012, -0.011, 0.000 - r * 0.012), "MAT_STA_Paper")
        p.box((0.010, 0.010, 0.030), (0.017, 0, 0.076), "MAT_STA_Black")

    def broom(p):
        p.cyl(0.013, 1.02, (0, 0, 0.10), "MAT_STA_DoorWood", 8)
        p.box((0.055, 0.045, 0.060), (0, 0, -0.420), "MAT_STA_Red", bevel=0.008)
        p.box((0.200, 0.050, 0.170), (0, 0, -0.530), "MAT_STA_Straw", taper=0.55)

    def mallet(p):
        p.cyl(0.017, 0.300, (0, 0, -0.030), "MAT_STA_DoorWood", 8)
        p.cyl(0.062, 0.190, (0, 0, 0.150), "MAT_STA_Red", 12, rot=(0, 90, 0))
        for x in (-0.100, 0.100):
            p.cyl(0.066, 0.022, (x, 0, 0.150), "MAT_STA_Gold", 12, rot=(0, 90, 0))

    def spiker(p):
        p.cyl(0.026, 0.090, (0, 0, -0.010), "MAT_STA_Toxic", 10)
        p.cyl(0.026, 0.030, (0, 0, 0.050), "MAT_STA_Toxic", 10, r2=0.012)
        p.cyl(0.015, 0.024, (0, 0, 0.076), "MAT_STA_Black", 10)
        p.box((0.034, 0.004, 0.040), (0, -0.026, -0.010), "MAT_STA_Paper")

    def camera(p):
        p.box((0.140, 0.055, 0.085), (0, 0, 0), "MAT_STA_Black", bevel=0.010)
        p.cyl(0.032, 0.045, (0.012, -0.045, -0.004), "MAT_STA_Steel", 12, rot=(90, 0, 0))
        p.cyl(0.024, 0.050, (0.012, -0.046, -0.004), "MAT_STA_PhoneScreen", 12, rot=(90, 0, 0))
        p.box((0.034, 0.012, 0.022), (-0.046, -0.028, 0.026), "MAT_STA_Paper")
        p.box((0.026, 0.020, 0.012), (0.044, 0, 0.047), "MAT_STA_Red")

    def wrench(p):
        p.box((0.030, 0.014, 0.230), (0, 0, -0.030), "MAT_STA_Steel", bevel=0.005)
        p.cyl(0.032, 0.018, (0, 0, -0.150), "MAT_STA_Steel", 10, rot=(90, 0, 0))
        p.cyl(0.040, 0.022, (0, 0, 0.105), "MAT_STA_Steel", 10, rot=(90, 0, 0))
        for s in (-1, 1):
            p.box((0.022, 0.022, 0.060), (s * 0.026, 0, 0.140), "MAT_STA_Steel", rot=(0, s * 8, 0), bevel=0.004)
        p.box((0.034, 0.018, 0.110), (0, 0, -0.060), "MAT_STA_Red", bevel=0.005)

    # Meeting room. Tables run front to back (along Y), so everyone sits side-on to the TV.
    def table_top(p, top, edge):
        rings = [(-1.98, 0.56), (-1.40, 0.72), (0.0, 0.78), (1.40, 0.72), (1.98, 0.56)]
        for z, grow, mat in ((0.735, 0.0, top), (0.700, -0.03, edge)):
            verts = [p.bm.verts.new((s * (w + grow), y, z + h)) for h in (0, 0.035) for s, y, w in
                     [(1, y, w) for y, w in rings] + [(-1, y, w) for y, w in reversed(rings)]]
            n = len(verts) // 2
            faces = [p.bm.faces.new(verts[n:]), p.bm.faces.new(list(reversed(verts[:n])))]
            faces += [p.bm.faces.new((verts[i], verts[(i + 1) % n], verts[n + (i + 1) % n], verts[n + i])) for i in range(n)]
            p._finish(faces, mat)

    def table_clutter(p, pad):
        # Conference phone, notepads and pens.
        p.cyl(0.115, 0.030, (0, 0.1, 0.785), "MAT_STA_Black", 6)
        p.cyl(0.050, 0.030, (0, 0.1, 0.812), "MAT_STA_Ink", 10, r2=0.034)
        for i in range(3):
            a = math.radians(90 + i * 120)
            p.box((0.055, 0.120, 0.022), (math.cos(a) * 0.12, 0.1 + math.sin(a) * 0.12, 0.783), "MAT_STA_Black",
                  rot=(0, 0, math.degrees(a) + 90), bevel=0.006)
        for s in (-1, 1):
            for k, y in enumerate((-1.15, 0.0, 1.15)):
                p.box((0.150, 0.210, 0.010), (s * 0.47, y + 0.02, 0.776), pad, rot=(0, 0, s * (4 + k * 3)))
                p.box((0.008, 0.130, 0.008), (s * 0.36, y + 0.05, 0.775), "MAT_STA_Ink", rot=(0, 0, s * 18))

    def table_jk(p):
        table_top(p, "MAT_JMK_WoodMahogany", "MAT_JMK_TrimDark")
        p.box((0.52, 3.00, 0.012), (0, 0, 0.774), "MAT_JMK_LeatherBeige")
        for y in (-1.25, 1.25):
            p.box((0.86, 0.34, 0.640), (0, y, 0.390), "MAT_JMK_WoodMahogany", bevel=0.02)
            p.box((0.98, 0.46, 0.070), (0, y, 0.035), "MAT_JMK_TrimDark", bevel=0.01)
        p.box((0.10, 2.20, 0.26), (0, 0, 0.44), "MAT_JMK_WoodMahogany")
        table_clutter(p, "MAT_STA_Gold")

    def table_csn(p):
        table_top(p, "MAT_CSN_DeskWhite", "MAT_CSN_PaleOak")
        p.box((0.24, 3.00, 0.012), (0, 0, 0.772), "MAT_CSN_BlackSteel")
        for y in (-1.40, 1.40):
            for s in (-1, 1):
                p.box((0.055, 0.055, 0.72), (s * 0.40, y, 0.36), "MAT_CSN_BlackSteel", rot=(0, s * 9, 0))
            p.box((0.90, 0.055, 0.040), (0, y, 0.680), "MAT_CSN_BlackSteel")
        p.box((0.05, 2.80, 0.040), (0, 0, 0.680), "MAT_CSN_BlackSteel")
        table_clutter(p, "MAT_STA_Paper")

    def podium(wood, plate):
        def build(p):
            p.box((0.66, 0.50, 0.070), (0, 0, 0.035), "MAT_STA_Trim", bevel=0.012)
            p.box((0.50, 0.36, 0.960), (0, 0, 0.550), wood, taper=1.16, bevel=0.012)
            p.box((0.34, 0.020, 0.460), (0, -0.200, 0.600), plate, rot=(3, 0, 0), bevel=0.006)
            for i, h in enumerate((0.09, 0.15, 0.22)):
                p.box((0.052, 0.016, h), (-0.078 + i * 0.078, -0.214, 0.500 + h / 2), "MAT_STA_Gold", rot=(3, 0, 0))
            p.box((0.70, 0.52, 0.045), (0, 0.010, 1.080), "MAT_STA_Trim", rot=(16, 0, 0), bevel=0.010)
            p.box((0.64, 0.46, 0.020), (0, 0.014, 1.106), wood, rot=(16, 0, 0))
            p.box((0.21, 0.29, 0.008), (0.02, 0.020, 1.120), "MAT_STA_Paper", rot=(16, 0, 6))
            p.cyl(0.007, 0.300, (-0.240, -0.120, 1.200), "MAT_STA_Black", 6, rot=(-28, 0, 0))
            p.cyl(0.022, 0.070, (-0.240, -0.045, 1.345), "MAT_STA_Ink", 8, rot=(-60, 0, 0))
        return build

    def tv(p):
        # 3.72 x 2.09 m of glass, added in Unity. The back sits on the wall.
        p.box((3.96, 0.100, 0.115), (0, -0.090, 1.100), "MAT_STA_Black", bevel=0.018)
        p.box((3.96, 0.100, 0.250), (0, -0.090, -1.170), "MAT_STA_Black", bevel=0.018)
        for s in (-1, 1):
            p.box((0.120, 0.100, 2.300), (s * 1.920, -0.090, 0.0), "MAT_STA_Black", bevel=0.018)
            p.box((1.150, 0.012, 0.110), (s * 1.180, -0.144, -1.190), "MAT_STA_Ink")
            for i in range(9):
                p.box((0.016, 0.016, 0.090), (s * (0.72 + i * 0.115), -0.148, -1.190), "MAT_STA_Black")
        p.box((3.80, 0.060, 2.220), (0, -0.062, 0.0), "MAT_STA_Ink")
        p.box((0.240, 0.010, 0.040), (0, -0.144, -1.180), "MAT_STA_Steel")
        p.box((0.024, 0.012, 0.024), (0.420, -0.144, -1.180), "MAT_STA_Toxic")
        p.box((1.20, 0.050, 0.700), (0, -0.025, 0.0), "MAT_STA_Steel")

    return {
        "Meeting": {"MTG_TableJkMorgan": table_jk, "MTG_TableColdman": table_csn, "MTG_WallTv": tv,
                    "MTG_PodiumJkMorgan": podium("MAT_JMK_WoodMahogany", "MAT_JMK_CobaltBlue"),
                    "MTG_PodiumColdman": podium("MAT_CSN_PaleOak", "MAT_CSN_BlackSteel")},
        "Shared": {"STA_WaterCooler": cooler, "STA_OfficeBin": bin_, "STA_Certificate": certificate, "STA_Poster": poster,
                   "STA_LetterTrays": trays, "STA_DeskPhone": phone, "STA_SmokeDetector": smoke, "STA_WallClock": clock},
        "Items": {"ITM_WireCutters": wire_cutters, "ITM_FakeEmailUsb": usb, "ITM_Lighter": lighter, "ITM_TempDisguiseBadge": badge,
                  "ITM_VisitorPass": visitor, "ITM_FireExtinguisher": extinguisher, "ITM_TradeReceipt": receipt,
                  "ITM_BurnerPhone": burner, "ITM_Broom": broom, "ITM_BonkMallet": mallet, "ITM_CoffeeSpiker": spiker,
                  "ITM_SpyCamera": camera, "ITM_Wrench": wrench},
    }


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    export("Characters", "CHR_OfficeWorker", worker())
    if "--character" in sys.argv:
        return
    export("Shared", "SHD_DoorStandard", [door()], keep_axes=True)
    export("JKMorgan", "JMK_PottedPlant", [plant()], keep_axes=True)
    for folder, items in props().items():
        for name, build in items.items():
            export(folder, name, [single(name, build)])


if __name__ == "__main__":
    main()
