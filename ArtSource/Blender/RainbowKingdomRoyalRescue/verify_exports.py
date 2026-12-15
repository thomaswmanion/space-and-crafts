"""Headless Blender round-trip checks for the static Unity FBX studies."""

import bpy
import os
from mathutils import Vector

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
OUT = os.path.join(ROOT, "Assets", "SpaceAndCrafts", "Art", "Environment",
                   "RainbowKingdom", "RoyalRescueConcepts")

expected = {
    "RainbowKing_RescueCharacter_Study.fbx": (0.8, 2.4, 0.5),
    "RainbowGatehouse_CastleLandmark_Study.fbx": (3.8, 3.2, 1.8),
    "RainbowScoutship_SmallCraft_Study.fbx": (3.6, 1.6, 3.2),
}


def imported_bounds(objects):
    vertices = []
    materials = set()
    for obj in objects:
        if obj.type != 'MESH':
            continue
        for corner in obj.bound_box:
            vertices.append(obj.matrix_world @ Vector(corner))
        materials.update(slot.material.name for slot in obj.material_slots if slot.material)
    if not vertices:
        raise RuntimeError("FBX import contained no mesh objects")
    minimum = Vector((min(v.x for v in vertices), min(v.y for v in vertices), min(v.z for v in vertices)))
    maximum = Vector((max(v.x for v in vertices), max(v.y for v in vertices), max(v.z for v in vertices)))
    return minimum, maximum, materials


for filename, minima in expected.items():
    path = os.path.join(OUT, filename)
    if not os.path.isfile(path) or os.path.getsize(path) < 10_000:
        raise RuntimeError("Missing or unexpectedly small FBX: " + filename)
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path, use_custom_normals=True)
    imported = [obj for obj in bpy.data.objects if obj not in before]
    low, high, materials = imported_bounds(imported)
    dims = high - low
    for axis, minimum in enumerate(minima):
        if dims[axis] < minimum:
            raise RuntimeError("Unexpected %s dimension for %s: %.3f < %.3f" %
                               ("XYZ"[axis], filename, dims[axis], minimum))
    if not materials:
        raise RuntimeError("FBX import lost all material slots: " + filename)
    if dims.y <= dims.x * 0.15:
        raise RuntimeError("Model does not appear Y-up after FBX import: " + filename)
    print("FBX_ROUNDTRIP_OK %s meshes=%d dims=(%.3f, %.3f, %.3f) materialSlots=%d" %
          (filename, sum(1 for obj in imported if obj.type == 'MESH'), dims.x, dims.y, dims.z, len(materials)))
    for obj in imported:
        bpy.data.objects.remove(obj, do_unlink=True)

