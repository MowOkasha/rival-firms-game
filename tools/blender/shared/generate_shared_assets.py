import math
import os
import bpy
import bmesh
from mathutils import Vector

OUT_DIR = "/Users/okasha/Desktop/rival-firms-game/unity/Assets/Models/Shared"
PREVIEW_PATH = "/Users/okasha/Desktop/rival-firms-game/tools/blender/shared/preview_shared.png"
os.makedirs(OUT_DIR, exist_ok=True)
os.makedirs(os.path.dirname(PREVIEW_PATH), exist_ok=True)


def srgb_to_linear(c):
    if c <= 0.04045:
        return c / 12.92
    return ((c + 0.055) / 1.055) ** 2.4


def hex_to_rgba(hex_str, alpha=1.0):
    h = hex_str.lstrip("#")
    r = srgb_to_linear(int(h[0:2], 16) / 255.0)
    g = srgb_to_linear(int(h[2:4], 16) / 255.0)
    b = srgb_to_linear(int(h[4:6], 16) / 255.0)
    return (r, g, b, alpha)


def make_mat(name, hex_color, roughness=0.5, metallic=0.0, emission_hex=None, emission_strength=0.0, alpha=1.0, transmission=0.0):
    if name in bpy.data.materials:
        return bpy.data.materials[name]
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = hex_to_rgba(hex_color, 1.0)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    if "Specular IOR Level" in bsdf.inputs:
        bsdf.inputs["Specular IOR Level"].default_value = 0.45
    if transmission > 0.0 and "Transmission Weight" in bsdf.inputs:
        bsdf.inputs["Transmission Weight"].default_value = transmission
    if alpha < 1.0 and "Alpha" in bsdf.inputs:
        bsdf.inputs["Alpha"].default_value = alpha
        mat.blend_method = 'BLEND' if hasattr(mat, 'blend_method') else 'OPAQUE'
    if emission_hex and emission_strength > 0.0:
        bsdf.inputs["Emission Color"].default_value = hex_to_rgba(emission_hex, 1.0)
        bsdf.inputs["Emission Strength"].default_value = emission_strength
    return mat


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = 'METRIC'
    scene.unit_settings.scale_length = 1.0


def init_materials():
    return {
        "wood": make_mat("MAT_SHD_WarmWood", "#8E6542", roughness=0.45, metallic=0.0),
        "wood_dark": make_mat("MAT_SHD_DarkWood", "#5A3D26", roughness=0.42, metallic=0.0),
        "stone": make_mat("MAT_SHD_CreamStone", "#E6DFD1", roughness=0.35, metallic=0.0),
        "steel": make_mat("MAT_SHD_BrushedSteel", "#8D959E", roughness=0.35, metallic=0.80),
        "dark_metal": make_mat("MAT_SHD_DarkMetal", "#2A2E35", roughness=0.42, metallic=0.65),
        "brass": make_mat("MAT_SHD_Brass", "#C89D46", roughness=0.30, metallic=0.88),
        "glass": make_mat("MAT_SHD_Glass", "#D4ECF5", roughness=0.08, metallic=0.0, alpha=0.32, transmission=0.82),
        "ceramic": make_mat("MAT_SHD_Ceramic", "#ECEAE4", roughness=0.25, metallic=0.0),
        "leather": make_mat("MAT_SHD_BrownLeather", "#6E4427", roughness=0.60, metallic=0.0),
        "amber": make_mat("MAT_SHD_EmissiveAmber", "#8C5518", roughness=0.3, emission_hex="#FFB347", emission_strength=2.2),
        "screen": make_mat("MAT_SHD_EmissiveScreen", "#1A4868", roughness=0.2, emission_hex="#4BC2FF", emission_strength=1.6),
        "pipe_rust": make_mat("MAT_SHD_PipeGray", "#555C65", roughness=0.52, metallic=0.70),
    }


def add_box(name, size, loc, mat, bevel=0.012):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=loc)
    obj = bpy.context.active_object
    obj.name = name
    obj.scale = size
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    if obj.data.materials:
        obj.data.materials[0] = mat
    else:
        obj.data.materials.append(mat)
    if bevel > 0.0:
        mod = obj.modifiers.new(name="Bevel", type='BEVEL')
        mod.width = min(bevel, min(size) * 0.25)
        mod.segments = 1
        mod.limit_method = 'ANGLE'
        mod.angle_limit = math.radians(35.0)
        mod.use_clamp_overlap = True
    return obj


def add_cyl(name, radius, depth, loc, mat, verts=10, rot=(0, 0, 0), bevel=0.0):
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=radius, depth=depth, location=loc, rotation=rot)
    obj = bpy.context.active_object
    obj.name = name
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    if obj.data.materials:
        obj.data.materials[0] = mat
    else:
        obj.data.materials.append(mat)
    if bevel > 0.0:
        mod = obj.modifiers.new(name="Bevel", type='BEVEL')
        mod.width = min(bevel, radius * 0.25, depth * 0.25)
        mod.segments = 1
        mod.limit_method = 'ANGLE'
        mod.angle_limit = math.radians(35.0)
        mod.use_clamp_overlap = True
    return obj


def finalize_and_export(parts, asset_name, origin_mode="bottom_center"):
    bpy.ops.object.select_all(action='DESELECT')
    for p in parts:
        p.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]

    # Apply modifiers on each part before join
    for p in parts:
        bpy.context.view_layer.objects.active = p
        for m in list(p.modifiers):
            bpy.ops.object.modifier_apply(modifier=m.name)

    bpy.ops.object.select_all(action='DESELECT')
    for p in parts:
        p.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    if len(parts) > 1:
        bpy.ops.object.join()
    obj = bpy.context.active_object
    obj.name = asset_name

    # Clean topology, normals, triangulate n-gons
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    ngons = [f for f in bm.faces if len(f.verts) > 4]
    if ngons:
        bmesh.ops.triangulate(bm, faces=ngons)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(obj.data)
    bm.free()

    # Set origin
    bbox = [obj.matrix_world @ Vector(corner) for corner in obj.bound_box]
    min_x = min(v.x for v in bbox)
    max_x = max(v.x for v in bbox)
    min_y = min(v.y for v in bbox)
    max_y = max(v.y for v in bbox)
    min_z = min(v.z for v in bbox)
    max_z = max(v.z for v in bbox)

    if origin_mode == "bottom_center":
        shift = Vector((-(min_x + max_x) * 0.5, -(min_y + max_y) * 0.5, -min_z))
    elif origin_mode == "hinge_left":
        shift = Vector((-min_x, -(min_y + max_y) * 0.5, -min_z))
    elif origin_mode == "back_center":
        shift = Vector((-(min_x + max_x) * 0.5, -max_y, -(min_z + max_z) * 0.5))
    else:
        shift = Vector((0, 0, 0))

    for v in obj.data.vertices:
        v.co += shift
    obj.location = (0.0, 0.0, 0.0)
    obj.rotation_euler = (0.0, 0.0, 0.0)
    obj.scale = (1.0, 1.0, 1.0)
    obj.data.update()

    # Flat shading + Smart UV Project
    obj.data.polygons.foreach_set("use_smooth", [False] * len(obj.data.polygons))
    if not obj.data.uv_layers:
        obj.data.uv_layers.new(name="UVMap")
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(66.0), island_margin=0.02)
    bpy.ops.object.mode_set(mode='OBJECT')

    # Count tris
    tris = sum(len(p.vertices) - 2 for p in obj.data.polygons)
    dims = obj.dimensions

    # Export FBX
    fbx_path = os.path.join(OUT_DIR, f"{asset_name}.fbx")
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(
        filepath=fbx_path,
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
    size_kb = os.path.getsize(fbx_path) / 1024.0
    print(f"[EXPORTED] {asset_name}.fbx | {tris:4d} tris | {dims.x:.2f}x{dims.y:.2f}x{dims.z:.2f}m | {size_kb:.1f} KB")
    return obj


def build_all():
    clear_scene()
    m = init_materials()
    exported_objs = []

    # 1. SHD_ReceptionDesk (3.4 x 1.0 x 1.08m)
    parts = [
        add_box("Base", (3.30, 0.90, 0.96), (0, 0, 0.48), m["wood"], 0.015),
        add_box("FrontSlats", (3.00, 0.06, 0.72), (0, -0.46, 0.50), m["wood_dark"], 0.008),
        add_box("StoneCounter", (3.44, 1.04, 0.08), (0, 0, 1.00), m["stone"], 0.015),
        add_box("PrivacyRiser", (2.20, 0.28, 0.14), (0, -0.36, 1.11), m["stone"], 0.012),
        add_box("MonitorStand", (0.14, 0.14, 0.18), (0, 0.12, 1.13), m["dark_metal"], 0.006),
        add_box("MonitorBody", (0.62, 0.06, 0.38), (0, 0.12, 1.32), m["dark_metal"], 0.008),
        add_box("MonitorScreen", (0.56, 0.02, 0.32), (0, 0.09, 1.32), m["screen"], 0.0),
    ]
    exported_objs.append(finalize_and_export(parts, "SHD_ReceptionDesk"))

    # 2. SHD_CafeCounter (6.2 x 1.15 x 1.55m)
    parts = [
        add_box("CounterBody", (6.10, 1.05, 0.98), (0, 0, 0.49), m["wood"], 0.015),
        add_box("CounterTop", (6.24, 1.18, 0.08), (0, 0, 1.02), m["stone"], 0.015),
        add_box("KickPlate", (6.00, 0.98, 0.12), (0, -0.02, 0.06), m["dark_metal"], 0.005),
        # Espresso machine
        add_box("EspressoBase", (0.85, 0.52, 0.48), (-1.45, 0.05, 1.30), m["dark_metal"], 0.015),
        add_box("EspressoTrim", (0.78, 0.06, 0.16), (-1.45, -0.22, 1.44), m["steel"], 0.008),
        add_cyl("EspressoCup1", 0.045, 0.09, (-1.60, -0.10, 1.12), m["ceramic"], 8),
        add_cyl("EspressoCup2", 0.045, 0.09, (-1.30, -0.10, 1.12), m["ceramic"], 8),
        # Pastry glass case
        add_box("PastryBase", (1.42, 0.66, 0.10), (1.50, -0.05, 1.11), m["dark_metal"], 0.008),
        add_box("PastryGlass", (1.38, 0.62, 0.46), (1.50, -0.05, 1.39), m["glass"], 0.005),
        add_box("PastryShelf", (1.30, 0.52, 0.03), (1.50, -0.05, 1.35), m["steel"], 0.003),
    ]
    exported_objs.append(finalize_and_export(parts, "SHD_CafeCounter"))

    # 3. SHD_CafeTableSet (table + 2 chairs)
    parts = [
        add_cyl("TableTop", 0.56, 0.05, (0, 0, 0.74), m["wood"], 12, bevel=0.01),
        add_cyl("TableStem", 0.06, 0.70, (0, 0, 0.37), m["dark_metal"], 8),
        add_cyl("TableFoot", 0.32, 0.04, (0, 0, 0.02), m["dark_metal"], 10, bevel=0.006),
    ]
    for sx in (-0.82, 0.82):
        parts.extend([
            add_box(f"ChairSeat_{sx}", (0.44, 0.44, 0.05), (sx, 0, 0.45), m["wood_dark"], 0.01),
            add_box(f"ChairBack_{sx}", (0.05, 0.42, 0.38), (sx + (0.20 if sx > 0 else -0.20), 0, 0.66), m["wood_dark"], 0.01),
            add_box(f"ChairLeg1_{sx}", (0.04, 0.04, 0.44), (sx - 0.17, -0.17, 0.22), m["dark_metal"], 0.0),
            add_box(f"ChairLeg2_{sx}", (0.04, 0.04, 0.44), (sx + 0.17, -0.17, 0.22), m["dark_metal"], 0.0),
            add_box(f"ChairLeg3_{sx}", (0.04, 0.04, 0.44), (sx - 0.17, 0.17, 0.22), m["dark_metal"], 0.0),
            add_box(f"ChairLeg4_{sx}", (0.04, 0.04, 0.44), (sx + 0.17, 0.17, 0.22), m["dark_metal"], 0.0),
        ])
    exported_objs.append(finalize_and_export(parts, "SHD_CafeTableSet"))

    # 4. SHD_ElevatorFrame (2.2 x 0.25 x 3.0m)
    parts = [
        add_box("FrameLeft", (0.20, 0.24, 2.82), (-1.00, 0, 1.41), m["dark_metal"], 0.01),
        add_box("FrameRight", (0.20, 0.24, 2.82), (1.00, 0, 1.41), m["dark_metal"], 0.01),
        add_box("FrameTop", (2.20, 0.24, 0.24), (0, 0, 2.74), m["dark_metal"], 0.01),
        add_box("DoorLeft", (0.89, 0.08, 2.60), (-0.45, 0.04, 1.30), m["steel"], 0.008),
        add_box("DoorRight", (0.89, 0.08, 2.60), (0.45, 0.04, 1.30), m["steel"], 0.008),
        add_box("IndicatorBox", (0.58, 0.10, 0.18), (0, -0.10, 2.95), m["dark_metal"], 0.008),
        add_box("IndicatorGlow", (0.46, 0.04, 0.10), (0, -0.14, 2.95), m["amber"], 0.0),
    ]
    exported_objs.append(finalize_and_export(parts, "SHD_ElevatorFrame"))

    # 5. SHD_LobbyBench (1.8 x 0.65 x 0.48m)
    parts = [
        add_box("BenchCushion", (1.80, 0.64, 0.14), (0, 0, 0.41), m["leather"], 0.025),
        add_box("BenchFrame", (1.76, 0.60, 0.06), (0, 0, 0.31), m["wood_dark"], 0.008),
        add_box("LegL", (0.08, 0.56, 0.29), (-0.76, 0, 0.145), m["dark_metal"], 0.006),
        add_box("LegR", (0.08, 0.56, 0.29), (0.76, 0, 0.145), m["dark_metal"], 0.006),
    ]
    exported_objs.append(finalize_and_export(parts, "SHD_LobbyBench"))

    # 6. SHD_DoorStandard (hinge-left origin, 2.14 x 0.12 x 2.66m)
    parts = [
        add_box("DoorLeaf", (2.14, 0.09, 2.66), (1.07, 0, 1.33), m["wood_dark"], 0.012),
        add_box("DoorWindowFrame", (0.36, 0.11, 1.10), (1.58, 0, 1.65), m["dark_metal"], 0.006),
        add_box("DoorWindowGlass", (0.28, 0.04, 1.00), (1.58, 0, 1.65), m["glass"], 0.0),
        add_box("HandlePlate", (0.08, 0.12, 0.22), (1.92, 0, 1.02), m["steel"], 0.005),
        add_box("HandleBarF", (0.18, 0.04, 0.04), (1.86, -0.09, 1.02), m["brass"], 0.005),
        add_box("HandleBarB", (0.18, 0.04, 0.04), (1.86, 0.09, 1.02), m["brass"], 0.005),
    ]
    exported_objs.append(finalize_and_export(parts, "SHD_DoorStandard", origin_mode="hinge_left"))

    # 7. SHD_MaintPipeCluster (4.0 x 0.45 x 0.45m)
    parts = [
        add_cyl("PipeUpper", 0.10, 4.0, (0, 0, 0.34), m["pipe_rust"], 10, rot=(0, math.radians(90), 0)),
        add_cyl("PipeLower", 0.07, 4.0, (0, 0.08, 0.10), m["dark_metal"], 10, rot=(0, math.radians(90), 0)),
        add_box("Bracket1", (0.08, 0.36, 0.44), (-1.5, 0.04, 0.22), m["dark_metal"], 0.005),
        add_box("Bracket2", (0.08, 0.36, 0.44), (0.0, 0.04, 0.22), m["dark_metal"], 0.005),
        add_box("Bracket3", (0.08, 0.36, 0.44), (1.5, 0.04, 0.22), m["dark_metal"], 0.005),
    ]
    exported_objs.append(finalize_and_export(parts, "SHD_MaintPipeCluster"))

    # 8. SHD_TrashBin (0.32 x 0.32 x 0.38m)
    parts = [
        add_cyl("BinBody", 0.15, 0.36, (0, 0, 0.18), m["dark_metal"], 8, bevel=0.008),
        add_cyl("BinRim", 0.165, 0.03, (0, 0, 0.365), m["steel"], 8, bevel=0.005),
    ]
    exported_objs.append(finalize_and_export(parts, "SHD_TrashBin"))

    # 9. SHD_CoffeeMug (0.11 x 0.09 x 0.11m)
    parts = [
        add_cyl("MugBody", 0.045, 0.105, (0, 0, 0.0525), m["ceramic"], 10, bevel=0.006),
        add_box("MugHandle", (0.035, 0.018, 0.06), (0.052, 0, 0.055), m["ceramic"], 0.004),
    ]
    exported_objs.append(finalize_and_export(parts, "SHD_CoffeeMug"))

    # 10. SHD_PickupBriefcase (0.42 x 0.14 x 0.32m)
    parts = [
        add_box("CaseBody", (0.42, 0.12, 0.28), (0, 0, 0.14), m["leather"], 0.015),
        add_box("CaseTrim", (0.43, 0.03, 0.29), (0, 0, 0.14), m["brass"], 0.004),
        add_box("HandleTop", (0.14, 0.03, 0.03), (0, 0, 0.325), m["dark_metal"], 0.005),
        add_box("HandlePostL", (0.025, 0.025, 0.045), (-0.055, 0, 0.295), m["brass"], 0.003),
        add_box("HandlePostR", (0.025, 0.025, 0.045), (0.055, 0, 0.295), m["brass"], 0.003),
    ]
    exported_objs.append(finalize_and_export(parts, "SHD_PickupBriefcase"))

    print(f"Successfully exported {len(exported_objs)} Shared assets to {OUT_DIR}")


if __name__ == "__main__":
    build_all()
