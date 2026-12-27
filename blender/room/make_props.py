"""Single models: monitor, keyboard, mouse, pad, packages, the five levels of cooling.

blender --background --factory-startup --python blender/room/make_props.py -- [name ...]
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from mathutils import Vector  # noqa: E402

from label_table import KEYBOARD_SIZE, KEYS  # noqa: E402
from roomlib import Model, curve, export, reset, rounded  # noqa: E402


def monitor():
    """Origin: desk top, below the middle of the screen. Screen 0.64 x 0.36 m at z = -0.05, middle 0.36 m high, faces +z."""
    m = Model()
    cy, z = 0.36, -0.05
    w, h, edge = 0.64, 0.36, 0.02
    # flat screen surface, a hair behind the picture of the game
    m.box((w + 0.004, h + 0.004, 0.004), (0, cy, z - 0.0030), "Screen", 0)
    # edge around the picture, ends exactly at the picture
    front, back = 0.0035, -0.012
    for side in (-1, 1):
        m.box((w + 2 * edge, edge, front - back), (0, cy + side * (h + edge) / 2, z + (front + back) / 2), "PlasticBlack", 0.0016, grain="x", segments=3)
        m.box((edge, h + 0.004, front - back), (side * (w + edge) / 2, cy, z + (front + back) / 2), "PlasticBlack", 0.0016, grain="y", segments=3)
    # case: thin plate and a thicker part behind
    m.box((w + 2 * edge - 0.002, h + 2 * edge - 0.002, 0.016), (0, cy, z - 0.018), "PlasticBlack", 0.005, segments=4)
    m.box((0.50, 0.24, 0.030), (0, cy - 0.03, z - 0.038), "PlasticBlack", 0.012, segments=4)
    for i in range(24):
        m.box((0.010, 0.030, 0.002), (-0.20 + i * 0.0174, cy + 0.055, z - 0.0531), "Void", 0.0008)
    m.box((0.020, 0.003, 0.0015), (0.30, cy - h / 2 - edge / 2, z + front), "GlowGreen", 0.0004)
    m.box((0.0010, 0.0035, 0.0006), (0, cy - h / 2 - edge / 2, z + front), "PlasticGrey", 0)
    for i in range(4):
        m.box((0.014, 0.004, 0.006), (0.18 + i * 0.022, cy - h / 2 - edge - 0.0015, z - 0.004), "PlasticBlack", 0.0015)
    # stand
    m.box((0.11, 0.11, 0.012), (0, cy - 0.03, z - 0.058), "PaintBlack", 0.003)
    m.box((0.060, 0.36, 0.022), (0, 0.185, z - 0.080), "PaintBlack", 0.006, grain="y", segments=3)
    m.box((0.050, 0.060, 0.026), (0, cy - 0.03, z - 0.070), "PlasticBlack", 0.004)
    m.ring(0.018, 0.003, (0, 0.12, z - 0.0685), "PlasticGrey", "z", 28, 8)
    outline = []
    for sx, sy in ((1, 1), (-1, 1), (-1, -1), (1, -1)):
        for step in range(7):
            a = math.radians({(1, 1): 0, (-1, 1): 90, (-1, -1): 180, (1, -1): 270}[(sx, sy)] + step * 15)
            outline.append((sx * (0.125 - 0.025) + math.cos(a) * 0.025, sy * (0.095 - 0.025) + math.sin(a) * 0.025))
    m.extrude([(a, b - 0.05) for a, b in outline], 0.007, (0, 0.0050, 0), "PaintBlack", "y")
    m.extrude([(a * 0.96, b * 0.96 - 0.05) for a, b in outline], 0.003, (0, 0.0015, 0), "Rubber", "y")
    # cables
    m.tube(curve([(-0.06, cy - 0.12, z - 0.052), (-0.06, cy - 0.17, z - 0.085), (-0.02, 0.10, z - 0.105), (-0.02, 0.012, z - 0.14)], 8), 0.0035, "Rubber", 8)
    m.tube(curve([(0.06, cy - 0.12, z - 0.052), (0.06, cy - 0.17, z - 0.085), (0.02, 0.10, z - 0.105), (0.05, 0.010, z - 0.13), (0.12, 0.006, z - 0.14)], 8), 0.0045, "PlasticBlack", 8)
    m.finish("Monitor")


def keyboard():
    """Origin: middle of the bottom. Letters from keyboard.png on the material Keycaps."""
    m = Model()
    w, d = KEYBOARD_SIZE
    slope = 5.0
    with m.at((0, 0.0105, 0), (slope, 0, 0)):
        m.box((w, 0.012, d), (0, 0, 0), "PlasticBlack", 0.003, segments=3)
        m.box((w - 0.014, 0.001, d - 0.018), (0, 0.0060, 0), "Void", 0)
        for text, x, y, width, depth in KEYS:
            left, back = x - w / 2, y - d / 2
            row_height = 0.0095 + 0.0012 * abs((y - 0.07) / 0.03)
            low, top = 0.0062, 0.0062 + row_height
            inset, slip = 0.0022, 0.0008
            x1, x2, z1, z2 = left, left + width, back, back + depth
            b = 0.0009
            # key: slanted sides, rounded edge, slightly hollow top
            rings = [((x1, z1, x2, z2), low), ((x1 + inset - b * 0.3, z1 + slip, x2 - inset + b * 0.3, z2 - inset * 1.4), top - b),
                     ((x1 + inset + b, z1 + slip + b, x2 - inset - b, z2 - inset * 1.4 - b), top)]
            vertices = []
            for (ax, az, bx, bz), height in rings:
                c = 0.0012
                vertices += [(ax + c, height, bz), (bx - c, height, bz), (bx, height, bz - c), (bx, height, az + c), (bx - c, height, az), (ax + c, height, az), (ax, height, az + c), (ax, height, bz - c)]
            center = ((x1 + x2) / 2, top - 0.0006, (z1 + z2) / 2 - 0.0005)
            vertices.append(center)
            faces, uvs, wear = [], [], []

            def uv(point):
                return ((point[0] + w / 2) / w, 1 - (point[2] + d / 2) / (w * 384 / 1024))

            for ring in range(2):
                for i in range(8):
                    j = (i + 1) % 8
                    faces.append([ring * 8 + i, ring * 8 + j, ring * 8 + 8 + j, ring * 8 + 8 + i])
                    uvs.append([(0.999, 0.001)] * 4)
                    wear.append(1.0 if ring else 0.0)
            for i in range(8):
                face = [16 + i, 16 + (i + 1) % 8, 24]
                faces.append(face)
                uvs.append([uv(vertices[k]) for k in face])
                wear.append(0.0)
            m.raw(vertices, faces, "Keycaps", uvs, wear)
        for i in range(3):
            m.cylinder(0.0014, 0.0008, (w / 2 - 0.055 + i * 0.012, 0.0064, -d / 2 + 0.0055), "GlowGreen" if i == 0 else "PlasticGrey", "y", 10, 0)
    for x in (-0.18, 0.18):
        m.box((0.03, 0.010, 0.008), (x, 0.0055, -d / 2 + 0.012), "PlasticBlack", 0.002)
    m.tube(curve([(-0.05, 0.013, -d / 2 - 0.002), (-0.05, 0.010, -d / 2 - 0.05), (-0.08, 0.004, -d / 2 - 0.12), (-0.12, 0.004, -d / 2 - 0.24), (-0.10, 0.004, -d / 2 - 0.40)], 8), 0.0022, "Rubber", 8)
    m.finish("Keyboard", angle=50)


def mouse():
    """Origin: middle of the bottom, the front points to -z."""
    m = Model()
    rows, sides = 22, 28
    vertices, faces = [], []
    for i in range(rows + 1):
        t = i / rows
        z = -0.060 + 0.120 * t
        width = 0.0315 * (max(0.0, 1 - abs(2 * t - 1) ** 3.2)) ** 0.5 * (0.93 + 0.10 * t) + 0.0005
        height = 0.037 * (max(0.0, math.sin(math.pi * min(1, 0.10 + 0.90 * t ** 0.72)))) ** 0.62 * (1 if 0 < i < rows else 0.25) + 0.002
        for j in range(sides + 1):
            a = math.pi * j / sides
            c, s = math.cos(a), math.sin(a)
            vertices.append((math.copysign(abs(c) ** 0.75, c) * width, 0.002 + max(0, s) ** 0.62 * height, z))
    n = sides + 1
    for i in range(rows):
        for j in range(sides):
            faces.append([i * n + j, i * n + j + 1, (i + 1) * n + j + 1, (i + 1) * n + j])
    m.raw(vertices, faces, "PlasticBlack")
    for index in (0, rows):
        ring = [vertices[index * n + j] for j in range(n)]
        m.raw(ring, [list(range(n))[::-1] if index == 0 else list(range(n))], "PlasticBlack")

    def height_at(z, x=0.0):
        best = min(vertices, key=lambda v: (v[2] - z) ** 2 + (v[0] - x) ** 2)
        return best[1]

    m.tube([(0, height_at(z) + 0.0002, z) for z in [-0.052 + i * 0.004 for i in range(15)]], 0.0007, "Void", 6)
    m.cylinder(0.0105, 0.0072, (0, height_at(-0.034) - 0.0045, -0.034), "Rubber", "x", 28, 0.0015)
    m.box((0.007, 0.0016, 0.013), (0, height_at(-0.012) + 0.0003, -0.012), "PlasticGrey", 0.0007)
    for z in (-0.045, 0.045):
        m.box((0.03, 0.002, 0.008), (0, 0.001, z), "PlasticSmooth", 0.0005)
    m.tube(curve([(0, 0.010, -0.058), (0.004, 0.006, -0.085), (0.02, 0.0045, -0.16), (0.0, 0.004, -0.26), (-0.04, 0.004, -0.36)], 8), 0.0019, "Rubber", 8)
    m.finish("Mouse", angle=60)


def mouse_pad():
    m = Model()
    outline = []
    w, d, r = 0.13, 0.11, 0.012
    for cx, cy, start in ((w - r, d - r, 0), (-w + r, d - r, 90), (-w + r, -d + r, 180), (w - r, -d + r, 270)):
        for step in range(7):
            a = math.radians(start + step * 15)
            outline.append((cx + math.cos(a) * r, cy + math.sin(a) * r))
    m.extrude(outline, 0.0022, (0, 0.0016, 0), "FabricDark", "y")
    m.extrude([(a * 0.995, b * 0.995) for a, b in outline], 0.0010, (0, 0.0005, 0), "Rubber", "y")
    m.tube([(a, 0.0022, b) for a, b in outline], 0.0011, "PlasticBlue", 6, True)
    m.finish("MousePad", angle=50)


# ---------- packages ----------

BOX = (0.45, 0.25, 0.35)


def package_closed():
    from clutter import carton
    m = Model()
    w, h, d = BOX
    carton(m, (w, h - 0.004, d), (0, 0, 0), 0, ("shipping", 0.155, 0.111, 0.11, 0.01))
    m.label("fragile", (0.21, 0.060), (-0.09, h / 2 - 0.05, d / 2 + 0.0012), (0, 0, 2))
    m.label("shipping", (0.155, 0.111), (0.10, h + 0.0022, 0.09), (-90, 0, 3))
    m.finish("Package")


def package_open():
    m = Model()
    w, h, d = BOX
    t = 0.004
    for side in (-1, 1):
        m.box((t, h, d), (side * (w / 2 - t / 2), h / 2, 0), "Cardboard", 0.001, grain="y")
        m.box((w - 2 * t, h, t), (0, h / 2, side * (d / 2 - t / 2)), "Cardboard", 0.001, grain="y")
        with m.at((side * (w / 2 - 0.001), h, 0), (0, 0, side * -124)):
            m.box((t, d * 0.48, d - 0.01), (0, d * 0.24, 0), "Cardboard", 0.001, grain="y")
        with m.at((0, h, side * (d / 2 - 0.001)), (side * (112 if side > 0 else 131), 0, 0)):
            m.box((w - 0.01, d * 0.48, t), (0, d * 0.24, 0), "Cardboard", 0.001, grain="y")
            m.box((w - 0.012, 0.024, 0.0008), (0, d * 0.48 - 0.012, side * (t / 2 + 0.0005)), "Tape", 0, grain="x")
    m.box((w - 2 * t, t, d - 2 * t), (0, t / 2 + 0.001, 0), "CardboardDark", 0)
    m.label("shipping", (0.155, 0.111), (0.11, h / 2 + 0.01, d / 2 + 0.0008))
    m.label("fragile", (0.21, 0.060), (-0.09, h / 2 - 0.05, d / 2 + 0.0008), (0, 0, 2))
    # foam and packing chips
    import random
    rnd = random.Random(4)
    m.box((w - 0.02, 0.05, d - 0.02), (0, 0.032, 0), "Foam", 0.006)
    for i in range(95):  # packing chips
        center = Vector((rnd.uniform(-w / 2 + 0.03, w / 2 - 0.03), 0.066 + rnd.uniform(0, 0.030), rnd.uniform(-d / 2 + 0.03, d / 2 - 0.03)))
        a, b = rnd.uniform(0, 6.28), rnd.uniform(-0.5, 0.5)
        along = Vector((math.cos(a) * math.cos(b), math.sin(b), math.sin(a) * math.cos(b)))
        across = along.cross(Vector((0, 1, 0))).normalized() * rnd.choice((-1, 1))
        points = [center + along * (t * 0.017) + across * (0.009 * (1 - t * t)) for t in (-1, -0.92, -0.6, 0, 0.6, 0.92, 1)]
        m.tube(points, [0.003, 0.0065, 0.0085, 0.0085, 0.0085, 0.0065, 0.003], "Paper", 9)
    m.finish("Package")


# ---------- cooling ----------

def blades(name, position, radius, hub, count, mat, pitch=32, depth=0.03, clockwise=1, hub_mat=None, axis_rotation=None):
    """Turning part as own object. Turns around local y. Origin = axis. Built lying, turned by the node."""
    m = Model()
    m.lathe([(0, -depth * 0.55), (hub * 0.96, -depth * 0.55), (hub, -depth * 0.5), (hub, depth * 0.35), (hub * 0.85, depth * 0.55), (0, depth * 0.65)], (0, 0, 0), hub_mat or mat, "y", 28)
    for i in range(count):
        base = i / count * 2 * math.pi
        rows, columns = 8, 7
        top_v, faces = [], []
        for r in range(rows + 1):
            t = r / rows
            distance = hub * 0.9 + (radius - hub * 0.9) * t
            chord = (2 * math.pi / count) * (0.62 + 0.18 * math.sin(t * math.pi)) * (1 - 0.25 * t ** 4)
            sweep = 0.35 * t * t
            for c in range(columns + 1):
                s = c / columns - 0.5
                a = base + sweep + s * chord
                y = clockwise * s * depth * 1.6 * (1 - 0.35 * t) + 0.004 * math.cos(s * math.pi)
                top_v.append((math.sin(a) * distance, y, math.cos(a) * distance))
        n = columns + 1
        for r in range(rows):
            for c in range(columns):
                faces.append([r * n + c, (r + 1) * n + c, (r + 1) * n + c + 1, r * n + c + 1])
        count_top = len(top_v)
        lower = [(x, y - 0.0018, z) for x, y, z in top_v]
        all_faces = faces + [[i2 + count_top for i2 in face][::-1] for face in faces]
        border = [c for c in range(n)] + [r * n + columns for r in range(1, rows + 1)] + [rows * n + c for c in range(columns - 1, -1, -1)] + [r * n for r in range(rows - 1, 0, -1)]
        for a, b in zip(border, border[1:] + border[:1]):
            all_faces.append([a, b, b + count_top, a + count_top])
        m.raw(top_v + lower, all_faces, mat)
    result = m.finish(name, (0, 0, 0), 45, False)
    from roomlib import TO_BLENDER, turn
    result.location = TO_BLENDER @ Vector(position)
    if axis_rotation:
        matrix = TO_BLENDER @ turn(axis_rotation) @ TO_BLENDER.inverted()
        result.rotation_mode = "QUATERNION"
        result.rotation_quaternion = matrix.to_quaternion()
    return result


def fan_guard(m, radius, depth, mat, rings=0, spokes=36, wire=0.0016):
    """Round wire basket around z, middle at the origin."""
    for side in (-1, 1):
        z = side * depth / 2
        for i in range(spokes):
            a = i / spokes * 2 * math.pi
            twist = 0.5 * side
            points = []
            for step in range(9):
                t = step / 8
                r = radius * (0.17 + 0.83 * t)
                b = a + twist * (1 - t) * 0.8
                bulge = z * (1 - t ** 5)
                points.append((math.cos(b) * r, math.sin(b) * r, bulge))
            m.tube(points, wire, mat, 5, caps=False)
        for r in (0.17, 0.55):
            m.ring(radius * r, wire * 1.3, (0, 0, z * (1 - r ** 5)), mat, "z", 48, 6)
        m.lathe([(0, 0.004), (radius * 0.16, 0.004), (radius * 0.175, 0), (radius * 0.175, -0.004)][::-1], (0, 0, z), mat, "z", 32, None if side > 0 else (0, 180, 0))
    m.ring(radius, wire * 2.6, (0, 0, 0), mat, "z", 72, 8)


def cooling_1():
    """Open vent in the wall. Origin: middle on the wall, faces +z."""
    m = Model()
    w, h = 0.40, 0.30
    for side in (-1, 1):
        m.box((w + 0.06, 0.034, 0.014), (0, side * (h / 2 + 0.013), 0.007), "PaintGrey", 0.003, grain="x")
        m.box((0.034, h, 0.014), (side * (w / 2 + 0.013), 0, 0.007), "PaintGrey", 0.003, grain="y")
        for sy in (-1, 1):
            m.screw((side * (w / 2 + 0.013), sy * (h / 2 + 0.013), 0.014), None, 0.005)
        m.box((0.004, h, 0.04), (side * (w / 2 - 0.002), 0, 0.020), "Galvanised", 0.001)
    m.box((w, h, 0.002), (0, 0, 0.0015), "Void", 0)
    # grid behind, open slats in front
    for i in range(20):
        m.cylinder(0.0011, h, (-w / 2 + 0.01 + i * 0.02, 0, 0.006), "Steel", "y", 5, 0)
    for i in range(15):
        m.cylinder(0.0011, w, (0, -h / 2 + 0.01 + i * 0.02, 0.007), "Steel", "x", 5, 0)
    for i in range(6):
        m.box((w - 0.012, 0.0022, 0.050), (0, -h / 2 + 0.028 + i * 0.049, 0.036), "PaintGrey", 0.0008, (28, 0, 0), grain="x")
    m.cylinder(0.003, h - 0.05, (w / 2 - 0.03, 0, 0.060), "Steel", "y", 8)
    m.tube(curve([(w / 2 - 0.03, -h / 2 + 0.03, 0.060), (w / 2 - 0.03, -h / 2 - 0.10, 0.058), (w / 2 - 0.028, -h / 2 - 0.42, 0.030)], 6), 0.0014, "Steel", 5)
    m.lathe([(0, -0.02), (0.006, -0.018), (0.008, 0), (0.004, 0.018), (0, 0.02)], (w / 2 - 0.028, -h / 2 - 0.44, 0.030), "PlasticRed", "y", 14)
    m.finish("Vent")


def cooling_2():
    """Fan on a stand. Origin: middle of the foot, blows to +z."""
    m = Model()
    m.lathe([(0, 0), (0.19, 0), (0.195, 0.006), (0.185, 0.018), (0.10, 0.034), (0.035, 0.046), (0.030, 0.07), (0, 0.07)], (0, 0, 0), "PaintCream", "y", 48)
    m.cylinder(0.016, 0.62, (0, 0.36, 0), "Chrome", "y", 24)
    m.lathe([(0, 0), (0.021, 0), (0.023, 0.01), (0.023, 0.10), (0.018, 0.115), (0, 0.115)], (0, 0.60, 0), "PlasticBlack", "y", 24)
    m.cylinder(0.011, 0.36, (0, 0.86, 0), "Chrome", "y", 20)
    head = (0, 1.12, 0)
    with m.at(head, (-6, 0, 0)):
        m.box((0.05, 0.10, 0.06), (0, -0.065, -0.085), "PaintCream", 0.012, segments=3)
        m.lathe([(0, -0.09), (0.040, -0.085), (0.058, -0.06), (0.062, 0.0), (0.058, 0.035), (0.03, 0.045), (0, 0.045)], (0, 0, -0.090), "PaintCream", "z", 36)
        for i in range(10):
            a = i / 10 * 2 * math.pi
            m.box((0.004, 0.018, 0.003), (math.sin(a) * 0.045, math.cos(a) * 0.045, -0.168), "Void", 0, (0, 0, -math.degrees(a)))
        m.cylinder(0.007, 0.03, (0, 0.070, -0.10), "PlasticBlack", "y", 14)
        with m.at((0, 0, 0.015)):
            fan_guard(m, 0.215, 0.115, "Chrome", spokes=40)
        m.label("box_fan", (0.05, 0.020), (0, 0, 0.0765), None, "Labels", (0.05, 0.80, 0.9, 0.18))
    m.box((0.065, 0.13, 0.04), (0, 0.80, 0.022), "PaintCream", 0.008, segments=3)
    for i in range(4):
        m.box((0.045, 0.014, 0.010), (0, 0.845 - i * 0.022, 0.045), "PlasticRed" if i == 0 else "PlasticWhite", 0.003)
    m.tube(curve([(0, 0.02, -0.19), (-0.02, 0.005, -0.25), (-0.12, 0.005, -0.33), (-0.10, 0.005, -0.42), (0.0, 0.005, -0.47)], 8), 0.0035, "PlasticWhite", 8)
    m.finish("Stand")
    blades("Fan_1", (0, 1.12 + 0.0016, 0.015), 0.195, 0.042, 4, "PlasticBlue", depth=0.05, axis_rotation=(84, 0, 0))


def cooling_3():
    """Air conditioner. Origin: middle of the back on the wall, faces +z."""
    m = Model()
    w, h, d = 0.86, 0.29, 0.21
    outline = [(0.0, -h / 2), (0.13, -h / 2), (0.175, -h / 2 + 0.035)]
    outline += [(d - 0.04 + math.cos(a) * 0.04, -h / 2 + 0.105 + math.sin(a) * 0.04) for a in [math.radians(x) for x in (-40, -20, 0)]]
    outline += [(d - 0.045 + math.cos(a) * 0.045, h / 2 - 0.045 + math.sin(a) * 0.045) for a in [math.radians(x) for x in (0, 18, 36, 54, 72, 90)]]
    outline += [(0.0, h / 2)]
    m.extrude(outline, w - 0.02, (0, 0, 0), "PlasticWhite", "x")
    smaller = [(a * 0.985, b * 0.985) for a, b in outline]
    for side in (-1, 1):
        m.extrude(smaller, 0.012, (side * (w / 2 - 0.005), 0, 0), "PlasticWhite", "x")
    m.box((w - 0.03, 0.0025, 0.003), (0, -0.038, d), "PlasticGrey", 0.0008)
    # air outlet with slats
    m.box((w - 0.10, 0.052, 0.004), (0, -h / 2 + 0.030, 0.158), "Void", 0, (43, 0, 0))
    with m.at((0, -h / 2 + 0.020, 0.172), (52, 0, 0)):
        m.box((w - 0.11, 0.0035, 0.055), (0, 0, 0.005), "PlasticWhite", 0.0015, grain="x")
    for i in range(13):
        m.box((0.002, 0.040, 0.018), (-0.35 + i * 0.0583, -h / 2 + 0.032, 0.150), "PlasticGrey", 0.0005, (43, 0, 0))
    for i in range(34):
        m.box((0.016, 0.002, 0.10), (-0.38 + i * 0.023, h / 2 + 0.0003, 0.09), "Void", 0)
    m.box((0.060, 0.020, 0.0016), (0.34, -0.075, d + 0.0002), "PlasticSmooth", 0.0006)
    m.box((0.004, 0.004, 0.0012), (0.325, -0.075, d + 0.0010), "GlowGreen", 0.0003)
    m.box((0.004, 0.004, 0.0012), (0.340, -0.075, d + 0.0010), "GlowCyan", 0.0003)
    m.label("cooler", (0.075, 0.0121), (-0.34, 0.04, d + 0.0006), None, "Labels", (0.12, 0.45, 0.76, 0.46))
    # insulated pipes to the wall
    for i, r in enumerate((0.016, 0.012)):
        m.tube(rounded([(w / 2 - 0.02, -0.09 - i * 0.032, 0.03), (w / 2 + 0.09, -0.09 - i * 0.032, 0.03), (w / 2 + 0.09, 0.28 - i * 0.05, 0.03)][: 2] + [(w / 2 + 0.10 + i * 0.035, -0.09 - i * 0.032, 0.03), (w / 2 + 0.10 + i * 0.035, -0.09 - i * 0.032, -0.02)], 0.03), r, "PaintWhite", 12)
    m.lathe([(0.055, 0.0), (0.055, 0.004), (0.030, 0.007), (0.02, 0.007)], (w / 2 + 0.118, -0.106, 0.0), "PlasticWhite", "z", 28)
    m.finish("AirConditioner")


def cooling_4():
    """Ventilation pipe under the ceiling along z, 4.1 m. Origin: middle of its axis at the end at the back wall."""
    m = Model()
    r, length = 0.155, 4.10
    pieces = 4
    for i in range(pieces):
        start, end = i * length / pieces, (i + 1) * length / pieces
        if i == 1:
            continue
        # spiral seam pipe
        m.lathe([(r, start + 0.02), (r, end - 0.02)], (0, 0, 0), "Galvanised", "z", 48)
        points = []
        turns = 8
        for step in range(turns * 32 + 1):
            t = step / (turns * 32)
            a = t * turns * 2 * math.pi
            points.append((math.cos(a) * r, math.sin(a) * r, start + 0.03 + (end - start - 0.06) * t))
        m.tube(points, 0.0022, "Galvanised", 5)
    for i in range(pieces + 1):
        z = min(length - 0.012, max(0.012, i * length / pieces))
        m.lathe([(r - 0.002, -0.026), (r + 0.004, -0.026), (r + 0.004, -0.004), (r + 0.016, -0.004), (r + 0.016, 0.004), (r + 0.004, 0.004), (r + 0.004, 0.026), (r - 0.002, 0.026)], (0, 0, z), "Galvanised", "z", 48)
        for k in range(8):
            a = (k + 0.5) / 8 * 2 * math.pi
            m.screw((math.cos(a) * (r + 0.011), math.sin(a) * (r + 0.011), z + 0.004), None, 0.0055, "Steel", True)
    # wall plate
    m.box((0.40, 0.40, 0.008), (0, 0, 0.004), "Galvanised", 0.002)
    # fan section with motor box
    start, end = length / pieces, 2 * length / pieces
    middle = (start + end) / 2
    m.lathe([(r, start + 0.02), (r + 0.002, start + 0.05), (r + 0.030, start + 0.12), (r + 0.030, end - 0.12), (r + 0.002, end - 0.05), (r, end - 0.02)], (0, 0, 0), "PaintBlue", "z", 48)
    for z in (start + 0.13, end - 0.13):
        m.ring(r + 0.030, 0.005, (0, 0, z), "PaintBlue", "z", 48, 8)
    m.box((0.05, 0.13, 0.20), (-r - 0.050, 0, middle), "PaintGrey", 0.006, segments=3)
    m.label("cooler", (0.15, 0.040), (-r - 0.0758, 0.02, middle), (0, -90, 0))
    m.box((0.002, 0.006, 0.006), (-r - 0.0758, -0.045, middle + 0.07), "GlowGreen", 0.0005)
    m.tube(curve([(-r - 0.05, 0.06, middle), (-r - 0.05, 0.16, middle), (-r - 0.03, 0.225, middle)], 6), 0.005, "Rubber", 8)
    # hangers
    for z in (0.62, 1.72, 2.9, 3.75):
        m.lathe([(r + 0.0045, -0.014), (r + 0.007, -0.014), (r + 0.007, 0.014), (r + 0.0045, 0.014)] if not 1.0 < z < 2.05 else [(r + 0.0305, -0.014), (r + 0.033, -0.014), (r + 0.033, 0.014), (r + 0.0305, 0.014)], (0, 0, z), "Steel", "z", 48)
        m.tube([(0, r, z), (0, 0.338, z)], 0.004, "Steel", 8)
        m.box((0.05, 0.004, 0.05), (0, 0.336, z), "Steel", 0.001)
    # outlets: two grilles at the side, open end with grid and visible fan
    for z in (2.42, 3.35):
        for side in (-1, 1):
            with m.at((side * (r - 0.004), -0.035, z), (0, side * 90, 0)):
                m.box((0.34, 0.12, 0.022), (0, 0, 0.004), "Galvanised", 0.003, grain="x")
                m.box((0.30, 0.085, 0.004), (0, 0, 0.0145), "Void", 0)
                for i in range(14):
                    m.box((0.0022, 0.085, 0.014), (-0.14 + i * 0.0215, 0, 0.019), "Galvanised", 0.0005, (0, 30, 0))
    m.lathe([(r - 0.003, length - 0.02), (r - 0.003, length - 0.30)], (0, 0, 0), "SteelDark", "z", 48)
    m.cylinder(r - 0.003, 0.003, (0, 0, length - 0.30), "Void", "z", 40, 0)
    for i in range(1, 7):
        m.ring(i * 0.0235, 0.0014, (0, 0, length + 0.002), "Steel", "z", 40, 5)
    for a in range(4):
        m.box((2 * r - 0.01, 0.004, 0.003), (0, 0, length + 0.0), "Steel", 0.001, (0, 0, a * 45))
    m.finish("Pipe")
    blades("Fan_1", (0, 0, length - 0.12), r - 0.012, 0.04, 7, "SteelDark", depth=0.06, axis_rotation=(90, 0, 0))


def cooling_5():
    """Liquid cooling unit with pipes. Origin: middle of the bottom, back 0.02 m in front of the wall, front +z. Pipes go into the wall at x = +0.95."""
    m = Model()
    w, h, d = 0.62, 1.25, 0.46
    m.box((w, 0.06, d - 0.02), (0, 0.045, 0), "PaintBlack", 0.004)
    for sx in (-1, 1):
        for sz in (-1, 1):
            m.cylinder(0.024, 0.016, (sx * (w / 2 - 0.05), 0.008, sz * (d / 2 - 0.05)), "Rubber", "y", 20)
    # case: sides, back, top, front as frame with openings for two fans
    for side in (-1, 1):
        m.box((0.004, h - 0.08, d), (side * (w / 2 - 0.002), 0.075 + (h - 0.08) / 2, 0), "PaintWhite", 0.0015, grain="y")
        for i in range(10):
            m.box((0.003, 0.010, 0.26), (side * (w / 2 + 0.0002), 0.18 + i * 0.026, 0), "Void", 0.0008)
    m.box((w, 0.006, d), (0, h - 0.004, 0), "PaintWhite", 0.002)
    m.box((w - 0.008, h - 0.08, 0.004), (0, 0.075 + (h - 0.08) / 2, -d / 2 + 0.002), "PaintWhite", 0.001)
    front = d / 2
    fan_r = 0.200
    centers = [(0, 0.98), (0, 0.545)]
    # front plate with two round holes, made of ring sectors
    bottom, top = 0.325, h - 0.005
    for (cx, cy), (y1, y2) in zip(centers, ((0.7625, top), (bottom, 0.7625))):
        steps = 48
        vertices, faces = [], []
        for i in range(steps):
            a = i / steps * 2 * math.pi + math.pi / steps
            c, s = math.cos(a), math.sin(a)
            scale = min((w / 2 - 0.002) / max(abs(c), 1e-6), ((y2 - cy) if s > 0 else (cy - y1)) / max(abs(s), 1e-6))
            vertices += [(cx + c * fan_r, cy + s * fan_r, front), (cx + c * scale, cy + s * scale, front), (cx + c * fan_r, cy + s * fan_r, front - 0.03)]
        for i in range(steps):
            j = (i + 1) % steps
            faces.append([i * 3, i * 3 + 1, j * 3 + 1, j * 3])
            faces.append([i * 3 + 2, i * 3, j * 3, j * 3 + 2])
        m.raw(vertices, faces, "PaintWhite")
        m.ring(fan_r + 0.004, 0.0045, (cx, cy, front + 0.001), "PlasticBlack", "z", 64, 8)
        for r in [0.03 + 0.0185 * k for k in range(10)]:
            m.ring(r, 0.0013, (cx, cy, front + 0.004), "Steel", "z", 48, 5)
        for a in range(3):
            m.box((2 * fan_r, 0.005, 0.003), (cx, cy, front + 0.002), "Steel", 0.001, (0, 0, a * 60 + 30))
        m.lathe([(0, 0.003), (0.030, 0.003), (0.032, 0)][::-1], (cx, cy, front + 0.004), "PlasticBlack", "z", 28)
    # radiator behind the fans
    m.box((w - 0.03, h - 0.36, 0.004), (0, 0.76, front - 0.135), "Void", 0)
    for i in range(110):
        m.box((0.0010, h - 0.38, 0.03), (-w / 2 + 0.025 + i * 0.00523, 0.76, front - 0.115), "Steel", 0)
    for i in range(16):
        m.box((w - 0.04, 0.004, 0.024), (0, 0.34 + i * 0.056, front - 0.108), "Copper", 0.001)
    # lower part: control field, pump, gauges
    m.box((w - 0.004, 0.245, 0.004), (0, 0.200, front - 0.002), "PaintGrey", 0.0015)
    m.label("cooler", (0.26, 0.0696), (-0.14, 0.255, front + 0.0006))
    m.box((0.12, 0.05, 0.004), (0.20, 0.265, front + 0.001), "PlasticSmooth", 0.001)
    for i in range(4):
        m.box((0.014, 0.022, 0.001), (0.166 + i * 0.020, 0.268, front + 0.0034), "GlowCyan", 0.0004)
    for i, mat in enumerate(("GlowGreen", "PlasticRed", "PlasticBlack")):
        m.lathe([(0.017, 0), (0.017, 0.004), (0.012, 0.005), (0.012, 0.010), (0.010, 0.012), (0, 0.012)], (0.15 + i * 0.05, 0.195, front), mat if i else "PlasticGreen", "z", 24, mats={0: "Steel", 1: "Steel"})
    for i in range(2):
        with m.at((-0.20 + i * 0.12, 0.155, front)):
            m.lathe([(0.044, 0), (0.044, 0.016), (0.041, 0.020), (0.038, 0.018), (0.038, 0.010)], (0, 0, 0), "Chrome", "z", 36)
            m.label("gauge", (0.0730, 0.0730), (0, 0, 0.0100))
            m.box((0.0022, 0.030, 0.0010), (0.004 - i * 0.012, 0.010, 0.0120), "PlasticRed", 0, (0, 0, -18 + i * 50))
            m.cylinder(0.004, 0.003, (0, 0, 0.0125), "PlasticBlack", "z", 14)
    for sx in (-1, 1):
        for y in (0.10, 0.31, 0.7625, 1.22):
            m.screw((sx * (w / 2 - 0.014), y, front), None, 0.0045)
    # pipes: feed (blue insulation) and return (red), over the top to the right wall
    for i, mat in enumerate(("PlasticBlue", "PlasticRed")):
        x = 0.14 + i * 0.10
        y = h + 0.16 + i * 0.075
        line = rounded([(x, h - 0.01, -0.12), (x, y, -0.12), (x, y, -d / 2 + 0.03), (0.95 + i * 0.06, y, -d / 2 + 0.03), (0.95 + i * 0.06, y, -d / 2 - 0.05)], 0.028, 6)
        m.tube(line, 0.0165, "Foam", 14)
        for at, axis in (((x, h + 0.035, -0.12), "y"), ((0.45, y, -d / 2 + 0.03), "x"), ((0.80, y, -d / 2 + 0.03), "x")):
            m.lathe([(0.0168, -0.012), (0.0182, -0.012), (0.0182, 0.012), (0.0168, 0.012)], at, mat, axis, 20)
        m.lathe([(0.019, 0), (0.030, 0), (0.030, 0.006), (0.024, 0.010), (0.024, 0.024), (0.017, 0.026)], (x, h - 0.001, -0.12), "Brass", "y", 6)
        m.lathe([(0.017, -0.018), (0.026, -0.018), (0.026, 0.018), (0.017, 0.018)], (0.60, y, -d / 2 + 0.03), "Brass", "x", 8)
        m.cylinder(0.006, 0.035, (0.60, y + 0.032, -d / 2 + 0.03), "Brass", "y", 12)
        m.box((0.075, 0.006, 0.014), (0.622, y + 0.052, -d / 2 + 0.03), mat, 0.0025)
        m.lathe([(0.042, 0), (0.042, 0.003), (0.026, 0.006), (0.0166, 0.006)], (0.95 + i * 0.06, y, -0.2595), "PlasticWhite", "z", 28)
        for px in (0.38, 0.88):
            m.lathe([(0.0170, -0.008), (0.021, -0.008), (0.021, 0.008), (0.0170, 0.008)], (px, y, -d / 2 + 0.03), "Galvanised", "x", 20)
            m.box((0.012, 0.012, 0.045), (px, y, -d / 2 + 0.000), "Galvanised", 0.001)
    m.finish("Unit")
    for i, (cx, cy) in enumerate(centers):
        blades(f"Fan_{i + 1}", (cx, cy, front - 0.050), 0.188, 0.055, 7, "PlasticBlack", depth=0.055, axis_rotation=(90, 0, 0))


MODELS = {"monitor": monitor, "keyboard": keyboard, "mouse": mouse, "mouse_pad": mouse_pad, "package_closed": package_closed, "package_open": package_open,
          "cooling_1": cooling_1, "cooling_2": cooling_2, "cooling_3": cooling_3, "cooling_4": cooling_4, "cooling_5": cooling_5}

if __name__ == "__main__":
    wanted = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    for name, build in MODELS.items():
        if not wanted or name in wanted:
            reset()
            build()
            export(name)
