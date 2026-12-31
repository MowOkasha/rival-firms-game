"""
Coldman Snacks (Firm B — Modern Quant Trading Floor) 3D Asset Generator
Rival Firms (Unity 6) — Blender 5.3.1 Headless Python Script

Generates and exports all 17 Coldman Snacks FBX assets to:
  /Users/okasha/Desktop/rival-firms-game/unity/Assets/Models/ColdmanSnacks/
and renders a studio overview contact sheet to:
  /Users/okasha/Desktop/rival-firms-game/tools/blender/coldman_snacks/preview_coldman_snacks.png
"""

import os
import math
import bpy
import bmesh
from mathutils import Vector, Matrix, Euler

OUTPUT_FBX_DIR = "/Users/okasha/Desktop/rival-firms-game/unity/Assets/Models/ColdmanSnacks"
PREVIEW_PNG_PATH = "/Users/okasha/Desktop/rival-firms-game/tools/blender/coldman_snacks/preview_coldman_snacks.png"

# ---------------------------------------------------------------------------
# Color & Material Helpers (Blender 5.3.1 Principled BSDF)
# ---------------------------------------------------------------------------

def srgb_to_linear(c):
    if c <= 0.04045:
        return c / 12.92
    return ((c + 0.055) / 1.055) ** 2.4

def hex_to_rgba(hex_str, alpha=1.0):
    h = hex_str.lstrip('#')
    r = srgb_to_linear(int(h[0:2], 16) / 255.0)
    g = srgb_to_linear(int(h[2:4], 16) / 255.0)
    b = srgb_to_linear(int(h[4:6], 16) / 255.0)
    return (r, g, b, alpha)

MATS = {}

def create_materials():
    MATS.clear()
    specs = {
        "MAT_CSN_DeskWhite":          dict(base="#F0F2F5", rough=0.35, metal=0.0),
        "MAT_CSN_PaleOak":            dict(base="#D2B892", rough=0.58, metal=0.0),
        "MAT_CSN_Carpet":             dict(base="#2E3239", rough=0.92, metal=0.0),
        "MAT_CSN_Aluminum":           dict(base="#BCC2CA", rough=0.28, metal=0.88),
        "MAT_CSN_BlackSteel":         dict(base="#1E2126", rough=0.38, metal=0.75),
        "MAT_CSN_MeshDark":           dict(base="#262A30", rough=0.82, metal=0.0),
        "MAT_CSN_Glass":              dict(base="#DDF0F8", rough=0.06, metal=0.0, trans=0.85, alpha=0.28),
        "MAT_CSN_HoodieYellow":       dict(base="#E6C229", rough=0.85, metal=0.0),
        "MAT_CSN_HoodieRed":          dict(base="#C83232", rough=0.85, metal=0.0),
        "MAT_CSN_HoodieCobalt":       dict(base="#2A60C8", rough=0.85, metal=0.0),
        "MAT_CSN_LimeAccent":         dict(base="#7CA832", rough=0.78, metal=0.0),
        "MAT_CSN_Skin":               dict(base="#E2C298", rough=0.72, metal=0.0),
        "MAT_CSN_EyeWhite":           dict(base="#FFFFFF", rough=0.16, metal=0.0),
        "MAT_CSN_EyePupil":           dict(base="#0A0B0E", rough=0.10, metal=0.0),
        "MAT_CSN_HairDark":           dict(base="#2A221C", rough=0.80, metal=0.0),
        "MAT_CSN_JeansBlue":          dict(base="#2E466E", rough=0.85, metal=0.0),
        "MAT_CSN_EmissiveLED":        dict(base="#F8FBFF", rough=0.25, metal=0.0, emit="#F8FBFF", emit_s=3.0),
        "MAT_CSN_EmissiveChartBlue":  dict(base="#14263D", rough=0.20, metal=0.0, emit="#38B6FF", emit_s=1.9),
        "MAT_CSN_EmissiveChartGreen": dict(base="#123322", rough=0.20, metal=0.0, emit="#2CE67A", emit_s=1.9),
        "MAT_CSN_EmissiveChartRed":   dict(base="#3D1418", rough=0.20, metal=0.0, emit="#FF4A5A", emit_s=1.8),
        "MAT_CSN_EmissiveDarkTerm":   dict(base="#141C28", rough=0.25, metal=0.0, emit="#223A58", emit_s=1.2),
    }

    for name, s in specs.items():
        mat = bpy.data.materials.new(name=name)
        mat.use_nodes = True
        nt = mat.node_tree
        nt.nodes.clear()
        out = nt.nodes.new("ShaderNodeOutputMaterial")
        bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
        nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

        bsdf.inputs["Base Color"].default_value = hex_to_rgba(s["base"], 1.0)
        bsdf.inputs["Metallic"].default_value = s["metal"]
        bsdf.inputs["Roughness"].default_value = s["rough"]
        bsdf.inputs["IOR"].default_value = 1.45
        bsdf.inputs["Specular IOR Level"].default_value = 0.5

        if "trans" in s:
            bsdf.inputs["Transmission Weight"].default_value = s["trans"]
            bsdf.inputs["Alpha"].default_value = s["alpha"]
            bsdf.inputs["IOR"].default_value = 1.52
            mat.blend_method = 'BLEND' if hasattr(mat, 'blend_method') else 'HASHED'

        if "emit" in s:
            bsdf.inputs["Emission Color"].default_value = hex_to_rgba(s["emit"], 1.0)
            bsdf.inputs["Emission Strength"].default_value = s["emit_s"]

        MATS[name] = mat


# ---------------------------------------------------------------------------
# Low-Poly Chunky Mesh Builder Utilities
# ---------------------------------------------------------------------------

class AssetBuilder:
    """Builds a multi-material low-poly mesh with Dale & Dawson chamfered DNA."""

    def __init__(self, name):
        self.name = name
        self.parts = []

    def _finish_part(self, bm, mat_name, bevel=0.0, bevel_angle=35.0):
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        if bevel > 0.0:
            edges = [
                e for e in bm.edges
                if len(e.link_faces) == 2 and e.calc_face_angle(0.0) >= math.radians(bevel_angle)
            ]
            if edges:
                bmesh.ops.bevel(
                    bm,
                    geom=edges,
                    offset=bevel,
                    offset_type='OFFSET',
                    segments=1,
                    profile=0.5,
                    affect='EDGES',
                    clamp_overlap=True,
                )
        # Triangulate any n-gons (>4 verts)
        ngons = [f for f in bm.faces if len(f.verts) > 4]
        if ngons:
            bmesh.ops.triangulate(bm, faces=ngons)

        mesh = bpy.data.meshes.new(f"{self.name}_part_{len(self.parts)}")
        bm.to_mesh(mesh)
        bm.free()

        obj = bpy.data.objects.new(mesh.name, mesh)
        bpy.context.collection.objects.link(obj)
        obj.data.materials.append(MATS[mat_name])
        for p in obj.data.polygons:
            p.material_index = 0
            p.use_smooth = False
        self.parts.append(obj)
        return obj

    def box(self, size, center=(0, 0, 0), rot=(0, 0, 0), mat="MAT_CSN_DeskWhite", bevel=0.0):
        bm = bmesh.new()
        sx, sy, sz = size
        m_scale = Matrix.Diagonal((sx, sy, sz, 1.0))
        m_rot = Euler(rot, 'XYZ').to_matrix().to_4x4()
        m_loc = Matrix.Translation(Vector(center))
        bmesh.ops.create_cube(bm, size=1.0, matrix=m_loc @ m_rot @ m_scale)
        return self._finish_part(bm, mat, bevel=bevel)

    def cyl(self, radius, depth, center=(0, 0, 0), rot=(0, 0, 0), segs=10, mat="MAT_CSN_Aluminum", bevel=0.0, r_top=None):
        bm = bmesh.new()
        r2 = radius if r_top is None else r_top
        m_rot = Euler(rot, 'XYZ').to_matrix().to_4x4()
        m_loc = Matrix.Translation(Vector(center))
        bmesh.ops.create_cone(
            bm,
            cap_ends=True,
            cap_tris=False,
            segments=segs,
            radius1=radius,
            radius2=r2,
            depth=depth,
            matrix=m_loc @ m_rot,
        )
        return self._finish_part(bm, mat, bevel=bevel)

    def wedge(self, verts, faces, center=(0, 0, 0), rot=(0, 0, 0), mat="MAT_CSN_PaleOak", bevel=0.0):
        bm = bmesh.new()
        m_rot = Euler(rot, 'XYZ').to_matrix().to_4x4()
        m_loc = Matrix.Translation(Vector(center))
        xform = m_loc @ m_rot
        bm_verts = [bm.verts.new(xform @ Vector(v)) for v in verts]
        for f in faces:
            bm.faces.new([bm_verts[i] for i in f])
        return self._finish_part(bm, mat, bevel=bevel)

    def torus(self, major_r, minor_r, major_segs=14, minor_segs=6, center=(0, 0, 0), rot=(0, 0, 0), mat="MAT_CSN_BlackSteel"):
        bm = bmesh.new()
        m_rot = Euler(rot, 'XYZ').to_matrix().to_4x4()
        m_loc = Matrix.Translation(Vector(center))
        xform = m_loc @ m_rot
        rings = []
        for i in range(major_segs):
            theta = 2.0 * math.pi * i / major_segs
            ct, st = math.cos(theta), math.sin(theta)
            ring = []
            for j in range(minor_segs):
                phi = 2.0 * math.pi * j / minor_segs
                cp, sp = math.cos(phi), math.sin(phi)
                r = major_r + minor_r * cp
                v = Vector((r * ct, r * st, minor_r * sp))
                ring.append(bm.verts.new(xform @ v))
            rings.append(ring)
        for i in range(major_segs):
            r_curr = rings[i]
            r_next = rings[(i + 1) % major_segs]
            for j in range(minor_segs):
                jn = (j + 1) % minor_segs
                bm.faces.new([r_curr[j], r_next[j], r_next[jn], r_curr[jn]])
        return self._finish_part(bm, mat, bevel=0.0)

    def ellipsoid(self, radii, center=(0, 0, 0), rot=(0, 0, 0), mat="MAT_CSN_EyeWhite", u_segs=10, v_segs=6):
        bm = bmesh.new()
        bmesh.ops.create_uvsphere(bm, u_segments=u_segs, v_segments=v_segs, radius=1.0)
        rx, ry, rz = radii
        for v in bm.verts:
            v.co.x *= rx
            v.co.y *= ry
            v.co.z *= rz
        m_rot = Euler(rot, 'XYZ').to_matrix().to_4x4()
        m_loc = Matrix.Translation(Vector(center))
        bmesh.ops.transform(bm, matrix=m_loc @ m_rot, verts=bm.verts)
        return self._finish_part(bm, mat, bevel=0.0)

    def build(self, wall_mounted=False):
        bpy.ops.object.select_all(action='DESELECT')
        for obj in self.parts:
            obj.select_set(True)
        bpy.context.view_layer.objects.active = self.parts[0]
        if len(self.parts) > 1:
            bpy.ops.object.join()
        obj = bpy.context.view_layer.objects.active
        obj.name = self.name
        obj.data.name = f"{self.name}_Mesh"

        # Normalize origin & clean geometry in bmesh
        bm = bmesh.new()
        bm.from_mesh(obj.data)

        xs = [v.co.x for v in bm.verts]
        ys = [v.co.y for v in bm.verts]
        zs = [v.co.z for v in bm.verts]
        min_x, max_x = min(xs), max(xs)
        min_y, max_y = min(ys), max(ys)
        min_z, max_z = min(zs), max(zs)

        dx = -0.5 * (min_x + max_x)
        dy = -max_y if wall_mounted else -0.5 * (min_y + max_y)
        dz = -min_z
        shift = Vector((dx, dy, dz))
        for v in bm.verts:
            v.co += shift

        # Triangulate any n-gons
        ngons = [f for f in bm.faces if len(f.verts) > 4]
        if ngons:
            bmesh.ops.triangulate(bm, faces=ngons)

        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)

        # Box-projected UVMap
        uv_layer = bm.loops.layers.uv.get("UVMap") or bm.loops.layers.uv.new("UVMap")
        for f in bm.faces:
            n = f.normal
            ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
            for loop in f.loops:
                co = loop.vert.co
                if az >= ax and az >= ay:
                    u, v = co.x, co.y
                elif ax >= ay and ax >= az:
                    u, v = co.y, co.z
                else:
                    u, v = co.x, co.z
                loop[uv_layer].uv = (u, v)

        bm.to_mesh(obj.data)
        bm.free()

        obj.location = (0.0, 0.0, 0.0)
        obj.rotation_euler = (0.0, 0.0, 0.0)
        obj.scale = (1.0, 1.0, 1.0)

        # Edge Split modifier for crisp faceted silhouette
        mod = obj.modifiers.new(name="EdgeSplit", type='EDGE_SPLIT')
        mod.use_edge_angle = True
        mod.split_angle = math.radians(36.0)
        bpy.ops.object.select_all(action='DESELECT')
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.modifier_apply(modifier=mod.name)

        return obj


# ---------------------------------------------------------------------------
# 17 Coldman Snacks Asset Generators
# ---------------------------------------------------------------------------

def make_quant_desk_bank():
    # 1. CSN_QuantDeskBank (1.80W x 0.90D x 0.75H, <= 1000 tris)
    b = AssetBuilder("CSN_QuantDeskBank")
    # Tabletop: 1.80 x 0.90 x 0.04 at Z=0.71..0.75
    b.box((1.80, 0.90, 0.04), (0, 0, 0.73), mat="MAT_CSN_DeskWhite", bevel=0.012)
    # Slim brushed-aluminum portal legs (left & right)
    for sx in (-0.82, 0.82):
        # Front & back vertical posts
        b.box((0.045, 0.045, 0.67), (sx, -0.36, 0.375), mat="MAT_CSN_Aluminum")
        b.box((0.045, 0.045, 0.67), (sx,  0.36, 0.375), mat="MAT_CSN_Aluminum")
        # Bottom glide bar
        b.box((0.05, 0.78, 0.04), (sx, 0.0, 0.02), mat="MAT_CSN_Aluminum", bevel=0.006)
        # Top rail under desk
        b.box((0.045, 0.76, 0.035), (sx, 0.0, 0.692), mat="MAT_CSN_Aluminum")
    # Crossbar beam
    b.box((1.60, 0.04, 0.04), (0, 0.22, 0.67), mat="MAT_CSN_Aluminum")
    # Under-desk black cable tray
    b.box((1.42, 0.14, 0.07), (0, 0.30, 0.63), mat="MAT_CSN_BlackSteel")
    # White rolling pedestal drawer unit under right side
    px, py = 0.50, -0.08
    b.box((0.42, 0.56, 0.60), (px, py, 0.36), mat="MAT_CSN_DeskWhite", bevel=0.012)
    # 3 drawer fronts + aluminum bar pulls
    for dz in (0.17, 0.36, 0.55):
        b.box((0.38, 0.02, 0.16), (px, py - 0.285, dz), mat="MAT_CSN_DeskWhite")
        b.box((0.14, 0.018, 0.016), (px, py - 0.30, dz + 0.045), mat="MAT_CSN_Aluminum")
    # 4 caster wheels
    for cx in (-0.15, 0.15):
        for cy in (-0.21, 0.21):
            b.cyl(0.028, 0.026, (px + cx, py + cy, 0.028), rot=(0, math.pi / 2, 0), segs=8, mat="MAT_CSN_BlackSteel")
    return b.build()


def make_quad_monitor_rig():
    # 2. CSN_QuadMonitorRig (1.45W x 0.45D x 0.85H, <= 2000 tris)
    b = AssetBuilder("CSN_QuadMonitorRig")
    # Desk clamp base & central brushed-silver pole
    b.box((0.12, 0.12, 0.03), (0, 0.165, 0.015), mat="MAT_CSN_Aluminum", bevel=0.006)
    b.cyl(0.022, 0.72, (0, 0.165, 0.38), segs=10, mat="MAT_CSN_Aluminum")
    b.cyl(0.028, 0.03, (0, 0.165, 0.74), segs=10, mat="MAT_CSN_BlackSteel")

    # 2x2 monitors with ±10 deg wrap-around curve
    # Each monitor: 0.66W x 0.032D x 0.36H
    # Left/right centers at X = ±0.355 so total width with yaw ≈ 1.45m
    screen_mats = [
        ("MAT_CSN_EmissiveChartBlue",  "MAT_CSN_EmissiveChartGreen"),
        ("MAT_CSN_EmissiveDarkTerm",   "MAT_CSN_EmissiveChartRed"),
        ("MAT_CSN_EmissiveChartGreen", "MAT_CSN_EmissiveChartBlue"),
        ("MAT_CSN_EmissiveChartBlue",  "MAT_CSN_EmissiveChartGreen"),
    ]
    idx = 0
    for row_z, pitch in ((0.67, -0.05), (0.28, 0.02)):
        # Pole collar for this row
        b.cyl(0.032, 0.05, (0, 0.165, row_z), segs=10, mat="MAT_CSN_BlackSteel")
        for side in (-1, 1):
            yaw = side * math.radians(-10.0)
            mx = side * 0.365
            my = 0.075
            # Articulated silver arm: inner segment + elbow + outer segment
            ex = side * 0.19
            ey = 0.145
            b.box((0.20, 0.024, 0.026), (side * 0.10, 0.155, row_z), rot=(0, 0, -side * 0.12), mat="MAT_CSN_Aluminum")
            b.cyl(0.020, 0.044, (ex, ey, row_z), segs=8, mat="MAT_CSN_Aluminum")
            b.box((0.18, 0.024, 0.026), (side * 0.275, 0.12, row_z), rot=(0, 0, side * 0.26), mat="MAT_CSN_Aluminum")
            # VESA mount
            b.box((0.10, 0.024, 0.10), (mx, my + 0.022, row_z), rot=(pitch, 0, yaw), mat="MAT_CSN_BlackSteel")
            # Monitor housing (slim bezel)
            b.box((0.66, 0.032, 0.36), (mx, my, row_z), rot=(pitch, 0, yaw), mat="MAT_CSN_BlackSteel", bevel=0.008)
            # Glowing screen face (front is -Y)
            s_mat, a_mat = screen_mats[idx]
            idx += 1
            rot_m = Euler((pitch, 0, yaw), 'XYZ').to_matrix()
            scr_offset = rot_m @ Vector((0, -0.017, 0))
            b.box((0.62, 0.005, 0.32), Vector((mx, my, row_z)) + scr_offset, rot=(pitch, 0, yaw), mat=s_mat)
            # Accent chart bars on screen
            bar_offset = rot_m @ Vector((-0.10, -0.020, -0.04))
            b.box((0.26, 0.004, 0.07), Vector((mx, my, row_z)) + bar_offset, rot=(pitch, 0, yaw), mat=a_mat)
            bar2_offset = rot_m @ Vector((0.14, -0.020, 0.05))
            b.box((0.18, 0.004, 0.05), Vector((mx, my, row_z)) + bar2_offset, rot=(pitch, 0, yaw), mat="MAT_CSN_EmissiveDarkTerm")

    # Sleek black mechanical keyboard at front (-Y)
    ky = -0.155
    b.box((0.44, 0.14, 0.024), (-0.06, ky, 0.012), mat="MAT_CSN_BlackSteel", bevel=0.005)
    b.box((0.40, 0.105, 0.014), (-0.06, ky + 0.004, 0.027), mat="MAT_CSN_MeshDark")
    b.box((0.39, 0.012, 0.006), (-0.06, ky + 0.060, 0.025), mat="MAT_CSN_EmissiveChartBlue")
    # Wireless mouse
    b.box((0.066, 0.115, 0.032), (0.28, ky, 0.016), mat="MAT_CSN_BlackSteel", bevel=0.012)
    b.box((0.010, 0.026, 0.008), (0.28, ky - 0.024, 0.032), mat="MAT_CSN_Aluminum")

    return b.build()


def make_ergonomic_chair():
    # 3. CSN_ErgonomicChair (0.62W x 0.60D x 1.02H, <= 1400 tris)
    b = AssetBuilder("CSN_ErgonomicChair")
    # 5-star aluminum caster base
    b.cyl(0.045, 0.07, (0, 0, 0.10), segs=10, mat="MAT_CSN_Aluminum")
    for i in range(5):
        ang = i * (2.0 * math.pi / 5.0) + math.pi / 10.0
        ca, sa = math.cos(ang), math.sin(ang)
        # Arm
        b.box((0.26, 0.034, 0.028), (ca * 0.145, sa * 0.145, 0.085), rot=(0, 0.08, ang), mat="MAT_CSN_Aluminum")
        # Caster wheel
        b.cyl(0.030, 0.036, (ca * 0.27, sa * 0.27, 0.030), rot=(0, math.pi / 2, ang), segs=8, mat="MAT_CSN_BlackSteel")
        b.cyl(0.014, 0.030, (ca * 0.27, sa * 0.27, 0.062), segs=6, mat="MAT_CSN_Aluminum")

    # Hydraulic stem & tilt mechanism
    b.cyl(0.024, 0.30, (0, 0, 0.26), segs=10, mat="MAT_CSN_Aluminum")
    b.box((0.18, 0.22, 0.07), (0, 0.01, 0.41), mat="MAT_CSN_BlackSteel", bevel=0.008)

    # Seat pan (Aeron-style perimeter + dark mesh center)
    b.box((0.50, 0.48, 0.055), (0, -0.02, 0.465), mat="MAT_CSN_BlackSteel", bevel=0.014)
    b.box((0.42, 0.40, 0.060), (0, -0.02, 0.468), mat="MAT_CSN_MeshDark", bevel=0.010)

    # Backrest spine + curved Aeron frame + dark mesh + lumbar bar
    b.box((0.065, 0.05, 0.22), (0, 0.23, 0.50), rot=(0.25, 0, 0), mat="MAT_CSN_Aluminum")
    # Outer backrest frame rails (left, right, top, bottom)
    b.box((0.045, 0.042, 0.52), (-0.21, 0.24, 0.75), rot=(-0.10, 0, 0), mat="MAT_CSN_BlackSteel", bevel=0.008)
    b.box((0.045, 0.042, 0.52), ( 0.21, 0.24, 0.75), rot=(-0.10, 0, 0), mat="MAT_CSN_BlackSteel", bevel=0.008)
    b.box((0.46, 0.045, 0.048), (0, 0.265, 0.996), rot=(-0.10, 0, 0), mat="MAT_CSN_BlackSteel", bevel=0.010)
    b.box((0.44, 0.042, 0.045), (0, 0.215, 0.51), rot=(-0.10, 0, 0), mat="MAT_CSN_BlackSteel", bevel=0.008)
    # Inset backrest mesh panel
    b.box((0.39, 0.024, 0.46), (0, 0.24, 0.755), rot=(-0.10, 0, 0), mat="MAT_CSN_MeshDark")
    # Lumbar support bar
    b.box((0.38, 0.036, 0.055), (0, 0.255, 0.65), rot=(-0.10, 0, 0), mat="MAT_CSN_Aluminum", bevel=0.006)

    # Sleek T-armrests (spanning 0.62W)
    for sx in (-1, 1):
        b.box((0.030, 0.036, 0.20), (sx * 0.275, 0.02, 0.56), mat="MAT_CSN_Aluminum")
        b.box((0.070, 0.26, 0.032), (sx * 0.275, -0.02, 0.67), mat="MAT_CSN_MeshDark", bevel=0.008)

    return b.build()


def make_mezzanine_facade():
    # 4. CSN_MezzanineFacade (4.00W x 0.55D x 1.45H, <= 600 tris)
    b = AssetBuilder("CSN_MezzanineFacade")
    # Cantilevered pale bleached oak angled overhang fascia beam (Z=0.0..0.48)
    # Back is +Y (+0.275), front overhang is -Y (-0.275)
    # Cross section in YZ: back-bottom (0.275, 0.0), front-angled-bottom (-0.275, 0.22),
    # front-top (-0.275, 0.48), back-top (0.275, 0.48)
    w2 = 2.00
    verts = [
        (-w2,  0.275, 0.00), ( w2,  0.275, 0.00),
        (-w2, -0.275, 0.20), ( w2, -0.275, 0.20),
        (-w2, -0.275, 0.48), ( w2, -0.275, 0.48),
        (-w2,  0.275, 0.48), ( w2,  0.275, 0.48),
    ]
    faces = [
        (0, 1, 3, 2), # angled soffit
        (2, 3, 5, 4), # front fascia
        (4, 5, 7, 6), # top deck
        (6, 7, 1, 0), # back
        (0, 2, 4, 6), # left cap
        (1, 7, 5, 3), # right cap
    ]
    b.wedge(verts, faces, mat="MAT_CSN_PaleOak", bevel=0.015)

    # Inset black-steel-mullioned 4x3 industrial glass mezzanine windows (Z=0.48..1.45)
    wy = 0.08
    # Perimeter frame (top, bottom, left, right)
    b.box((4.00, 0.10, 0.055), (0, wy, 0.5075), mat="MAT_CSN_BlackSteel")
    b.box((4.00, 0.10, 0.055), (0, wy, 1.4225), mat="MAT_CSN_BlackSteel")
    for sx in (-1.9725, 1.9725):
        b.box((0.055, 0.10, 0.97), (sx, wy, 0.965), mat="MAT_CSN_BlackSteel")
    # 3 interior vertical mullions (4 columns)
    for mx in (-1.0, 0.0, 1.0):
        b.box((0.040, 0.085, 0.92), (mx, wy, 0.965), mat="MAT_CSN_BlackSteel")
    # 2 interior horizontal mullions (3 rows)
    for mz in (0.80, 1.13):
        b.box((3.92, 0.085, 0.036), (0, wy, mz), mat="MAT_CSN_BlackSteel")
    # Glass pane
    b.box((3.92, 0.018, 0.90), (0, wy, 0.965), mat="MAT_CSN_Glass")

    return b.build()


def make_glass_partition():
    # 5. CSN_GlassPartition (2.00W x 0.12D x 3.80H, <= 500 tris)
    b = AssetBuilder("CSN_GlassPartition")
    # Perimeter frame
    b.box((2.00, 0.12, 0.08), (0, 0, 0.04), mat="MAT_CSN_BlackSteel")
    b.box((2.00, 0.12, 0.08), (0, 0, 3.76), mat="MAT_CSN_BlackSteel")
    for sx in (-0.97, 0.97):
        b.box((0.06, 0.12, 3.64), (sx, 0, 1.90), mat="MAT_CSN_BlackSteel")
    # 3x5 mullion grid (2 interior verticals, 4 interior horizontals)
    for mx in (-0.333, 0.333):
        b.box((0.042, 0.095, 3.64), (mx, 0, 1.90), mat="MAT_CSN_BlackSteel")
    for i in range(1, 5):
        mz = 0.08 + i * (3.64 / 5.0)
        b.box((1.90, 0.095, 0.038), (0, 0, mz), mat="MAT_CSN_BlackSteel")
    # Glass pane
    b.box((1.90, 0.018, 3.64), (0, 0, 1.90), mat="MAT_CSN_Glass")
    return b.build()


def make_white_column():
    # 6. CSN_WhiteColumn (0.65W x 0.65D x 3.80H, <= 300 tris)
    b = AssetBuilder("CSN_WhiteColumn")
    # Recessed black-steel kickplate reveal at base
    b.box((0.60, 0.60, 0.12), (0, 0, 0.06), mat="MAT_CSN_BlackSteel")
    # Crisp matte-white square atrium structural column
    b.box((0.65, 0.65, 3.60), (0, 0, 1.92), mat="MAT_CSN_DeskWhite", bevel=0.016)
    # Top shadow reveal cap
    b.box((0.60, 0.60, 0.08), (0, 0, 3.76), mat="MAT_CSN_BlackSteel")
    return b.build()


def make_linear_ceiling_coffer():
    # 7. CSN_LinearCeilingCoffer (2.00W x 2.00D x 0.20H, <= 400 tris)
    b = AssetBuilder("CSN_LinearCeilingCoffer")
    # Top backing slab
    b.box((2.00, 2.00, 0.04), (0, 0, 0.18), mat="MAT_CSN_DeskWhite")
    # Perimeter coffer rim (4 sides, hanging down to Z=0.0)
    b.box((2.00, 0.14, 0.16), (0, -0.93, 0.08), mat="MAT_CSN_DeskWhite", bevel=0.010)
    b.box((2.00, 0.14, 0.16), (0,  0.93, 0.08), mat="MAT_CSN_DeskWhite", bevel=0.010)
    b.box((0.14, 1.72, 0.16), (-0.93, 0, 0.08), mat="MAT_CSN_DeskWhite", bevel=0.010)
    b.box((0.14, 1.72, 0.16), ( 0.93, 0, 0.08), mat="MAT_CSN_DeskWhite", bevel=0.010)
    # Acoustic ribbed beams parallel to X
    for ry in (-0.68, -0.44, -0.22, 0.22, 0.44, 0.68):
        b.box((1.72, 0.055, 0.13), (0, ry, 0.095), mat="MAT_CSN_DeskWhite")
    # Central aluminum LED channel + bright cool-white linear LED strip
    b.box((1.76, 0.22, 0.06), (0, 0, 0.13), mat="MAT_CSN_Aluminum")
    b.box((1.72, 0.15, 0.035), (0, 0, 0.095), mat="MAT_CSN_EmissiveLED")
    return b.build()


def make_modern_exec_desk():
    # 8. CSN_ModernExecDesk (2.40W x 1.15D x 0.76H desk height; with monitors ~1.24H, <= 1600 tris)
    b = AssetBuilder("CSN_ModernExecDesk")
    # Matte-white desktop (2.40 x 1.15 x 0.055, top at Z=0.76)
    b.box((2.40, 1.15, 0.055), (0, 0, 0.7325), mat="MAT_CSN_DeskWhite", bevel=0.014)
    # Pale-oak front modesty apron & right floating executive drawer credenza
    b.box((1.65, 0.045, 0.48), (-0.22, -0.44, 0.44), mat="MAT_CSN_PaleOak", bevel=0.010)
    b.box((0.52, 0.96, 0.54), (0.86, 0.0, 0.41), mat="MAT_CSN_PaleOak", bevel=0.012)
    # Drawer seams + aluminum pulls on inner side (+Y facing boss)
    for dz in (0.28, 0.52):
        b.box((0.46, 0.02, 0.20), (0.86, 0.485, dz), mat="MAT_CSN_DeskWhite")
        b.box((0.16, 0.018, 0.016), (0.86, 0.50, dz + 0.05), mat="MAT_CSN_Aluminum")
    # Brushed-aluminum sculpted loop legs on left & right base
    b.box((0.06, 0.98, 0.045), (-1.06, 0.0, 0.0225), mat="MAT_CSN_Aluminum", bevel=0.008)
    b.box((0.06, 0.06, 0.68), (-1.06, -0.44, 0.365), mat="MAT_CSN_Aluminum")
    b.box((0.06, 0.06, 0.68), (-1.06,  0.44, 0.365), mat="MAT_CSN_Aluminum")
    b.box((0.50, 0.92, 0.045), (0.86, 0.0, 0.0225), mat="MAT_CSN_Aluminum", bevel=0.008)
    b.box((0.05, 0.86, 0.12), (0.86, 0.0, 0.09), mat="MAT_CSN_BlackSteel")

    # Dark executive desk blotter & sleek keyboard (boss sits at +Y, visitors at -Y)
    b.box((0.86, 0.40, 0.008), (-0.15, 0.24, 0.764), mat="MAT_CSN_MeshDark")
    b.box((0.42, 0.13, 0.020), (-0.15, 0.26, 0.778), mat="MAT_CSN_BlackSteel", bevel=0.004)

    # Dual ultrawide curved-angle glowing terminal displays on silver arms
    b.box((0.16, 0.12, 0.025), (-0.15, -0.34, 0.772), mat="MAT_CSN_Aluminum")
    b.cyl(0.024, 0.36, (-0.15, -0.34, 0.95), segs=10, mat="MAT_CSN_Aluminum")
    for side, s_mat, a_mat in (
        (-1, "MAT_CSN_EmissiveChartBlue",  "MAT_CSN_EmissiveChartGreen"),
        ( 1, "MAT_CSN_EmissiveChartGreen", "MAT_CSN_EmissiveChartRed"),
    ):
        yaw = side * math.radians(13.0)
        mx = -0.15 + side * 0.41
        my = -0.22
        mz = 1.07
        # Silver arm
        b.box((0.36, 0.026, 0.028), (-0.15 + side * 0.20, -0.29, 1.05), rot=(0, 0, -side * 0.22), mat="MAT_CSN_Aluminum")
        # Ultrawide monitor bezel (facing +Y toward boss)
        b.box((0.78, 0.036, 0.34), (mx, my, mz), rot=(0, 0, yaw), mat="MAT_CSN_BlackSteel", bevel=0.008)
        rot_m = Euler((0, 0, yaw), 'XYZ').to_matrix()
        b.box((0.74, 0.005, 0.30), Vector((mx, my, mz)) + rot_m @ Vector((0, 0.019, 0)), rot=(0, 0, yaw), mat=s_mat)
        b.box((0.28, 0.004, 0.08), Vector((mx, my, mz)) + rot_m @ Vector((-0.14, 0.022, -0.04)), rot=(0, 0, yaw), mat=a_mat)

    return b.build()


def make_modern_server_rack():
    # 9. CSN_ModernServerRack (0.90W x 0.95D x 2.30H, <= 1400 tris)
    b = AssetBuilder("CSN_ModernServerRack")
    # Leveling feet
    for fx in (-0.38, 0.38):
        for fy in (-0.40, 0.40):
            b.cyl(0.035, 0.05, (fx, fy, 0.025), segs=8, mat="MAT_CSN_Aluminum")
    # Main high-density matte-black chassis
    b.box((0.90, 0.95, 2.25), (0, 0, 1.175), mat="MAT_CSN_BlackSteel", bevel=0.015)
    # Recessed front perforated door panel (-Y face)
    b.box((0.76, 0.03, 2.08), (0, -0.468, 1.18), mat="MAT_CSN_MeshDark")
    # Horizontal server U-bay ribs
    for i in range(9):
        rz = 0.28 + i * 0.22
        b.box((0.70, 0.02, 0.03), (0, -0.482, rz), mat="MAT_CSN_BlackSteel")
    # Vertical cyan & green fiber LED indicator columns
    b.box((0.026, 0.02, 1.96), (-0.40, -0.478, 1.18), mat="MAT_CSN_EmissiveChartBlue")
    b.box((0.026, 0.02, 1.96), ( 0.40, -0.478, 1.18), mat="MAT_CSN_EmissiveChartGreen")
    # Top status header strip & red alert LED
    b.box((0.46, 0.022, 0.045), (-0.08, -0.478, 2.16), mat="MAT_CSN_EmissiveDarkTerm")
    b.box((0.05, 0.024, 0.028), ( 0.26, -0.480, 2.16), mat="MAT_CSN_EmissiveChartRed")
    # Vertical brushed-aluminum handle
    b.box((0.028, 0.045, 0.30), (0.31, -0.495, 1.12), mat="MAT_CSN_Aluminum", bevel=0.006)
    return b.build()


def make_modern_printer():
    # 10. CSN_ModernPrinter (1.05W x 0.80D x 1.15H, <= 1200 tris)
    b = AssetBuilder("CSN_ModernPrinter")
    # Base plinth + lower paper tray pedestal
    b.box((0.78, 0.76, 0.06), (-0.06, 0.0, 0.03), mat="MAT_CSN_BlackSteel")
    b.box((0.82, 0.78, 0.62), (-0.06, 0.0, 0.37), mat="MAT_CSN_DeskWhite", bevel=0.014)
    # 3 stacked paper drawer fronts with charcoal recessed handles
    for dz in (0.18, 0.37, 0.56):
        b.box((0.74, 0.025, 0.16), (-0.06, -0.392, dz), mat="MAT_CSN_DeskWhite")
        b.box((0.24, 0.020, 0.032), (-0.06, -0.402, dz + 0.04), mat="MAT_CSN_MeshDark")
    # Mid-section with recessed output catch bin
    b.box((0.26, 0.76, 0.26), (0.22, 0.0, 0.81), mat="MAT_CSN_DeskWhite", bevel=0.010)
    b.box((0.54, 0.44, 0.24), (-0.18, 0.16, 0.80), mat="MAT_CSN_MeshDark")
    b.box((0.50, 0.34, 0.03), (-0.18, -0.18, 0.695), mat="MAT_CSN_BlackSteel")
    # Upper scanner deck & automatic document feeder (ADF)
    b.box((0.84, 0.78, 0.14), (-0.06, 0.0, 0.99), mat="MAT_CSN_DeskWhite", bevel=0.012)
    b.box((0.68, 0.56, 0.09), (-0.10, 0.04, 1.105), mat="MAT_CSN_MeshDark", bevel=0.012)
    b.box((0.28, 0.36, 0.022), (0.22, 0.04, 1.075), rot=(0, 0.18, 0), mat="MAT_CSN_DeskWhite")
    # Right-side fold-out bypass tray (bringing total width to 1.05W)
    b.box((0.22, 0.46, 0.028), (0.45, 0.0, 0.74), rot=(0, -0.35, 0), mat="MAT_CSN_MeshDark")
    # Angled glowing cyan touchscreen control panel on front-right
    b.box((0.28, 0.14, 0.055), (0.24, -0.36, 1.02), rot=(0.55, 0, 0), mat="MAT_CSN_BlackSteel", bevel=0.008)
    b.box((0.21, 0.095, 0.012), (0.24, -0.375, 1.045), rot=(0.55, 0, 0), mat="MAT_CSN_EmissiveChartBlue")
    return b.build()


def make_espresso_break_bar():
    # 11. CSN_EspressoBreakBar (4.60W x 0.90D x 1.45H, <= 1600 tris)
    # Filtered water dispenser tower at left end (X = -2.0m)
    b = AssetBuilder("CSN_EspressoBreakBar")
    # Water dispenser tower at left end (X = -2.0m, span X=-2.30..-1.76)
    wx = -2.02
    b.box((0.52, 0.58, 1.45), (wx, 0.06, 0.725), mat="MAT_CSN_DeskWhite", bevel=0.016)
    b.box((0.46, 0.04, 0.56), (wx, -0.23, 0.34), mat="MAT_CSN_Aluminum")
    # Dark dispense alcove
    b.box((0.36, 0.16, 0.34), (wx, -0.17, 0.92), mat="MAT_CSN_BlackSteel")
    b.box((0.34, 0.02, 0.04), (wx, -0.245, 1.18), mat="MAT_CSN_EmissiveChartBlue")
    b.cyl(0.014, 0.06, (wx - 0.06, -0.20, 1.05), segs=8, mat="MAT_CSN_Aluminum")
    b.cyl(0.014, 0.06, (wx + 0.06, -0.20, 1.05), segs=8, mat="MAT_CSN_Aluminum")

    # Main kitchenette counter (X=-1.68..+2.30, length 3.98m, depth 0.90m)
    cx = 0.31
    # Black toe kick
    b.box((3.92, 0.78, 0.08), (cx, 0.04, 0.04), mat="MAT_CSN_BlackSteel")
    # Pale-oak cabinet base
    b.box((3.98, 0.86, 0.78), (cx, 0.02, 0.47), mat="MAT_CSN_PaleOak", bevel=0.012)
    # 5 cabinet door panels with aluminum bar pulls
    for i in range(5):
        dx = -1.25 + i * 0.78
        b.box((0.72, 0.025, 0.68), (dx, -0.422, 0.48), mat="MAT_CSN_PaleOak")
        b.box((0.18, 0.022, 0.018), (dx, -0.442, 0.74), mat="MAT_CSN_Aluminum")
    # White-quartz countertop (Z=0.86..0.92) & backsplash (Z=0.92..1.08)
    b.box((4.02, 0.90, 0.06), (cx, 0.0, 0.89), mat="MAT_CSN_DeskWhite", bevel=0.012)
    b.box((4.02, 0.05, 0.16), (cx, 0.425, 1.00), mat="MAT_CSN_DeskWhite")

    # Brushed-aluminum commercial espresso machine (center-left X=-0.78)
    ex = -0.78
    b.box((0.82, 0.54, 0.08), (ex, 0.04, 0.96), mat="MAT_CSN_BlackSteel") # drip tray base
    b.box((0.80, 0.46, 0.44), (ex, 0.08, 1.18), mat="MAT_CSN_Aluminum", bevel=0.014)
    b.box((0.74, 0.18, 0.12), (ex, -0.14, 1.32), mat="MAT_CSN_Aluminum", bevel=0.008) # group hood
    # Dual portafilters
    for px in (ex - 0.18, ex + 0.18):
        b.cyl(0.042, 0.05, (px, -0.14, 1.23), segs=10, mat="MAT_CSN_BlackSteel")
        b.box((0.026, 0.15, 0.026), (px, -0.24, 1.21), rot=(0.2, 0, 0), mat="MAT_CSN_BlackSteel")
    # Glowing status LEDs on espresso front
    b.box((0.18, 0.015, 0.03), (ex, -0.232, 1.34), mat="MAT_CSN_EmissiveChartGreen")
    # Espresso cups stacked on top warmer
    for ux in (ex - 0.20, ex - 0.06, ex + 0.10):
        b.cyl(0.038, 0.065, (ux, 0.08, 1.43), segs=8, mat="MAT_CSN_DeskWhite")

    # Sleek black microwave (center-right X=+0.58)
    mx = 0.58
    b.box((0.58, 0.42, 0.34), (mx, 0.10, 1.09), mat="MAT_CSN_BlackSteel", bevel=0.012)
    b.box((0.36, 0.02, 0.24), (mx - 0.06, -0.112, 1.09), mat="MAT_CSN_Glass")
    b.box((0.10, 0.016, 0.045), (mx + 0.20, -0.112, 1.17), mat="MAT_CSN_EmissiveChartGreen")
    b.box((0.025, 0.03, 0.22), (mx + 0.14, -0.125, 1.09), mat="MAT_CSN_Aluminum")

    # Stainless 4-slot toaster (right X=+1.55)
    tx = 1.55
    b.box((0.34, 0.28, 0.22), (tx, 0.12, 1.03), mat="MAT_CSN_Aluminum", bevel=0.014)
    b.box((0.26, 0.035, 0.015), (tx, 0.07, 1.142), mat="MAT_CSN_BlackSteel")
    b.box((0.26, 0.035, 0.015), (tx, 0.17, 1.142), mat="MAT_CSN_BlackSteel")
    b.box((0.05, 0.025, 0.025), (tx, -0.028, 1.06), mat="MAT_CSN_BlackSteel")

    return b.build()


def make_modern_breaker_panel():
    # 12. CSN_ModernBreakerPanel (0.95W x 0.22D x 1.30H, <= 700 tris, origin back-center Y=0)
    b = AssetBuilder("CSN_ModernBreakerPanel")
    # Main brushed-aluminum enclosure (back at Y=0, extends to Y=-0.16)
    b.box((0.95, 0.16, 1.30), (0, -0.08, 0.65), mat="MAT_CSN_Aluminum", bevel=0.014)
    # Recessed black-steel upper control bezel
    b.box((0.78, 0.03, 0.48), (0, -0.165, 0.96), mat="MAT_CSN_BlackSteel", bevel=0.008)
    # Glowing cyan digital load screen
    b.box((0.46, 0.018, 0.28), (-0.10, -0.182, 0.98), mat="MAT_CSN_EmissiveChartBlue")
    # Phase status LEDs (green/green/red)
    b.box((0.04, 0.02, 0.04), (0.24, -0.182, 1.08), mat="MAT_CSN_EmissiveChartGreen")
    b.box((0.04, 0.02, 0.04), (0.24, -0.182, 1.00), mat="MAT_CSN_EmissiveChartGreen")
    b.box((0.04, 0.02, 0.04), (0.24, -0.182, 0.92), mat="MAT_CSN_EmissiveChartRed")
    # Bold red emergency cutoff switch on yellow warning plate (protrudes to Y=-0.22)
    b.box((0.22, 0.025, 0.22), (0.24, -0.172, 0.50), mat="MAT_CSN_HoodieYellow", bevel=0.006)
    b.cyl(0.055, 0.035, (0.24, -0.195, 0.50), rot=(math.pi / 2, 0, 0), segs=10, mat="MAT_CSN_HoodieRed")
    b.box((0.14, 0.035, 0.036), (0.24, -0.202, 0.50), rot=(0, 0.45, 0), mat="MAT_CSN_HoodieRed", bevel=0.005)
    # Lower breaker door seam & dark vent slots & handle
    b.box((0.44, 0.02, 0.46), (-0.16, -0.165, 0.40), mat="MAT_CSN_Aluminum")
    for vz in (0.24, 0.30, 0.36):
        b.box((0.32, 0.024, 0.022), (-0.16, -0.172, vz), mat="MAT_CSN_BlackSteel")
    b.box((0.03, 0.04, 0.16), (-0.34, -0.185, 0.52), mat="MAT_CSN_BlackSteel")
    return b.build(wall_mounted=True)


def make_quant_clutter_pack():
    # 13. CSN_QuantClutterPack (0.90W x 0.65D x <=0.55H, <= 900 tris)
    b = AssetBuilder("CSN_QuantClutterPack")
    # 1) Draped / folded bright yellow hoodie (left/back cluster)
    b.box((0.44, 0.36, 0.13), (-0.23, 0.08, 0.065), rot=(0, 0, 0.14), mat="MAT_CSN_HoodieYellow", bevel=0.022)
    b.box((0.30, 0.24, 0.10), (-0.20, 0.12, 0.155), rot=(0.08, -0.06, -0.18), mat="MAT_CSN_HoodieYellow", bevel=0.020)
    # Rolled sleeve
    b.cyl(0.055, 0.34, (-0.32, -0.10, 0.055), rot=(0.1, math.pi / 2, 0.42), segs=10, mat="MAT_CSN_HoodieYellow")

    # 2) Insulated stainless water bottle (back-right)
    bx, by = 0.24, 0.18
    b.cyl(0.046, 0.24, (bx, by, 0.12), segs=10, mat="MAT_CSN_Aluminum", bevel=0.008)
    b.cyl(0.036, 0.045, (bx, by, 0.26), segs=8, mat="MAT_CSN_BlackSteel")
    b.torus(0.022, 0.007, major_segs=8, minor_segs=4, center=(bx, by, 0.295), rot=(math.pi / 2, 0, 0.3), mat="MAT_CSN_BlackSteel")

    # 3) Ceramic coffee mug (front-right)
    mx, my = 0.33, -0.16
    b.cyl(0.048, 0.115, (mx, my, 0.0575), segs=10, mat="MAT_CSN_DeskWhite", bevel=0.006)
    b.cyl(0.040, 0.010, (mx, my, 0.112), segs=8, mat="MAT_CSN_HairDark") # dark coffee top
    b.box((0.038, 0.016, 0.065), (mx + 0.055, my, 0.060), mat="MAT_CSN_DeskWhite", bevel=0.005)

    # 4) Coiled black cable loop (front-left/center)
    b.torus(0.085, 0.011, major_segs=10, minor_segs=5, center=(-0.06, -0.22, 0.012), mat="MAT_CSN_BlackSteel")
    b.torus(0.072, 0.010, major_segs=10, minor_segs=5, center=(-0.05, -0.21, 0.028), mat="MAT_CSN_BlackSteel")
    b.box((0.045, 0.018, 0.014), (0.04, -0.26, 0.012), rot=(0, 0, -0.35), mat="MAT_CSN_Aluminum")

    # 5) Colorful sticky-note block & fanned notes (front-center-right)
    b.box((0.11, 0.11, 0.045), (0.14, -0.20, 0.0225), rot=(0, 0, 0.12), mat="MAT_CSN_LimeAccent", bevel=0.004)
    b.box((0.105, 0.105, 0.014), (0.15, -0.19, 0.050), rot=(0, 0, -0.18), mat="MAT_CSN_HoodieYellow")
    b.box((0.10, 0.10, 0.010), (0.13, -0.21, 0.060), rot=(0, 0, 0.30), mat="MAT_CSN_HoodieCobalt")

    return b.build()


def make_trading_pennant():
    # 14. CSN_TradingPennant (0.40W x 0.12D x 2.15H, <= 400 tris)
    b = AssetBuilder("CSN_TradingPennant")
    # Weighted floor-mounted base (0.12D x 0.24W oval/block or 0.12D base)
    # Keep depth <= 0.12m as specified (0.40W x 0.12D x 2.15H)
    b.box((0.26, 0.12, 0.035), (0, 0, 0.0175), mat="MAT_CSN_BlackSteel", bevel=0.008)
    b.box((0.22, 0.10, 0.020), (0, 0, 0.045), mat="MAT_CSN_Aluminum", bevel=0.005)
    # Tall brushed-silver stand pole
    b.cyl(0.016, 2.06, (-0.16, 0, 1.07), segs=10, mat="MAT_CSN_Aluminum")
    b.cyl(0.026, 0.05, (-0.16, 0, 2.125), segs=10, mat="MAT_CSN_Aluminum", bevel=0.008)
    # Bright yellow triangular quant trading-desk pennant flag (Z=1.66..2.08, X=-0.14..+0.24)
    y_t = 0.010
    verts = [
        (-0.14, -y_t, 1.66), (-0.14,  y_t, 1.66),
        (-0.14, -y_t, 2.08), (-0.14,  y_t, 2.08),
        ( 0.24, -y_t, 1.87), ( 0.24,  y_t, 1.87),
    ]
    faces = [
        (0, 4, 2),       # front triangle
        (1, 3, 5),       # back triangle
        (0, 1, 5, 4),    # bottom edge
        (2, 4, 5, 3),    # top edge
        (0, 2, 3, 1),    # hoist edge
    ]
    b.wedge(verts, faces, mat="MAT_CSN_HoodieYellow")
    # Cobalt hoist trim strip
    b.box((0.045, 0.026, 0.40), (-0.135, 0, 1.87), mat="MAT_CSN_HoodieCobalt")
    return b.build()


def make_lime_accent_wall():
    # 15. CSN_LimeAccentWall (2.00W x 0.12D x 2.60H, <= 400 tris, origin back-center Y=0)
    b = AssetBuilder("CSN_LimeAccentWall")
    # Acoustic dark backing panel (flush at Y=0 to Y=-0.04)
    b.box((2.00, 0.04, 2.60), (0, -0.02, 1.30), mat="MAT_CSN_MeshDark")
    # Top & bottom black-steel trim rails
    b.box((2.00, 0.12, 0.045), (0, -0.06, 0.0225), mat="MAT_CSN_BlackSteel")
    b.box((2.00, 0.12, 0.045), (0, -0.06, 2.5775), mat="MAT_CSN_BlackSteel")
    # 13 vertical lime-green acoustic wood slats (extending to Y=-0.12)
    n_slats = 13
    for i in range(n_slats):
        sx = -0.92 + i * (1.84 / (n_slats - 1))
        b.box((0.085, 0.08, 2.51), (sx, -0.08, 1.30), mat="MAT_CSN_LimeAccent")
    return b.build(wall_mounted=True)


def make_saboteur_locker():
    # 16. CSN_SaboteurLocker (1.10W x 0.70D x 2.10H, <= 900 tris)
    b = AssetBuilder("CSN_SaboteurLocker")
    # Recessed black-steel plinth
    b.box((1.04, 0.64, 0.10), (0, 0.01, 0.05), mat="MAT_CSN_BlackSteel")
    # Matte-white main locker carcass
    b.box((1.10, 0.68, 2.00), (0, 0.01, 1.10), mat="MAT_CSN_DeskWhite", bevel=0.016)
    # Twin front locker doors (-Y face)
    for sx in (-0.265, 0.265):
        b.box((0.50, 0.032, 1.92), (sx, -0.334, 1.10), mat="MAT_CSN_DeskWhite", bevel=0.008)
        # Top & bottom vent slots
        for vz in (1.92, 1.86, 0.30, 0.24):
            b.box((0.30, 0.016, 0.020), (sx, -0.348, vz), mat="MAT_CSN_MeshDark")
    # Recessed brushed-aluminum vertical grab handles
    b.box((0.032, 0.036, 0.32), (-0.065, -0.354, 1.12), mat="MAT_CSN_Aluminum", bevel=0.006)
    b.box((0.032, 0.036, 0.32), ( 0.065, -0.354, 1.12), mat="MAT_CSN_Aluminum", bevel=0.006)
    # Smart electronic keypad on right door
    b.box((0.12, 0.030, 0.20), (0.24, -0.354, 1.32), mat="MAT_CSN_BlackSteel", bevel=0.006)
    b.box((0.08, 0.015, 0.11), (0.24, -0.366, 1.30), mat="MAT_CSN_EmissiveChartBlue")
    b.box((0.05, 0.015, 0.022), (0.24, -0.366, 1.39), mat="MAT_CSN_EmissiveChartGreen")
    return b.build()


def make_character_quant():
    # 17. CSN_CharacterQuant (0.60W x 0.36D x 1.80H, <= 2000 tris)
    # Blocky Dale & Dawson style casual quant employee
    b = AssetBuilder("CSN_CharacterQuant")

    # Blocky white-sole sneakers (Z=0.0..0.11)
    for sx in (-0.115, 0.115):
        b.box((0.14, 0.26, 0.042), (sx, -0.025, 0.021), mat="MAT_CSN_DeskWhite", bevel=0.008)
        b.box((0.13, 0.22, 0.072), (sx, -0.010, 0.074), mat="MAT_CSN_BlackSteel", bevel=0.012)
        b.box((0.132, 0.05, 0.032), (sx, -0.06, 0.078), mat="MAT_CSN_HoodieCobalt")

    # Casual relaxed jeans legs (Z=0.11..0.80) + pelvis
    for sx in (-0.115, 0.115):
        b.box((0.155, 0.185, 0.69), (sx, 0.0, 0.455), mat="MAT_CSN_JeansBlue", bevel=0.016)
    b.box((0.39, 0.22, 0.14), (0, 0.0, 0.80), mat="MAT_CSN_JeansBlue", bevel=0.016)

    # Relaxed cobalt hoodie torso (Z=0.80..1.38)
    b.box((0.42, 0.26, 0.58), (0, 0.0, 1.09), mat="MAT_CSN_HoodieCobalt", bevel=0.022)
    # Kangaroo pocket on front (-Y)
    b.box((0.28, 0.045, 0.18), (0, -0.135, 0.94), mat="MAT_CSN_HoodieCobalt", bevel=0.012)
    # Bright yellow hoodie drawstrings
    b.box((0.018, 0.018, 0.18), (-0.055, -0.135, 1.24), mat="MAT_CSN_HoodieYellow")
    b.box((0.018, 0.018, 0.18), ( 0.055, -0.135, 1.24), mat="MAT_CSN_HoodieYellow")
    # Molded hood collar resting behind neck
    b.box((0.32, 0.16, 0.13), (0, 0.09, 1.38), mat="MAT_CSN_HoodieCobalt", bevel=0.020)
    b.box((0.24, 0.08, 0.07), (0, 0.06, 1.40), mat="MAT_CSN_HoodieYellow", bevel=0.012)

    # Arms (sleeves + blocky skin hands, total span = 0.60W)
    for sx in (-1, 1):
        # Upper/lower hoodie sleeve slightly angled outward
        b.box((0.115, 0.14, 0.48), (sx * 0.232, 0.0, 1.11), rot=(0, sx * 0.05, 0), mat="MAT_CSN_HoodieCobalt", bevel=0.016)
        # Cuff
        b.box((0.105, 0.125, 0.045), (sx * 0.242, 0.0, 0.86), mat="MAT_CSN_HoodieCobalt", bevel=0.008)
        # Blocky hand
        b.box((0.090, 0.105, 0.11), (sx * 0.246, -0.005, 0.79), mat="MAT_CSN_Skin", bevel=0.014)

    # Neck
    b.box((0.12, 0.12, 0.08), (0, 0.0, 1.41), mat="MAT_CSN_Skin", bevel=0.012)

    # Oversized rounded-block head (0.30W x 0.28D x 0.34H, Z=1.44..1.78)
    b.box((0.30, 0.28, 0.34), (0, -0.01, 1.61), mat="MAT_CSN_Skin", bevel=0.028)
    # Ears
    for sx in (-0.16, 0.16):
        b.box((0.035, 0.06, 0.085), (sx, 0.0, 1.60), mat="MAT_CSN_Skin", bevel=0.008)
    # Big bulbous expressive white cartoon eyes + large glossy black pupils + thick rounded eyebrows (-Y face)
    for side_sign in (-1.0, 1.0):
        sx = side_sign * 0.065
        # Big slightly oval protruding pure-white eyeball
        b.ellipsoid((0.062, 0.046, 0.070), (sx, -0.144, 1.615), mat="MAT_CSN_EyeWhite", u_segs=10, v_segs=6)
        # Large glossy black pupil (slightly focused inward for comedic expression)
        b.ellipsoid((0.034, 0.022, 0.038), (sx - side_sign * 0.008, -0.180, 1.615), mat="MAT_CSN_EyePupil", u_segs=8, v_segs=5)
        # Crisp white specular catchlight dot
        b.ellipsoid((0.010, 0.007, 0.011), (sx - side_sign * 0.008 - 0.012, -0.199, 1.629), mat="MAT_CSN_EyeWhite", u_segs=6, v_segs=4)
        # Thick chunky rounded dark eyebrow floating above eyeball (slightly quirky raised quant brow)
        b.box((0.095, 0.038, 0.034), (sx, -0.164, 1.696), rot=(0.0, side_sign * 0.10, 0.0), mat="MAT_CSN_HairDark", bevel=0.012)
    # Small chunky nose block tucked below the big eyes
    b.box((0.040, 0.036, 0.045), (0, -0.160, 1.555), mat="MAT_CSN_Skin", bevel=0.010)

    # Messy dark hair cap + tufts (reaching Z=1.80)
    b.box((0.325, 0.305, 0.115), (0, 0.005, 1.742), mat="MAT_CSN_HairDark", bevel=0.022)
    b.box((0.32, 0.12, 0.20), (0, 0.105, 1.62), mat="MAT_CSN_HairDark", bevel=0.016) # back hair
    b.box((0.08, 0.16, 0.10), (-0.145, 0.02, 1.68), mat="MAT_CSN_HairDark", bevel=0.012)
    b.box((0.08, 0.16, 0.10), ( 0.145, 0.02, 1.68), mat="MAT_CSN_HairDark", bevel=0.012)
    # Messy front fringe tuft
    b.box((0.18, 0.08, 0.065), (-0.03, -0.14, 1.73), rot=(0.15, 0.0, 0.12), mat="MAT_CSN_HairDark", bevel=0.012)

    return b.build()


# ---------------------------------------------------------------------------
# Export, Verification & Studio Overview Render
# ---------------------------------------------------------------------------

def count_tris(obj):
    tris = 0
    for p in obj.data.polygons:
        n = len(p.vertices)
        tris += max(0, n - 2)
    return tris

def get_bbox_dims(obj):
    xs = [v.co.x for v in obj.data.vertices]
    ys = [v.co.y for v in obj.data.vertices]
    zs = [v.co.z for v in obj.data.vertices]
    return (max(xs) - min(xs), max(ys) - min(ys), max(zs) - min(zs))

def export_fbx(obj, filepath):
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(
        filepath=filepath,
        use_selection=True,
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_ALL',
        axis_forward='-Z',
        axis_up='Y',
        use_mesh_modifiers=True,
        mesh_smooth_type='FACE',
        path_mode='COPY',
        embed_textures=True,
    )

def render_studio_contact_sheet(assets):
    # Arrange all 17 assets in a clean 3-row studio gallery
    # Facing -Y (camera looks from -Y/+Z towards +Y)
    layout = {
        # Front row (Y = -4.2)
        "CSN_CharacterQuant":     (-6.2, -4.2, 0.0,  0.25),
        "CSN_ErgonomicChair":     (-4.4, -4.2, 0.0, -0.35),
        "CSN_QuantClutterPack":   (-2.6, -4.2, 0.0,  0.15),
        "CSN_QuadMonitorRig":     (-0.4, -4.2, 0.0,  0.00),
        "CSN_ModernPrinter":      ( 2.0, -4.2, 0.0, -0.20),
        "CSN_TradingPennant":     ( 4.0, -4.2, 0.0,  0.10),
        "CSN_ModernBreakerPanel": ( 5.8, -4.2, 0.6,  0.00),

        # Middle row (Y = 0.0)
        "CSN_QuantDeskBank":      (-5.6,  0.0, 0.0,  0.00),
        "CSN_ModernExecDesk":     (-2.2,  0.0, 0.0,  math.pi), # rotate so monitors & front read well
        "CSN_ModernServerRack":   ( 0.8,  0.0, 0.0, -0.15),
        "CSN_SaboteurLocker":     ( 2.8,  0.0, 0.0, -0.10),
        "CSN_LinearCeilingCoffer":( 5.4,  0.0, 1.1,  0.00),

        # Back row (Y = 4.5)
        "CSN_EspressoBreakBar":   (-5.2,  4.5, 0.0,  0.00),
        "CSN_MezzanineFacade":    ( 0.2,  4.5, 0.8,  0.00),
        "CSN_GlassPartition":     ( 4.0,  4.5, 0.0,  0.00),
        "CSN_LimeAccentWall":     ( 6.6,  4.5, 0.0,  0.00),
        "CSN_WhiteColumn":        ( 8.4,  4.5, 0.0,  0.00),
    }

    for name, obj in assets.items():
        if name in layout:
            x, y, z, rz = layout[name]
            obj.location = (x, y, z)
            obj.rotation_euler = (0.0, 0.0, rz)
            # Tilt ceiling coffer slightly forward so the recessed linear LED strip is visible
            if name == "CSN_LinearCeilingCoffer":
                obj.rotation_euler = (math.radians(-62.0), 0.0, 0.0)

    # Studio backdrop floor (medium-cool grey so white desks & black racks both pop)
    bm = bmesh.new()
    bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=32.0)
    floor_mesh = bpy.data.meshes.new("StudioFloor")
    bm.to_mesh(floor_mesh)
    bm.free()
    floor_obj = bpy.data.objects.new("StudioFloor", floor_mesh)
    bpy.context.collection.objects.link(floor_obj)
    floor_mat = bpy.data.materials.new("StudioFloorMat")
    floor_mat.use_nodes = True
    bsdf = floor_mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = hex_to_rgba("#525A66")
    bsdf.inputs["Roughness"].default_value = 0.82
    floor_obj.data.materials.append(floor_mat)

    # World lighting
    world = bpy.context.scene.world
    if world is None:
        world = bpy.data.worlds.new("StudioWorld")
        bpy.context.scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = hex_to_rgba("#CBD5E1")
        bg.inputs["Strength"].default_value = 0.9

    # 3-Point Studio Area Lights
    def add_area_light(name, loc, target, energy, size, color_hex):
        ldata = bpy.data.lights.new(name=name, type='AREA')
        ldata.energy = energy
        ldata.size = size
        ldata.color = hex_to_rgba(color_hex)[:3]
        lobj = bpy.data.objects.new(name=name, object_data=ldata)
        bpy.context.collection.objects.link(lobj)
        lobj.location = Vector(loc)
        direction = Vector(target) - Vector(loc)
        lobj.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()

    add_area_light("KeyLight",  (-10.0, -14.0, 14.0), (0.5, 0.5, 1.0), 4200.0, 8.0, "#FFFDF8")
    add_area_light("FillLight", ( 14.0, -10.0, 10.0), (0.5, 0.5, 1.0), 2200.0, 10.0, "#E2EEFF")
    add_area_light("RimLight",  (  1.0,  14.0, 12.0), (0.5, 0.5, 1.0), 2600.0, 10.0, "#FFFFFF")

    # Studio Camera framing all 17 assets
    cam_data = bpy.data.cameras.new("StudioCam")
    cam_data.lens = 36.0
    cam_obj = bpy.data.objects.new("StudioCam", cam_data)
    bpy.context.collection.objects.link(cam_obj)
    cam_loc = Vector((0.8, -16.8, 10.5))
    cam_target = Vector((0.8, 0.6, 1.1))
    cam_obj.location = cam_loc
    cam_obj.rotation_euler = (cam_target - cam_loc).to_track_quat('-Z', 'Y').to_euler()
    bpy.context.scene.camera = cam_obj

    # Cycles CPU Render Settings (Headless macOS safe)
    scene = bpy.context.scene
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'CPU'
    scene.cycles.samples = 16
    if hasattr(scene.cycles, "use_denoising"):
        scene.cycles.use_denoising = True
    scene.render.resolution_x = 1280
    scene.render.resolution_y = 720
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = 'PNG'
    scene.render.filepath = PREVIEW_PNG_PATH

    os.makedirs(os.path.dirname(PREVIEW_PNG_PATH), exist_ok=True)
    bpy.ops.render.render(write_still=True)


def main():
    # Clean scene
    bpy.ops.wm.read_factory_settings(use_empty=True)
    os.makedirs(OUTPUT_FBX_DIR, exist_ok=True)

    create_materials()

    generators = [
        ("CSN_QuantDeskBank",       make_quant_desk_bank,       1000),
        ("CSN_QuadMonitorRig",      make_quad_monitor_rig,      2000),
        ("CSN_ErgonomicChair",      make_ergonomic_chair,       1400),
        ("CSN_MezzanineFacade",     make_mezzanine_facade,       600),
        ("CSN_GlassPartition",      make_glass_partition,        500),
        ("CSN_WhiteColumn",         make_white_column,           300),
        ("CSN_LinearCeilingCoffer", make_linear_ceiling_coffer,  400),
        ("CSN_ModernExecDesk",      make_modern_exec_desk,      1600),
        ("CSN_ModernServerRack",    make_modern_server_rack,    1400),
        ("CSN_ModernPrinter",       make_modern_printer,        1200),
        ("CSN_EspressoBreakBar",    make_espresso_break_bar,    1600),
        ("CSN_ModernBreakerPanel",  make_modern_breaker_panel,   700),
        ("CSN_QuantClutterPack",    make_quant_clutter_pack,     900),
        ("CSN_TradingPennant",      make_trading_pennant,        400),
        ("CSN_LimeAccentWall",      make_lime_accent_wall,       400),
        ("CSN_SaboteurLocker",      make_saboteur_locker,        900),
        ("CSN_CharacterQuant",      make_character_quant,       2000),
    ]

    assets = {}
    summary_rows = []

    for name, fn, budget in generators:
        obj = fn()
        assets[name] = obj
        tris = count_tris(obj)
        w, d, h = get_bbox_dims(obj)
        fbx_path = os.path.join(OUTPUT_FBX_DIR, f"{name}.fbx")
        export_fbx(obj, fbx_path)
        fsize_kb = os.path.getsize(fbx_path) / 1024.0
        status = "OK" if tris <= budget else f"OVER({tris}>{budget})"
        summary_rows.append((f"{name}.fbx", fsize_kb, tris, budget, w, d, h, status))

    # Render studio contact sheet
    render_studio_contact_sheet(assets)
    png_exists = os.path.exists(PREVIEW_PNG_PATH)
    png_kb = os.path.getsize(PREVIEW_PNG_PATH) / 1024.0 if png_exists else 0.0

    # Print verification summary table
    print("\n" + "=" * 96)
    print("COLDMAN SNACKS (FIRM B) — EXPORT VERIFICATION SUMMARY")
    print("=" * 96)
    print(f"{'Filename':<28} {'Size(KB)':>9} {'Tris':>7} {'Budget':>7} {'W(m)':>7} {'D(m)':>7} {'H(m)':>7} {'Status':>10}")
    print("-" * 96)
    for fname, kb, tris, budget, w, d, h, status in summary_rows:
        print(f"{fname:<28} {kb:9.1f} {tris:7d} {budget:7d} {w:7.2f} {d:7.2f} {h:7.2f} {status:>10}")
    print("-" * 96)
    print(f"Total FBX exported: {len(summary_rows)} / 17")
    print(f"Preview PNG: {PREVIEW_PNG_PATH} ({'OK, ' + f'{png_kb:.1f} KB' if png_exists else 'MISSING'})")
    print("=" * 96 + "\n")


if __name__ == "__main__":
    main()
