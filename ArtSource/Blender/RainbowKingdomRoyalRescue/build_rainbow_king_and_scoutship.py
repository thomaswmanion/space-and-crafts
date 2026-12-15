"""Build original, unrigged Rainbow Kingdom craft-material study assets.

Run with Blender 5.x in background mode. Geometry is authored in metres and
front-facing surfaces point along Blender +Z (Unity-facing +Z after FBX export).
"""

import bpy
import math
import os
import re
import uuid
from mathutils import Vector


ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
OUT = os.path.join(ROOT, "Assets", "SpaceAndCrafts", "Art", "Environment",
                   "RainbowKingdom", "RoyalRescueConcepts")
SOURCE = os.path.dirname(os.path.abspath(__file__))
os.makedirs(OUT, exist_ok=True)


def clear_scene():
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.object.delete(use_global=False)
    for data in list(bpy.data.collections):
        if data.name != "Collection":
            bpy.data.collections.remove(data)
    for data in list(bpy.data.materials):
        bpy.data.materials.remove(data)


clear_scene()
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
scene.unit_settings.scale_length = 1.0

king_collection = bpy.data.collections.new("RainbowKing_ConceptMesh")
ship_collection = bpy.data.collections.new("RainbowScoutship_ConceptMesh")
castle_collection = bpy.data.collections.new("RainbowGatehouse_ConceptMesh")
scene.collection.children.link(king_collection)
scene.collection.children.link(ship_collection)
scene.collection.children.link(castle_collection)


def make_material(name, color, roughness=0.7, metallic=0.0, texture_hint=None,
                  emission=None):
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = (*color, 1.0)
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    links = mat.node_tree.links
    shader = nodes.get("Principled BSDF")
    shader.inputs["Base Color"].default_value = (*color, 1.0)
    shader.inputs["Roughness"].default_value = roughness
    shader.inputs["Metallic"].default_value = metallic
    if emission:
        shader.inputs["Emission Color"].default_value = (*emission, 1.0)
        shader.inputs["Emission Strength"].default_value = 1.4
    if texture_hint:
        tex_path = os.path.join(ROOT, "Assets", "SpaceAndCrafts", "Art", "Enemies",
                                "CraftPack", "Textures", texture_hint)
        if os.path.isfile(tex_path):
            image = bpy.data.images.load(tex_path, check_existing=True)
            image.pack()
            tex = nodes.new("ShaderNodeTexImage")
            tex.image = image
            multiply = nodes.new("ShaderNodeMixRGB")
            multiply.blend_type = 'MULTIPLY'
            multiply.inputs[0].default_value = 0.56
            multiply.inputs[1].default_value = (*color, 1.0)
            links.new(tex.outputs["Color"], multiply.inputs[2])
            links.new(multiply.outputs["Color"], shader.inputs["Base Color"])
    return mat


M = {
    "KingFelt": make_material("Mat_Royal_FeltDeepTeal", (0.045, 0.16, 0.20), 0.88),
    "KingCape": make_material("Mat_Royal_CapeCoralFelt", (0.66, 0.105, 0.18), 0.88, texture_hint="Craft_Felt_Albedo.png"),
    "KingFace": make_material("Mat_Royal_PaperWarmIvory", (0.94, 0.78, 0.56), 0.74, texture_hint="Craft_Cardboard_Albedo.png"),
    "Crown": make_material("Mat_Royal_CrownFoilCard", (0.98, 0.61, 0.105), 0.34, 0.12, texture_hint="Craft_PaintedTin_Albedo.png"),
    "Trim": make_material("Mat_Royal_StitchedHoneyGold", (0.98, 0.73, 0.24), 0.54, texture_hint="Craft_WashiTape_Albedo.png"),
    "Gem": make_material("Mat_Royal_GemLagoonGlass", (0.035, 0.69, 0.77), 0.22, 0.18, emission=(0.02, 0.25, 0.29)),
    "Eye": make_material("Mat_Royal_EyeInk", (0.045, 0.024, 0.036), 0.28),
    "Glint": make_material("Mat_Royal_EyeGlint", (1.0, 0.95, 0.79), 0.2),
    "Sole": make_material("Mat_Royal_ShoeSlate", (0.13, 0.20, 0.28), 0.62, texture_hint="Craft_Cardboard_Albedo.png"),
    "ShipCard": make_material("Mat_Scoutship_CardboardIvory", (0.88, 0.70, 0.47), 0.78, texture_hint="Craft_Cardboard_Albedo.png"),
    "ShipTeal": make_material("Mat_Scoutship_PaintedTinTeal", (0.055, 0.42, 0.50), 0.43, 0.12, texture_hint="Craft_PaintedTin_Albedo.png"),
    "ShipCoral": make_material("Mat_Scoutship_CoralWashi", (0.79, 0.13, 0.20), 0.58, texture_hint="Craft_WashiTape_Albedo.png"),
    "ShipGold": make_material("Mat_Scoutship_BrassPaper", (0.92, 0.59, 0.16), 0.4, 0.24),
    "Glass": make_material("Mat_Scoutship_CockpitInkBlue", (0.035, 0.12, 0.25), 0.16, 0.22, emission=(0.015, 0.08, 0.14)),
    "Glow": make_material("Mat_Scoutship_EngineGlow", (0.28, 0.94, 0.99), 0.23, 0.05, emission=(0.12, 0.84, 1.0)),
    "Dark": make_material("Mat_Scoutship_EngineGraphite", (0.12, 0.16, 0.23), 0.38, 0.3),
    "CastleStone": make_material("Mat_Gatehouse_CardstockWarmLimestone", (0.82, 0.66, 0.47), 0.8, texture_hint="Craft_Cardboard_Albedo.png"),
    "CastleRoof": make_material("Mat_Gatehouse_FeltLagoonRoof", (0.035, 0.35, 0.43), 0.84, texture_hint="Craft_Felt_Albedo.png"),
    "CastleDoor": make_material("Mat_Gatehouse_DoorPaintedPlum", (0.13, 0.075, 0.18), 0.76, texture_hint="Craft_PaintedTin_Albedo.png"),
    "RainbowRed": make_material("Mat_Gatehouse_RainbowRed", (0.89, 0.12, 0.20), 0.58, texture_hint="Craft_WashiTape_Albedo.png"),
    "RainbowOrange": make_material("Mat_Gatehouse_RainbowOrange", (0.98, 0.39, 0.12), 0.58),
    "RainbowYellow": make_material("Mat_Gatehouse_RainbowYellow", (0.99, 0.73, 0.16), 0.58),
    "RainbowGreen": make_material("Mat_Gatehouse_RainbowGreen", (0.18, 0.62, 0.32), 0.58),
    "RainbowBlue": make_material("Mat_Gatehouse_RainbowBlue", (0.08, 0.46, 0.72), 0.58),
    "RainbowIndigo": make_material("Mat_Gatehouse_RainbowIndigo", (0.20, 0.27, 0.63), 0.58),
    "RainbowViolet": make_material("Mat_Gatehouse_RainbowViolet", (0.48, 0.22, 0.65), 0.58),
    "PreviewGround": make_material("PreviewGround", (0.10, 0.15, 0.21), 0.93),
    "PreviewPanel": make_material("Mat_Preview_CaptionPanel", (0.055, 0.13, 0.21), 0.78),
    "PreviewLabel": make_material("Mat_Preview_StudyLabels", (0.96, 0.88, 0.67), 0.4, emission=(0.96, 0.88, 0.67)),
}


def assign_collection(obj, collection, root):
    for old in list(obj.users_collection):
        old.objects.unlink(obj)
    collection.objects.link(obj)
    if root:
        matrix = obj.matrix_world.copy()
        obj.parent = root
        obj.matrix_world = matrix
    return obj


def mesh_material(obj, mat):
    if mat:
        obj.data.materials.append(mat)
    return obj


def rounded_box(name, loc, dims, mat, collection, root, bevel=0.04):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=loc)
    obj = bpy.context.object
    obj.name = name
    obj.dimensions = dims
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    bevel_mod = obj.modifiers.new("Soft hand-cut corners", 'BEVEL')
    bevel_mod.width = bevel
    bevel_mod.segments = 3
    bevel_mod.limit_method = 'ANGLE'
    norm = obj.modifiers.new("Weighted paper normals", 'WEIGHTED_NORMAL')
    norm.keep_sharp = True
    mesh_material(obj, mat)
    return assign_collection(obj, collection, root)


def sphere(name, loc, scale, mat, collection, root, segments=24, rings=16):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=segments, ring_count=rings, radius=1.0, location=loc)
    obj = bpy.context.object
    obj.name = name
    obj.scale = scale
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    for poly in obj.data.polygons:
        poly.use_smooth = True
    mesh_material(obj, mat)
    return assign_collection(obj, collection, root)


def cylinder(name, loc, radius, depth, mat, collection, root, vertices=24, rotation=None, bevel=0.015):
    bpy.ops.mesh.primitive_cylinder_add(vertices=vertices, radius=radius, depth=depth,
                                       location=loc, rotation=rotation or (0.0, 0.0, 0.0))
    obj = bpy.context.object
    obj.name = name
    if bevel:
        mod = obj.modifiers.new("Rounded cut edge", 'BEVEL')
        mod.width = bevel
        mod.segments = 2
        obj.modifiers.new("Weighted normals", 'WEIGHTED_NORMAL')
    mesh_material(obj, mat)
    return assign_collection(obj, collection, root)


def torus(name, loc, major, minor, mat, collection, root, scale=(1.0, 1.0, 1.0)):
    bpy.ops.mesh.primitive_torus_add(major_radius=major, minor_radius=minor,
                                     major_segments=32, minor_segments=8, location=loc)
    obj = bpy.context.object
    obj.name = name
    obj.scale = scale
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    for poly in obj.data.polygons:
        poly.use_smooth = True
    mesh_material(obj, mat)
    return assign_collection(obj, collection, root)


def prism_xy(name, points, z_center, thickness, mat, collection, root, bevel=0.012):
    n = len(points)
    z0, z1 = z_center - thickness * 0.5, z_center + thickness * 0.5
    verts = [(x, y, z0) for x, y in points] + [(x, y, z1) for x, y in points]
    faces = [tuple(range(n - 1, -1, -1)), tuple(range(n, 2 * n))]
    for i in range(n):
        j = (i + 1) % n
        faces.append((i, j, j + n, i + n))
    mesh = bpy.data.meshes.new(name + "Mesh")
    mesh.from_pydata(verts, [], faces)
    mesh.materials.append(mat)
    obj = bpy.data.objects.new(name, mesh)
    collection.objects.link(obj)
    if root:
        obj.parent = root
    if bevel:
        mod = obj.modifiers.new("Soft cardstock edge", 'BEVEL')
        mod.width = bevel
        mod.segments = 2
        obj.modifiers.new("Card normals", 'WEIGHTED_NORMAL')
    return obj


def prism_xz(name, points, y_center, thickness, mat, collection, root, bevel=0.014):
    n = len(points)
    y0, y1 = y_center - thickness * 0.5, y_center + thickness * 0.5
    verts = [(x, y0, z) for x, z in points] + [(x, y1, z) for x, z in points]
    faces = [tuple(range(n)), tuple(range(2 * n - 1, n - 1, -1))]
    for i in range(n):
        j = (i + 1) % n
        faces.append((i, j, j + n, i + n))
    mesh = bpy.data.meshes.new(name + "Mesh")
    mesh.from_pydata(verts, [], faces)
    mesh.materials.append(mat)
    obj = bpy.data.objects.new(name, mesh)
    collection.objects.link(obj)
    if root:
        obj.parent = root
    if bevel:
        mod = obj.modifiers.new("Soft cardstock edge", 'BEVEL')
        mod.width = bevel
        mod.segments = 2
        obj.modifiers.new("Card normals", 'WEIGHTED_NORMAL')
    return obj


def line(name, points, radius, mat, collection, root, cyclic=False):
    data = bpy.data.curves.new(name + "Curve", 'CURVE')
    data.dimensions = '3D'
    data.resolution_u = 12
    data.bevel_depth = radius
    data.bevel_resolution = 3
    spline = data.splines.new('POLY')
    spline.points.add(len(points) - 1)
    for i, p in enumerate(points):
        spline.points[i].co = (*p, 1.0)
    spline.use_cyclic_u = cyclic
    obj = bpy.data.objects.new(name, data)
    collection.objects.link(obj)
    if root:
        obj.parent = root
    obj.data.materials.append(mat)
    return obj


def lathed_hull(name, center_y, profile, mat, collection, root, segments=24):
    """Build a smooth tapered fuselage from ordered (z, x-radius, y-radius) rings."""
    verts = []
    faces = []
    for z, rx, ry in profile:
        for i in range(segments):
            angle = math.tau * i / segments
            verts.append((rx * math.cos(angle), center_y + ry * math.sin(angle), z))
    for ring in range(len(profile) - 1):
        start_a, start_b = ring * segments, (ring + 1) * segments
        for i in range(segments):
            j = (i + 1) % segments
            faces.append((start_a + i, start_a + j, start_b + j, start_b + i))
    faces.append(tuple(range(segments - 1, -1, -1)))
    end = (len(profile) - 1) * segments
    faces.append(tuple(end + i for i in range(segments)))
    mesh = bpy.data.meshes.new(name + "Mesh")
    mesh.from_pydata(verts, [], faces)
    mesh.materials.append(mat)
    obj = bpy.data.objects.new(name, mesh)
    collection.objects.link(obj)
    if root:
        obj.parent = root
    for poly in mesh.polygons:
        poly.use_smooth = True
    return obj


def root_empty(name, collection):
    obj = bpy.data.objects.new(name, None)
    obj.empty_display_type = 'PLAIN_AXES'
    collection.objects.link(obj)
    return obj


# --- Rainbow King: a neutral, friendly craft-puppet silhouette study. ---
king_root = root_empty("RainbowKing_RescueCharacter_StudyRoot", king_collection)
# Layered cape behind a simple flared tunic.
prism_xy("King_CoralFeltCape", [(-0.35, 1.45), (0.35, 1.45), (0.64, 0.23),
                                (0.48, 0.30), (0.30, 0.22), (0.08, 0.30),
                                (-0.12, 0.22), (-0.34, 0.30), (-0.57, 0.22),
                                (-0.65, 0.31)], -0.34, 0.055, M["KingCape"], king_collection, king_root)
rounded_box("King_RoundedFeltTunic", (0.0, 0.91, 0.0), (0.92, 1.02, 0.62),
            M["KingFelt"], king_collection, king_root, bevel=0.18)
rounded_box("King_GoldHemBand", (0.0, 0.45, 0.0), (0.88, 0.11, 0.64),
            M["Trim"], king_collection, king_root, bevel=0.05)
rounded_box("King_IvoryCollar", (0.0, 1.42, 0.0), (0.48, 0.18, 0.53),
            M["KingFace"], king_collection, king_root, bevel=0.075)
for side in (-1, 1):
    # Sleeves angle gently downward; the simple hands leave pose design open.
    sleeve = sphere("King_TealFeltSleeve_L" if side < 0 else "King_TealFeltSleeve_R",
                    (side * 0.53, 1.16, 0.0), (0.20, 0.42, 0.22), M["KingFelt"], king_collection, king_root)
    sleeve.rotation_euler[2] = math.radians(side * -24)
    sphere("King_IvoryPaperHand_L" if side < 0 else "King_IvoryPaperHand_R",
           (side * 0.68, 0.84, 0.02), (0.17, 0.17, 0.16), M["KingFace"], king_collection, king_root)
    rounded_box("King_SlateBoot_L" if side < 0 else "King_SlateBoot_R",
                (side * 0.24, 0.14, 0.04), (0.34, 0.24, 0.47), M["Sole"],
                king_collection, king_root, bevel=0.08)
    rounded_box("King_BootGoldTab_L" if side < 0 else "King_BootGoldTab_R",
                (side * 0.24, 0.20, 0.286), (0.12, 0.09, 0.022), M["Trim"],
                king_collection, king_root, bevel=0.025)

sphere("King_WarmPaperHead", (0.0, 1.76, 0.02), (0.53, 0.51, 0.43), M["KingFace"], king_collection, king_root, 32, 20)
# Oversized readable ink eyes with a single paper-white glint each.
for side in (-1, 1):
    sphere("King_InkEye_L" if side < 0 else "King_InkEye_R",
           (side * 0.17, 1.78, 0.422), (0.071, 0.093, 0.039), M["Eye"], king_collection, king_root)
    sphere("King_EyeGlint_L" if side < 0 else "King_EyeGlint_R",
           (side * 0.17 - 0.018, 1.812, 0.455), (0.018, 0.022, 0.012), M["Glint"], king_collection, king_root, 16, 12)
line("King_SoftInkSmile", [(-0.095, 1.60, 0.425), (-0.05, 1.575, 0.447),
                            (0.0, 1.568, 0.452), (0.05, 1.575, 0.447),
                            (0.095, 1.60, 0.425)], 0.014, M["Eye"], king_collection, king_root)

# Crown: an irregular hand-cut silhouette, rounded band and a single lagoon gem.
rounded_box("King_CrownFoilBand", (0.0, 2.13, 0.01), (0.80, 0.17, 0.50),
            M["Crown"], king_collection, king_root, bevel=0.045)
prism_xy("King_CrownFiveFoldSilhouette", [(-0.42, 2.18), (-0.45, 2.51), (-0.24, 2.33),
                                           (-0.08, 2.56), (0.02, 2.34), (0.24, 2.50),
                                           (0.40, 2.19)], 0.018, 0.12, M["Crown"], king_collection, king_root, bevel=0.025)
prism_xy("King_CrownGemSetting", [(-0.11, 2.23), (0.0, 2.34), (0.11, 2.23), (0.0, 2.12)],
         0.096, 0.045, M["Trim"], king_collection, king_root, bevel=0.01)
sphere("King_LagoonCrownGem", (0.0, 2.23, 0.132), (0.067, 0.079, 0.032), M["Gem"], king_collection, king_root)
# Two stitched cape borders and three paper buttons make the silhouette legible at game distance.
line("King_CapeStitchLeft", [(-0.47, 1.30, -0.296), (-0.50, 0.92, -0.296), (-0.54, 0.53, -0.296)],
     0.011, M["Trim"], king_collection, king_root)
line("King_CapeStitchRight", [(0.47, 1.30, -0.296), (0.50, 0.92, -0.296), (0.54, 0.53, -0.296)],
     0.011, M["Trim"], king_collection, king_root)
for y in (1.19, 0.94, 0.70):
    sphere("King_PaperButton_" + str(y), (0.0, y, 0.324), (0.055, 0.055, 0.025), M["Trim"], king_collection, king_root)


# --- Scoutship: a small, non-branded cardboard and painted-tin spacecraft. ---
ship_root = root_empty("RainbowScoutship_SmallCraftStudyRoot", ship_collection)
lathed_hull("Ship_TaperedCardHull", 0.72,
            [(-1.70, 0.27, 0.26), (-1.46, 0.48, 0.37), (-0.95, 0.60, 0.43),
             (0.42, 0.61, 0.43), (1.04, 0.49, 0.34), (1.53, 0.30, 0.22),
             (1.86, 0.035, 0.035)], M["ShipCard"], ship_collection, ship_root, 32)
# Broad upright folded paper wings make a bold silhouette from the rescue approach.
# Their XY faces are deliberate: horizontal XZ wings become invisible from a front review view.
prism_xy("Ship_LeftTealFoldedWing", [(-0.46, 0.88), (-1.52, 1.07), (-1.91, 0.90),
                                     (-1.66, 0.57), (-0.48, 0.45)], -0.12, 0.16,
         M["ShipTeal"], ship_collection, ship_root, 0.042)
prism_xy("Ship_RightTealFoldedWing", [(0.46, 0.88), (1.52, 1.07), (1.91, 0.90),
                                      (1.66, 0.57), (0.48, 0.45)], -0.12, 0.16,
         M["ShipTeal"], ship_collection, ship_root, 0.042)
prism_xy("Ship_LeftCoralWingTip", [(-1.52, 1.07), (-1.91, 0.90), (-1.66, 0.57)], -0.015, 0.035,
         M["ShipCoral"], ship_collection, ship_root, 0.01)
prism_xy("Ship_RightCoralWingTip", [(1.52, 1.07), (1.91, 0.90), (1.66, 0.57)], -0.015, 0.035,
         M["ShipCoral"], ship_collection, ship_root, 0.01)
prism_xy("Ship_LeftCoralTailFold", [(-0.36, 0.72), (-0.78, 1.28), (-0.46, 1.08),
                                     (-0.20, 0.88)], -1.0, 0.12, M["ShipCoral"], ship_collection, ship_root, 0.03)
prism_xy("Ship_RightCoralTailFold", [(0.36, 0.72), (0.78, 1.28), (0.46, 1.08),
                                      (0.20, 0.88)], -1.0, 0.12, M["ShipCoral"], ship_collection, ship_root, 0.03)
# Raised dorsal tail fin gives the small craft a legible side silhouette.
prism_xy("Ship_CoralDorsalFold", [(-0.29, 0.92), (0.29, 0.92), (0.20, 1.63),
                                  (0.0, 1.87), (-0.20, 1.59)], -0.96, 0.12,
         M["ShipCoral"], ship_collection, ship_root, 0.03)
# A small gold folded nose tip and hand-painted hull stripe.
sphere("Ship_GoldNoseButton", (0.0, 0.72, 1.82), (0.075, 0.075, 0.07), M["ShipGold"], ship_collection, ship_root, 20, 12)
line("Ship_HullWashiStripe", [(-0.22, 0.97, 1.03), (-0.14, 1.06, 1.31),
                              (0.0, 1.10, 1.47), (0.14, 1.06, 1.31), (0.22, 0.97, 1.03)],
     0.031, M["ShipCoral"], ship_collection, ship_root)
# Cockpit made from layered dark painted tin with a brass-paper frame.
torus("Ship_CockpitPaperRim", (0.0, 1.04, 1.02), 0.31, 0.052, M["ShipGold"], ship_collection, ship_root, (0.88, 1.0, 1.0))
sphere("Ship_DarkBlueCockpit", (0.0, 1.04, 1.035), (0.24, 0.20, 0.075), M["Glass"], ship_collection, ship_root)
sphere("Ship_CockpitHighlight", (-0.08, 1.11, 1.105), (0.035, 0.040, 0.015), M["Glint"], ship_collection, ship_root, 16, 12)
# Rivet-like craft buttons and four point compass mark.
prism_xy("Ship_FourPointPaperCompass", [(0.0, 1.05), (0.075, 0.96), (0.0, 0.87), (-0.075, 0.96)],
         1.16, 0.027, M["Trim"], ship_collection, ship_root, 0.005)
for side in (-1, 1):
    for position in (0.75, 1.08, 1.42):
        sphere("Ship_WingStitch_%s_%s" % (side, position), (side * position, 0.82, -0.025),
               (0.025, 0.013, 0.025), M["Trim"], ship_collection, ship_root, 12, 8)
    line("Ship_WingFoldLine_L" if side < 0 else "Ship_WingFoldLine_R",
         [(side * 0.53, 0.76, -0.025), (side * 1.05, 0.88, -0.025), (side * 1.55, 0.95, -0.025)],
         0.018, M["ShipGold"], ship_collection, ship_root)
    # A small side porthole with a distinct dark inset.
    torus("Ship_SidePortholeRim_L" if side < 0 else "Ship_SidePortholeRim_R",
          (side * 0.61, 0.83, 1.02), 0.095, 0.025, M["ShipGold"], ship_collection, ship_root)
    sphere("Ship_SidePortholeGlass_L" if side < 0 else "Ship_SidePortholeGlass_R",
           (side * 0.62, 0.83, 1.04), (0.071, 0.071, 0.024), M["Glass"], ship_collection, ship_root)
    # Forward-facing auxiliary nozzle badges make the twin boost pods readable in the study render.
    cylinder("Ship_WingBoostPod_L" if side < 0 else "Ship_WingBoostPod_R",
             (side * 1.30, 0.59, 0.12), 0.19, 0.46, M["Dark"], ship_collection, ship_root,
             vertices=20, bevel=0.025)
    torus("Ship_WingBoostRim_L" if side < 0 else "Ship_WingBoostRim_R",
          (side * 1.30, 0.59, 0.37), 0.14, 0.028, M["ShipGold"], ship_collection, ship_root)
    sphere("Ship_WingBoostGlow_L" if side < 0 else "Ship_WingBoostGlow_R",
           (side * 1.30, 0.59, 0.39), (0.105, 0.105, 0.028), M["Glow"], ship_collection, ship_root)

# Twin aft engines have layered cardboard rings and a clear cyan nozzle.
for side in (-1, 1):
    x = side * 0.43
    cylinder("Ship_EngineGraphite_%d" % side, (x, 0.52, -1.33), 0.27, 0.68,
             M["Dark"], ship_collection, ship_root, rotation=(0.0, 0.0, 0.0), bevel=0.035)
    torus("Ship_EngineFoilRim_%d" % side, (x, 0.52, -1.69), 0.205, 0.043,
          M["ShipGold"], ship_collection, ship_root)
    cylinder("Ship_CyanEngineNozzle_%d" % side, (x, 0.52, -1.69), 0.157, 0.08,
             M["Glow"], ship_collection, ship_root, vertices=20, bevel=0.014)
    # Landing runners lift the keel slightly above the ground.
    line("Ship_LandingRunner_%d" % side, [(x, 0.17, -0.9), (x, 0.14, -0.35),
                                          (x, 0.15, 0.15), (x, 0.21, 0.55)],
         0.036, M["ShipGold"], ship_collection, ship_root)


# --- Rainbow Castle gatehouse: a compact landmark study with a true open portal. ---
castle_root = root_empty("RainbowGatehouse_LandmarkStudyRoot", castle_collection)
rounded_box("Gatehouse_HandCutFooting", (0.0, 0.11, 0.34), (4.12, 0.22, 2.15),
            M["CastleStone"], castle_collection, castle_root, bevel=0.09)
# A clear central opening is framed by paired towers and a high cardstock lintel.
rounded_box("Gatehouse_CentralLintel", (0.0, 2.39, 0.0), (1.82, 0.48, 0.78),
            M["CastleStone"], castle_collection, castle_root, bevel=0.13)
for side in (-1, 1):
    x = side * 0.73
    rounded_box("Gatehouse_PortalPier_L" if side < 0 else "Gatehouse_PortalPier_R",
                (x, 1.26, 0.0), (0.39, 2.28, 0.74), M["CastleStone"],
                castle_collection, castle_root, bevel=0.08)
    x = side * 1.43
    rounded_box("Gatehouse_SideTower_L" if side < 0 else "Gatehouse_SideTower_R",
                (x, 1.39, -0.04), (0.78, 2.66, 0.82), M["CastleStone"],
                castle_collection, castle_root, bevel=0.105)
    # Folded six-sided turret roofs read as paper caps, with soft brass finials.
    bpy.ops.mesh.primitive_cone_add(vertices=6, radius1=0.53, radius2=0.055, depth=0.78,
                                   location=(x, 3.09, -0.04), rotation=(-math.pi / 2.0, 0.0, 0.0))
    roof = bpy.context.object
    roof.name = "Gatehouse_FoldedRoof_L" if side < 0 else "Gatehouse_FoldedRoof_R"
    roof.modifiers.new("Soft folded edge", 'BEVEL').width = 0.035
    roof.modifiers.new("Roof normals", 'WEIGHTED_NORMAL')
    mesh_material(roof, M["CastleRoof"])
    assign_collection(roof, castle_collection, castle_root)
    sphere("Gatehouse_RoofFinial_L" if side < 0 else "Gatehouse_RoofFinial_R",
           (x, 3.49, -0.04), (0.105, 0.105, 0.105), M["Trim"], castle_collection, castle_root)
    # Three cardstock crenels on each tower establish a castle silhouette without tiny noise.
    for crenel in (-1, 0, 1):
        rounded_box("Gatehouse_Crenel_%d_%d" % (side, crenel),
                    (x + crenel * 0.22, 2.78, 0.0), (0.14, 0.22, 0.82),
                    M["CastleStone"], castle_collection, castle_root, bevel=0.03)
    # Deep teal arrow-shaped windows face the route; gold tabs stay large enough to read.
    rounded_box("Gatehouse_Window_L" if side < 0 else "Gatehouse_Window_R",
                (x, 1.60, 0.437), (0.20, 0.47, 0.035), M["CastleDoor"],
                castle_collection, castle_root, bevel=0.075)
    sphere("Gatehouse_WindowPin_L" if side < 0 else "Gatehouse_WindowPin_R",
           (x, 1.67, 0.462), (0.047, 0.047, 0.018), M["Trim"], castle_collection, castle_root, 16, 10)
    # Two banners use visible swallow-tail notches to retain the handmade-cut edge.
    bx = side * 1.05
    prism_xy("Gatehouse_CoralBanner_L" if side < 0 else "Gatehouse_CoralBanner_R",
             [(bx - 0.16, 2.48), (bx + 0.16, 2.48), (bx + 0.16, 1.88),
              (bx, 2.04), (bx - 0.16, 1.88)], 0.435, 0.045, M["KingCape"],
             castle_collection, castle_root, bevel=0.018)
    line("Gatehouse_BannerStitch_L" if side < 0 else "Gatehouse_BannerStitch_R",
         [(bx, 2.38, 0.464), (bx, 2.23, 0.464)], 0.016, M["Trim"], castle_collection, castle_root)

# The dark arch is an open passage silhouette; nested colored paper ribs identify the Rainbow Kingdom.
door_points = [(-0.59, 0.20), (0.59, 0.20), (0.59, 1.56)]
# The right spring endpoint is already the preceding point; start at 1 so the
# cap polygon has no zero-length edge for Blender/Unity FBX triangulation.
for i in range(1, 25):
    angle = math.pi * i / 24.0
    door_points.append((0.59 * math.cos(angle), 1.56 + 0.59 * math.sin(angle)))
prism_xy("Gatehouse_DarkPassageInset", door_points, 0.405, 0.035,
         M["CastleDoor"], castle_collection, castle_root, bevel=0.007)
rainbow_mats = [M[k] for k in ("RainbowRed", "RainbowOrange", "RainbowYellow", "RainbowGreen",
                                "RainbowBlue", "RainbowIndigo", "RainbowViolet")]
for index, mat in enumerate(rainbow_mats):
    radius = 0.35 + index * 0.047
    spring_y = 1.44
    arc = [(-radius, 0.24, 0.455), (-radius, spring_y, 0.455)]
    for i in range(25):
        angle = math.pi - math.pi * i / 24.0
        arc.append((radius * math.cos(angle), spring_y + radius * math.sin(angle), 0.455))
    arc.append((radius, 0.24, 0.455))
    line("Gatehouse_RainbowPaperRib_%02d" % index, arc, 0.027, mat, castle_collection, castle_root)
# A four-point cardstock rosette sits over the lintel; no text or royal insignia is asserted.
prism_xy("Gatehouse_LintelFourPointRosette", [(0.0, 2.66), (0.13, 2.50), (0.0, 2.34),
                                               (-0.13, 2.50)], 0.415, 0.04,
         M["Gem"], castle_collection, castle_root, bevel=0.012)
sphere("Gatehouse_RosetteBrassCenter", (0.0, 2.50, 0.447), (0.05, 0.05, 0.022),
       M["Trim"], castle_collection, castle_root, 16, 10)
# Broad colored paper roof tabs and low seam marks keep the asset readable from a route camera.
for side in (-1, 1):
    for i, mat in enumerate(rainbow_mats[:4]):
        rounded_box("Gatehouse_RoofTab_%d_%d" % (side, i),
                    (side * (1.43 + (i - 1.5) * 0.09), 2.55, 0.455), (0.075, 0.055, 0.028),
                    mat, castle_collection, castle_root, bevel=0.018)


def export_collection(collection, root, filename, preview_x, preview_rotation_y=0.0):
    root.location = (0.0, 0.0, 0.0)
    bpy.ops.object.select_all(action='DESELECT')
    meshes = [obj for obj in collection.objects if obj.type == 'MESH']
    for obj in meshes:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    path = os.path.join(OUT, filename)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'MESH'},
                             apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
                             bake_space_transform=False, axis_forward='-Z', axis_up='Y',
                             path_mode='AUTO', embed_textures=False,
                             use_mesh_modifiers=True, add_leaf_bones=False,
                             mesh_smooth_type='FACE')
    root.location = (preview_x, 0.0, 0.0)
    root.rotation_euler = (0.0, math.radians(preview_rotation_y), 0.0)
    for obj in collection.objects:
        obj.select_set(False)


export_collection(king_collection, king_root, "RainbowKing_RescueCharacter_Study.fbx", -3.05)
export_collection(ship_collection, ship_root, "RainbowScoutship_SmallCraft_Study.fbx", 4.3, 18.0)
export_collection(castle_collection, castle_root, "RainbowGatehouse_CastleLandmark_Study.fbx", 0.0)


# Preview-only studio stage: excluded from both FBX exports.
bpy.ops.mesh.primitive_plane_add(size=30.0, location=(0.0, -0.025, 0.0))
ground = bpy.context.object
ground.name = "PREVIEW_ONLY_MatteCyclorama"
ground.rotation_euler[0] = math.radians(-90.0)
mesh_material(ground, M["PreviewGround"])

for x, label, width in [(-3.05, "KING  /  STUDY", 1.55),
                        (0.0, "GATEHOUSE  /  STUDY", 2.50),
                        (4.3, "SCOUTSHIP  /  STUDY", 2.05)]:
    rounded_box("PREVIEW_ONLY_CaptionPanel_" + label.replace(" ", "_"),
                (x, -0.58, 2.02), (width, 0.36, 0.07), M["PreviewPanel"], scene.collection, None, bevel=0.055)
    bpy.ops.object.text_add(location=(x, -0.635, 2.065))
    txt = bpy.context.object
    txt.name = "PREVIEW_ONLY_" + label.replace(" ", "_")
    txt.data.body = label
    txt.data.align_x = 'CENTER'
    txt.data.size = 0.15
    txt.data.extrude = 0.001
    txt.data.materials.append(M["PreviewLabel"])

rounded_box("PREVIEW_ONLY_StudyStatusPanel", (1.25, 4.10, 2.02), (4.30, 0.34, 0.07),
            M["PreviewPanel"], scene.collection, None, bevel=0.05)
bpy.ops.object.text_add(location=(1.25, 4.05, 2.065))
status_text = bpy.context.object
status_text.name = "PREVIEW_ONLY_UNAPPROVED_STUDY_LABEL"
status_text.data.body = "UNAPPROVED  /  CRAFT-MATERIAL STUDIES"
status_text.data.align_x = 'CENTER'
status_text.data.size = 0.16
status_text.data.materials.append(M["PreviewLabel"])

def area_light(name, loc, power, size, color):
    data = bpy.data.lights.new(name, 'AREA')
    data.energy = power
    data.shape = 'DISK'
    data.size = size
    data.color = color
    obj = bpy.data.objects.new(name, data)
    scene.collection.objects.link(obj)
    obj.location = loc
    obj.rotation_euler = (Vector((0.0, 1.0, 0.0)) - obj.location).to_track_quat('-Z', 'Y').to_euler()
    return obj


area_light("PREVIEW_KeySoftbox", (1.0, 6.0, 7.5), 1450, 6.0, (1.0, 0.84, 0.68))
area_light("PREVIEW_FillSoftbox", (-6.0, 3.0, 3.0), 1000, 5.0, (0.55, 0.78, 1.0))
area_light("PREVIEW_RimSoftbox", (4.5, 4.0, -5.5), 1800, 4.0, (1.0, 0.42, 0.32))

camera_data = bpy.data.cameras.new("PREVIEW_AssetCamera")
camera = bpy.data.objects.new("PREVIEW_AssetCamera", camera_data)
scene.collection.objects.link(camera)
camera.location = (1.25, 1.30, 15.5)
# The authored assets use +Y as game-world up. Keeping the review camera square
# to +Z avoids a Blender Z-up look-at roll and shows the intended model orientation.
camera.rotation_euler = (0.0, 0.0, 0.0)
camera_data.type = 'ORTHO'
camera_data.ortho_scale = 14.5
scene.camera = camera

world = bpy.data.worlds.new("RoyalRescueStudyWorld") if bpy.data.worlds.get("RoyalRescueStudyWorld") is None else bpy.data.worlds["RoyalRescueStudyWorld"]
scene.world = world
world.use_nodes = True
world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.025, 0.038, 0.062, 1.0)
world.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.45
scene.render.engine = 'BLENDER_EEVEE'
scene.eevee.taa_render_samples = 96
scene.render.resolution_x = 1600
scene.render.resolution_y = 1000
scene.render.resolution_percentage = 100
scene.render.image_settings.file_format = 'PNG'
scene.render.image_settings.color_mode = 'RGBA'
scene.render.image_settings.color_depth = '8'
scene.render.filepath = os.path.join(OUT, "RainbowKing_RainbowScoutship_BlenderPreview.png")
scene.view_settings.view_transform = 'AgX'
scene.render.film_transparent = False
scene.camera.data.lens = 50

# Keep preview staging grouped and clearly separated from export meshes.
preview_collection = bpy.data.collections.new("PREVIEW_ONLY_StudioStage")
scene.collection.children.link(preview_collection)
for obj in list(scene.objects):
    if obj.name.startswith("PREVIEW_ONLY") or obj.type in {'LIGHT', 'CAMERA'}:
        for col in list(obj.users_collection):
            col.objects.unlink(obj)
        preview_collection.objects.link(obj)

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(SOURCE, "RainbowKingdomRoyalRescueStudy.blend"))
scene.render.filepath = os.path.join(OUT, "RainbowKing_RainbowScoutship_BlenderPreview.png")
bpy.ops.render.render(write_still=True)


def stable_guid(asset_path):
    rel = os.path.relpath(asset_path, ROOT).replace(os.sep, "/").lower()
    return uuid.uuid5(uuid.NAMESPACE_URL, "space-and-crafts/" + rel).hex


def write_import_metadata(asset_path, kind):
    guid = stable_guid(asset_path)
    meta_path = asset_path + ".meta"
    if kind == "model":
        template = os.path.join(ROOT, "Assets", "SpaceAndCrafts", "Art", "Enemies",
                                "CraftPack", "CraftRattleBoss.fbx.meta")
        with open(template, "r", encoding="utf-8") as handle:
            meta = handle.read()
        meta = re.sub(r"(?m)^guid: .*?$", "guid: " + guid, meta, count=1)
        # These are static studies; do not create humanoid avatars or collision meshes at import.
        meta = re.sub(r"(?m)^  animationType: \d+", "  animationType: 0", meta)
        meta = re.sub(r"(?m)^    addColliders: \d+", "    addColliders: 0", meta)
        meta = re.sub(r"(?m)^  isReadable: \d+", "  isReadable: 0", meta)
    elif kind == "texture":
        template = os.path.join(ROOT, "Assets", "SpaceAndCrafts", "Art", "Enemies", "CraftPack",
                                "Textures", "Craft_Cardboard_Albedo.png.meta")
        with open(template, "r", encoding="utf-8") as handle:
            meta = handle.read()
        meta = re.sub(r"(?m)^guid: .*?$", "guid: " + guid, meta, count=1)
        meta = re.sub(r"(?m)^  maxTextureSize: \d+", "  maxTextureSize: 2048", meta)
        meta = re.sub(r"(?m)^  isReadable: \d+", "  isReadable: 0", meta)
    else:
        meta = ("fileFormatVersion: 2\n"
                "guid: %s\n"
                "TextScriptImporter:\n"
                "  externalObjects: {}\n"
                "  userData: \n"
                "  assetBundleName: \n"
                "  assetBundleVariant: \n") % guid
    with open(meta_path, "w", encoding="utf-8", newline="\n") as handle:
        handle.write(meta)


# Check in deterministic Unity GUIDs so regenerating geometry will not break future references.
folder_guid = stable_guid(OUT)
with open(OUT + ".meta", "w", encoding="utf-8", newline="\n") as handle:
    handle.write("fileFormatVersion: 2\nguid: %s\nfolderAsset: yes\nDefaultImporter:\n"
                 "  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n" % folder_guid)
for filename in ("RainbowKing_RescueCharacter_Study.fbx",
                 "RainbowScoutship_SmallCraft_Study.fbx",
                 "RainbowGatehouse_CastleLandmark_Study.fbx"):
    write_import_metadata(os.path.join(OUT, filename), "model")
write_import_metadata(os.path.join(OUT, "RainbowKing_RainbowScoutship_BlenderPreview.png"), "texture")
write_import_metadata(os.path.join(OUT, "README.md"), "text")

print("EXPORT_KING=" + os.path.join(OUT, "RainbowKing_RescueCharacter_Study.fbx"))
print("EXPORT_SHIP=" + os.path.join(OUT, "RainbowScoutship_SmallCraft_Study.fbx"))
print("PREVIEW=" + scene.render.filepath)
print("BLEND_SOURCE=" + os.path.join(SOURCE, "RainbowKingdomRoyalRescueStudy.blend"))
