"""Measurements and pieces that all server models share. Built on the geometry kit of the PC parts.

Godot axes (Y up, +Z front, metres). A module has its origin in the middle of the bottom at the front edge: its front plate
ends at z = 0, handles and plugs stand in front of it, the body reaches to -Z.
"""
import json
import math
import os
import random
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(os.path.dirname(HERE), "parts")]

import bpy
import numpy as np
from mathutils import Matrix
from mathutils.bvhtree import BVHTree

import common
import partslib
from partslib import FALLBACK, Geo, Part, X, Y, Z, build_mesh, circle, curve, frame, frame_axis, rounded, unit

DECALS = json.load(open(os.path.join(HERE, "decals.json")))

# ---------------------------------------------------------------- measurements

UNIT = 0.04445
BAY = 6 * UNIT                      # height of a free bay
GAP = 0.0012                        # air above every module
HEIGHTS = {"free": BAY - GAP, "psu": 3 * UNIT - GAP, "network": 2 * UNIT - GAP}
FRONT = 0.2405                      # half width of the front plates
BODY = 0.2165                       # half width of the body
SLIDE = 0.2190                      # half width with the slide rails
SLIDE_Y = {"free": 0.128, "psu": 0.066, "network": 0.044}
DEPTH = 0.700
PLATE = 0.004                       # thickness of the front plates
WINDOW = 0.1960                     # half width of the opening in the front
HOLE_X = 0.2326                     # holes of the rails

# Rack
RACK_W, RACK_D, RACK_H = 0.600, 0.900, 1.880
UNITS = 38
UNIT_BASE = 0.112                   # height of the lowest unit
FRONT_Z = 0.370                     # front edge of the modules in the rack
NETWORK_Y = UNIT_BASE
PSU_Y = UNIT_BASE + 2 * UNIT
COMB_Y = UNIT_BASE + 5 * UNIT
BAY_Y = [UNIT_BASE + (6 + 6 * (4 - i)) * UNIT for i in range(5)]      # bay 1 is the highest
DISPLAY_Y = UNIT_BASE + 36 * UNIT

# Places of the sockets, the cables end here. (x, y) from the origin of the module
UPLINK = (0.1735, 0.2400)
INLET = (-0.1500, 0.0520)
NETWORK_PORTS = [(0.0905 + i * 0.0215, 0.0520) for i in range(5)]     # sockets of the bays 1 to 5 in the network unit
NETWORK_INLET = (-0.1500, 0.0400)
OUTLETS = [(-0.1350 + i * 0.0400, 0.0880) for i in range(6)]          # at the back of the power unit: bay 1 to 5, network unit
MAINS = [(-0.0800, 0.0330), (0.0400, 0.0330)]

BRANDS = ("stratorack", "colossum")
PAINT = {"stratorack": "StratoPaint", "colossum": "ColossumPaint"}    # strong colour of the brand
PANEL = {"stratorack": "StratoPanel", "colossum": "ColossumPanel"}    # dark front plates
GLOW = {"stratorack": "GlowStrato", "colossum": "GlowColossum"}
GRIP = {"stratorack": "Aluminium", "colossum": "AluminiumGrey"}

FALLBACK.update({
    "StratoPaint": ("5f8f86", 0.1, 0.45), "StratoPanel": ("323a39", 0.2, 0.5), "ColossumPaint": ("b8503f", 0.1, 0.45), "ColossumPanel": ("38262a", 0.2, 0.5),
    "VentSteel": ("b0b0b0", 0.5, 0.5), "VentDark": ("26282c", 0.2, 0.5),
    "RackPaint": ("25272b", 0.1, 0.5), "RackInside": ("3a3d42", 0.1, 0.5), "ServerDecals": ("ffffff", 0, 0.5), "ClearCover": ("ffffff", 0, 0.05), "DoorGlass": ("202428", 0, 0.05), "Display": ("05070a", 0, 0.1),
    "GlowGreen": ("58e060", 0, 0.5), "GlowStrato": ("6fe0c8", 0, 0.5), "GlowColossum": ("ff5a3a", 0, 0.5), "GlowBusy1": ("58e060", 0, 0.5), "GlowBusy2": ("58e060", 0, 0.5), "GlowBusy3": ("ffb040", 0, 0.5),
})


class ServerGeo(Geo):
    """Geometry with stickers from the sheet of the servers."""

    def decal(self, name, centre, right, up, height=None, width=None, lift=0.00015):
        u0, v0, u1, v1, ratio = DECALS[name]
        if height is None:
            height = width / ratio
        width = height * ratio
        normal = np.cross(unit(right), unit(up))
        self.quad(np.asarray(centre, float) + normal * lift, right, up, width, height, "ServerDecals", (u0, v0, u1, v1))

    def part_of_decal(self, name, share, centre, right, up, width, height, lift=0.00015):
        """Only a piece of a sticker: share = (u0, u1) from 0 to 1."""
        u0, v0, u1, v1, _ = DECALS[name]
        normal = np.cross(unit(right), unit(up))
        self.quad(np.asarray(centre, float) + normal * lift, right, up, width, height, "ServerDecals", (u0 + (u1 - u0) * share[0], v0, u0 + (u1 - u0) * share[1], v1))

    def panel(self, outline, z0, z1, mat, holes=(), bevel=0.0005, smooth=32):
        """Plate that faces the front."""
        self.prism(np.eye(4), outline, z0, z1, mat, holes, bevel, smooth)

    def screw(self, at, axis, radius=0.0028, mat="Screw", height=None):
        """Same screw as in the PC parts with fewer triangles, a rack has hundreds of them."""
        height = height or radius * 0.55
        m = frame_axis(at, axis)
        self.lathe(m, [(radius, 0), (radius * 0.94, height * 0.6), (radius * 0.6, height), (0, height)], mat, 10, 60)
        self.push(m)
        for size in ((radius * 1.05, radius * 0.24), (radius * 0.24, radius * 1.05)):
            self.quad((0, 0, height + 0.00004), X, Y, size[0], size[1], "SlotDark")
        self.pop()

    def rect_mesh(self, matrix, a0, a1, b0, b1, mat):
        """Perforated sheet, rectangle in local x/y."""
        self.mesh_patch(matrix, [(a0, b0), (a1, b0), (a1, b1), (a0, b1)], mat)


def geo():
    return ServerGeo()


# ---------------------------------------------------------------- export

class ServerPart(Part):
    """Part whose nodes may share one mesh. Shadows also see the shared meshes."""

    def __init__(self, name):
        super().__init__(name)
        self.source = {}

    def copies(self, name, shape, matrices, parent=None):
        """Nodes name_1, name_2, ... with one mesh."""
        first = None
        for number, matrix in enumerate(matrices, 1):
            node = self.node(f"{name}_{number}", shape, matrix, parent)
            if first:
                self.source[node] = first
            else:
                first = node

    def points(self, skip=()):
        """All corners in the space of the model."""
        return np.concatenate([np.concatenate(g.p) @ m[:3, :3].T + m[:3, 3] for n, g, m, _ in self.nodes if g is not None and g.count and not n.startswith(tuple(skip) or ("\0",))])

    def export(self, folder, shadow=True, rays=36, distance=0.09, strength=0.85, open_names=("Cover", "Door")):
        bpy.ops.object.select_all(action="SELECT")
        bpy.ops.object.delete()
        for mesh in list(bpy.data.meshes):
            bpy.data.meshes.remove(mesh)
        solid_p, solid_f, base = [], [], 0
        no_shadow = ("ServerDecals", "ClearCover", "DoorGlass")
        for name, shape, matrix, _ in self.nodes:
            if shape is None or not shape.count or name.startswith(open_names):
                continue
            solid_p.append(np.concatenate(shape.p) @ matrix[:3, :3].T + matrix[:3, 3])
            solid_f += [[i + base for i in f] for f, m in zip(shape.faces, shape.mats) if m not in no_shadow and not m.startswith(("Holes", "Vent"))]
            base += shape.count
        tree = BVHTree.FromPolygons(np.concatenate(solid_p).tolist(), solid_f) if shadow and solid_p else None
        swap = np.array([[1, 0, 0, 0], [0, 0, -1, 0], [0, 1, 0, 0], [0, 0, 0, 1]], float)
        objects, total, unique = {}, 0, 0
        for name, shape, matrix, _ in self.nodes:
            if shape is None:
                item = bpy.data.objects.new(name, None)
                item.empty_display_size = 0.02
            else:
                if name in self.source:
                    mesh = objects[self.source[name]].data
                else:
                    mesh = build_mesh(name, shape, matrix, tree, rays, distance, strength)
                    unique += shape.triangles()
                item = bpy.data.objects.new(name, mesh)
                total += shape.triangles()
            bpy.context.scene.collection.objects.link(item)
            item.matrix_world = Matrix((swap @ matrix @ swap.T).tolist())
            objects[name] = item
        for name, _, _, parent in self.nodes:
            if parent:
                keep = objects[name].matrix_world.copy()
                objects[name].parent = objects[parent]
                objects[name].matrix_parent_inverse.identity()
                bpy.context.view_layer.update()
                objects[name].matrix_basis = objects[parent].matrix_world.inverted() @ keep
        os.makedirs(folder, exist_ok=True)
        path = os.path.join(folder, self.name + ".glb")
        bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", export_yup=True, export_apply=False, export_image_format="NONE",
                                  export_animations=False, export_skins=False, export_morph=False, export_vertex_color="ACTIVE",
                                  export_all_vertex_colors=False, export_active_vertex_color_when_no_material=True)
        points = self.points()
        lo, hi = points.min(0) * 1000, points.max(0) * 1000
        surfaces = sum(len(set(g.mats)) for n, g, *_ in self.nodes if g is not None and n not in self.source)
        print(f"SERVER {self.name}: {total} triangles ({unique} stored, {surfaces} surfaces), {os.path.getsize(path) // 1024} KB, "
              f"x {lo[0]:.1f}..{hi[0]:.1f} y {lo[1]:.1f}..{hi[1]:.1f} z {lo[2]:.1f}..{hi[2]:.1f} mm", flush=True)


def place(x=0.0, y=0.0, z=0.0):
    return frame((x, y, z))


# Matrix of a circuit board that lies flat: the pieces of common.py measure the height along -X.
def flat(y):
    return frame((0, y, 0), -Y, X)


# Sheets: local x/y plane, thickness along local z
def floor_frame(y):
    """Local x = x, local y = depth (-z), thickness upwards."""
    return frame((0, y, 0), X, -Z)


def side_frame(x):
    """Local x = depth (-z), local y = y, thickness towards +X."""
    return frame((x, 0, 0), -Z, Y)


BACK = frame((0, 0, 0), -X, Y)     # local x = -x, y = y, z = towards the back


# ---------------------------------------------------------------- shared pieces

def board(shape, x0, x1, z0, z1, y, mat, holes=0, seed=1, thickness=0.0016):
    """Lying circuit board with its picture. y is the upper side."""
    start = len(shape.p)
    shape.box((x0, y - thickness, z0), (x1, y, z1), mat, 0.0002, 0.05)
    offset = random.Random(seed).random() * 0.5
    for i in range(start, len(shape.p)):
        p = shape.p[i]
        shape.uv[i] = np.stack([p[:, 0] / 0.305 + offset, p[:, 2] / 0.305], 1)
    for x in ([x0 + 0.006, x1 - 0.006] if holes else []):
        for z in np.linspace(z0 + 0.006, z1 - 0.006, holes):
            shape.screw((x, y, z), Y, 0.0026)


def small_parts(shape, x0, x1, z0, z1, y, count, seed, blocked=()):
    """Tiny resistors and capacitors on a lying board. blocked: (x0, x1, z0, z1)."""
    shape.push(flat(y))
    common.tiny_parts(shape, (z0, z1, x0, x1), count, seed, [(b[2], b[3], b[0], b[1]) for b in blocked])
    shape.pop()


def chip(shape, x, z, size_x, size_z, y, name=None, height=0.0014):
    shape.box((x - size_x / 2, y, z - size_z / 2), (x + size_x / 2, y + height, z + size_z / 2), "Chip", 0.0002)
    if name:
        shape.decal(name, (x, y + height, z), X, -Z, width=size_x * 0.8)


def can(shape, x, z, y, radius=0.005, height=0.016, colour="Aluminium", segments=12):
    shape.push(flat(y))
    common.capacitor(shape, z, x, radius, height, colour, segments)
    shape.pop()


def coil(shape, x, z, y, size=0.011, height=0.009, mat="Ferrite"):
    shape.push(flat(y))
    common.choke(shape, z, x, size, height, mat)
    shape.pop()


def fins_x(shape, x0, x1, pitch, y0, y1, z0, z1, mat="Aluminium", thickness=0.0006):
    """Thin plates side by side along X."""
    count = max(1, int((x1 - x0 - thickness) / pitch + 1e-6))
    pitch = (x1 - x0 - thickness) / count
    for i in range(count + 1):
        x = x0 + i * pitch
        shape.box((x, y0, z0), (x + thickness, y1, z1), mat, 0, 0.09)


def heat_sink(shape, x0, x1, z0, z1, y, height, mat="AluminiumBlack", pitch=0.0045, screws=True):
    """Low cooler on a chip, fins along Z."""
    shape.box((x0, y, z0), (x1, y + height * 0.22, z1), mat, 0.0004)
    fins_x(shape, x0 + 0.001, x1 - 0.001, pitch, y + height * 0.2, y + height, z0 + 0.0005, z1 - 0.0005, mat, 0.0010)


def grip_round(shape, x, y0, y1, reach, mat, radius=0.0042, z=0.0):
    """Slim round handle that stands upright on the front plate."""
    bend = min(0.012, reach * 0.6)
    points = [(x, y0, z)]
    for a in np.linspace(0, math.pi / 2, 5):
        points.append((x, y0 + bend * (1 - math.cos(a)), z + reach - bend + bend * math.sin(a)))
    for a in np.linspace(math.pi / 2, 0, 5):
        points.append((x, y1 - bend * (1 - math.cos(a)), z + reach - bend + bend * math.sin(a)))
    points.append((x, y1, z))
    shape.tube(points, radius, mat, 10)
    for y in (y0, y1):
        shape.ring((x, y, z), Z, radius * 0.9, radius * 1.65, 0.0016, mat, 14, 0.0003)


def grip_block(shape, x, y0, y1, reach, mat, width=0.013, z=0.0):
    """Massive angular handle."""
    side = frame((x - width / 2, 0, 0), Z, Y)      # local x = z, y = y, extruded towards -X
    side = side @ place(0, 0, -width)
    cut = min(0.012, reach * 0.4)
    outer = [(z, y0), (z + reach - cut, y0), (z + reach, y0 + cut), (z + reach, y1 - cut), (z + reach - cut, y1), (z, y1)]
    t = 0.0085
    inner = [(z + 0.001, y0 + t), (z + reach - cut * 0.8 - 0.002, y0 + t), (z + reach - t, y0 + cut + 0.003), (z + reach - t, y1 - cut - 0.003), (z + reach - cut * 0.8 - 0.002, y1 - t), (z + 0.001, y1 - t)]
    shape.prism(side, outer + [], 0, width, mat, [inner], bevel=0.0012, smooth=20)


def jack(shape, x, y, z=0.0, turned=False, depth=0.011, frame_mat="Chrome", size=(0.0142, 0.0120)):
    """RJ45 socket in a plate at z, opening towards +Z. turned: latch at the bottom."""
    w, h = size
    shape.push(place(x, y, z) @ (frame((0, 0, 0), -X, -Y) if turned else np.eye(4)))
    a, b = w / 2, h / 2
    key = [(-a + 0.0012, -b + 0.0008), (a - 0.0012, -b + 0.0008), (a - 0.0012, b - 0.0034), (a - 0.0036, b - 0.0034), (a - 0.0036, b - 0.0014), (-a + 0.0036, b - 0.0014), (-a + 0.0036, b - 0.0034), (-a + 0.0012, b - 0.0034)]
    shape.prism(np.eye(4), [(-a, -b), (a, -b), (a, b), (-a, b)], -0.0004, 0.0010, frame_mat, [key], 0.0002, 0)
    # Dark inside with golden contacts
    shape.quad((0, 0, -depth), X, Y, w * 0.9, h * 0.9, "SlotDark")
    for q, r in zip(key, key[1:] + key[:1]):
        along = np.subtract(r, q)
        out = np.array([along[1], -along[0]]) / np.linalg.norm(along)
        shape.add([(*q, 0), (*r, 0), (*r, -depth), (*q, -depth)], [(-out[0], -out[1], 0)] * 4, [[0, 1, 2, 3]], "PlasticBlack")
    for i in range(8):
        px = (i - 3.5) * 0.00102
        shape.quad((px, -b + 0.0019, -0.0045), X, unit((0, 1, 0.9)), 0.0005, 0.0050, "Gold")
    shape.pop()


def cage(shape, x, y, z=0.0, size=(0.0190, 0.0100), mat="Nickel", depth=0.016):
    """Socket for a fast plug (metal cage), opening towards +Z."""
    w, h = size
    a, b = w / 2, h / 2
    shape.push(place(x, y, z))
    inner = [(-a + 0.0010, -b + 0.0010), (a - 0.0010, -b + 0.0010), (a - 0.0010, b - 0.0010), (-a + 0.0010, b - 0.0010)]
    shape.prism(np.eye(4), [(-a, -b), (a, -b), (a, b), (-a, b)], -0.0004, 0.0022, mat, [inner], 0.0002, 0)
    for (qx, qy), (rx, ry) in zip(inner, inner[1:] + inner[:1]):
        along = unit((rx - qx, ry - qy, 0))
        shape.add([(qx, qy, 0), (rx, ry, 0), (rx, ry, -depth), (qx, qy, -depth)], [(-along[1], along[0], 0)] * 4, [[0, 1, 2, 3]], mat)
    shape.quad((0, 0, -depth), X, Y, w * 0.95, h * 0.95, "SlotDark")
    shape.box((-a * 0.72, -0.0007, -depth), (a * 0.72, 0.0007, -0.004), "PlasticBlack", 0.0002)
    shape.pop()


def rj_plug(shape, x, y, z, colour, turned=False, length=0.0195):
    """Plug in a socket at z, its cable leaves at z + length. Boot in the colour of the cable."""
    shape.push(place(x, y, z) @ (frame((0, 0, 0), -X, -Y) if turned else np.eye(4)))
    shape.box((-0.0056, -0.0044, -0.0060), (0.0056, 0.0026, 0.0040), "PlasticFrost", 0.0004)
    shape.box((-0.0062, -0.0048, 0.0030), (0.0062, 0.0036, 0.0110), colour, 0.0012)
    shape.box((-0.0018, 0.0034, -0.0020), (0.0018, 0.0046, 0.0075), colour, 0.0005)
    shape.lathe(frame_axis((0, -0.0004, 0.0105), Z), [(0.0044, 0), (0.0038, 0.0030), (0.0040, 0.0034), (0.0034, 0.0058), (0.0036, 0.0062), (0.0030, length - 0.0105)], colour, 12, 60)
    shape.pop()


def mains_socket(shape, matrix, size=(0.0300, 0.0225), pins=True, mat="PlasticBlack", female=False):
    """Power socket (three contacts), opening along local +z, the outer frame lies on the plate at z = 0."""
    w, h = size
    shape.push(matrix)
    a, b, c = w / 2, h / 2, min(w, h) * 0.22
    outer = rounded(-a, a, -b, b, 0.0022, 3)
    ia, ib = a - 0.0028, b - 0.0028
    inner = [(-ia, -ib), (ia, -ib), (ia, ib - c), (ia - c, ib), (-ia + c, ib), (-ia, ib - c)]
    shape.prism(np.eye(4), outer, -0.0004, 0.0024, mat, [inner], 0.0005, 32)
    depth = 0.0150
    for (qx, qy), (rx, ry) in zip(inner, inner[1:] + inner[:1]):
        along = unit((rx - qx, ry - qy, 0))
        shape.add([(qx, qy, 0.0005), (rx, ry, 0.0005), (rx, ry, -depth), (qx, qy, -depth)], [(-along[1], along[0], 0)] * 4, [[0, 1, 2, 3]], mat)
    shape.quad((0, 0, -depth), X, Y, w, h, "SlotDark")
    spots = ((-w * 0.22, -h * 0.10), (w * 0.22, -h * 0.10), (0, h * 0.10))
    if female:
        shape.prism(np.eye(4), [(q[0] * 0.90, q[1] * 0.88) for q in inner], -depth, 0.0006, mat, bevel=0.0005, smooth=0)
        for px, py in spots:
            shape.quad((px, py, 0.00065), X, Y, 0.0022, 0.0060, "SlotDark")
    elif pins:
        for px, py in spots:
            shape.box((px - 0.0009, py - 0.0028, -depth), (px + 0.0009, py + 0.0028, -0.0025), "Nickel", 0.0003)
    shape.pop()


def mains_plug(shape, matrix, size=(0.0300, 0.0225), mat="PlasticBlack"):
    """Plug in such a socket. Its cable leaves along local z at 0.034."""
    w, h = size
    shape.push(matrix)
    shape.box((-w / 2 + 0.0034, -h / 2 + 0.0034, -0.0060), (w / 2 - 0.0034, h / 2 - 0.0034, 0.0030), mat, 0.0008)
    shape.box((-w / 2 + 0.0008, -h / 2 + 0.0008, 0.0025), (w / 2 - 0.0008, h / 2 - 0.0008, 0.0200), mat, 0.0030)
    for i in range(3):
        shape.box((-w / 2 + 0.0002, -h / 2 + 0.0040, 0.0070 + i * 0.0038), (w / 2 - 0.0002, h / 2 - 0.0040, 0.0088 + i * 0.0038), mat, 0.0006)
    shape.lathe(np.eye(4), [(0.0078, 0.0195), (0.0070, 0.0240), (0.0073, 0.0246), (0.0063, 0.0290), (0.0066, 0.0296), (0.0052, 0.0340)], mat, 14, 60)
    shape.pop()


def led(shape, x, y, mat, z=0.0, radius=0.0017):
    """Small round light in a dark ring."""
    shape.lathe(frame_axis((x, y, z), Z), [(radius, 0.0005), (radius * 0.7, 0.0011), (0, 0.0013)], mat, 10, 60)


def led_ring(shape, x, y, z=0.0, radius=0.0017):
    shape.lathe(place(x, y, z), [(radius * 1.45, -0.0002), (radius * 1.40, 0.0008), (radius, 0.0008), (radius, -0.0002)], "PlasticBlack", 12, 40)


def wheel(radius, hub, blades, sticker, mat="PlasticFan", height=0.018, sweep=0.5):
    """Fan wheel, turns around its local Y, that points to the viewer."""
    shape = geo()
    partslib.fan_wheel(shape, radius, hub, height, blades, mat, 46, 26, sweep, False, sticker, stations=4, chord_steps=3, thickness=0.0010)
    return shape


def wheel_places(centres, z):
    return [frame((x, y, z), X, Z) for x, y in centres]


def fan_wall(shape, centres, radius, outline, z, depth, mat="PlasticBlack", segments=36, spokes=4):
    """One plate with round openings, ducts and motor struts for several fans. z: front side. Returns the depth of the wheels."""
    shape.prism(np.eye(4), outline, z - 0.003, z, mat, [circle(radius + 0.0015, segments, c) for c in centres], 0.0005)
    hub = radius * 0.36
    for x, y in centres:
        m = place(x, y, 0)
        shape.lathe(m, [(radius + 0.0015, z - 0.001), (radius + 0.0015, z - depth)], mat, segments)
        shape.lathe(m, [(radius + 0.0032, z - depth), (radius + 0.0032, z - 0.002)], mat, segments)
        shape.lathe(m, [(radius + 0.0015, z - depth), (radius + 0.0032, z - depth)], mat, segments)
        shape.cylinder((x, y, z - depth), Z, hub, 0.0045, mat, 18, 0.0005)
        for i in range(spokes):
            a = i * math.tau / spokes + 0.6
            direction = np.array([math.cos(a), math.sin(a), 0])
            shape.push(frame((x, y, z - depth), direction, np.cross(Z, direction)))
            shape.box((hub * 0.9, -0.0016, 0), (radius + 0.002, 0.0016, 0.0032), mat, 0.0004)
            shape.pop()
    return z - depth * 0.48


def washer(shape):
    """Black disc below a screw on the front, at the origin of the current matrix."""
    shape.lathe(np.eye(4), [(0.0062, -0.0002), (0.0060, 0.0010), (0.0036, 0.0010)], "ScrewBlack", 14, 40)


# ---------------------------------------------------------------- body and front of a module

def plate_outline(brand, height):
    y0, y1 = 0.0004, height
    if brand == "stratorack":
        return rounded(-FRONT, FRONT, y0, y1, 0.0022, 3)
    c = 0.0060
    return [(-FRONT + c, y0), (FRONT - c, y0), (FRONT, y0 + c), (FRONT, y1 - c), (FRONT - c, y1), (-FRONT + c, y1), (-FRONT, y1 - c), (-FRONT, y0 + c)]


def front_plate(shape, brand, generation, kind, windows, height, unit_screws):
    """Front plate with ears, handles, brand strip, screws. windows: openings (outlines)."""
    small = kind in ("psu", "network")
    mat = PANEL[brand]
    outline = plate_outline(brand, height)
    shape.panel(outline, -PLATE, 0, mat, windows, 0.0007)
    lo, hi = (0.030, height - 0.052) if not small else (0.018, height - 0.022)
    if kind == "network":
        lo, hi = 0.016, height - 0.016
    for side in (-1, 1):
        x = side * 0.2165
        if brand == "stratorack":
            grip_round(shape, x - side * 0.002, lo, hi, 0.030 if not small else 0.026, GRIP[brand], 0.0038 if kind != "network" else 0.0032)
        else:
            grip_block(shape, x - side * 0.002, lo, hi, 0.034 if not small else 0.027, GRIP[brand], 0.0125 if not small else 0.010)
        for y in unit_screws:
            m = place(side * HOLE_X, y, 0)
            shape.push(m)
            washer(shape)
            shape.pop()
            shape.screw((side * HOLE_X, y, 0.0004), Z, 0.0046, "Screw", 0.0038)
    # Strip in the colour of the brand on the left edge
    if brand == "stratorack":
        shape.panel(rounded(-FRONT + 0.0006, -FRONT + 0.0036, 0.004, height - 0.004, 0.0012, 3), -0.0002, 0.0010, PAINT[brand], bevel=0.0004)
    else:
        for side in (-1, 1):
            a, b = side * (FRONT - 0.0002), side * (FRONT - 0.0046)
            shape.panel([(a, 0.0075), (b, 0.0110), (b, height - 0.0110), (a, height - 0.0075)], -0.0002, 0.0018, PAINT[brand], bevel=0.0005, smooth=0)


def head_strip(shape, lights, brand, generation, kind, height):
    """Upper strip of a big module: logo, label, buttons, lights and the socket of the network cable. Returns the place of the label."""
    y = UPLINK[1]
    if brand == "stratorack":
        shape.panel(rounded(-0.192, 0.192, y - 0.0125, y + 0.0125, 0.0030, 3), -0.0004, 0.0008, "PlasticGloss" if generation == 2 else "AluminiumBlack", [UPLINK_CUT], bevel=0.0003)
        shape.decal("stratorack", (-0.139, y, 0.0008), X, Y, height=0.0096)
    else:
        c = 0.007
        shape.panel([(-0.194 + c, y - 0.0135), (0.194 - c, y - 0.0135), (0.194, y - 0.0135 + c), (0.194, y + 0.0135), (-0.194, y + 0.0135), (-0.194, y - 0.0135 + c)], -0.0004, 0.0024, "AluminiumBlack", [UPLINK_CUT], bevel=0.0008, smooth=0)
        shape.decal("colossum", (-0.133, y, 0.0024), X, Y, height=0.0100)
    top = 0.0008 if brand == "stratorack" else 0.0024
    # Button and lights
    for x, r in ((0.118, 0.0046), (0.133, 0.0034)):
        shape.ring((x, y, top - 0.0002), Z, r, r + 0.0010, 0.0010, "Chrome", 18, 0.0002)
        shape.cylinder((x, y, top - 0.0004), Z, r - 0.0002, 0.0012, "PlasticGrey", 18, 0.0003)
    shape.decal("power", (0.118, y, top + 0.0008), X, Y, height=0.0050)
    for i, mat in enumerate(("GlowGreen", "GlowBusy1", "GlowBusy2")):
        led_ring(shape, 0.146 + (i % 3) * 0.0062, y, top)
        led(lights, 0.146 + (i % 3) * 0.0062, y, mat, top - 0.0003)
    jack(shape, UPLINK[0] + 0.0, y, top)
    label = (0.030, y, top + 0.0004)
    if brand == "stratorack":
        shape.panel(rounded(-0.040, 0.100, y - 0.0088, y + 0.0088, 0.0015, 2), top - 0.0002, top + 0.0003, "PlasticBlack", bevel=0.0002)
    else:
        shape.panel([(-0.040, y - 0.0092), (0.100, y - 0.0092), (0.100, y + 0.0092), (-0.040, y + 0.0092)], top - 0.0002, top + 0.0005, "PlasticBlack", bevel=0.0003, smooth=0)
        label = (0.030, y, top + 0.0006)
    return label


def body(shape, brand, generation, kind, height, open_top, back_windows, floor="Steel", side_windows=True):
    """Metal box behind the front plate. open_top: (depth from, depth to) of the opening in the lid. back_windows: rectangles (x0, x1, y0, y1) in the rear wall."""
    t = 0.0012
    lo, hi = 0.0010, height - 0.0016
    metal = "Steel" if brand == "stratorack" else "SteelDark"
    shape.sheet(floor_frame(lo), -BODY, BODY, PLATE, DEPTH, t, metal, (), 0.06)
    # Side walls with vents
    slide_y = SLIDE_Y["free" if kind not in ("psu", "network") else kind]
    holes = []
    if side_windows:
        if height > 0.2:
            for i in range(6):
                d = 0.075 + i * 0.094
                holes += [(d, d + 0.070, 0.170, 0.212), (d, d + 0.070, 0.040, 0.082)]
        elif kind == "psu":
            holes = [(0.10 + i * 0.094, 0.17 + i * 0.094, 0.092, 0.114) for i in range(6)]
    for side in (-1, 1):
        x = side * (BODY - t / 2) - t / 2
        shape.sheet(side_frame(x), PLATE, DEPTH, lo, hi, t, metal, holes, 0.06)
        for h in holes:
            m = side_frame(side * (BODY - t * 1.2))
            if side < 0:
                m = frame((side * (BODY - t * 1.2), 0, 0), Z, Y)
                shape.rect_mesh(m, -h[1], -h[0], h[2], h[3], "VentSteel" if brand == "stratorack" else "VentDark")
            else:
                shape.rect_mesh(m, h[0], h[1], h[2], h[3], "VentSteel" if brand == "stratorack" else "VentDark")
        # Inner half of the slide rail
        a, b = sorted((side * BODY, side * SLIDE))
        shape.box((a, slide_y - 0.0160, -DEPTH + 0.012), (b, slide_y - 0.0110, -0.012), "Chrome", 0.0006, 0.09)
        shape.box((a, slide_y + 0.0110, -DEPTH + 0.012), (b, slide_y + 0.0160, -0.012), "Chrome", 0.0006, 0.09)
        shape.box((a, slide_y - 0.0112, -DEPTH + 0.014), (side * (BODY + 0.0010), slide_y + 0.0112, -0.014), "Steel", 0, 0.09)
        for z in np.linspace(-0.05, -DEPTH + 0.05, 7):
            shape.lathe(frame_axis((side * (BODY + 0.0008), slide_y, z), X * side), [(0.0036, 0), (0.0036, 0.0007), (0.0020, 0.0011), (0, 0.0011)], "Screw", 12, 50)
        # Rivets
        for y in (lo + 0.010, hi - 0.010):
            for z in np.linspace(-0.03, -DEPTH + 0.02, 8):
                shape.lathe(frame_axis((side * BODY, y, z), X * side), [(0.0022, 0), (0.0016, 0.0008), (0, 0.0010)], metal, 8, 60)
    # Rear wall. Empty holes around the sockets only add corners, they keep the soft shadow close to the socket.
    windows = [(-x1, -x0, y0, y1) for x0, x1, y0, y1 in back_windows]
    margin = 0.006
    guards = [(a - margin, b + margin, y, y) for a, b, c, d in windows if d - c < 0.040 for y in (c - margin, d + margin)]
    shape.sheet(BACK @ place(0, 0, DEPTH - t), -BODY, BODY, lo, hi, t, metal, windows + guards, 0.06)
    # Lid: narrow strip at the front, a big piece at the back, a frame around the opening
    d0, d1 = open_top
    shape.sheet(floor_frame(hi - t), -BODY, BODY, PLATE, DEPTH, t, metal, [(-BODY + 0.014, BODY - 0.014, d0, d1)], 0.06)
    for x in (-BODY + 0.007, BODY - 0.007):
        for d in np.linspace(d0 + 0.01, d1 - 0.01, 4):
            shape.screw((x, hi, -d), Y, 0.0024, "Screw", 0.0009)
    # Clear window in the lid
    shape.quad((0, hi - 0.0004, -(d0 + d1) / 2), X, -Z, 2 * BODY - 0.022, d1 - d0 + 0.006, "ClearCover")
    middle = -(d1 + DEPTH) / 2
    if DEPTH - d1 > 0.09:
        shape.box((-0.030, hi - 0.0004, -DEPTH + 0.012), (0.030, hi + 0.0002, -DEPTH + 0.020), "PlasticBlack", 0.0002)
        shape.decal(brand + ("" if brand == "colossum" else "_colour"), (-0.110, hi, middle), X, -Z, height=0.017)
        shape.decal(f"data_{kind}_{brand}", (0.055, hi, middle), X, -Z, width=0.100)
        shape.decal("warning_volt" if kind == "psu" else "warning_heavy", (0.158, hi, middle), X, -Z, width=0.062)
    if height > 0.2:
        shape.decal("warning_heavy", (BODY, 0.024, -0.560), -Z, Y, width=0.052)
        shape.decal("warning_heavy", (-BODY, 0.024, -0.560), Z, Y, width=0.052)
        shape.decal("serial", (BODY, 0.024, -0.130), -Z, Y, width=0.055)
        shape.decal("serial", (-BODY, 0.024, -0.130), Z, Y, width=0.055)
        shape.decal(brand + "_colour", (BODY, 0.236, -0.330), -Z, Y, height=0.014)
        shape.decal(brand + "_colour", (-BODY, 0.236, -0.330), Z, Y, height=0.014)


def rect_outline(x, y, w, h):
    return [(x - w / 2, y - h / 2), (x + w / 2, y - h / 2), (x + w / 2, y + h / 2), (x - w / 2, y + h / 2)]


UPLINK_CUT = rect_outline(*UPLINK, 0.0130, 0.0108)
# Holes in the rear wall for the sockets of rear_side: (x0, x1, y0, y1)
NET_PLATE = (-0.0680, 0.0040, 0.0290, 0.0770)
REAR_CUTS = [(INLET[0] - 0.0140, INLET[0] + 0.0140, INLET[1] - 0.0102, INLET[1] + 0.0102), tuple(v + s for v, s in zip(NET_PLATE, (0.003, -0.003, 0.003, -0.003)))]


def socket_plate(shape, rect, sockets, mat="AluminiumBlack"):
    """Small plate over a hole of the rear wall. sockets: (x, y, width, height) of the openings, x as in the module."""
    x0, x1, y0, y1 = rect
    shape.prism(BACK @ place(0, 0, DEPTH), rounded(-x1, -x0, y0, y1, 0.0020, 2), -0.0002, 0.0010, mat, [rect_outline(-x, y, w, h) for x, y, w, h in sockets], 0.0003)
    for x, y in ((x0 + 0.0030, y0 + 0.0030), (x1 - 0.0030, y1 - 0.0030)):
        shape.screw((x, y, -DEPTH - 0.0010), -Z, 0.0016, "Screw", 0.0007)


def rear_side(shape, brand, kind):
    """Back of a big module: power socket, network sockets, handle."""
    z = -DEPTH
    mains_socket(shape, BACK @ place(-INLET[0], INLET[1], DEPTH))
    shape.decal("data_" + kind + "_" + brand, (-0.150, 0.110, z), -X, Y, width=0.075)
    jacks = [(-0.0565 + i * 0.0165, 0.0400) for i in range(4)]
    cages = [(-0.0520, 0.0660), (-0.0290, 0.0660)]
    socket_plate(shape, NET_PLATE, [(x, y, 0.0130, 0.0108) for x, y in jacks] + [(x, y, 0.0172, 0.0082) for x, y in cages])
    shape.push(BACK @ place(0, 0, DEPTH + 0.0010))
    for x, y in jacks:
        jack(shape, -x, y)
    for x, y in cages:
        cage(shape, -x, y)
    shape.pop()
    grip_z = -DEPTH
    for y in (0.232,):
        points = [(-0.060, y, grip_z), (-0.060, y, grip_z - 0.012), (-0.052, y, grip_z - 0.019), (0.052, y, grip_z - 0.019), (0.060, y, grip_z - 0.012), (0.060, y, grip_z)]
        shape.tube(points, 0.0036, "PlasticBlack", 8)


def back_mesh(shape, windows, mat="VentSteel"):
    """Perforated sheets behind the openings of the rear wall."""
    for x0, x1, y0, y1 in windows:
        shape.rect_mesh(BACK @ place(0, 0, DEPTH - 0.0016), -x1 - 0.002, -x0 + 0.002, y0 - 0.002, y1 + 0.002, mat)
