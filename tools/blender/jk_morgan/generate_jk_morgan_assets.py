"""
Rival Firms — Firm A: JK Morgan (Legacy Corporate) 3D Asset Generator
Blender 5.3.1 headless Python script.

Generates all 16 stylized low-poly 90s/2000s corporate assets, exports them as FBX
to /Users/okasha/Desktop/rival-firms-game/unity/Assets/Models/JKMorgan/,
and renders a 4x4 studio contact sheet preview to
/Users/okasha/Desktop/rival-firms-game/tools/blender/jk_morgan/preview_jk_morgan.png.
"""

import math
import os
import sys
import bpy
import bmesh
from mathutils import Matrix, Vector, Euler

EXPORT_DIR = "/Users/okasha/Desktop/rival-firms-game/unity/Assets/Models/JKMorgan"
PREVIEW_PATH = "/Users/okasha/Desktop/rival-firms-game/tools/blender/jk_morgan/preview_jk_morgan.png"


# ---------------------------------------------------------------------------
# Color & Material Helpers
# ---------------------------------------------------------------------------

def srgb_to_linear(c: float) -> float:
    if c <= 0.04045:
        return c / 12.92
    return ((c + 0.055) / 1.055) ** 2.4


def hex_to_rgba(hex_str: str) -> tuple:
    h = hex_str.lstrip("#")
    r = srgb_to_linear(int(h[0:2], 16) / 255.0)
    g = srgb_to_linear(int(h[2:4], 16) / 255.0)
    b = srgb_to_linear(int(h[4:6], 16) / 255.0)
    return (r, g, b, 1.0)


PALETTE_SPEC = {
    "MAT_JMK_WallTaupe": ("#9E9382", 0.85, 0.0, None, 0.0),
    "MAT_JMK_WallSage": ("#55685E", 0.82, 0.0, None, 0.0),
    "MAT_JMK_Carpet": ("#262932", 0.95, 0.0, None, 0.0),
    "MAT_JMK_WoodHoney": ("#8C5A32", 0.42, 0.0, None, 0.0),
    "MAT_JMK_WoodMahogany": ("#59331B", 0.38, 0.0, None, 0.0),
    "MAT_JMK_CubicleFabric": ("#76797E", 0.90, 0.0, None, 0.0),
    "MAT_JMK_CobaltBlue": ("#263B8C", 0.55, 0.0, None, 0.0),
    "MAT_JMK_PlasticBeige": ("#C2B89E", 0.55, 0.0, None, 0.0),
    "MAT_JMK_TrimDark": ("#24262B", 0.50, 0.15, None, 0.0),
    "MAT_JMK_SteelGray": ("#6A7078", 0.42, 0.65, None, 0.0),
    "MAT_JMK_LeatherBeige": ("#C4AD84", 0.62, 0.0, None, 0.0),
    "MAT_JMK_WhitePlaque": ("#E8E6DF", 0.45, 0.0, None, 0.0),
    "MAT_JMK_PlantGreen": ("#2F6E32", 0.75, 0.0, None, 0.0),
    "MAT_JMK_RedAccent": ("#B82929", 0.45, 0.0, None, 0.0),
    "MAT_JMK_YellowAccent": ("#D6A829", 0.45, 0.0, None, 0.0),
    "MAT_JMK_Skin": ("#E2C298", 0.72, 0.0, None, 0.0),
    "MAT_JMK_EyeWhite": ("#FFFFFF", 0.16, 0.0, None, 0.0),
    "MAT_JMK_EyePupil": ("#0A0B0E", 0.10, 0.0, None, 0.0),
    "MAT_JMK_HairBrown": ("#593820", 0.80, 0.0, None, 0.0),
    "MAT_JMK_ShirtWhite": ("#ECEEEB", 0.78, 0.0, None, 0.0),
    "MAT_JMK_SuitNavy": ("#1E2845", 0.75, 0.0, None, 0.0),
    "MAT_JMK_EmissiveFluorescent": ("#FFF5E0", 0.30, 0.0, "#FFF5E0", 2.4),
    "MAT_JMK_EmissiveCRT": ("#204A6E", 0.25, 0.0, "#62A4FF", 1.6),
    "MAT_JMK_EmissiveGreen": ("#1C5C2E", 0.30, 0.0, "#35D461", 2.2),
    "MAT_JMK_EmissiveAmber": ("#8A5214", 0.30, 0.0, "#FFB347", 2.2),
    "MAT_JMK_EmissiveRed": ("#781A20", 0.30, 0.0, "#FF3B47", 2.0),
    "MAT_JMK_WaterJugBlue": ("#3B74C4", 0.15, 0.0, None, 0.0),
}

MATERIALS = {}


def init_materials():
    MATERIALS.clear()
    for name, (base_hex, rough, metal, emis_hex, emis_str) in PALETTE_SPEC.items():
        mat = bpy.data.materials.new(name=name)
        mat.use_nodes = True
        nt = mat.node_tree
        bsdf = None
        for node in nt.nodes:
            if node.type == "BSDF_PRINCIPLED":
                bsdf = node
                break
        if bsdf is None:
            bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
        bsdf.inputs["Base Color"].default_value = hex_to_rgba(base_hex)
        bsdf.inputs["Roughness"].default_value = rough
        bsdf.inputs["Metallic"].default_value = metal
        if "IOR" in bsdf.inputs:
            bsdf.inputs["IOR"].default_value = 1.45
        if "Specular IOR Level" in bsdf.inputs:
            bsdf.inputs["Specular IOR Level"].default_value = 0.5
        if emis_hex is not None and emis_str > 0.0:
            bsdf.inputs["Emission Color"].default_value = hex_to_rgba(emis_hex)
            bsdf.inputs["Emission Strength"].default_value = emis_str
        MATERIALS[name] = mat


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0


# ---------------------------------------------------------------------------
# BMesh Stylized Modeling Builder
# ---------------------------------------------------------------------------

class AssetBuilder:
    """Builds a single multi-material stylized low-poly asset in bmesh."""

    def __init__(self, name: str):
        self.name = name
        self.bm = bmesh.new()
        self.mat_list = []
        self.mat_index_map = {}

    def mat_idx(self, mat_name: str) -> int:
        if mat_name not in self.mat_index_map:
            idx = len(self.mat_list)
            self.mat_list.append(MATERIALS[mat_name])
            self.mat_index_map[mat_name] = idx
        return self.mat_index_map[mat_name]

    def _transform_verts(self, verts, center, rot_euler):
        mat = Matrix.Translation(Vector(center))
        if rot_euler is not None:
            mat = mat @ Euler(rot_euler, "XYZ").to_matrix().to_4x4()
        bmesh.ops.transform(self.bm, matrix=mat, verts=verts)

    def add_box(
        self,
        size,
        center=(0.0, 0.0, 0.0),
        mat="MAT_JMK_PlasticBeige",
        bevel=0.015,
        rot=None,
    ):
        """Add a box of (sx, sy, sz) centered at `center`, with optional 1-segment chamfer."""
        sx, sy, sz = size
        m_idx = self.mat_idx(mat)

        # Create in a temporary bmesh so bevel never affects neighboring geometry
        tmp = bmesh.new()
        bmesh.ops.create_cube(tmp, size=1.0)
        bmesh.ops.scale(tmp, vec=(sx, sy, sz), verts=tmp.verts)

        if bevel and bevel > 0.0:
            max_b = min(sx, sy, sz) * 0.42
            b_amt = min(bevel, max_b)
            if b_amt > 0.001:
                bmesh.ops.bevel(
                    tmp,
                    geom=list(tmp.edges),
                    offset=b_amt,
                    offset_type="OFFSET",
                    segments=1,
                    profile=0.5,
                    affect="EDGES",
                    clamp_overlap=True,
                )

        if rot is not None:
            bmesh.ops.rotate(tmp, matrix=Euler(rot, "XYZ").to_matrix(), verts=tmp.verts)
        bmesh.ops.translate(tmp, vec=Vector(center), verts=tmp.verts)

        for f in tmp.faces:
            f.material_index = m_idx
            f.smooth = False

        self._merge_tmp(tmp)

    def add_wedge_box(
        self,
        size,
        center=(0.0, 0.0, 0.0),
        top_scale=(1.0, 1.0),
        top_offset=(0.0, 0.0),
        mat="MAT_JMK_PlasticBeige",
        bevel=0.012,
        rot=None,
    ):
        """Add a tapered/sloped box (useful for CRT backs, keyboards, lamps)."""
        sx, sy, sz = size
        m_idx = self.mat_idx(mat)
        tmp = bmesh.new()
        bmesh.ops.create_cube(tmp, size=1.0)
        for v in tmp.verts:
            if v.co.z > 0:
                v.co.x = v.co.x * sx * top_scale[0] + top_offset[0]
                v.co.y = v.co.y * sy * top_scale[1] + top_offset[1]
            else:
                v.co.x *= sx
                v.co.y *= sy
            v.co.z *= sz

        if bevel and bevel > 0.0:
            max_b = min(sx, sy, sz) * 0.35
            b_amt = min(bevel, max_b)
            if b_amt > 0.001:
                bmesh.ops.bevel(
                    tmp,
                    geom=list(tmp.edges),
                    offset=b_amt,
                    offset_type="OFFSET",
                    segments=1,
                    profile=0.5,
                    affect="EDGES",
                    clamp_overlap=True,
                )

        if rot is not None:
            bmesh.ops.rotate(tmp, matrix=Euler(rot, "XYZ").to_matrix(), verts=tmp.verts)
        bmesh.ops.translate(tmp, vec=Vector(center), verts=tmp.verts)

        for f in tmp.faces:
            f.material_index = m_idx
            f.smooth = False

        self._merge_tmp(tmp)

    def add_cylinder(
        self,
        radius1,
        radius2,
        depth,
        segments=10,
        center=(0.0, 0.0, 0.0),
        mat="MAT_JMK_SteelGray",
        bevel=0.0,
        rot=None,
        smooth=False,
    ):
        m_idx = self.mat_idx(mat)
        tmp = bmesh.new()
        bmesh.ops.create_cone(
            tmp,
            cap_ends=True,
            cap_tris=False,
            segments=segments,
            radius1=radius1,
            radius2=radius2,
            depth=depth,
        )
        if bevel and bevel > 0.0:
            cap_edges = [e for e in tmp.edges if len(e.link_faces) == 2 and abs(e.link_faces[0].normal.dot(e.link_faces[1].normal)) < 0.5]
            b_amt = min(bevel, min(radius1, radius2, depth) * 0.35)
            if cap_edges and b_amt > 0.001:
                bmesh.ops.bevel(
                    tmp,
                    geom=cap_edges,
                    offset=b_amt,
                    offset_type="OFFSET",
                    segments=1,
                    profile=0.5,
                    affect="EDGES",
                    clamp_overlap=True,
                )

        if rot is not None:
            bmesh.ops.rotate(tmp, matrix=Euler(rot, "XYZ").to_matrix(), verts=tmp.verts)
        bmesh.ops.translate(tmp, vec=Vector(center), verts=tmp.verts)

        for f in tmp.faces:
            f.material_index = m_idx
            f.smooth = smooth

        self._merge_tmp(tmp)

    def add_ellipsoid(
        self,
        radii,
        center=(0.0, 0.0, 0.0),
        mat="MAT_JMK_EyeWhite",
        u_segments=10,
        v_segments=6,
        rot=None,
        smooth=True,
    ):
        m_idx = self.mat_idx(mat)
        tmp = bmesh.new()
        bmesh.ops.create_uvsphere(
            tmp,
            u_segments=u_segments,
            v_segments=v_segments,
            radius=1.0,
        )
        rx, ry, rz = radii
        for v in tmp.verts:
            v.co.x *= rx
            v.co.y *= ry
            v.co.z *= rz
        if rot is not None:
            bmesh.ops.rotate(tmp, matrix=Euler(rot, "XYZ").to_matrix(), verts=tmp.verts)
        bmesh.ops.translate(tmp, vec=Vector(center), verts=tmp.verts)
        for f in tmp.faces:
            f.material_index = m_idx
            f.smooth = smooth
        self._merge_tmp(tmp)

    def add_palm_frond(
        self,
        base_pos,
        yaw,
        pitch,
        length=0.65,
        width=0.16,
        arch=0.22,
        segs=5,
        mat="MAT_JMK_PlantGreen",
    ):
        """Create a stylized low-poly arched tropical palm frond (double-sided thickness)."""
        m_idx = self.mat_idx(mat)
        tmp = bmesh.new()
        thickness = 0.012
        rings_top = []
        rings_bot = []

        for i in range(segs + 1):
            t = i / segs
            # Width profile: narrow stem -> wide mid -> pointed tip
            if i == 0:
                w = width * 0.14
            elif i == segs:
                w = width * 0.05
            else:
                w = width * math.sin(t * math.pi) ** 0.72

            y_local = -t * length
            z_local = math.sin(t * math.pi * 0.82) * arch - (t ** 2) * (arch * 0.45)
            droop = 0.025 * math.sin(t * math.pi)

            v_l = tmp.verts.new((-w, y_local, z_local - droop))
            v_c = tmp.verts.new((0.0, y_local, z_local + thickness))
            v_r = tmp.verts.new((w, y_local, z_local - droop))
            rings_top.append((v_l, v_c, v_r))

            v_cb = tmp.verts.new((0.0, y_local, z_local - thickness))
            rings_bot.append((v_l, v_cb, v_r))

        for i in range(segs):
            tl0, tc0, tr0 = rings_top[i]
            tl1, tc1, tr1 = rings_top[i + 1]
            _, cb0, _ = rings_bot[i]
            _, cb1, _ = rings_bot[i + 1]
            # Top faces
            tmp.faces.new((tl0, tc0, tc1, tl1))
            tmp.faces.new((tc0, tr0, tr1, tc1))
            # Bottom faces (reversed winding)
            tmp.faces.new((tl1, cb1, cb0, tl0))
            tmp.faces.new((cb1, tr1, tr0, cb0))

        # Cap base & tip
        tl0, tc0, tr0 = rings_top[0]
        _, cb0, _ = rings_bot[0]
        tmp.faces.new((tl0, cb0, tr0, tc0))

        tl_e, tc_e, tr_e = rings_top[-1]
        _, cb_e, _ = rings_bot[-1]
        tmp.faces.new((tl_e, tc_e, tr_e, cb_e))

        rot_m = Euler((pitch, 0.0, yaw), "XYZ").to_matrix()
        bmesh.ops.rotate(tmp, matrix=rot_m, verts=tmp.verts)
        bmesh.ops.translate(tmp, vec=Vector(base_pos), verts=tmp.verts)

        for f in tmp.faces:
            f.material_index = m_idx
            f.smooth = False

        self._merge_tmp(tmp)

    def _merge_tmp(self, tmp: bmesh.types.BMesh):
        v_map = {}
        for v in tmp.verts:
            v_map[v.index] = self.bm.verts.new(v.co)
        self.bm.verts.ensure_lookup_table()
        for f in tmp.faces:
            try:
                nf = self.bm.faces.new([v_map[v.index] for v in f.verts])
                nf.material_index = f.material_index
                nf.smooth = f.smooth
            except ValueError:
                pass
        tmp.free()

    def build_object(self, origin_mode="bottom_center") -> bpy.types.Object:
        """Finalize bmesh: recalc normals, triangulate n-gons, box-project UVs, normalize origin."""
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)

        # Triangulate any n-gons (> 4 verts)
        ngons = [f for f in self.bm.faces if len(f.verts) > 4]
        if ngons:
            bmesh.ops.triangulate(
                self.bm,
                faces=ngons,
                quad_method="BEAUTY",
                ngon_method="BEAUTY",
            )

        # Compute bounding box and normalize origin
        xs = [v.co.x for v in self.bm.verts]
        ys = [v.co.y for v in self.bm.verts]
        zs = [v.co.z for v in self.bm.verts]
        min_x, max_x = min(xs), max(xs)
        min_y, max_y = min(ys), max(ys)
        min_z, max_z = min(zs), max(zs)

        if origin_mode == "bottom_center":
            offset = Vector((-(min_x + max_x) * 0.5, -(min_y + max_y) * 0.5, -min_z))
        elif origin_mode == "back_center":
            # Wall mounted: back face at Y=0, extends forward to -Y, centered in X and Z
            offset = Vector((-(min_x + max_x) * 0.5, -max_y, -(min_z + max_z) * 0.5))
        else:
            offset = Vector((0.0, 0.0, 0.0))

        bmesh.ops.translate(self.bm, vec=offset, verts=self.bm.verts)

        # Box-project UVMap directly in bmesh (clean, fast, crash-proof headless)
        uv_layer = self.bm.loops.layers.uv.new("UVMap")
        for f in self.bm.faces:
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
                loop[uv_layer].uv = (u * 0.5 + 0.5, v * 0.5 + 0.5)

        mesh = bpy.data.meshes.new(self.name)
        self.bm.to_mesh(mesh)
        self.bm.free()

        for mat in self.mat_list:
            mesh.materials.append(mat)

        obj = bpy.data.objects.new(self.name, mesh)
        bpy.context.collection.objects.link(obj)

        # Add EDGE_SPLIT modifier at 36 deg and apply it so crisp silhouettes bake cleanly
        mod = obj.modifiers.new(name="EdgeSplit", type="EDGE_SPLIT")
        mod.use_edge_angle = True
        mod.split_angle = math.radians(36.0)
        mod.use_edge_sharp = False

        bpy.ops.object.select_all(action="DESELECT")
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.modifier_apply(modifier=mod.name)
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)

        return obj


# ---------------------------------------------------------------------------
# 16 JK Morgan Asset Generators
# ---------------------------------------------------------------------------

def build_cubicle_desk():
    """1. JMK_CubicleDesk (1.60W x 0.85D x 0.76H, <= 1200 tris)"""
    b = AssetBuilder("JMK_CubicleDesk")
    # Desktop: 1.60W x 0.85D x 0.045H, top at Z=0.76
    b.add_box((1.60, 0.85, 0.045), (0.0, 0.0, 0.76 - 0.0225), "MAT_JMK_WoodHoney", bevel=0.014)
    # Dark trim edge apron under desktop
    b.add_box((1.56, 0.81, 0.03), (0.0, 0.0, 0.70), "MAT_JMK_TrimDark", bevel=0.0)
    # Modesty panel at back (+Y)
    b.add_box((1.50, 0.035, 0.56), (0.0, 0.37, 0.42), "MAT_JMK_WoodHoney", bevel=0.01)
    # Left dark trim steel leg frame (front + back posts + bottom runner)
    b.add_box((0.05, 0.05, 0.70), (-0.74, -0.36, 0.35), "MAT_JMK_TrimDark", bevel=0.008)
    b.add_box((0.05, 0.05, 0.70), (-0.74, 0.36, 0.35), "MAT_JMK_TrimDark", bevel=0.008)
    b.add_box((0.05, 0.76, 0.04), (-0.74, 0.0, 0.02), "MAT_JMK_TrimDark", bevel=0.008)
    # Right 3-drawer pedestal cabinet
    b.add_box((0.44, 0.76, 0.67), (0.55, 0.0, 0.375), "MAT_JMK_WoodHoney", bevel=0.014)
    # Pedestal dark plinth base
    b.add_box((0.42, 0.72, 0.04), (0.55, 0.0, 0.02), "MAT_JMK_TrimDark", bevel=0.0)
    # 3 Drawer fronts + metal bar pulls (facing -Y)
    drawer_zs = [0.58, 0.375, 0.17]
    for dz in drawer_zs:
        b.add_box((0.39, 0.025, 0.18), (0.55, -0.388, dz), "MAT_JMK_WoodHoney", bevel=0.008)
        b.add_box((0.14, 0.022, 0.018), (0.55, -0.408, dz + 0.02), "MAT_JMK_SteelGray", bevel=0.0)
    return b.build_object("bottom_center")


def build_cubicle_divider():
    """2. JMK_CubicleDivider (1.80W x 0.08D x 1.45H, <= 500 tris)"""
    b = AssetBuilder("JMK_CubicleDivider")
    # Main gray fabric panel
    b.add_box((1.72, 0.06, 1.29), (0.0, 0.0, 0.06 + 0.645), "MAT_JMK_CubicleFabric", bevel=0.008)
    # Dark vertical steel frame posts (left & right)
    b.add_box((0.045, 0.078, 1.45), (-0.8775, 0.0, 0.725), "MAT_JMK_TrimDark", bevel=0.01)
    b.add_box((0.045, 0.078, 1.45), (0.8775, 0.0, 0.725), "MAT_JMK_TrimDark", bevel=0.01)
    # Bottom baseboard kickplate
    b.add_box((1.72, 0.076, 0.07), (0.0, 0.0, 0.035), "MAT_JMK_TrimDark", bevel=0.008)
    # Cobalt-blue top accent rail
    b.add_box((1.72, 0.08, 0.10), (0.0, 0.0, 1.40), "MAT_JMK_CobaltBlue", bevel=0.012)
    # White diegetic nameplate plaque on front (-Y) upper right (+X)
    b.add_box((0.30, 0.014, 0.11), (0.58, -0.038, 1.18), "MAT_JMK_WhitePlaque", bevel=0.004)
    # Subtle dark text bar stripe on plaque
    b.add_box((0.20, 0.006, 0.016), (0.58, -0.047, 1.19), "MAT_JMK_TrimDark", bevel=0.0)
    return b.build_object("bottom_center")


def build_crt_workstation():
    """3. JMK_CRTWorkstation (0.65W x 0.55D x 0.56H, <= 1200 tris)"""
    b = AssetBuilder("JMK_CRTWorkstation")
    # Horizontal beige desktop tower base
    b.add_box((0.46, 0.36, 0.12), (-0.06, 0.08, 0.06), "MAT_JMK_PlasticBeige", bevel=0.012)
    # Floppy drive slot + eject button + power LED on tower front
    b.add_box((0.12, 0.012, 0.028), (0.06, -0.10, 0.08), "MAT_JMK_TrimDark", bevel=0.0)
    b.add_box((0.018, 0.014, 0.018), (-0.22, -0.10, 0.07), "MAT_JMK_EmissiveGreen", bevel=0.0)
    # CRT swivel stand pedestal
    b.add_box((0.24, 0.22, 0.05), (-0.06, 0.07, 0.145), "MAT_JMK_PlasticBeige", bevel=0.008)
    # CRT main front housing
    b.add_box((0.42, 0.20, 0.39), (-0.06, 0.00, 0.365), "MAT_JMK_PlasticBeige", bevel=0.018)
    # CRT sloped rear cathode housing (tapered back toward +Y)
    b.add_wedge_box(
        (0.36, 0.32, 0.20),
        center=(-0.06, 0.16, 0.365),
        top_scale=(0.62, 0.62),
        top_offset=(0.0, 0.0),
        mat="MAT_JMK_PlasticBeige",
        bevel=0.014,
        rot=(-math.pi / 2, 0.0, 0.0),
    )
    # Inset dark screen bezel + glowing CRT glass screen
    b.add_box((0.34, 0.02, 0.27), (-0.06, -0.095, 0.385), "MAT_JMK_TrimDark", bevel=0.006)
    b.add_box((0.30, 0.014, 0.23), (-0.06, -0.104, 0.385), "MAT_JMK_EmissiveCRT", bevel=0.0)
    # Power LED on CRT chin
    b.add_box((0.016, 0.012, 0.012), (0.10, -0.102, 0.21), "MAT_JMK_EmissiveGreen", bevel=0.0)

    # Chunky retro beige keyboard (angled slightly toward -Y)
    b.add_box((0.42, 0.16, 0.032), (-0.07, -0.19, 0.018), "MAT_JMK_PlasticBeige", bevel=0.008, rot=(math.radians(7), 0.0, 0.0))
    # Keyblock cluster
    b.add_box((0.28, 0.10, 0.016), (-0.11, -0.19, 0.036), "MAT_JMK_WhitePlaque", bevel=0.0, rot=(math.radians(7), 0.0, 0.0))
    b.add_box((0.08, 0.10, 0.016), (0.09, -0.19, 0.036), "MAT_JMK_WhitePlaque", bevel=0.0, rot=(math.radians(7), 0.0, 0.0))

    # Chunky beige mouse on right
    b.add_box((0.068, 0.105, 0.034), (0.24, -0.18, 0.017), "MAT_JMK_PlasticBeige", bevel=0.012)
    b.add_box((0.056, 0.035, 0.008), (0.24, -0.21, 0.035), "MAT_JMK_TrimDark", bevel=0.0)

    # Small ceramic corporate mug on right back
    b.add_cylinder(0.042, 0.042, 0.095, segments=10, center=(0.24, 0.05, 0.0475), mat="MAT_JMK_CobaltBlue", bevel=0.004)
    b.add_box((0.032, 0.014, 0.052), (0.285, 0.05, 0.048), "MAT_JMK_CobaltBlue", bevel=0.0)
    return b.build_object("bottom_center")


def build_swivel_chair():
    """4. JMK_SwivelChair (0.58W x 0.58D x 0.96H, <= 1200 tris)"""
    b = AssetBuilder("JMK_SwivelChair")
    # 5-star caster base
    b.add_cylinder(0.048, 0.042, 0.06, segments=10, center=(0.0, 0.0, 0.09), mat="MAT_JMK_TrimDark")
    for i in range(5):
        ang = i * (2.0 * math.pi / 5.0) + math.radians(18)
        cx = math.cos(ang) * 0.145
        cy = math.sin(ang) * 0.145
        b.add_box((0.26, 0.036, 0.03), (cx, cy, 0.085), "MAT_JMK_TrimDark", bevel=0.006, rot=(0.0, 0.0, ang))
        # Caster wheel at tip
        wx = math.cos(ang) * 0.26
        wy = math.sin(ang) * 0.26
        b.add_cylinder(0.028, 0.028, 0.032, segments=8, center=(wx, wy, 0.028), mat="MAT_JMK_TrimDark", rot=(math.pi / 2, 0.0, ang))

    # Central pneumatic cylinder
    b.add_cylinder(0.028, 0.028, 0.34, segments=10, center=(0.0, 0.0, 0.27), mat="MAT_JMK_SteelGray")
    # Under-seat mechanism box
    b.add_box((0.22, 0.22, 0.05), (0.0, 0.0, 0.43), "MAT_JMK_TrimDark", bevel=0.008)
    # Padded cobalt-blue seat cushion
    b.add_box((0.48, 0.46, 0.085), (0.0, -0.02, 0.49), "MAT_JMK_CobaltBlue", bevel=0.024)
    # Backrest spine bar
    b.add_box((0.075, 0.04, 0.36), (0.0, 0.22, 0.61), "MAT_JMK_TrimDark", bevel=0.008, rot=(math.radians(-8), 0.0, 0.0))
    # Contoured cobalt-blue backrest cushion
    b.add_box((0.44, 0.085, 0.42), (0.0, 0.21, 0.75), "MAT_JMK_CobaltBlue", bevel=0.025, rot=(math.radians(-6), 0.0, 0.0))
    # Black plastic armrests (L & R)
    for sx in (-1.0, 1.0):
        # Vertical support strut
        b.add_box((0.032, 0.045, 0.20), (sx * 0.265, 0.01, 0.56), "MAT_JMK_TrimDark", bevel=0.006)
        # Horizontal armrest pad
        b.add_box((0.055, 0.30, 0.036), (sx * 0.265, -0.02, 0.67), "MAT_JMK_TrimDark", bevel=0.01)
    return b.build_object("bottom_center")


def build_exec_desk():
    """5. JMK_ExecDesk (2.40W x 1.20D x 0.78H desk + CRT/phone on top, <= 1600 tris)"""
    b = AssetBuilder("JMK_ExecDesk")
    # Heavy mahogany tabletop (top at Z=0.78)
    b.add_box((2.40, 1.20, 0.065), (0.0, 0.0, 0.78 - 0.0325), "MAT_JMK_WoodMahogany", bevel=0.018)
    # Twin mahogany pedestals (left & right)
    for sx in (-1.0, 1.0):
        b.add_box((0.62, 1.06, 0.68), (sx * 0.84, 0.0, 0.375), "MAT_JMK_WoodMahogany", bevel=0.015)
        b.add_box((0.58, 1.02, 0.04), (sx * 0.84, 0.0, 0.02), "MAT_JMK_TrimDark", bevel=0.0)
        # 3 drawers on executive side (+Y or -Y -> put drawers on -Y chair side)
        for dz in (0.58, 0.375, 0.17):
            b.add_box((0.54, 0.025, 0.18), (sx * 0.84, -0.535, dz), "MAT_JMK_WoodMahogany", bevel=0.008)
            b.add_box((0.18, 0.02, 0.02), (sx * 0.84, -0.555, dz + 0.01), "MAT_JMK_YellowAccent", bevel=0.0)
    # Front visitor-facing recessed executive modesty panel (+Y side)
    b.add_box((1.12, 0.05, 0.66), (0.0, 0.44, 0.38), "MAT_JMK_WoodMahogany", bevel=0.01)
    # Decorative molding frame on visitor-facing panel
    b.add_box((0.92, 0.025, 0.46), (0.0, 0.47, 0.38), "MAT_JMK_TrimDark", bevel=0.0)

    # Leather desk blotter pad in center
    b.add_box((0.88, 0.54, 0.012), (0.0, -0.18, 0.786), "MAT_JMK_LeatherBeige", bevel=0.004)

    # Retro beige landline desk phone on left side
    b.add_box((0.20, 0.22, 0.065), (-0.78, -0.14, 0.812), "MAT_JMK_PlasticBeige", bevel=0.01, rot=(0.0, 0.0, math.radians(-15)))
    b.add_box((0.10, 0.10, 0.025), (-0.74, -0.16, 0.85), "MAT_JMK_TrimDark", bevel=0.0, rot=(math.radians(15), 0.0, math.radians(-15)))
    # Handset cradle & receiver
    b.add_box((0.055, 0.23, 0.042), (-0.84, -0.13, 0.865), "MAT_JMK_PlasticBeige", bevel=0.01, rot=(0.0, 0.0, math.radians(-15)))

    # Chunky CRT monitor on right side (angled slightly toward executive seat)
    crt_x, crt_y = 0.68, 0.10
    crt_yaw = math.radians(22)
    b.add_box((0.24, 0.22, 0.05), (crt_x, crt_y, 0.805), "MAT_JMK_PlasticBeige", bevel=0.008, rot=(0.0, 0.0, crt_yaw))
    b.add_box((0.40, 0.22, 0.36), (crt_x, crt_y, 1.01), "MAT_JMK_PlasticBeige", bevel=0.016, rot=(0.0, 0.0, crt_yaw))
    # Rear cathode block
    dx_b = -math.sin(crt_yaw) * 0.17
    dy_b = math.cos(crt_yaw) * 0.17
    b.add_box((0.28, 0.18, 0.24), (crt_x + dx_b, crt_y + dy_b, 1.01), "MAT_JMK_PlasticBeige", bevel=0.014, rot=(0.0, 0.0, crt_yaw))
    # Glowing blue CRT screen
    dx_f = math.sin(crt_yaw) * 0.112
    dy_f = -math.cos(crt_yaw) * 0.112
    b.add_box((0.30, 0.015, 0.23), (crt_x + dx_f, crt_y + dy_f, 1.02), "MAT_JMK_EmissiveCRT", bevel=0.0, rot=(0.0, 0.0, crt_yaw))
    return b.build_object("bottom_center")


def build_leather_couch():
    """6. JMK_LeatherCouch (1.85W x 0.85D x 0.82H, <= 1200 tris)"""
    b = AssetBuilder("JMK_LeatherCouch")
    # 4 short mahogany wooden feet
    for sx in (-0.82, 0.82):
        for sy in (-0.34, 0.34):
            b.add_box((0.08, 0.08, 0.09), (sx, sy, 0.045), "MAT_JMK_WoodMahogany", bevel=0.008)
    # Lower sofa base chassis
    b.add_box((1.80, 0.82, 0.19), (0.0, 0.0, 0.185), "MAT_JMK_LeatherBeige", bevel=0.022)
    # Left & right chunky armrests
    for sx in (-0.79, 0.79):
        b.add_box((0.27, 0.84, 0.44), (sx, 0.0, 0.40), "MAT_JMK_LeatherBeige", bevel=0.045)
    # Rear backrest shell
    b.add_box((1.40, 0.22, 0.54), (0.0, 0.31, 0.52), "MAT_JMK_LeatherBeige", bevel=0.03)
    # 2 Plump beveled seat cushions
    for sx in (-0.34, 0.34):
        b.add_box((0.66, 0.62, 0.17), (sx, -0.09, 0.365), "MAT_JMK_LeatherBeige", bevel=0.042)
    # 2 Plump beveled back cushions with subtle tuft button accents
    for sx in (-0.34, 0.34):
        b.add_box((0.65, 0.20, 0.39), (sx, 0.19, 0.625), "MAT_JMK_LeatherBeige", bevel=0.045, rot=(math.radians(-8), 0.0, 0.0))
        # 2 tuft buttons per back cushion
        for bx in (-0.15, 0.15):
            b.add_box((0.035, 0.02, 0.035), (sx + bx, 0.09, 0.62), "MAT_JMK_WoodMahogany", bevel=0.0)
    return b.build_object("bottom_center")


def build_wood_bookshelf():
    """7. JMK_WoodBookshelf (1.50W x 0.40D x 2.05H, <= 1400 tris)"""
    b = AssetBuilder("JMK_WoodBookshelf")
    # Side walls
    b.add_box((0.045, 0.38, 2.00), (-0.7275, 0.0, 1.00), "MAT_JMK_WoodHoney", bevel=0.008)
    b.add_box((0.045, 0.38, 2.00), (0.7275, 0.0, 1.00), "MAT_JMK_WoodHoney", bevel=0.008)
    # Back panel
    b.add_box((1.44, 0.025, 1.98), (0.0, 0.18, 1.00), "MAT_JMK_WoodHoney", bevel=0.0)
    # Top cornice & bottom plinth
    b.add_box((1.50, 0.40, 0.05), (0.0, 0.0, 2.025), "MAT_JMK_WoodHoney", bevel=0.012)
    b.add_box((1.46, 0.38, 0.08), (0.0, 0.0, 0.04), "MAT_JMK_WoodHoney", bevel=0.008)

    # 5 interior shelves
    shelf_zs = [0.42, 0.80, 1.18, 1.56]
    for sz in shelf_zs:
        b.add_box((1.42, 0.35, 0.032), (0.0, -0.01, sz), "MAT_JMK_WoodHoney", bevel=0.006)

    # Populate with upright & tilted binders (red, cobalt, yellow) and white paper stacks
    # Shelf levels (base Z where items rest): 0.08, 0.436, 0.816, 1.196, 1.576
    binder_colors = ["MAT_JMK_CobaltBlue", "MAT_JMK_RedAccent", "MAT_JMK_YellowAccent"]
    shelf_bases = [0.08, 0.436, 0.816, 1.196, 1.576]

    # Row 0 (bottom): large binder cluster + paper stack
    for i in range(6):
        c = binder_colors[i % 3]
        b.add_box((0.07, 0.27, 0.29), (-0.60 + i * 0.082, -0.02, shelf_bases[0] + 0.145), c, bevel=0.0)
    b.add_box((0.32, 0.24, 0.14), (0.38, -0.02, shelf_bases[0] + 0.07), "MAT_JMK_WhitePlaque", bevel=0.0)

    # Row 1: tilted binders + upright cluster
    for i in range(5):
        c = binder_colors[(i + 1) % 3]
        b.add_box((0.068, 0.26, 0.30), (0.20 + i * 0.08, -0.02, shelf_bases[1] + 0.15), c, bevel=0.0)
    b.add_box((0.068, 0.26, 0.30), (0.08, -0.02, shelf_bases[1] + 0.145), "MAT_JMK_RedAccent", bevel=0.0, rot=(0.0, math.radians(-18), 0.0))
    b.add_box((0.30, 0.24, 0.10), (-0.44, -0.02, shelf_bases[1] + 0.05), "MAT_JMK_WhitePlaque", bevel=0.0)

    # Row 2: dense binders left & right
    for i in range(5):
        c = binder_colors[(i + 2) % 3]
        b.add_box((0.065, 0.26, 0.31), (-0.62 + i * 0.075, -0.02, shelf_bases[2] + 0.155), c, bevel=0.0)
    for i in range(4):
        c = binder_colors[i % 3]
        b.add_box((0.07, 0.26, 0.28), (0.30 + i * 0.08, -0.02, shelf_bases[2] + 0.14), c, bevel=0.0)

    # Row 3: center binders + paper stack
    for i in range(6):
        c = binder_colors[(i + 1) % 3]
        b.add_box((0.068, 0.26, 0.30), (-0.28 + i * 0.078, -0.02, shelf_bases[3] + 0.15), c, bevel=0.0)
    b.add_box((0.068, 0.26, 0.29), (0.24, -0.02, shelf_bases[3] + 0.142), "MAT_JMK_YellowAccent", bevel=0.0, rot=(0.0, math.radians(16), 0.0))

    # Row 4 (top): small binder group + paper stack
    for i in range(4):
        c = binder_colors[i % 3]
        b.add_box((0.072, 0.26, 0.30), (-0.56 + i * 0.085, -0.02, shelf_bases[4] + 0.15), c, bevel=0.0)
    b.add_box((0.34, 0.24, 0.12), (0.36, -0.02, shelf_bases[4] + 0.06), "MAT_JMK_WhitePlaque", bevel=0.0)
    return b.build_object("bottom_center")


def build_drop_ceiling_tile():
    """8. JMK_DropCeilingTile (2.00W x 2.00D x 0.12H, <= 400 tris)"""
    b = AssetBuilder("JMK_DropCeilingTile")
    # Outer T-bar perimeter frame (dark gray)
    b.add_box((2.00, 0.08, 0.10), (0.0, -0.96, 0.05), "MAT_JMK_TrimDark", bevel=0.008)
    b.add_box((2.00, 0.08, 0.10), (0.0, 0.96, 0.05), "MAT_JMK_TrimDark", bevel=0.008)
    b.add_box((0.08, 1.84, 0.10), (-0.96, 0.0, 0.05), "MAT_JMK_TrimDark", bevel=0.008)
    b.add_box((0.08, 1.84, 0.10), (0.96, 0.0, 0.05), "MAT_JMK_TrimDark", bevel=0.008)
    # Cross T-bars dividing into 2x2 grid
    b.add_box((1.84, 0.06, 0.08), (0.0, 0.0, 0.04), "MAT_JMK_TrimDark", bevel=0.006)
    b.add_box((0.06, 1.84, 0.08), (0.0, 0.0, 0.04), "MAT_JMK_TrimDark", bevel=0.006)
    # Top backing acoustic ceiling plate (up to Z=0.12)
    b.add_box((1.96, 1.96, 0.03), (0.0, 0.0, 0.105), "MAT_JMK_WallTaupe", bevel=0.0)
    # 2 Recessed glowing warm-white fluorescent diffuser panels (diagonal or twin strips)
    for sx in (-0.48, 0.48):
        b.add_box((0.82, 0.82, 0.03), (sx, -0.48, 0.075), "MAT_JMK_EmissiveFluorescent", bevel=0.0)
        b.add_box((0.82, 0.82, 0.03), (sx, 0.48, 0.075), "MAT_JMK_EmissiveFluorescent", bevel=0.0)
    return b.build_object("bottom_center")


def build_legacy_printer():
    """9. JMK_LegacyPrinter (1.05W x 0.85D x 1.12H, <= 1200 tris)"""
    b = AssetBuilder("JMK_LegacyPrinter")
    # Dark charcoal rolling plinth base
    b.add_box((0.80, 0.78, 0.10), (-0.06, 0.0, 0.05), "MAT_JMK_TrimDark", bevel=0.01)
    # Main chunky beige photocopier body
    b.add_box((0.82, 0.80, 0.82), (-0.06, 0.0, 0.51), "MAT_JMK_PlasticBeige", bevel=0.02)
    # 3 Paper tray drawer seams on front (-Y)
    for dz in (0.22, 0.42, 0.62):
        b.add_box((0.70, 0.025, 0.15), (-0.06, -0.408, dz), "MAT_JMK_PlasticBeige", bevel=0.008)
        b.add_box((0.18, 0.018, 0.024), (-0.06, -0.425, dz + 0.02), "MAT_JMK_TrimDark", bevel=0.0)
    # Side paper output tray on right (+X)
    b.add_box((0.24, 0.44, 0.03), (0.44, 0.0, 0.74), "MAT_JMK_TrimDark", bevel=0.006, rot=(0.0, math.radians(-10), 0.0))
    # Paper stack resting in output tray
    b.add_box((0.18, 0.30, 0.025), (0.43, 0.0, 0.77), "MAT_JMK_WhitePlaque", bevel=0.0, rot=(0.0, math.radians(-10), 0.0))
    # Dark recessed scanner glass collar
    b.add_box((0.80, 0.76, 0.06), (-0.06, 0.0, 0.95), "MAT_JMK_TrimDark", bevel=0.008)
    # Raised chunky scanner lid & automatic feeder hump (top at 1.12)
    b.add_box((0.80, 0.76, 0.08), (-0.06, 0.02, 1.02), "MAT_JMK_PlasticBeige", bevel=0.016)
    b.add_box((0.46, 0.50, 0.06), (-0.18, 0.04, 1.09), "MAT_JMK_PlasticBeige", bevel=0.012)
    # Angled front control console
    b.add_box((0.52, 0.14, 0.06), (-0.06, -0.37, 0.96), "MAT_JMK_TrimDark", bevel=0.008, rot=(math.radians(22), 0.0, 0.0))
    # Control buttons (green start, red stop, beige keypad) + glowing green status LED
    b.add_box((0.055, 0.045, 0.022), (0.12, -0.38, 0.99), "MAT_JMK_EmissiveGreen", bevel=0.0, rot=(math.radians(22), 0.0, 0.0))
    b.add_box((0.04, 0.035, 0.018), (0.05, -0.38, 0.99), "MAT_JMK_RedAccent", bevel=0.0, rot=(math.radians(22), 0.0, 0.0))
    b.add_box((0.12, 0.05, 0.018), (-0.12, -0.38, 0.99), "MAT_JMK_PlasticBeige", bevel=0.0, rot=(math.radians(22), 0.0, 0.0))
    return b.build_object("bottom_center")


def build_filing_cabinet():
    """10. JMK_FilingCabinet (0.55W x 0.65D x 1.38H, <= 800 tris)"""
    b = AssetBuilder("JMK_FilingCabinet")
    # Main steel cabinet body
    b.add_box((0.55, 0.63, 1.38), (0.0, 0.01, 0.69), "MAT_JMK_SteelGray", bevel=0.016)
    # 4 vertical drawer fronts facing -Y
    drawer_zs = [0.19, 0.52, 0.85, 1.18]
    for dz in drawer_zs:
        b.add_box((0.48, 0.028, 0.295), (0.0, -0.312, dz), "MAT_JMK_SteelGray", bevel=0.008)
        # Recessed dark handle bar
        b.add_box((0.18, 0.02, 0.028), (0.0, -0.332, dz - 0.03), "MAT_JMK_TrimDark", bevel=0.0)
        # Brass/yellow frame + white label card holder
        b.add_box((0.12, 0.014, 0.06), (0.0, -0.330, dz + 0.065), "MAT_JMK_YellowAccent", bevel=0.0)
        b.add_box((0.095, 0.016, 0.04), (0.0, -0.334, dz + 0.065), "MAT_JMK_WhitePlaque", bevel=0.0)
    return b.build_object("bottom_center")


def build_server_rack():
    """11. JMK_ServerRack (0.90W x 0.90D x 2.25H, <= 1400 tris)"""
    b = AssetBuilder("JMK_ServerRack")
    # Outer charcoal steel cabinet frame
    b.add_box((0.90, 0.88, 2.25), (0.0, 0.01, 1.125), "MAT_JMK_TrimDark", bevel=0.018)
    # Beige side accent panels
    b.add_box((0.02, 0.78, 2.05), (-0.452, 0.01, 1.125), "MAT_JMK_PlasticBeige", bevel=0.0)
    b.add_box((0.02, 0.78, 2.05), (0.452, 0.01, 1.125), "MAT_JMK_PlasticBeige", bevel=0.0)
    # Horizontal vintage rack units on front (-Y)
    rack_zs = [0.28, 0.56, 0.84, 1.14, 1.44, 1.74, 2.02]
    for idx, rz in enumerate(rack_zs):
        mat = "MAT_JMK_PlasticBeige" if idx in (2, 4, 5) else "MAT_JMK_SteelGray"
        b.add_box((0.76, 0.04, 0.22), (0.0, -0.435, rz), mat, bevel=0.008)
        # Tape drive slot / vented bezel ribs
        if idx in (4, 5):
            b.add_box((0.36, 0.018, 0.08), (-0.12, -0.458, rz), "MAT_JMK_TrimDark", bevel=0.0)
            b.add_box((0.14, 0.018, 0.04), (0.20, -0.458, rz + 0.03), "MAT_JMK_TrimDark", bevel=0.0)
        else:
            for vy in (-0.05, 0.0, 0.05):
                b.add_box((0.52, 0.012, 0.018), (-0.06, -0.458, rz + vy), "MAT_JMK_TrimDark", bevel=0.0)
        # Blinking green / amber LED strips on right side of each unit
        led_mat = "MAT_JMK_EmissiveGreen" if idx % 2 == 0 else "MAT_JMK_EmissiveAmber"
        b.add_box((0.09, 0.016, 0.022), (0.28, -0.460, rz + 0.04), led_mat, bevel=0.0)
        b.add_box((0.05, 0.016, 0.022), (0.28, -0.460, rz - 0.03), "MAT_JMK_EmissiveGreen", bevel=0.0)
    return b.build_object("bottom_center")


def build_breakroom_set():
    """12. JMK_BreakroomSet (4.60W x 0.90D x 1.45H, <= 1600 tris)
    Watercooler cleanly positioned at left end (X = -2.0m).
    """
    b = AssetBuilder("JMK_BreakroomSet")

    # --- Standalone 5-gallon watercooler at X = -2.0m ---
    # Total width spans X = -2.30 to +2.30 (4.60m)
    wc_x = -2.00
    # Base body (0.44W x 0.44D x 0.92H)
    b.add_box((0.44, 0.44, 0.92), (wc_x, 0.0, 0.46), "MAT_JMK_PlasticBeige", bevel=0.016)
    # Recessed dispenser alcove on front (-Y)
    b.add_box((0.28, 0.06, 0.24), (wc_x, -0.20, 0.72), "MAT_JMK_TrimDark", bevel=0.0)
    # Hot (red) & cold (blue) tap levers
    b.add_box((0.035, 0.04, 0.04), (wc_x - 0.06, -0.22, 0.79), "MAT_JMK_RedAccent", bevel=0.0)
    b.add_box((0.035, 0.04, 0.04), (wc_x + 0.06, -0.22, 0.79), "MAT_JMK_CobaltBlue", bevel=0.0)
    # 5-gallon blue water jug on top (Z = 0.92 to 1.45)
    b.add_cylinder(0.08, 0.16, 0.10, segments=12, center=(wc_x, 0.0, 0.97), mat="MAT_JMK_WaterJugBlue")
    b.add_cylinder(0.165, 0.165, 0.43, segments=12, center=(wc_x, 0.0, 1.235), mat="MAT_JMK_WaterJugBlue", bevel=0.015)

    # --- Retro honey-wood kitchenette counter (X = -1.40 to +2.30 -> width 3.70m) ---
    ctr_x = 0.45
    ctr_w = 3.70
    # Lower honey-wood cabinet body
    b.add_box((ctr_w, 0.82, 0.85), (ctr_x, 0.02, 0.425), "MAT_JMK_WoodHoney", bevel=0.015)
    # Dark toe kick
    b.add_box((ctr_w - 0.04, 0.74, 0.08), (ctr_x, 0.06, 0.04), "MAT_JMK_TrimDark", bevel=0.0)
    # 5 cabinet doors along front (-Y)
    for i in range(5):
        dx = -1.03 + i * 0.74
        b.add_box((0.68, 0.025, 0.68), (dx, -0.398, 0.46), "MAT_JMK_WoodHoney", bevel=0.008)
        b.add_box((0.022, 0.022, 0.12), (dx + 0.24, -0.418, 0.56), "MAT_JMK_SteelGray", bevel=0.0)
    # Beige laminate countertop (top at Z = 0.90)
    b.add_box((ctr_w + 0.06, 0.90, 0.05), (ctr_x, 0.0, 0.875), "MAT_JMK_PlasticBeige", bevel=0.012)
    # Backsplash & low upper cabinet valance (Z = 0.90 to 1.45)
    b.add_box((ctr_w, 0.06, 0.55), (ctr_x, 0.42, 1.175), "MAT_JMK_WallSage", bevel=0.008)
    b.add_box((ctr_w, 0.28, 0.20), (ctr_x, 0.31, 1.35), "MAT_JMK_WoodHoney", bevel=0.012)

    # --- Drip coffee maker (X = -0.85) ---
    cm_x = -0.85
    b.add_box((0.26, 0.26, 0.05), (cm_x, 0.05, 0.925), "MAT_JMK_TrimDark", bevel=0.008)
    b.add_box((0.24, 0.12, 0.34), (cm_x, 0.12, 1.12), "MAT_JMK_TrimDark", bevel=0.01)
    b.add_box((0.26, 0.26, 0.08), (cm_x, 0.05, 1.28), "MAT_JMK_TrimDark", bevel=0.01)
    # Glass carafe (dark coffee filled)
    b.add_cylinder(0.085, 0.072, 0.16, segments=10, center=(cm_x, 0.0, 1.03), mat="MAT_JMK_WoodMahogany")
    b.add_box((0.024, 0.06, 0.10), (cm_x + 0.09, 0.0, 1.04), "MAT_JMK_TrimDark", bevel=0.0)
    b.add_box((0.022, 0.012, 0.022), (cm_x + 0.09, -0.082, 0.925), "MAT_JMK_EmissiveRed", bevel=0.0)

    # --- Chunky beige microwave (X = 0.55) ---
    mw_x = 0.55
    b.add_box((0.64, 0.44, 0.38), (mw_x, 0.08, 1.09), "MAT_JMK_PlasticBeige", bevel=0.016)
    b.add_box((0.40, 0.02, 0.26), (mw_x - 0.08, -0.142, 1.09), "MAT_JMK_TrimDark", bevel=0.006)
    b.add_box((0.12, 0.02, 0.24), (mw_x + 0.22, -0.142, 1.09), "MAT_JMK_SteelGray", bevel=0.0)
    b.add_box((0.08, 0.016, 0.035), (mw_x + 0.22, -0.154, 1.16), "MAT_JMK_EmissiveGreen", bevel=0.0)

    # --- Chrome 2-slot toaster (X = 1.65) ---
    ts_x = 1.65
    b.add_box((0.30, 0.20, 0.21), (ts_x, 0.02, 1.005), "MAT_JMK_SteelGray", bevel=0.02)
    b.add_box((0.20, 0.028, 0.012), (ts_x, -0.025, 1.112), "MAT_JMK_TrimDark", bevel=0.0)
    b.add_box((0.20, 0.028, 0.012), (ts_x, 0.035, 1.112), "MAT_JMK_TrimDark", bevel=0.0)
    b.add_box((0.04, 0.03, 0.025), (ts_x + 0.165, 0.02, 1.03), "MAT_JMK_TrimDark", bevel=0.0)

    return b.build_object("bottom_center")


def build_breaker_panel():
    """13. JMK_BreakerPanel (0.95W x 0.24D x 1.30H, <= 700 tris, origin back-center)"""
    b = AssetBuilder("JMK_BreakerPanel")
    # Main industrial steel electrical cabinet (back at Y=0, front toward -Y)
    b.add_box((0.86, 0.22, 1.18), (0.0, -0.11, 0.0), "MAT_JMK_SteelGray", bevel=0.016)
    # Recessed hinged door panel + seam + 2 hinge knuckles on left
    b.add_box((0.76, 0.025, 1.06), (0.0, -0.225, 0.0), "MAT_JMK_SteelGray", bevel=0.008)
    for hz in (-0.34, 0.34):
        b.add_cylinder(0.016, 0.016, 0.10, segments=8, center=(-0.40, -0.22, hz), mat="MAT_JMK_TrimDark")
    # Yellow/black hazard warning placard on door
    b.add_box((0.28, 0.012, 0.16), (0.0, -0.240, 0.22), "MAT_JMK_YellowAccent", bevel=0.0)
    b.add_box((0.20, 0.010, 0.03), (0.0, -0.246, 0.22), "MAT_JMK_TrimDark", bevel=0.0)
    # Heavy red pull-switch handle assembly on right side (+X)
    b.add_box((0.06, 0.10, 0.26), (0.45, -0.11, 0.05), "MAT_JMK_TrimDark", bevel=0.008)
    b.add_box((0.05, 0.14, 0.05), (0.45, -0.17, 0.16), "MAT_JMK_RedAccent", bevel=0.008)
    b.add_box((0.045, 0.045, 0.22), (0.45, -0.22, 0.06), "MAT_JMK_RedAccent", bevel=0.008)
    # Amber warning beacon on top (brings total H to 1.30)
    b.add_cylinder(0.065, 0.065, 0.04, segments=10, center=(0.0, -0.11, 0.61), mat="MAT_JMK_TrimDark")
    b.add_cylinder(0.055, 0.048, 0.09, segments=10, center=(0.0, -0.11, 0.665), mat="MAT_JMK_EmissiveAmber", bevel=0.006)
    return b.build_object("back_center")


def build_whiteboard():
    """14. JMK_Whiteboard (2.60W x 0.08D x 1.35H, <= 500 tris, origin back-center)"""
    b = AssetBuilder("JMK_Whiteboard")
    # Aluminum perimeter frame (2.60W x 1.35H)
    b.add_box((2.60, 0.045, 0.055), (0.0, -0.0225, 0.6475), "MAT_JMK_SteelGray", bevel=0.008)
    b.add_box((2.60, 0.045, 0.055), (0.0, -0.0225, -0.6475), "MAT_JMK_SteelGray", bevel=0.008)
    b.add_box((0.055, 0.045, 1.24), (-1.2725, -0.0225, 0.0), "MAT_JMK_SteelGray", bevel=0.008)
    b.add_box((0.055, 0.045, 1.24), (1.2725, -0.0225, 0.0), "MAT_JMK_SteelGray", bevel=0.008)
    # White dry-erase board surface
    b.add_box((2.50, 0.028, 1.24), (0.0, -0.016, 0.0), "MAT_JMK_WhitePlaque", bevel=0.0)
    # Bottom protruding marker tray (extends to Y = -0.08)
    b.add_box((1.60, 0.06, 0.025), (0.0, -0.05, -0.65), "MAT_JMK_SteelGray", bevel=0.005)
    # Colored markers & felt eraser on tray
    b.add_box((0.15, 0.022, 0.022), (-0.42, -0.06, -0.625), "MAT_JMK_RedAccent", bevel=0.0)
    b.add_box((0.15, 0.022, 0.022), (-0.22, -0.06, -0.625), "MAT_JMK_CobaltBlue", bevel=0.0)
    b.add_box((0.15, 0.022, 0.022), (-0.02, -0.06, -0.625), "MAT_JMK_PlantGreen", bevel=0.0)
    b.add_box((0.14, 0.045, 0.038), (0.36, -0.055, -0.618), "MAT_JMK_TrimDark", bevel=0.004)
    # Subtle bar-chart geometry / quarterly stripes on the board
    bar_specs = [
        (-0.85, 0.24, "MAT_JMK_CobaltBlue"),
        (-0.65, 0.42, "MAT_JMK_CobaltBlue"),
        (-0.45, 0.58, "MAT_JMK_CobaltBlue"),
        (-0.25, 0.34, "MAT_JMK_RedAccent"),
        (-0.05, 0.72, "MAT_JMK_PlantGreen"),
    ]
    for bx, bh, bmat in bar_specs:
        b.add_box((0.12, 0.008, bh), (bx, -0.032, -0.35 + bh * 0.5), bmat, bevel=0.0)
    # Chart baseline & right-side bullet lines
    b.add_box((1.05, 0.008, 0.022), (-0.45, -0.032, -0.36), "MAT_JMK_TrimDark", bevel=0.0)
    for idx, ly in enumerate((0.32, 0.14, -0.04, -0.22)):
        lw = 0.65 if idx % 2 == 0 else 0.48
        b.add_box((lw, 0.008, 0.024), (0.62 - (0.65 - lw) * 0.5, -0.032, ly), "MAT_JMK_CobaltBlue" if idx == 0 else "MAT_JMK_TrimDark", bevel=0.0)
    return b.build_object("back_center")


def build_potted_plant():
    """15. JMK_PottedPlant (0.65W x 0.65D x 1.75H, <= 900 tris)"""
    b = AssetBuilder("JMK_PottedPlant")
    # Chunky dark-gray square planter pot (tapered slightly wider at top)
    b.add_wedge_box(
        (0.42, 0.42, 0.54),
        center=(0.0, 0.0, 0.27),
        top_scale=(1.14, 1.14),
        mat="MAT_JMK_TrimDark",
        bevel=0.018,
    )
    # Rim collar
    b.add_box((0.50, 0.50, 0.05), (0.0, 0.0, 0.54), "MAT_JMK_TrimDark", bevel=0.01)
    # Soil bed
    b.add_box((0.43, 0.43, 0.04), (0.0, 0.0, 0.535), "MAT_JMK_WoodMahogany", bevel=0.0)
    # Central woody stem cluster
    b.add_cylinder(0.045, 0.032, 0.48, segments=8, center=(0.0, 0.0, 0.74), mat="MAT_JMK_PlantGreen")
    # 8 stylized low-poly arched tropical office palm fronds radiating upward & outward
    # Note: frond extends along -Y, so negative X rotation pitches it UPWARD (+Z)
    # Lower outer ring (5 fronds)
    for i in range(5):
        yaw = i * (2.0 * math.pi / 5.0) + 0.2
        b.add_palm_frond(
            base_pos=(0.0, 0.0, 0.86),
            yaw=yaw,
            pitch=-math.radians(48 + (i % 2) * 8),
            length=0.52,
            width=0.125,
            arch=0.18,
            segs=4,
            mat="MAT_JMK_PlantGreen",
        )
    # Upper crown ring (3 taller fronds reaching ~1.75H within ~0.65W x 0.65D)
    for i in range(3):
        yaw = i * (2.0 * math.pi / 3.0) + 0.75
        b.add_palm_frond(
            base_pos=(0.0, 0.0, 0.94),
            yaw=yaw,
            pitch=-math.radians(74),
            length=0.80,
            width=0.115,
            arch=0.14,
            segs=4,
            mat="MAT_JMK_PlantGreen",
        )
    return b.build_object("bottom_center")


def build_character_suited():
    """16. JMK_CharacterSuited (0.60W x 0.36D x 1.80H, <= 2000 tris)
    Classic Dale & Dawson blocky corporate employee facing -Y.
    """
    b = AssetBuilder("JMK_CharacterSuited")

    # Chunky flat dress shoes (Z = 0.00 to 0.09)
    for sx in (-0.115, 0.115):
        b.add_box((0.125, 0.24, 0.085), (sx, -0.035, 0.0425), "MAT_JMK_TrimDark", bevel=0.016)

    # Dark navy slacks / legs (Z = 0.08 to 0.84)
    for sx in (-0.115, 0.115):
        b.add_box((0.155, 0.185, 0.76), (sx, 0.0, 0.46), "MAT_JMK_SuitNavy", bevel=0.018)

    # Pelvis / belt block (Z = 0.82 to 0.94)
    b.add_box((0.39, 0.22, 0.12), (0.0, 0.0, 0.88), "MAT_JMK_SuitNavy", bevel=0.016)
    b.add_box((0.40, 0.23, 0.035), (0.0, 0.0, 0.93), "MAT_JMK_TrimDark", bevel=0.006)
    b.add_box((0.055, 0.02, 0.04), (0.0, -0.118, 0.93), "MAT_JMK_SteelGray", bevel=0.0)

    # Boxy torso: crisp white dress shirt core + open navy suit jacket panels (Z = 0.93 to 1.41)
    b.add_box((0.36, 0.22, 0.47), (0.0, 0.0, 1.17), "MAT_JMK_ShirtWhite", bevel=0.016)
    # Suit jacket back & sides
    b.add_box((0.41, 0.15, 0.49), (0.0, 0.055, 1.165), "MAT_JMK_SuitNavy", bevel=0.02)
    # Open left & right suit jacket front panels
    for sx in (-0.135, 0.135):
        b.add_box((0.155, 0.12, 0.48), (sx, -0.068, 1.165), "MAT_JMK_SuitNavy", bevel=0.016)
        # Jacket lapel accent
        b.add_box((0.06, 0.028, 0.22), (sx * 0.68, -0.128, 1.27), "MAT_JMK_SuitNavy", bevel=0.006, rot=(0.0, sx * math.radians(14), 0.0))

    # Corporate cobalt-blue tie + knot on front of white shirt
    b.add_box((0.052, 0.028, 0.048), (0.0, -0.118, 1.355), "MAT_JMK_CobaltBlue", bevel=0.006)
    b.add_box((0.046, 0.022, 0.30), (0.0, -0.115, 1.185), "MAT_JMK_CobaltBlue", bevel=0.006)

    # Boxy sleeves & hands at sides (total W = 0.60)
    for sx in (-1.0, 1.0):
        # Upper + lower sleeve in navy
        b.add_box((0.125, 0.14, 0.46), (sx * 0.238, 0.0, 1.155), "MAT_JMK_SuitNavy", bevel=0.018, rot=(0.0, sx * math.radians(-4), 0.0))
        # White shirt cuff peeking out
        b.add_box((0.11, 0.12, 0.04), (sx * 0.252, 0.0, 0.92), "MAT_JMK_ShirtWhite", bevel=0.006)
        # Blocky skin hand
        b.add_box((0.095, 0.105, 0.12), (sx * 0.255, -0.01, 0.845), "MAT_JMK_Skin", bevel=0.016)

    # Short neck block
    b.add_box((0.13, 0.13, 0.07), (0.0, 0.0, 1.43), "MAT_JMK_Skin", bevel=0.012)

    # Oversized Dale & Dawson rounded-block head (0.34m tall, Z = 1.45 to 1.79)
    b.add_box((0.29, 0.29, 0.32), (0.0, 0.0, 1.615), "MAT_JMK_Skin", bevel=0.048)
    # Chunky nose block tucked below the big cartoon eyes
    b.add_box((0.042, 0.042, 0.048), (0.0, -0.156, 1.565), "MAT_JMK_Skin", bevel=0.012)
    # Big bulbous expressive white cartoon eyes + large glossy black pupils + thick rounded eyebrows
    for side_sign in (-1.0, 1.0):
        sx = side_sign * 0.064
        # Big slightly oval protruding pure-white eyeball
        b.add_ellipsoid((0.062, 0.046, 0.070), (sx, -0.138, 1.622), "MAT_JMK_EyeWhite", u_segments=10, v_segments=6, smooth=True)
        # Large glossy black pupil (slightly focused inward for comedic expression)
        b.add_ellipsoid((0.034, 0.022, 0.038), (sx - side_sign * 0.008, -0.174, 1.622), "MAT_JMK_EyePupil", u_segments=8, v_segments=5, smooth=True)
        # Crisp white specular catchlight dot
        b.add_ellipsoid((0.010, 0.007, 0.011), (sx - side_sign * 0.008 - 0.012, -0.193, 1.636), "MAT_JMK_EyeWhite", u_segments=6, v_segments=4, smooth=True)
        # Thick chunky rounded dark eyebrow floating above eyeball (slight serious banker furrow)
        b.add_box((0.095, 0.038, 0.034), (sx, -0.158, 1.702), "MAT_JMK_HairBrown", bevel=0.012, rot=(0.0, side_sign * math.radians(-8), 0.0))

    # Molded combed brown hair cap (top + back + sideburns, top reaches 1.80H)
    b.add_box((0.31, 0.30, 0.095), (0.0, 0.005, 1.752), "MAT_JMK_HairBrown", bevel=0.024)
    b.add_box((0.305, 0.12, 0.24), (0.0, 0.105, 1.655), "MAT_JMK_HairBrown", bevel=0.02)
    for sx in (-0.148, 0.148):
        b.add_box((0.035, 0.12, 0.15), (sx, 0.04, 1.66), "MAT_JMK_HairBrown", bevel=0.008)

    return b.build_object("bottom_center")


# ---------------------------------------------------------------------------
# Export, Verification & Studio Contact Sheet
# ---------------------------------------------------------------------------

ASSET_REGISTRY = [
    ("JMK_CubicleDesk", build_cubicle_desk, 1200),
    ("JMK_CubicleDivider", build_cubicle_divider, 500),
    ("JMK_CRTWorkstation", build_crt_workstation, 1200),
    ("JMK_SwivelChair", build_swivel_chair, 1200),
    ("JMK_ExecDesk", build_exec_desk, 1600),
    ("JMK_LeatherCouch", build_leather_couch, 1200),
    ("JMK_WoodBookshelf", build_wood_bookshelf, 1400),
    ("JMK_DropCeilingTile", build_drop_ceiling_tile, 400),
    ("JMK_LegacyPrinter", build_legacy_printer, 1200),
    ("JMK_FilingCabinet", build_filing_cabinet, 800),
    ("JMK_ServerRack", build_server_rack, 1400),
    ("JMK_BreakroomSet", build_breakroom_set, 1600),
    ("JMK_BreakerPanel", build_breaker_panel, 700),
    ("JMK_Whiteboard", build_whiteboard, 500),
    ("JMK_PottedPlant", build_potted_plant, 900),
    ("JMK_CharacterSuited", build_character_suited, 2000),
]


def count_triangles(obj: bpy.types.Object) -> int:
    mesh = obj.data
    mesh.calc_loop_triangles()
    return len(mesh.loop_triangles)


def get_world_dims(obj: bpy.types.Object):
    dims = obj.dimensions
    return (dims.x, dims.y, dims.z)


def export_fbx(obj: bpy.types.Object, filepath: str):
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(
        filepath=filepath,
        use_selection=True,
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        path_mode="COPY",
        embed_textures=True,
    )


def render_contact_sheet(objects: list):
    """Arrange all 16 assets on a clean 4x4 studio stage and render Cycles CPU PNG."""
    # Position objects in a clean 4x4 grid (row 0 in front, row 3 in back)
    # Give extra spacing so all 16 assets are 100% unobstructed in the overview
    col_xs = [-6.0, -1.8, 2.4, 6.6]
    row_ys = [-4.6, -1.2, 2.6, 6.4]

    for idx, obj in enumerate(objects):
        row = idx // 4
        col = idx % 4
        x = col_xs[col]
        y = row_ys[row]
        z = 0.0
        rot = (0.0, 0.0, math.radians(-18))
        if obj.name in ("JMK_BreakerPanel", "JMK_Whiteboard"):
            z = obj.dimensions.z * 0.5 + 0.15
        elif obj.name == "JMK_DropCeilingTile":
            # Flip face-up in studio preview ONLY (FBX already exported ceiling-ready)
            z = 0.12
            rot = (math.pi, 0.0, math.radians(-18))
        elif obj.name == "JMK_BreakroomSet":
            x = 7.4
        elif obj.name == "JMK_PottedPlant":
            x = 3.5
        obj.location = (x, y, z)
        obj.rotation_euler = rot

    # Studio floor backdrop
    floor_mesh = bpy.data.meshes.new("StudioFloor")
    bm = bmesh.new()
    bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=35.0)
    bm.to_mesh(floor_mesh)
    bm.free()
    floor_obj = bpy.data.objects.new("StudioFloor", floor_mesh)
    bpy.context.collection.objects.link(floor_obj)
    floor_obj.location = (0.5, 0.5, -0.005)
    floor_mat = bpy.data.materials.new("MAT_StudioFloor")
    floor_mat.use_nodes = True
    bsdf = floor_mat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = hex_to_rgba("#D6D2C9")
        bsdf.inputs["Roughness"].default_value = 0.88
    floor_obj.data.materials.append(floor_mat)

    # World background
    world = bpy.data.worlds.new("StudioWorld")
    bpy.context.scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = hex_to_rgba("#C8C5BC")
        bg.inputs["Strength"].default_value = 0.55

    # 3-Point Studio Lighting
    def add_light(name, ltype, loc, rot_deg, energy, color=(1.0, 1.0, 1.0), size=5.0):
        ldata = bpy.data.lights.new(name=name, type=ltype)
        ldata.energy = energy
        ldata.color = color
        if ltype == "AREA":
            ldata.size = size
        lobj = bpy.data.objects.new(name=name, object_data=ldata)
        bpy.context.collection.objects.link(lobj)
        lobj.location = loc
        lobj.rotation_euler = tuple(math.radians(a) for a in rot_deg)
        return lobj

    add_light("KeySun", "SUN", (8.0, -10.0, 14.0), (42.0, 12.0, 32.0), 3.2, (1.0, 0.96, 0.90))
    add_light("FillArea", "AREA", (-12.0, -12.0, 8.0), (55.0, 0.0, -45.0), 900.0, (0.85, 0.92, 1.0), size=10.0)
    add_light("RimArea", "AREA", (2.0, 14.0, 9.0), (-55.0, 0.0, 180.0), 650.0, (1.0, 0.95, 0.88), size=12.0)

    # Camera framing all 16 assets
    cam_data = bpy.data.cameras.new("StudioCam")
    cam_data.lens = 34.0
    cam_obj = bpy.data.objects.new("StudioCam", cam_data)
    bpy.context.collection.objects.link(cam_obj)
    cam_obj.location = (0.7, -17.0, 12.2)
    # Point camera toward center of grid (0.7, 1.0, 0.8)
    direction = Vector((0.7, 1.0, 0.8)) - cam_obj.location
    cam_obj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.camera = cam_obj

    # Cycles CPU render settings
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 16
    scene.cycles.use_denoising = True
    scene.render.resolution_x = 1280
    scene.render.resolution_y = 720
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.filepath = PREVIEW_PATH

    bpy.ops.render.render(write_still=True)


def main():
    os.makedirs(EXPORT_DIR, exist_ok=True)
    os.makedirs(os.path.dirname(PREVIEW_PATH), exist_ok=True)

    clear_scene()
    init_materials()

    built_objects = []
    report_rows = []

    for name, builder_fn, budget in ASSET_REGISTRY:
        obj = builder_fn()
        tris = count_triangles(obj)
        w, d, h = get_world_dims(obj)
        fbx_path = os.path.join(EXPORT_DIR, f"{name}.fbx")
        export_fbx(obj, fbx_path)
        size_kb = os.path.getsize(fbx_path) / 1024.0
        status = "OK" if tris <= budget else f"OVER({budget})"
        report_rows.append((f"{name}.fbx", size_kb, tris, budget, w, d, h, status))
        built_objects.append(obj)

    render_contact_sheet(built_objects)

    print("\n" + "=" * 96)
    print("JK MORGAN ASSET EXPORT SUMMARY")
    print("=" * 96)
    print(f"{'Filename':<26} {'Size(KB)':>9} {'Tris':>7} {'Budget':>7} {'W(m)':>7} {'D(m)':>7} {'H(m)':>7}  {'Status'}")
    print("-" * 96)
    for fname, kb, tris, bud, w, d, h, st in report_rows:
        print(f"{fname:<26} {kb:>9.1f} {tris:>7d} {bud:>7d} {w:>7.2f} {d:>7.2f} {h:>7.2f}  {st}")
    print("-" * 96)
    print(f"Preview PNG: {PREVIEW_PATH} (exists={os.path.exists(PREVIEW_PATH)}, size={os.path.getsize(PREVIEW_PATH)/1024.0:.1f} KB)")
    print("=" * 96 + "\n")


if __name__ == "__main__":
    main()
