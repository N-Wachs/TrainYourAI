"""Checks with the finished files whether all parts fit together: blender --background --factory-startup --python check_fit.py -- <folder with the glb files>

For every pair of neighbours it first compares the bounding boxes. If these touch, it looks for triangles that really cut each other and
prints the size of the area. For parts that belong into each other (contacts in their slot, plug in its socket) a size is allowed.
"""
import glob
import os
import sys

import bpy
import numpy as np
from mathutils.bvhtree import BVHTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import layout as L

FOLDER = os.path.abspath(sys.argv[sys.argv.index("--") + 1])
CASES = {"case_old": "old", **{f"case_{b}_{i + 1}": k for b in ("boxwood", "monolit") for i, k in enumerate(("mini", "tower", "big"))}}
cache = {}


def load(name):
    """All triangles of a file per node, in Godot axes relative to the origin of the part."""
    if name not in cache:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.gltf(filepath=os.path.join(FOLDER, name + ".glb"))
        bpy.context.view_layer.update()
        nodes = {}
        for item in bpy.context.scene.objects:
            if item.type != "MESH":
                nodes[item.name] = np.array(item.matrix_world.translation)[[0, 2, 1]] * [1, 1, -1]
                continue
            mesh = item.data
            mesh.calc_loop_triangles()
            points = np.empty(len(mesh.vertices) * 3)
            mesh.vertices.foreach_get("co", points)
            world = np.array(item.matrix_world)
            points = points.reshape(-1, 3) @ world[:3, :3].T + world[:3, 3]
            triangles = np.empty(len(mesh.loop_triangles) * 3, int)
            mesh.loop_triangles.foreach_get("vertices", triangles)
            nodes[item.name] = (points[:, [0, 2, 1]] * [1, 1, -1], triangles.reshape(-1, 3))
        cache[name] = nodes
    return cache[name]


class Shape:
    """Some nodes of a part, moved to its place."""

    def __init__(self, name, at=(0, 0, 0), only=None, without=()):
        points, triangles, count = [], [], 0
        for node, value in load(name).items():
            if not isinstance(value, tuple) or only and not node.startswith(only) or any(node.startswith(w) for w in without):
                continue
            points.append(value[0] + np.asarray(at, float))
            triangles.append(value[1] + count)
            count += len(value[0])
        self.name = name
        self.points, self.triangles = np.concatenate(points), np.concatenate(triangles)
        self.low, self.high = self.points.min(0), self.points.max(0)
        self._tree = None

    @property
    def tree(self):
        if self._tree is None:
            self._tree = BVHTree.FromPolygons(self.points.tolist(), self.triangles.tolist())
        return self._tree


def names(start):
    return sorted(os.path.basename(f)[:-4] for f in glob.glob(os.path.join(FOLDER, start + "_*.glb")))


checked, problems = 0, {}


def test(a, b, where, allowed=0.0, expected=()):
    """allowed: size of a cut in metres that nobody sees. expected: boxes (low, high) in which the parts belong into each other."""
    global checked
    checked += 1
    if np.any(a.low > b.high) or np.any(b.low > a.high):
        return
    pairs = a.tree.overlap(b.tree)
    if not pairs:
        return
    points = cut_points(a.points[a.triangles[[p[0] for p in pairs]]], b.points[b.triangles[[p[1] for p in pairs]]])
    for lowest, highest in expected:
        points = points[~np.all((points >= lowest) & (points <= highest), axis=1)]
    if not len(points):
        return
    low, high = points.min(0), points.max(0)
    if np.sort(high - low)[1] > max(allowed, 0.0003):       # a line that only touches is no problem
        problems[(where, a.name, b.name)] = f"{len(pairs)} cuts, area {np.round((high - low) * 1000, 1)} mm at {np.round(low * 1000, 1)}"


def cut_points(first, second):
    """Points where the edges of one triangle go through the other one, for many pairs at once (pairs, 3 corners, 3)."""
    found = []
    for t, other in ((first, second), (second, first)):
        u, v = other[:, 1] - other[:, 0], other[:, 2] - other[:, 0]
        normal = np.cross(u, v)
        for i in range(3):
            start, along = t[:, i], t[:, (i + 1) % 3] - t[:, i]
            slope = np.einsum("ij,ij->i", normal, along)
            with np.errstate(all="ignore"):
                k = np.einsum("ij,ij->i", normal, other[:, 0] - start) / slope
                point = start + along * k[:, None]
                w = point - other[:, 0]
                uu, uv, vv = (np.einsum("ij,ij->i", *q) for q in ((u, u), (u, v), (v, v)))
                wu, wv = np.einsum("ij,ij->i", w, u), np.einsum("ij,ij->i", w, v)
                d = uv * uv - uu * vv
                p, q = (uv * wv - vv * wu) / d, (uv * wu - uu * wv) / d
                good = (k >= 0) & (k <= 1) & (p >= 0) & (q >= 0) & (p + q <= 1)
            found.append(point[good])
    return np.concatenate(found)


def in_slot(slot):
    """The contacts of a card stand in the slot, its bracket touches the row of ports."""
    x, y, z = slot
    return [((x - 0.0140, y - 0.006, 0.040), (x + 0.002, y + 0.006, 0.150)), ((-1, -1, -1), (1, 1, 0.0035))]


def plug(slot):
    """The power plug in the socket of a card."""
    x, y, z = slot
    return [((x - 0.1190, y - 0.0115, z + 0.138), (x - 0.0990, y + 0.0015, z + 0.162))]


# The rim of the CPU lies below the steel frame of the socket, its contacts on the springs
SOCKET = [((-0.0103, L.CPU_Y - 0.0235, L.CPU_Z - 0.0235), (-0.0060, L.CPU_Y + 0.0235, L.CPU_Z + 0.0235))]
# Screws and pins of the coolers go through the four holes of the board, the plate touches the screws of the frame
SCREWS = [((-0.0115, L.CPU_Y + y * 0.0375 - 0.0065, L.CPU_Z + z * 0.0375 - 0.0065), (0.001, L.CPU_Y + y * 0.0375 + 0.0065, L.CPU_Z + z * 0.0375 + 0.0065)) for y in (-1, 1) for z in (-1, 1)] + \
         [((-0.0113, L.CPU_Y - 0.0300, L.CPU_Z - 0.0300), (-0.0090, L.CPU_Y + 0.0300, L.CPU_Z + 0.0300))]


def main():
    boards, gpus, coolers, rams = names("board"), names("gpu"), names("cooler"), names("ram")
    s = -L.PCB
    slot_cooler = (s - L.SOCKET_H - L.CPU_H, L.CPU_Y, L.CPU_Z)
    slot_ram = (s, L.RAM_Y, L.RAM_Z[1])
    slot_gpu = [(s, y, 0) for y in L.SLOT_Y]

    # On the board, the same in every case
    cooler_shapes = [Shape(n, slot_cooler) for n in coolers]
    ram_shapes = [Shape(n, slot_ram) for n in rams]
    first_gpu = [Shape(n, slot_gpu[0]) for n in gpus]
    second_gpu = [Shape(n, slot_gpu[1]) for n in gpus]
    for c in cooler_shapes:
        for r in ram_shapes:
            test(c, r, "cooler and RAM")
        for g in first_gpu:
            test(c, g, "cooler and GPU 1")
        for b in boards:
            test(c, Shape(b), "cooler and board", 0, SCREWS)
    for r in ram_shapes:
        for g in first_gpu:
            test(r, g, "RAM and GPU 1")
    for a in first_gpu:
        for b in second_gpu:
            test(a, b, "GPU below GPU")
    for b in boards:
        board = Shape(b)
        for i in range(int(b[-1])):
            for g in gpus:
                test(Shape(g, slot_gpu[i]), board, "GPU and board", 0, in_slot(slot_gpu[i]))
        for n in names("cpu"):
            test(Shape(n, (s - L.SOCKET_H, L.CPU_Y, L.CPU_Z)), board, "CPU and board", 0, SOCKET)

    # In the cases
    for case_name, kind in CASES.items():
        c = L.CASES[kind]
        old = kind == "old"
        at = np.array([c.board_x, c.board_y, c.board_z])
        psu_at = np.array(load(case_name)["Slot_Psu"])
        ssd_at = np.array(load(case_name)["Slot_Ssd"])
        body = Shape(case_name, without=("Panel", "RearFan", "Fan_Rear", "SlotCover"))
        fan = Shape(case_name, only=("RearFan", "Fan_Rear"))
        panel = Shape(case_name, only=("Panel",))
        ending = "_old" if old else ""
        cable = Shape("cable_board" + ending, at, only=("Body",))
        slots = 2 if kind in ("old", "mini") else 4
        gpu_cables = {(i, n): Shape("cable_gpu" + ending, at, only=(f"Cable_{i + 1}_{n}",)) for i in range(slots) for n in (1, 2, 3)}
        psus = [Shape(n, psu_at) for n in names("psu")]
        ssds = [Shape(n, ssd_at) for n in names("ssd")]
        for n in coolers:
            shape = Shape(n, at + slot_cooler)
            test(shape, body, f"{case_name}: cooler and case")
            test(shape, panel, f"{case_name}: cooler and side panel")
            if "zephyrine" not in n:
                test(shape, fan, f"{case_name}: cooler and rear fan")
            test(shape, cable, f"{case_name}: cooler and cables of the board")
            for (i, size), wire in gpu_cables.items():
                test(shape, wire, f"{case_name}: cooler and cable of GPU {i + 1} size {size}")
            for p in psus:
                test(shape, p, f"{case_name}: cooler and power supply")
        for n in rams:
            shape = Shape(n, at + slot_ram)
            test(shape, cable, f"{case_name}: RAM and cables of the board")
            for (i, size), wire in gpu_cables.items():
                test(shape, wire, f"{case_name}: RAM and cable of GPU {i + 1} size {size}")
        for n in gpus:
            for i in range(slots):
                shape = Shape(n, at + slot_gpu[i])
                test(shape, body, f"{case_name}: GPU and case", 0, [((-1, -1, -1), (1, 1, c.board_z + 0.004))])   # bracket at the rear wall
                test(shape, panel, f"{case_name}: GPU and side panel")
                test(shape, cable, f"{case_name}: GPU and cables of the board")
                for (k, size), wire in gpu_cables.items():
                    if k != i or size == min(int(n[-1]), 3):
                        test(shape, wire, f"{case_name}: GPU {i + 1} and cable of GPU {k + 1} size {size}", 0, plug(at + slot_gpu[i]) if k == i else ())
                for p in psus:
                    test(shape, p, f"{case_name}: GPU and power supply")
                for d in ssds:
                    test(shape, d, f"{case_name}: GPU and SSD")
        for (i, size), wire in gpu_cables.items():
            test(wire, panel, f"{case_name}: cable of GPU {i + 1} and side panel")
        for p in psus:
            test(p, body, f"{case_name}: power supply and case", 0, [((-1, -1, -1), (1, 1, psu_at[2] + 0.001)), ((-1, -1, -1), (1, psu_at[1] + 0.0012, 1))])   # stands on its rails, screwed to the wall
            test(p, panel, f"{case_name}: power supply and side panel")
        for d in ssds:
            test(d, body, f"{case_name}: SSD and case", 0, [((ssd_at[0] - 0.0003, -1, -1), (1, 1, 1))])   # lies on its plate
            test(d, panel, f"{case_name}: SSD and side panel")
            for (i, size), wire in gpu_cables.items():
                test(d, wire, f"{case_name}: SSD and cable of GPU {i + 1} size {size}")
    for key, text in problems.items():
        print("CUT", *key, text)
    print(f"RESULT: {checked} pairs checked, {len(problems)} problems")


main()
