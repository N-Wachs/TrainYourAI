"""Checks with the finished files that everything fits: blender --background --factory-startup --python check_fit.py -- <folder with the glb files>

1. The outer sizes of all modules: inside their bay, away from the neighbours above and below.
2. Real geometry: no triangle of a pushed in or half pulled out module, of a cable or of the closed door cuts through another part.
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glob

import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

import serverlib as S

folder = os.path.abspath(sys.argv[sys.argv.index("--") + 1])
problems = 0


def load(name):
    """Meshes of a file in Godot axes: list of (node, points, triangles) and the places of the empty nodes."""
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete()
    bpy.ops.import_scene.gltf(filepath=os.path.join(folder, name + ".glb"))
    meshes, empties = [], {}
    bpy.context.view_layer.update()
    for item in bpy.context.scene.objects:
        world = np.array(item.matrix_world)
        if item.type != "MESH":
            at = world[:3, 3]
            empties[item.name] = np.array([at[0], at[2], -at[1]])
            continue
        points = np.array([v.co for v in item.data.vertices]) @ world[:3, :3].T + world[:3, 3]
        item.data.calc_loop_triangles()
        glass = {i for i, m in enumerate(item.data.materials) if m.name.split(".")[0] in ("ClearCover", "ServerDecals")}
        triangles = [tuple(t.vertices) for t in item.data.loop_triangles if t.material_index not in glass]
        meshes.append((item.name, np.stack([points[:, 0], points[:, 2], -points[:, 1]], 1), triangles))
    return meshes, empties


def tree(meshes, move=(0, 0, 0), skip=()):
    p, f, base = [], [], 0
    for name, points, triangles in meshes:
        if name.startswith(tuple(skip) or ("\0",)):
            continue
        p.append(points + np.asarray(move))
        f += [(a + base, b + base, c + base) for a, b, c in triangles]
        base += len(points)
    p = np.concatenate(p)
    return BVHTree.FromPolygons([Vector(q) for q in p.tolist()], f), p, f


def report(title, first, second):
    """Prints where two parts cut through each other."""
    global problems
    hits = first[0].overlap(second[0])
    if hits:
        problems += 1
        at = np.array([first[1][list(first[2][a])].mean(0) for a, _ in hits]) * 1000
        print(f"  CUT  {title}: {len(hits)} pairs, x {at[:, 0].min():.0f}..{at[:, 0].max():.0f} y {at[:, 1].min():.0f}..{at[:, 1].max():.0f} z {at[:, 2].min():.0f}..{at[:, 2].max():.0f}")


rack, slots = load("rack")
expected = {f"Slot_Bay{i}" for i in range(1, 6)} | {"Slot_Psu", "Slot_Network", "Label"}
nodes = {name for name, *_ in rack}
print("missing nodes of the rack:", (expected - set(slots)) | ({"Power_Button", "Door", "Cover_Psu", "Cover_Network"} | {f"Cover_{i}" for i in range(1, 6)}) - nodes or "none")
open_rack = tree(rack, skip=("Cover", "Door"))
door = tree([m for m in rack if m[0].startswith("Door")])
for name in sorted(nodes):
    if name.startswith("Cover"):
        report(f"{name} in the rack", tree([m for m in rack if m[0] == name]), open_rack)
report("door on the rack", door, open_rack)

files = sorted(os.path.basename(f)[:-4] for f in glob.glob(os.path.join(folder, "srv_*.glb")))
modules, sizes = {}, {}
for name in files:
    modules[name], empties = load(name)
    if "cable" in name:
        continue
    points = np.concatenate([m[1] for m in modules[name]])
    lo, hi = points.min(0), points.max(0)
    kind = name.split("_")[1]
    limit = {"psu": 3 * S.UNIT, "network": 2 * S.UNIT}.get(kind, S.BAY)
    fits = lo[1] > 0 and hi[1] < limit and max(-lo[0], hi[0]) <= S.FRONT + 1e-5 and lo[2] > -0.75
    problems += not fits or "Label" not in empties
    sizes.setdefault(kind, []).append((lo, hi))
    print(f"{name}: {(hi - lo)[0] * 1000:.1f} x {(hi - lo)[1] * 1000:.1f} x {(hi - lo)[2] * 1000:.1f} mm, {(limit - hi[1]) * 1000:.1f} mm free above, {lo[1] * 1000:.1f} below {'ok' if fits else 'DOES NOT FIT'}")
for name, meshes in modules.items():
    if "cable" in name:
        continue
    kind = name.split("_")[1]
    bays = {"psu": ["Slot_Psu"], "network": ["Slot_Network"]}.get(kind, [f"Slot_Bay{i}" for i in range(1, 6)])
    for bay in bays:
        for out in (0, 0.2, 0.45):
            here = tree(meshes, slots[bay] + (0, 0, out))
            report(f"{name} in {bay}, {out} m pulled out, with the rack", here, open_rack)
            if not out:
                report(f"{name} in {bay} with the closed door", here, door)
cables = {name: tree(meshes) for name, meshes in modules.items() if "cable" in name}
names = sorted(cables)
for i, name in enumerate(names):
    if "mains" not in name:         # goes through the brush in the floor
        report(f"{name} with the rack", cables[name], open_rack)
    report(f"{name} with the door", cables[name], door)
    for other in names[i + 1:]:
        report(f"{name} with {other}", cables[name], cables[other])
# A cable may only touch the module it is plugged in
for name, meshes in modules.items():
    if name.split("_")[1] in ("gpu", "ram", "ssd", "cpu"):
        for bay in range(1, 6):
            here = tree(meshes, slots[f"Slot_Bay{bay}"])
            for cable, shape in cables.items():
                if not cable.endswith(f"_{bay}"):
                    report(f"{cable} with {name} in bay {bay}", shape, here)
print("problems:", problems)
