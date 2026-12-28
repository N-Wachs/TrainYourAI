"""Things lying around in the garage, at their final place. Used by make_room.py."""
import math
import random

from mathutils import Vector

from roomlib import Model, curve, rounded

W, D = 3.0, 3.5


def carton(m, size, position, angle=0, label=None, mat="Cardboard", tape=True, open_flaps=False):
    """Cardboard box standing on position."""
    w, h, d = size
    with m.at(position, (0, angle, 0)):
        if open_flaps:
            t = 0.004
            for side in (-1, 1):
                m.box((t, h, d), (side * (w / 2 - t / 2), h / 2, 0), mat, 0.001, grain="y")
                m.box((w, h, t), (0, h / 2, side * (d / 2 - t / 2)), mat, 0.001, grain="y")
                with m.at((side * w / 2, h, 0), (0, 0, side * -118)):
                    m.box((t, d * 0.45, d - 0.01), (0, d * 0.225, 0), mat, 0.001, grain="y")
                with m.at((0, h, side * d / 2), (side * 125, 0, 0)):
                    m.box((w - 0.01, d * 0.45, t), (0, d * 0.225, 0), mat, 0.001, grain="y")
            m.box((w - 0.01, t, d - 0.01), (0, t, 0), mat, 0)
        else:
            m.box((w, h, d), (0, h / 2, 0), mat, 0.004, grain="y")
            # flaps meet in the middle
            for side in (-1, 1):
                m.box((w - 0.004, 0.003, d / 2 - 0.003), (0, h + 0.001, side * d / 4), mat, 0.001, grain="z")
            if tape:
                m.box((w + 0.002, 0.0008, 0.05), (0, h + 0.0030, 0), "Tape", 0, grain="x")
                for side in (-1, 1):
                    m.box((0.0008, 0.09, 0.05), (side * (w / 2 + 0.0006), h - 0.042, 0), "Tape", 0, grain="y")
        if label:
            name, lw, lh, dx, dy = label
            m.label(name, (lw, lh), (dx, h / 2 + dy, d / 2 + 0.0012), None, "LabelsBox" if name == "box_moving" else "Labels")


def paint_can(m, position, radius, height, label, angle=0, dripping=True, lying=False):
    with m.at(position, (0, angle, 90 if lying else 0)):
        m.lathe([(0, 0.004), (radius - 0.006, 0.004), (radius - 0.003, 0.0), (radius, 0.003), (radius, 0.008), (radius - 0.002, 0.012), (radius - 0.002, height - 0.016),
                 (radius, height - 0.012), (radius + 0.0015, height - 0.006), (radius, height), (radius - 0.004, height), (radius - 0.006, height - 0.006),
                 (radius * 0.80, height - 0.006), (radius * 0.78, height - 0.003), (radius * 0.66, height - 0.003), (radius * 0.64, height - 0.007), (0, height - 0.007)],
                (0, 0, 0), "Steel", "y", 36, uv_label=(5, label))
        side = radius + 0.001
        for sign in (-1, 1):
            m.cylinder(0.009, 0.006, (sign * side, height * 0.80, 0), "Steel", "x", 14)
        arc = [(math.cos(a) * (side + 0.004), height * 0.80 - math.sin(a) * height * 0.55, math.sin(a) * (radius * 0.35) + radius * 0.0)
               for a in [i / 14 * math.pi for i in range(15)]]
        arc = [(x, y, z + (radius * 0.98 if 0 < i < 14 else 0) * math.sin(i / 14 * math.pi)) for i, (x, y, z) in enumerate(arc)]
        m.tube(arc, 0.0016, "Steel", 6)
        if dripping:
            for a, length in ((0.2, 0.06), (0.35, 0.035), (0.5, 0.08)):
                x, z = math.sin(a) * (radius - 0.001), math.cos(a) * (radius - 0.001)
                m.tube([(x, height - 0.012, z), (x, height - 0.012 - length, z)], [0.004, 0.0028], "PaintWhite", 6)


def jar(m, position, content, radius=0.036, height=0.10):
    rnd = random.Random(int(position[2] * 1000))
    with m.at(position):
        m.lathe([(0, 0.001), (radius - 0.004, 0.001), (radius, 0.006), (radius, height * 0.76), (radius * 0.82, height * 0.86), (radius * 0.82, height)], (0, 0, 0), "Glass", "y", 24)
        m.lathe([(0, 0.004), (radius - 0.004, 0.006), (radius - 0.003, height * 0.5), (radius * 0.5, height * 0.56), (0, height * 0.54)], (0, 0, 0), content, "y", 16)
        for _ in range(26):
            a, r = rnd.uniform(0, 6.28), rnd.uniform(0, radius * 0.72)
            m.cylinder(0.003, 0.018, (math.cos(a) * r, height * 0.55, math.sin(a) * r), content, "y", 6, 0.0005, (rnd.uniform(-80, 80), 0, rnd.uniform(-80, 80)))
        m.cylinder(radius * 0.90, 0.014, (0, height + 0.004, 0), rnd.choice(("PaintRed", "Steel", "PaintGreen")), "y", 28)


def toolbox(m, position, angle=0):
    """Steel tool box with fold-out trays, closed."""
    with m.at(position, (0, angle, 0)):
        w, h, d = 0.46, 0.20, 0.22
        m.box((w, h * 0.55, d), (0, h * 0.275 + 0.004, 0), "PaintRed", 0.006, grain="x")
        for side in (-1, 1):
            m.box((w - 0.004, h * 0.42, d / 2 - 0.004), (0, h * 0.77, side * d / 4), "PaintRed", 0.010, grain="x", segments=3)
            m.box((w + 0.004, 0.006, d / 2 - 0.02), (0, h * 0.555, side * d / 4), "PaintRed", 0.002, grain="x")
            for x in (-w / 2 - 0.004, w / 2 + 0.004):
                m.box((0.003, 0.014, 0.12), (x, h * 0.62, side * 0.055), "Steel", 0.001, (side * 35, 0, 0))
            m.tube(rounded([(-w * 0.36, h * 0.93, side * 0.02), (-w * 0.36, h * 1.32, side * 0.006), (w * 0.36, h * 1.32, side * 0.006), (w * 0.36, h * 0.93, side * 0.02)], 0.03), 0.0055, "Steel", 10)
        m.box((0.05, 0.035, 0.008), (0, h * 0.62, d / 2 + 0.003), "Steel", 0.002)
        m.label("toolbox", (0.24, 0.051), (-0.06, h * 0.30, d / 2 + 0.0012))
        for x in (-w / 2 + 0.03, w / 2 - 0.03):
            for z in (-d / 2 + 0.03, d / 2 - 0.03):
                m.cylinder(0.010, 0.006, (x, 0.003, z), "Rubber", "y", 10)


def crate(m, position, size=(0.42, 0.28, 0.32), angle=0, label=True):
    """Wooden crate of boards."""
    w, h, d = size
    with m.at(position, (0, angle, 0)):
        t = 0.014
        for sx in (-1, 1):
            for sz in (-1, 1):
                m.box((0.03, h - 0.004, 0.03), (sx * (w / 2 - t - 0.015), h / 2, sz * (d / 2 - t - 0.015)), "WoodRough", 0.002, grain="y")
        rows = 3
        bh = h / rows
        for i in range(rows):
            y = bh * (i + 0.5)
            for side in (-1, 1):
                m.box((w, bh - 0.012, t), (0, y, side * (d / 2 - t / 2)), "WoodRough", 0.002, grain="x")
                m.box((t, bh - 0.012, d - 2 * t - 0.001), (side * (w / 2 - t / 2), y, 0), "WoodRough", 0.002, grain="z")
                for x in (-w / 2 + 0.03, w / 2 - 0.03):
                    m.cylinder(0.003, 0.0012, (x, y, side * d / 2), "RustySteel", "z", 8, 0.0003)
        for i in range(4):
            m.box(((w - 2 * t) / 4 - 0.006, 0.010, d - 2 * t), (-w / 2 + t + (w - 2 * t) / 4 * (i + 0.5), 0.012, 0), "WoodRough", 0.001, grain="z")
        if label:
            m.label("crate", (min(0.22, w * 0.6), min(0.22, w * 0.6) * 0.357), (0, h / 2, d / 2 + 0.0008), None, "LabelsBox")


def tire(m, center, axis="y", rotation=None, radius=0.31, width=0.195, rim=True):
    """Car tyre with tread blocks, old steel rim."""
    half = width / 2
    inner = 0.195
    with m.at(center, rotation):
        profile = [(inner, -half * 0.62), (inner + 0.012, -half * 0.80), (inner + 0.05, -half * 0.98), (radius - 0.045, -half), (radius - 0.018, -half * 0.90),
                   (radius - 0.008, -half * 0.74), (radius - 0.008, -half * 0.42), (radius - 0.014, -half * 0.40), (radius - 0.014, -half * 0.34), (radius - 0.007, -half * 0.32),
                   (radius - 0.007, -half * 0.05), (radius - 0.014, -half * 0.03)]
        profile = profile + [(r, -h) for r, h in reversed(profile)]
        profile += [(inner - 0.004, half * 0.3), (inner - 0.004, -half * 0.3)]
        m.lathe(profile, (0, 0, 0), "Rubber", axis, 64, closed=True)
        place = {"y": lambda a, r, h: (math.sin(a) * r, h, math.cos(a) * r)}["y"]
        for i in range(52):
            a = i / 52 * 2 * math.pi
            for side in (-1, 1):
                m.box((0.022, half * 0.36, 0.010), place(a + side * 0.02, radius - 0.007, side * half * 0.58), "Rubber", 0.002, (0, math.degrees(a + side * 0.02), 0), segments=1)
                m.box((0.024, half * 0.28, 0.010), place(a + 0.06, radius - 0.006, side * half * 0.19), "Rubber", 0.002, (0, math.degrees(a + 0.06), 0), segments=1)
        for h in (-half, half):
            s = math.copysign(1, h)
            m.ring(inner + 0.055, 0.0018, (0, h * 0.985, 0), "Rubber", "y", 48, 5)
            m.ring(radius - 0.052, 0.0018, (0, h * 1.0, 0), "Rubber", "y", 48, 5)
        if rim:
            m.lathe([(0.194, half * 0.80), (0.200, half * 0.86), (0.196, half * 0.90), (0.180, half * 0.80), (0.174, half * 0.45), (0.150, half * 0.28), (0.125, half * 0.42),
                     (0.095, half * 0.50), (0.070, half * 0.34), (0.034, half * 0.34), (0.034, -half * 0.1), (0, -half * 0.1)], (0, 0, 0), "RustySteel", "y", 40)
            m.lathe([(0, -half * 0.12), (0.17, -half * 0.12), (0.18, -half * 0.8), (0.198, -half * 0.9)], (0, 0, 0), "RustySteel", "y", 32)
            for i in range(5):
                a = i / 5 * 2 * math.pi
                m.cylinder(0.0085, 0.004, (math.sin(a) * 0.056, half * 0.35, math.cos(a) * 0.056), "Void", "y", 12, 0)
            for i in range(10):
                a = (i + 0.5) / 10 * 2 * math.pi
                m.cylinder(0.011, 0.003, (math.sin(a) * 0.137, half * 0.355, math.cos(a) * 0.137), "Void", "y", 12, 0, (0, 0, 0))


def bucket(m, position, mat="PaintGrey", angle=0):
    with m.at(position, (0, angle, 0)):
        m.lathe([(0, 0.006), (0.098, 0.006), (0.100, 0.0), (0.104, 0.0), (0.106, 0.012), (0.138, 0.255), (0.144, 0.258), (0.144, 0.266), (0.137, 0.268), (0.134, 0.262),
                 (0.102, 0.016), (0, 0.014)], (0, 0, 0), "Galvanised", "y", 36)
        for h, r in ((0.075, 0.1140), (0.17, 0.1268)):
            m.ring(r + 0.001, 0.003, (0, h, 0), "Galvanised", "y", 36, 6)
        for side in (-1, 1):
            m.box((0.006, 0.045, 0.035), (side * 0.140, 0.225, 0), "Galvanised", 0.002)
        arc = [(math.cos(a) * 0.146, 0.232 + math.sin(a) * 0.05, math.sin(a) * 0.145) for a in [i / 16 * math.pi for i in range(17)]]
        m.tube(arc, 0.0028, "Steel", 6)
        # cloth in the bucket
        rnd = random.Random(5)
        for i in range(5):
            points = [(rnd.uniform(-0.07, 0.07), rnd.uniform(0.17, 0.25), rnd.uniform(-0.07, 0.07)) for _ in range(5)]
            m.tube(curve(points, 5), 0.022, "PaintCream" if i % 2 else "FabricDark", 8)


def broom(m, foot, top):
    foot, top = Vector(foot), Vector(top)
    direction = (top - foot).normalized()
    m.tube([foot + direction * 0.10, top], 0.0125, "WoodHandle", 12)
    m.cylinder(0.017, 0.07, foot + direction * 0.13, "PlasticRed", "y", 14)
    m.box((0.05, 0.035, 0.40), foot + Vector((0, 0.095, 0)), "WoodRough", 0.008, grain="z", segments=3)
    rnd = random.Random(9)
    for i in range(34):
        for j in range(4):
            x, z = (j - 1.5) * 0.011, -0.19 + i * 0.0115
            start = foot + Vector((x, 0.082, z))
            end = foot + Vector((x * 2.1 + rnd.uniform(-0.006, 0.006) + 0.004, 0.003, z * 1.05 + rnd.uniform(-0.006, 0.006)))
            m.tube([start, end], [0.0036, 0.0046], "Bristle", 5)


def jerrycan(m, position, angle=0, mat="PaintGreen"):
    with m.at(position, (0, angle, 0)):
        m.box((0.34, 0.44, 0.15), (0, 0.22, 0), mat, 0.030, grain="x", segments=4)
        for side in (-1, 1):
            m.box((0.25, 0.30, 0.006), (0, 0.21, side * 0.075), mat, 0.0029, grain="x")
            for angle2 in (38, -38):
                m.box((0.30, 0.020, 0.006), (0, 0.21, side * 0.0785), mat, 0.0029, (0, 0, angle2), grain="x")
        for z in (-0.042, 0, 0.042):
            m.tube(rounded([(-0.05, 0.435, z), (-0.05, 0.485, z), (0.12, 0.485, z), (0.12, 0.435, z)], 0.02), 0.008, mat, 10)
        m.cylinder(0.026, 0.045, (-0.125, 0.45, 0), mat, "y", 24, 0.003, (0, 0, 25))
        m.box((0.06, 0.012, 0.04), (-0.135, 0.478, 0), "Steel", 0.003, (0, 0, 25))


def bicycle(m, origin):
    """Racing bicycle hanging flat at the right wall, wheels in the y-z plane. origin = bottom bracket."""
    with m.at(origin):
        rear, front = Vector((0, 0.05, 0.42)), Vector((0, 0.05, -0.59))
        seat_top = Vector((0, 0.53, 0.165))
        head_top, head_bottom = Vector((0, 0.545, -0.375)), Vector((0, 0.415, -0.415))
        bracket = Vector((0, 0, 0))
        m.tube([bracket, seat_top], 0.0145, "PaintBike", 14)
        m.tube([bracket, head_bottom + Vector((0, 0.015, 0))], 0.0165, "PaintBike", 14)
        m.tube([seat_top - Vector((0, 0.03, 0.009)), head_top - Vector((0, 0.02, 0))], 0.0135, "PaintBike", 14)
        m.tube([head_bottom, head_top], 0.0185, "PaintBike", 16)
        for side in (-1, 1):
            off = Vector((side * 0.055, 0, 0))
            m.tube([bracket + Vector((side * 0.025, 0, 0.02)), rear + off], [0.010, 0.007], "PaintBike", 10)
            m.tube([seat_top + Vector((side * 0.012, -0.03, 0.006)), rear + off], [0.008, 0.006], "PaintBike", 10)
            fork_off = Vector((side * 0.048, 0, 0))
            crown = head_bottom - Vector((0, 0.02, 0.004))
            m.tube(curve([crown + Vector((side * 0.02, 0, 0)), crown + fork_off + Vector((0, -0.03, -0.006)), (crown + front) / 2 + fork_off + Vector((0, 0, 0.012)), front + fork_off], 5), 0.0085, "PaintBike", 10)
        m.cylinder(0.021, 0.074, bracket, "PaintBike", "x", 20)
        # wheels
        for hub in (rear, front):
            m.ring(0.334, 0.0125, hub, "Rubber", "x", 72, 8)
            m.lathe([(0.310, -0.008), (0.322, -0.010), (0.322, 0.010), (0.310, 0.008)], hub, "Chrome", "x", 72, closed=True)
            m.cylinder(0.014, 0.07, hub, "Chrome", "x", 16)
            m.cylinder(0.005, 0.135, hub, "Steel", "x", 10)
            for side in (-1, 1):
                m.cylinder(0.024, 0.004, hub + Vector((side * 0.030, 0, 0)), "Chrome", "x", 20, 0.001)
            for i in range(28):
                a = i / 28 * 2 * math.pi
                side = 1 if i % 2 else -1
                b = a + (0.75 if i % 4 < 2 else -0.75)
                start = hub + Vector((side * 0.030, math.sin(b) * 0.021, math.cos(b) * 0.021))
                end = hub + Vector((0, math.sin(a) * 0.312, math.cos(a) * 0.312))
                m.tube([start, end], 0.0011, "Steel", 4, caps=False)
        # cranks, chain, sprockets (the visible side is -x)
        x = -0.045
        m.lathe([(0.078, -0.002), (0.085, -0.002), (0.085, 0.002), (0.078, 0.002)], (x, 0, 0), "Steel", "x", 48, closed=True)
        for i in range(5):
            a = i / 5 * 360
            m.box((0.004, 0.08, 0.012), (x, math.cos(math.radians(a)) * 0.04, math.sin(math.radians(a)) * 0.04), "Steel", 0.001, (a, 0, 0))
        for side, sign in ((x - 0.014, 1), (0.055, -1)):
            m.box((0.012, 0.17, 0.022), (side, sign * 0.075 * 0.6, sign * 0.075 * 0.8), "Chrome", 0.004, (sign * 0 + 53, 0, 0))
            m.box((0.06, 0.018, 0.085), (side + (-0.04 if side < 0 else 0.0), sign * 0.150 * 0.6, sign * 0.150 * 0.8), "PlasticBlack", 0.004)
        for r, off in ((0.046, 0), (0.038, 0.004), (0.030, 0.008)):
            m.cylinder(r, 0.002, rear + Vector((x + 0.006 + off, 0, 0)), "Steel", "x", 28, 0.0005)
        m.tube([(x, 0.085, 0), rear + Vector((x + 0.006, 0.046, 0))], 0.0035, "RustySteel", 6)
        m.tube([(x, -0.085, 0), rear + Vector((x + 0.006, -0.09, -0.02)), rear + Vector((x + 0.006, -0.046, 0.0))], 0.0035, "RustySteel", 6)
        # saddle
        m.tube([seat_top, seat_top + Vector((0, 0.13, 0.035))], 0.0115, "Chrome", 12)
        top = seat_top + Vector((0, 0.145, 0.035))
        rows, columns = 16, 12
        vertices, faces = [], []
        for i in range(rows + 1):
            t = i / rows  # 0 = nose
            half_width = (0.016 + 0.054 * max(0.0, min(1.0, (t - 0.35) / 0.45)) ** 1.5) * (1 if 0 < i < rows else 0.35)
            crown = 0.030 * (1 if 0 < i < rows else 0.4)
            for j in range(columns + 1):
                a = math.pi * 1.12 * j / columns - math.pi * 0.06
                vertices.append(top + Vector((math.cos(a) * half_width, 0.004 + 0.012 * (2 * t - 1) ** 2 + math.sin(a) * crown, -0.14 + t * 0.27)))
        n = columns + 1
        for i in range(rows):
            for j in range(columns):
                faces.append([i * n + j, i * n + j + 1, (i + 1) * n + j + 1, (i + 1) * n + j])
            faces.append([i * n + columns, i * n, (i + 1) * n, (i + 1) * n + columns])
        faces.append(list(range(n))[::-1])
        faces.append([rows * n + j for j in range(n)])
        m.raw(vertices, faces, "PlasticBlack")
        for side in (-1, 1):
            m.tube(curve([top + Vector((side * 0.008, 0.002, -0.10)), top + Vector((side * 0.02, -0.022, -0.03)), top + Vector((side * 0.02, -0.022, 0.04)), top + Vector((side * 0.045, 0.004, 0.10))], 5), 0.0035, "Chrome", 8)
        # handle bar (drop bar turned flat to the wall) and stem
        stem = head_top + Vector((0, 0.035, 0.010))
        m.tube([head_top, stem], 0.012, "Chrome", 12)
        m.tube([stem, stem + Vector((0, 0.015, -0.09))], 0.012, "Chrome", 12)
        bar = stem + Vector((0, 0.015, -0.09))
        for side in (-1, 1):
            m.tube(curve([bar, bar + Vector((side * 0.05, 0, 0)), bar + Vector((side * 0.085, 0, -0.01)), bar + Vector((side * 0.09, -0.01, -0.07)), bar + Vector((side * 0.09, -0.07, -0.095)), bar + Vector((side * 0.09, -0.125, -0.05)), bar + Vector((side * 0.09, -0.13, 0.01))], 5),
                   0.0125, "FabricDark", 10)
        # hooks in the wall
    for dz in (-0.18, 0.02):
        y = origin[1] + 0.515
        z = origin[2] + dz
        m.box((0.012, 0.12, 0.04), (W - 0.006, y + 0.02, z), "PaintBlack", 0.002)
        m.tube(rounded([(W - 0.01, y - 0.018, z), (origin[0] - 0.035, y - 0.018, z), (origin[0] - 0.035, y + 0.02, z)], 0.015), 0.007, "Rubber", 10)


def battery(m, position, angle=0):
    with m.at(position, (0, angle, 0)):
        m.box((0.24, 0.155, 0.17), (0, 0.0775, 0), "PlasticBlack", 0.006)
        m.box((0.246, 0.02, 0.176), (0, 0.160, 0), "PlasticBlack", 0.004)
        for i in range(6):
            m.cylinder(0.011, 0.006, (-0.09 + i * 0.036, 0.172, 0.02), "PlasticYellow", "y", 16)
        for side, mat in ((-1, "PlasticRed"), (1, "PlasticBlue")):
            m.cylinder(0.009, 0.018, (side * 0.095, 0.179, -0.055), "Steel", "y", 16)
            m.ring(0.012, 0.003, (side * 0.095, 0.172, -0.055), mat, "y", 16, 6)


def spray_can(m, position, mat):
    with m.at(position):
        m.lathe([(0, 0.004), (0.028, 0.004), (0.032, 0), (0.0325, 0.005), (0.0325, 0.150), (0.031, 0.155), (0.020, 0.168), (0.014, 0.172), (0, 0.172)], (0, 0, 0), mat, "y", 28)
        m.lathe([(0.0275, 0.160), (0.0275, 0.196), (0.025, 0.199), (0, 0.199)], (0, 0, 0), mat if mat != "Steel" else "PlasticRed", "y", 24)
        m.lathe([(0.0328, 0.03), (0.0328, 0.125)], (0, 0, 0), "PaintWhite", "y", 28)


def left_side(place):
    """Content of the shelf at the left wall and what stands next to it."""
    m = Model()
    cx, cz, levels, length, depth = place
    floor, low, middle, high = levels
    top = 2.0
    # bottom: tool box, battery, paint
    toolbox(m, (cx + 0.05, floor, cz - 0.42), 86)
    battery(m, (cx + 0.02, floor, cz - 0.02), 80)
    paint_can(m, (cx + 0.05, floor, cz + 0.30), 0.118, 0.25, "paint_1", 70)
    paint_can(m, (cx + 0.06, floor, cz + 0.57), 0.086, 0.19, "paint_2", 120)
    # second: cartons and crate
    carton(m, (0.44, 0.27, 0.32), (cx + 0.01, low, cz - 0.46), 88, ("box_moving", 0.32, 0.21, 0, 0))
    crate(m, (cx + 0.02, low, cz + 0.03), (0.42, 0.24, 0.32), 91)
    with m.at((cx + 0.02, low + 0.03, cz + 0.03)):
        rnd = random.Random(12)
        for i, mat in enumerate(("PlasticBlack", "PlasticGrey", "Rubber", "PlasticBlue", "PlasticBlack")):
            points = [(rnd.uniform(-0.12, 0.12), 0.13 + rnd.uniform(0, 0.10) + 0.012 * i, rnd.uniform(-0.17, 0.17)) for _ in range(9)]
            m.tube(curve(points, 6, True), 0.0045 + 0.001 * (i % 3), mat, 7, True)
    paint_can(m, (cx + 0.03, low, cz + 0.40), 0.086, 0.19, "paint_3", 75)
    paint_can(m, (cx + 0.05, low, cz + 0.60), 0.086, 0.19, "paint_2", 95)
    paint_can(m, (cx + 0.035, low + 0.192, cz + 0.41), 0.055, 0.12, "paint_3", 40, False)
    # third: jars, spray cans, small boxes, radio
    for i, content in enumerate(("Steel", "Brass", "SteelDark", "RustySteel", "Steel")):
        jar(m, (cx + 0.10 - 0.015 * (i % 2), middle, cz - 0.66 + i * 0.085), content)
    for i, mat in enumerate(("PaintBlue", "PaintOrange", "Steel", "PaintGreen")):
        spray_can(m, (cx + 0.07 + 0.02 * (i % 2), middle, cz - 0.20 + i * 0.075), mat)
    for i, mat in enumerate(("PaintRed", "PaintYellow")):
        spray_can(m, (cx - 0.05, middle, cz - 0.16 + i * 0.085), mat)
    radio(m, (cx + 0.06, middle, cz + 0.38), 82)
    # top shelf boards: cartons
    carton(m, (0.40, 0.30, 0.34), (cx, high, cz - 0.50), 93, ("box_fan", 0.20, 0.20, -0.05, 0))
    carton(m, (0.36, 0.20, 0.30), (cx, high, cz - 0.08), 85, ("fragile", 0.18, 0.052, 0.05, 0.02), "CardboardDark")
    carton(m, (0.30, 0.15, 0.26), (cx + 0.01, high + 0.205, cz - 0.07), 101, ("shipping", 0.12, 0.085, 0.03, 0))
    for i in range(3):
        m.lathe([(0.018, -0.028), (0.052, -0.028), (0.052, 0.028), (0.018, 0.028)], (cx + 0.06, high + 0.028 + i * 0.057, cz + 0.22), "PlasticYellow" if i == 1 else "PlasticGrey", "y", 30, closed=True)
    carton(m, (0.34, 0.24, 0.30), (cx, high, cz + 0.52), 90, None, "Cardboard", True)
    # corner to the door: broom, bucket, crate
    crate(m, (-W + 0.30, 0, 3.05), (0.44, 0.30, 0.36), 78)
    crate(m, (-W + 0.29, 0.302, 3.07), (0.40, 0.24, 0.32), 97, False)
    with m.at((-W + 0.29, 0.33, 3.07)):
        for i in range(7):
            m.cylinder(0.030, 0.15, (-0.09 + 0.066 * (i % 4), 0.10, -0.06 + 0.10 * (i // 4)), "Glass", "y", 16, 0.006)
            m.cylinder(0.012, 0.075, (-0.09 + 0.066 * (i % 4), 0.21, -0.06 + 0.10 * (i // 4)), "Glass", "y", 12, 0.003)
    broom(m, (-2.02, 0, 3.26), (-2.06, 1.42, 3.485))
    return m


def radio(m, position, angle):
    with m.at(position, (0, angle, 0)):
        m.box((0.30, 0.17, 0.085), (0, 0.088, 0), "PaintCream", 0.012, segments=4)
        m.box((0.155, 0.13, 0.004), (-0.06, 0.088, 0.0425), "PlasticBlack", 0.002)
        for i in range(17):
            m.box((0.145, 0.003, 0.004), (-0.06, 0.030 + i * 0.0072, 0.0455), "PlasticGrey", 0.0008)
        m.box((0.095, 0.034, 0.003), (0.083, 0.135, 0.0425), "PaintWhite", 0.001)
        for i in range(14):
            m.box((0.0008, 0.010 if i % 2 else 0.018, 0.0006), (0.042 + i * 0.0063, 0.137, 0.0443), "PlasticBlack", 0)
        m.box((0.0015, 0.030, 0.001), (0.091, 0.135, 0.0446), "PlasticRed", 0)
        for x in (0.055, 0.11):
            m.cylinder(0.019, 0.016, (x, 0.070, 0.050), "PlasticBlack", "z", 28, 0.003)
            m.box((0.002, 0.012, 0.001), (x, 0.078, 0.0585), "PaintWhite", 0)
        m.tube([(0.12, 0.172, -0.02), (0.15, 0.55, -0.05)], 0.0018, "Chrome", 6)
        m.tube(rounded([(-0.12, 0.165, 0), (-0.12, 0.215, 0), (0.09, 0.215, 0), (0.09, 0.165, 0)], 0.02), 0.006, "PlasticBlack", 8)
        for x in (-0.12, 0.12):
            m.box((0.03, 0.004, 0.06), (x, 0.002, 0), "Rubber", 0.001)


def right_side():
    """Tyres, bicycle, cartons at the right wall, content of the steel rack."""
    m = Model()
    door_corner(m)
    rack_content(m)
    below_workbench(m)
    # small things on the workbench, places of the PCs stay free
    top = 0.85
    coil_on_table(m, (-2.50, top, -1.86 + 0.02))
    wall_prints(m)
    return m


def door_corner(m):
    """Tyres, bicycle and what stands below it."""
    # tyre stack
    rnd = random.Random(21)
    for i in range(4):
        tire(m, (2.62 + rnd.uniform(-0.02, 0.02), 0.0985 + i * 0.196, 0.98 + rnd.uniform(-0.02, 0.02)), "y", (0, rnd.uniform(0, 360), 0), rim=i in (0, 3))
    bicycle(m, (W - 0.13, 1.33, 2.33))
    # under the bicycle
    carton(m, (0.55, 0.42, 0.42), (2.66, 0, 1.72), -84, ("box_moving", 0.36, 0.236, 0, 0))
    carton(m, (0.40, 0.26, 0.32), (2.68, 0.425, 1.70), -97, ("fragile", 0.20, 0.057, 0.04, 0.03), "CardboardDark")
    jerrycan(m, (2.76, 0, 2.20), -78)
    bucket(m, (2.70, 0, 2.62), angle=40)


def rack_content(m):
    # rack: upper board
    cx, cz = W - 0.050 - 0.32, -0.98
    y = 1.739
    carton(m, (0.50, 0.32, 0.38), (cx, y, cz - 0.92), -90, ("box_moving", 0.33, 0.216, 0, 0))
    carton(m, (0.42, 0.24, 0.34), (cx + 0.02, y, cz - 0.40), -86, ("shipping", 0.16, 0.114, -0.06, 0.01))
    carton(m, (0.34, 0.20, 0.30), (cx + 0.02, y + 0.246, cz - 0.41), -99, None, "CardboardDark")
    crate(m, (cx, y, cz + 0.12), (0.46, 0.26, 0.36), -92)
    carton(m, (0.40, 0.34, 0.36), (cx + 0.01, y, cz + 0.62), -94, ("box_fan", 0.22, 0.22, 0.02, 0), "Cardboard")
    paint_can(m, (cx - 0.10, y, cz + 0.98), 0.118, 0.25, "paint_1", -60)
    # rack: lower board
    y = 0.179
    carton(m, (0.52, 0.36, 0.44), (cx, y, cz - 0.86), -90, None, "CardboardDark", False, True)
    with m.at((cx, y + 0.17, cz - 0.86)):
        rnd = random.Random(31)
        for i, mat in enumerate(("PlasticBlack", "Rubber", "PlasticGrey", "PlasticBlack", "PlasticBlue", "PlasticBlack")):
            points = [(rnd.uniform(-0.16, 0.16), rnd.uniform(0, 0.16), rnd.uniform(-0.2, 0.2)) for _ in range(9)]
            m.tube(curve(points, 6, True), 0.005, mat, 7, True)
    old_screen(m, (cx - 0.02, y, cz - 0.25), -84)
    crate(m, (cx, y, cz + 0.33), (0.46, 0.30, 0.38), -88)
    toolbox(m, (cx - 0.05, y, cz + 0.86), -95)


def below_workbench(m):
    # below the left workbench
    lx, y = -W + 0.36, 0.247
    crate(m, (lx, y, -1.62), (0.46, 0.27, 0.36), 88)
    carton(m, (0.44, 0.30, 0.36), (lx, y, -1.12), 92, ("shipping", 0.17, 0.121, 0.08, 0.02))
    jerrycan(m, (lx + 0.02, y, -0.58), 70, "PaintRed")
    paint_can(m, (lx + 0.12, y, -0.24), 0.118, 0.25, "paint_1", 60)
    paint_can(m, (lx - 0.10, y, -0.06), 0.086, 0.19, "paint_3", 90)
    paint_can(m, (lx + 0.13, y, 0.06), 0.086, 0.19, "paint_2", 110)


def wall_prints(m):
    # poster and licence plate
    m.label("poster", (0.40, 0.567), (-1.86, 1.62, D - 0.004), (0, 180, 0))
    for sx in (-1, 1):
        for sy in (-1, 1):
            m.box((0.05, 0.02, 0.0006), (-1.86 + sx * 0.195, 1.62 + sy * 0.28, D - 0.0045), "Tape", 0, (0, 0, sx * sy * 45))
    m.box((0.52, 0.12, 0.002), (1.32, 1.60, -D + 0.003), "Steel", 0.0008)
    m.label("licence", (0.516, 0.119), (1.32, 1.60, -D + 0.0048))
    for x in (-0.22, 0.22):
        m.screw((1.32 + x, 1.60, -D + 0.005), None, 0.005)


def coil_on_table(m, position):
    points = []
    for i in range(6 * 10):
        a = i / 10 * 2 * math.pi
        r = 0.085 + 0.006 * math.sin(i * 1.7)
        points.append((position[0] + math.cos(a) * r, position[1] + 0.005 + 0.0022 * (i // 10) + 0.002 * math.sin(i), position[2] + math.sin(a) * r))
    m.tube(curve(points, 3), 0.0042, "PlasticGrey", 7)


def old_screen(m, position, angle):
    """Old tube monitor, dusty."""
    with m.at(position, (0, angle, 0)):
        m.box((0.36, 0.31, 0.10), (0, 0.205, 0.14), "PaintCream", 0.012, segments=3)
        m.box((0.31, 0.27, 0.12), (0, 0.205, 0.04), "PaintCream", 0.016, segments=3)
        m.box((0.24, 0.22, 0.16), (0, 0.205, -0.09), "PaintCream", 0.02, segments=3)
        m.box((0.30, 0.235, 0.006), (0, 0.215, 0.189), "PlasticBlack", 0.0025)
        m.box((0.275, 0.21, 0.012), (0, 0.215, 0.190), "PlasticSmooth", 0.0058, segments=4)
        m.box((0.02, 0.01, 0.006), (0.14, 0.072, 0.190), "PlasticGrey", 0.002)
        for i in range(9):
            m.box((0.24, 0.005, 0.002), (0, 0.317, 0.0 - i * 0.012 + 0.02), "Void", 0) if i < 4 else None
        m.lathe([(0, 0), (0.12, 0.002), (0.12, 0.012), (0.08, 0.026), (0.05, 0.045), (0, 0.055)], (0, 0, 0.05), "PaintCream", "y", 28)
