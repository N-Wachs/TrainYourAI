"""Single things for garage_1 to garage_3. Used by garages.py.

Everything stands with the middle of its bottom on position and faces +z before it is turned by yaw (90 = left wall, -90 = right wall, 180 = door wall).
Things for walls have their origin on the wall.
"""
import math
import random

from mathutils import Vector

from roomlib import curve, rounded


# ---------- steel furniture ----------

def cabinet(m, position, yaw=0, size=(0.9, 0.86, 0.42), mat="PaintGrey", doors=2, drawers=0, vents=True, base=0.05):
    """Steel cabinet with doors or drawers."""
    w, h, d = size
    with m.at(position, (0, yaw, 0)):
        m.box((w - 0.03, base + 0.01, d - 0.05), (0, 0, -0.015), "PaintBlack", 0, base=True)
        m.box((w, h - base, d - 0.022), (0, base, -0.011), mat, 0.004, base=True, grain="y")
        front = d / 2 - 0.022
        if drawers:
            for i in range(drawers):
                each = (h - base - 0.02) / drawers
                y = base + 0.01 + each * (i + 0.5)
                m.box((w - 0.024, each - 0.006, 0.020), (0, y, front + 0.010), mat, 0.004, grain="x")
                m.box((min(0.16, w * 0.4), 0.012, 0.016), (0, y + each * 0.24, front + 0.028), "Steel", 0.003)
                m.box((0.055, 0.026, 0.002), (0, y - each * 0.06, front + 0.0208), "Paper", 0)
            m.cylinder(0.008, 0.006, (w / 2 - 0.045, h - 0.045, front + 0.022), "Steel", "z", 14)
            return
        each = (w - 0.024) / doors
        for i in range(doors):
            x = -w / 2 + 0.012 + each * (i + 0.5)
            m.box((each - 0.004, h - base - 0.024, 0.020), (x, base + 0.012 + (h - base - 0.024) / 2, front + 0.010), mat, 0.004, grain="y")
            side = 1 if (doors > 1 and i % 2 == 0) else -1
            hx, hy = x + side * (each / 2 - 0.045), base + (h - base) * (0.55 if h > 1.2 else 0.66)
            m.box((0.024, 0.11, 0.004), (hx, hy, front + 0.022), "SteelDark", 0.0015)
            m.box((0.012, 0.075, 0.016), (hx, hy, front + 0.030), "Steel", 0.004)
            for dy in (0.15, 0.5, 0.85):
                m.cylinder(0.005, 0.05, (x - side * (each / 2 - 0.001), base + (h - base) * dy, front + 0.019), "Steel", "y", 8)
            if vents:
                for top in ((h - 0.10, base + 0.10) if h > 1.2 else (base + 0.10,)):
                    for k in range(5):
                        m.box((each * 0.42, 0.006, 0.001), (x, top + (k - 2) * 0.016, front + 0.0204), "Void", 0)


def tool_trolley(m, position, yaw=0):
    """Red tool trolley with drawers on castors, 0.70 x 0.46 m, 0.95 m high."""
    w, d = 0.66, 0.44
    with m.at(position, (0, yaw, 0)):
        castors(m, w - 0.12, d - 0.10, 0.055)
        m.box((w, 0.74, d - 0.02), (0, 0.13, -0.01), "PaintRed", 0.006, base=True, grain="y")
        heights = (0.17, 0.17, 0.11, 0.08, 0.08, 0.07)
        y = 0.145
        for h in heights:
            m.box((w - 0.05, h - 0.006, 0.018), (0, y + h / 2, d / 2 - 0.012), "PaintRed", 0.004, grain="x")
            m.box((w - 0.07, 0.014, 0.012), (0, y + h - 0.012, d / 2 + 0.002), "Steel", 0.004, grain="x")
            y += h
        m.label("toolbox", (0.20, 0.042), (-0.16, 0.23, d / 2 - 0.0022))
        # top with a raised edge and a rubber mat
        m.box((w + 0.02, 0.018, d + 0.02), (0, 0.876, 0), "PaintBlack", 0.005, grain="x")
        for side in (-1, 1):
            m.box((w + 0.02, 0.035, 0.012), (0, 0.895, side * (d / 2 + 0.004)), "PaintBlack", 0.004, grain="x")
            m.box((0.012, 0.035, d + 0.02), (side * (w / 2 + 0.004), 0.895, 0), "PaintBlack", 0.004, grain="z")
        m.box((w - 0.03, 0.003, d - 0.03), (0, 0.8865, 0), "Rubber", 0)
        m.tube(rounded([(w / 2, 0.80, -0.15), (w / 2 + 0.06, 0.80, -0.15), (w / 2 + 0.06, 0.80, 0.15), (w / 2, 0.80, 0.15)], 0.03), 0.010, "Chrome", 10)


def castors(m, across, along, radius):
    for sx in (-1, 1):
        for sz in (-1, 1):
            x, z = sx * across / 2, sz * along / 2
            m.cylinder(radius, 0.028, (x, radius, z), "Rubber", "x", 20, 0.005)
            m.cylinder(radius * 0.45, 0.031, (x, radius, z), "PlasticGrey", "x", 14)
            for side in (-1, 1):
                m.box((0.003, radius * 1.3, 0.030), (x + side * 0.019, radius * 1.45, z), "Galvanised", 0)
            m.box((0.060, 0.005, 0.060), (x, radius * 2.1 + 0.003, z), "Galvanised", 0)


def storage_box(m, position, yaw=0, size=(0.40, 0.24, 0.30), mat="PlasticGrey", lid="PlasticBlue", label=True):
    """Plastic box with lid."""
    w, h, d = size
    with m.at(position, (0, yaw, 0)):
        m.box((w - 0.02, h - 0.02, d - 0.02), (0, (h - 0.02) / 2, 0), mat, 0.012, taper=0.93, grain="x", segments=2)
        for side in (-1, 1):
            for x in (-0.3, 0, 0.3):
                m.box((0.012, h * 0.62, 0.010), (x * w, h * 0.44, side * (d / 2 - 0.013)), mat, 0.003, (side * 1.8, 0, 0))
            m.box((0.022, 0.045, 0.012), (side * (w / 2 - 0.004), h - 0.045, 0), lid, 0.004)
        m.box((w, 0.022, d), (0, h - 0.012, 0), lid, 0.006, grain="x")
        m.box((w - 0.07, 0.008, d - 0.07), (0, h + 0.001, 0), lid, 0.003, grain="x")
        if label:
            m.box((0.10, 0.055, 0.001), (0, h * 0.55, d / 2 - 0.0062), "Paper", 0, (1.8, 0, 0))
            for i, share in enumerate((0.7, 0.45)):
                m.box((0.07 * share, 0.004, 0.0004), (-0.02, h * 0.55 + 0.010 - i * 0.016, d / 2 - 0.0050 - i * 0.0004), "PlasticBlack", 0, (1.8, 0, 0))


def bin_shelf(m, position, yaw=0, width=1.80, rows=6, seed=3):
    """Steel shelf full of open coloured bins for small parts, 0.36 m deep, 1.95 m high."""
    rnd = random.Random(seed)
    d, h = 0.36, 1.95
    with m.at(position, (0, yaw, 0)):
        for sx in (-1, 1):
            for sz in (-1, 1):
                m.box((0.035, h, 0.035), (sx * (width / 2 - 0.0175), 0, sz * (d / 2 - 0.0175)), "PaintGrey", 0.002, base=True, grain="y")
                m.box((0.06, 0.005, 0.06), (sx * (width / 2 - 0.0175), 0.0025, sz * (d / 2 - 0.0175)), "Steel", 0)
        for side in (-1, 1):
            m.tube([(side * 0.02 - width / 2 * side, 0.2, -d / 2 + 0.004), (width / 2 * side - side * 0.02, 1.75, -d / 2 + 0.004)], 0.005, "Galvanised", 6)
        colors = ("PlasticBlue", "PlasticBlue", "PlasticYellow", "PlasticRed", "PlasticBlue", "PlasticGreen")
        heights = [0.10, 0.47, 0.80, 1.10, 1.37, 1.62][:rows]
        for row, y in enumerate(heights):
            m.box((width - 0.01, 0.022, d - 0.01), (0, y, 0), "Galvanised", 0.002, grain="x")
            count = (5, 6, 8, 9, 9, 9)[row]
            each = (width - 0.09) / count
            bh = (0.25, 0.20, 0.17, 0.15, 0.13, 0.13)[row]
            for i in range(count):
                x = -width / 2 + 0.045 + each * (i + 0.5)
                part_bin(m, (x, y + 0.0115, 0.0 + rnd.uniform(-0.006, 0.010)), (each - 0.012, bh, 0.31), colors[row],
                         rnd.choice(("Steel", "Brass", "PlasticBlack", "PlasticBlack", "Copper", "PlasticGrey", None)), rnd)
        # upper board with closed boxes
        m.box((width - 0.01, 0.022, d - 0.01), (0, h - 0.03, 0), "Galvanised", 0.002, grain="x")


def part_bin(m, position, size, mat, content, rnd):
    w, h, d = size
    t = 0.004
    with m.at(position):
        m.box((w, t, d), (0, t / 2, 0), mat, 0)
        m.box((w, h, t), (0, h / 2, -d / 2 + t / 2), mat, 0)
        m.box((w, h * 0.45, t), (0, h * 0.225, d / 2 - t / 2), mat, 0)
        m.box((w * 0.62, h * 0.24, 0.0008), (0, h * 0.24, d / 2 + 0.0006), "Paper", 0)
        for side in (-1, 1):
            # side with a slanted front edge
            outline = [(d / 2, 0), (d / 2, h * 0.45), (d / 2 - 0.09, h), (-d / 2, h), (-d / 2, 0)]
            m.extrude(outline, t, (side * (w / 2 - t / 2), 0, 0), mat, "x")
        if content:
            level = h * rnd.uniform(0.22, 0.42)
            m.box((w - 2 * t, level, d - 2 * t), (0, t + level / 2, 0), content, 0)
            for _ in range(7):
                m.box((rnd.uniform(0.012, 0.03), 0.012, rnd.uniform(0.02, 0.05)), (rnd.uniform(-0.32, 0.32) * w, t + level, rnd.uniform(-0.38, 0.38) * d), content, 0,
                      (rnd.uniform(-30, 30), rnd.uniform(0, 180), rnd.uniform(-30, 30)))


# ---------- garden and household ----------

def ladder(m, position, length=2.3, width=0.36):
    """Wooden ladder hanging lengthwise along z on two hooks at the right wall. position = middle on the wall."""
    x, y, z = position
    for side in (-1, 1):
        m.box((0.030, 0.062, length), (x - 0.050, y + side * (width / 2 - 0.031), z), "WoodHandle", 0.006, grain="z")
    count = int(length / 0.28)
    for i in range(count):
        m.cylinder(0.015, width - 0.05, (x - 0.050, y, z - (count - 1) * 0.14 + i * 0.28), "WoodHandle", "y", 12)
    for dz in (-length * 0.28, length * 0.28):
        m.box((0.010, 0.13, 0.035), (x - 0.005, y + width / 2 - 0.045, z + dz), "PaintBlack", 0.002)
        m.tube(rounded([(x - 0.006, y + width / 2 - 0.071, z + dz), (x - 0.080, y + width / 2 - 0.071, z + dz), (x - 0.080, y + width / 2 - 0.03, z + dz)], 0.012), 0.007, "Rubber", 8)


def garden_tools(m, position, yaw=-90):
    """Board with pegs, spade, rake and broom hang on it with the head up. position = middle of the board on the wall."""
    with m.at(position, (0, yaw, 0)):
        m.box((0.90, 0.09, 0.022), (0, 0, 0.011), "WoodRough", 0.003, grain="x")
        for x in (-0.40, 0.40):
            m.screw((x, 0, 0.022), None, 0.006)
        for x in (-0.28, 0.0, 0.28):
            for side in (-1, 1):
                m.cylinder(0.009, 0.075, (x + side * 0.032, 0.012, 0.055), "WoodHandle", "z", 10)
        # spade
        with m.at((-0.28, 0, 0.062)):
            m.tube([(0, 0.05, 0), (0, -1.02, 0)], [0.014, 0.0155], "WoodHandle", 10)
            m.cylinder(0.017, 0.13, (0, 0.06, 0), "SteelDark", "y", 14)
            outline = [(-0.092, 0.115), (0.092, 0.115), (0.095, 0.30), (0.070, 0.365), (0.0, 0.395), (-0.070, 0.365), (-0.095, 0.30)]
            m.extrude(outline, 0.004, (0, 0, 0), "SteelDark", "z")
            m.box((0.12, 0.028, 0.028), (0, -1.03, 0), "PlasticBlack", 0.010, segments=2)
        # rake
        with m.at((0.0, 0, 0.062)):
            m.tube([(0, 0.05, 0), (0, -1.28, 0)], [0.0125, 0.014], "WoodHandle", 10)
            m.cylinder(0.015, 0.09, (0, 0.06, 0), "PaintGreen", "y", 14)
            m.box((0.34, 0.022, 0.010), (0, 0.108, 0), "PaintGreen", 0.003)
            for i in range(12):
                m.tube([(-0.16 + i * 0.0291, 0.108, 0.004), (-0.16 + i * 0.0291, 0.112, 0.045), (-0.16 + i * 0.0291, 0.104, 0.070)], 0.0032, "PaintGreen", 5)
        # fork
        with m.at((0.28, 0, 0.062)):
            m.tube([(0, 0.05, 0), (0, -1.05, 0)], [0.014, 0.0155], "WoodHandle", 10)
            m.cylinder(0.017, 0.12, (0, 0.06, 0), "SteelDark", "y", 14)
            m.box((0.17, 0.016, 0.014), (0, 0.125, 0), "SteelDark", 0.004)
            for i in range(4):
                m.tube([(-0.075 + i * 0.05, 0.125, 0), (-0.075 + i * 0.05, 0.37, 0.012), (-0.075 + i * 0.05, 0.40, 0.014)], [0.006, 0.0055, 0.002], "SteelDark", 6)
            m.box((0.12, 0.028, 0.028), (0, -1.06, 0), "PlasticBlack", 0.010, segments=2)


def lawn_mower(m, position, yaw=0):
    """Petrol lawn mower with grass bag. The front shows to +z, the handle to -z. 0.50 m wide, about 1.40 m long."""
    with m.at(position, (0, yaw, 0)):
        for sx in (-1, 1):
            for z, r in ((0.40, 0.085), (-0.12, 0.10)):
                m.lathe([(r * 0.55, -0.022), (r - 0.006, -0.022), (r, -0.014), (r, 0.014), (r - 0.006, 0.022), (r * 0.55, 0.022)], (sx * 0.232, r, z), "Rubber", "x", 24, closed=True)
                m.cylinder(r * 0.60, 0.034, (sx * 0.232, r, z), "PlasticGrey", "x", 20, 0.004)
                m.cylinder(0.012, 0.050, (sx * 0.232, r, z), "Steel", "x", 10)
        # deck
        m.box((0.42, 0.13, 0.62), (0, 0.155, 0.14), "PaintRed", 0.035, grain="z", segments=3)
        m.box((0.34, 0.03, 0.46), (0, 0.228, 0.16), "PaintRed", 0.012, grain="z")
        # engine
        m.box((0.24, 0.07, 0.26), (0, 0.275, 0.17), "SteelDark", 0.012)
        m.cylinder(0.105, 0.075, (0, 0.345, 0.17), "PlasticBlack", "y", 32, 0.018)
        for i in range(12):
            a = i / 12 * 360
            m.box((0.004, 0.002, 0.05), (math.sin(math.radians(a)) * 0.065, 0.383, 0.17 + math.cos(math.radians(a)) * 0.065), "Void", 0, (0, a, 0))
        for i in range(6):
            m.box((0.09, 0.075, 0.003), (0, 0.29, 0.315 + i * 0.010), "SteelDark", 0)
        m.box((0.10, 0.07, 0.09), (0.135, 0.315, 0.10), "PlasticBlack", 0.014, segments=3)
        m.cylinder(0.022, 0.022, (0.135, 0.36, 0.10), "PlasticRed", "y", 16)
        m.box((0.07, 0.055, 0.10), (-0.15, 0.30, 0.20), "Steel", 0.008)
        # handle
        for sx in (-1, 1):
            m.tube(rounded([(sx * 0.19, 0.17, -0.12), (sx * 0.19, 0.30, -0.20), (sx * 0.19, 0.95, -0.80), (sx * 0.19, 1.00, -0.90)], 0.05), 0.0115, "PaintBlack", 10)
            m.cylinder(0.016, 0.030, (sx * 0.206, 0.60, -0.477), "PlasticYellow", "x", 12)
        m.tube([(-0.19, 1.00, -0.90), (0.19, 1.00, -0.90)], 0.015, "Foam", 10)
        m.tube(rounded([(-0.18, 0.95, -0.80), (-0.18, 1.045, -0.86), (0.18, 1.045, -0.86), (0.18, 0.95, -0.80)], 0.03), 0.0045, "Steel", 6)
        m.tube(curve([(0.19, 0.92, -0.77), (0.17, 0.70, -0.62), (0.16, 0.45, -0.30), (0.10, 0.33, 0.02)], 6), 0.0035, "PlasticBlack", 6)
        # grass bag
        m.box((0.38, 0.30, 0.46), (0, 0.34, -0.42), "FabricDark", 0.05, (-14, 0, 0), grain="z", segments=3)
        m.box((0.40, 0.025, 0.42), (0, 0.495, -0.44), "PlasticBlack", 0.010, (-14, 0, 0))


def fridge(m, position, yaw=0):
    """Small refrigerator, 0.55 x 0.55 m, 0.86 m high."""
    with m.at(position, (0, yaw, 0)):
        m.box((0.50, 0.04, 0.46), (0, 0, -0.02), "PlasticBlack", 0, base=True)
        m.box((0.55, 0.80, 0.49), (0, 0.035, -0.03), "PlasticWhite", 0.008, base=True, grain="y", segments=3)
        m.box((0.55, 0.755, 0.050), (0, 0.042, 0.244), "PlasticWhite", 0.010, base=True, grain="y", segments=3)
        m.box((0.545, 0.030, 0.040), (0, 0.820, 0.232), "PlasticGrey", 0.004)
        m.box((0.022, 0.20, 0.022), (0.235, 0.66, 0.278), "PlasticGrey", 0.006, segments=2)
        m.box((0.57, 0.022, 0.55), (0, 0.835, -0.005), "PlasticWhite", 0.006, base=True, grain="x")


def coffee_corner(m, position, yaw=0):
    """Coffee machine, mugs and sugar for a cupboard. position = middle of its surface."""
    with m.at(position, (0, yaw, 0)):
        with m.at((-0.10, 0, -0.06)):
            m.box((0.19, 0.030, 0.24), (0, 0, 0.0), "PlasticBlack", 0.008, base=True, segments=2)
            m.box((0.19, 0.30, 0.10), (0, 0.02, -0.07), "PlasticBlack", 0.010, base=True, segments=2)
            m.box((0.19, 0.075, 0.23), (0, 0.255, -0.005), "PlasticBlack", 0.012, base=True, segments=2)
            m.cylinder(0.062, 0.004, (0, 0.0315, 0.045), "SteelDark", "y", 28)
            m.lathe([(0, 0.0), (0.055, 0.0), (0.066, 0.02), (0.068, 0.075), (0.050, 0.125), (0.052, 0.140)], (0, 0.034, 0.045), "Glass", "y", 28)
            m.lathe([(0, 0.003), (0.053, 0.003), (0.064, 0.02), (0.0655, 0.060), (0, 0.060)], (0, 0.034, 0.045), "Oil", "y", 28)
            m.lathe([(0.0535, 0.128), (0.0535, 0.150), (0.0, 0.158)], (0, 0.034, 0.045), "PlasticBlack", "y", 28)
            m.tube(curve([(0.052, 0.165, 0.050), (0.095, 0.165, 0.075), (0.100, 0.115, 0.080), (0.068, 0.070, 0.060)], 5), 0.007, "PlasticBlack", 8)
            m.box((0.012, 0.018, 0.004), (0.065, 0.285, 0.111), "GlowRed", 0.0015)
        for i, (x, z, mat, angle) in enumerate(((0.10, 0.06, "Ceramic", 30), (0.19, -0.02, "PaintBlue", 200), (0.11, -0.09, "Ceramic", 120))):
            mug(m, (x, 0, z), angle, mat)
        m.lathe([(0, 0), (0.038, 0), (0.040, 0.004), (0.040, 0.10), (0.030, 0.108), (0, 0.110)], (0.20, 0, -0.14), "Steel", "y", 24)


def mug(m, position, angle=0, mat="Ceramic"):
    with m.at(position, (0, angle, 0)):
        m.lathe([(0, 0.001), (0.034, 0.001), (0.038, 0.005), (0.0405, 0.030), (0.041, 0.092), (0.0395, 0.095), (0.0375, 0.092), (0.0365, 0.030), (0.034, 0.008), (0, 0.007)], (0, 0, 0), mat, "y", 28)
        m.tube(curve([(0.039, 0.078, 0), (0.058, 0.080, 0), (0.070, 0.062, 0), (0.064, 0.038, 0), (0.039, 0.024, 0)], 5), 0.0055, mat, 8)


def compressor(m, position, yaw=0):
    """Air compressor with lying tank, 0.95 m long along x, 0.42 m deep, 0.70 m high."""
    with m.at(position, (0, yaw, 0)):
        r, y = 0.145, 0.235
        m.lathe([(0, -0.42), (0.06, -0.415), (0.115, -0.395), (r, -0.35), (r, 0.35), (0.115, 0.395), (0.06, 0.415), (0, 0.42)], (0, y, 0), "PaintBlue", "x", 32)
        for x in (-0.352, 0.352):
            m.ring(r, 0.003, (x, y, 0), "PaintBlue", "x", 32, 6)
        for side in (-1, 1):
            m.cylinder(0.090, 0.035, (-0.24, 0.090, side * 0.185), "Rubber", "z", 28, 0.010)
            m.cylinder(0.048, 0.038, (-0.24, 0.090, side * 0.185), "PlasticGrey", "z", 20)
            m.box((0.03, 0.10, 0.04), (0.26, 0.05, side * 0.08), "PaintBlue", 0.003, (side * 14, 0, 0))
            m.cylinder(0.020, 0.018, (0.26, 0.009, side * 0.094), "Rubber", "y", 14)
        m.cylinder(0.009, 0.37, (-0.24, 0.090, 0), "Steel", "z", 10)
        m.box((0.56, 0.012, 0.22), (0, y + r + 0.012, 0), "PaintBlue", 0.003, grain="x")
        for sx in (-0.22, 0.22):
            m.box((0.02, 0.03, 0.16), (sx, y + r - 0.005, 0), "PaintBlue", 0)
        # motor and pump
        m.cylinder(0.080, 0.23, (0.14, y + r + 0.10, 0), "PlasticBlack", "x", 28, 0.012)
        for i in range(12):
            a = i / 12 * 360
            m.box((0.19, 0.012, 0.004), (0.14, y + r + 0.10 + math.cos(math.radians(a)) * 0.081, math.sin(math.radians(a)) * 0.081), "PlasticBlack", 0, (a, 0, 0))
        m.box((0.13, 0.12, 0.12), (-0.10, y + r + 0.08, 0), "SteelDark", 0.012, segments=2)
        for i in range(7):
            m.box((0.12, 0.004, 0.13), (-0.10, y + r + 0.15 + i * 0.011, 0), "Steel", 0)
        m.box((0.11, 0.030, 0.11), (-0.10, y + r + 0.238, 0), "SteelDark", 0.006)
        m.lathe([(0, 0), (0.035, 0), (0.035, 0.05), (0.028, 0.055), (0, 0.055)], (-0.10, y + r + 0.23, 0.065), "PlasticBlack", "z", 20)
        m.tube(rounded([(-0.17, y + r + 0.23, 0), (-0.27, y + r + 0.23, 0), (-0.27, y + r - 0.015, 0)], 0.04), 0.007, "Copper", 8)
        # gauges and valve
        m.box((0.06, 0.05, 0.05), (0.33, y + r + 0.045, 0.02), "PlasticBlack", 0.005)
        for i, x in enumerate((0.30, 0.375)):
            m.lathe([(0.030, 0), (0.030, 0.014), (0.027, 0.017), (0.026, 0.010)], (x, y + r + 0.075, 0.05), "Chrome", "z", 24)
            m.label("gauge", (0.049, 0.049), (x, y + r + 0.075, 0.0605))
        m.cylinder(0.016, 0.02, (0.33, y + r + 0.08, 0.02), "PlasticRed", "y", 14)
        m.tube(rounded([(0.36, y + r - 0.02, 0.0), (0.46, 0.56, 0.0), (0.46, 0.56, -0.001)], 0.03), 0.011, "PaintBlack", 8)
        for side in (-1, 1):
            m.tube(rounded([(0.36, y + 0.09, side * 0.10), (0.47, 0.53, side * 0.10), (0.47, 0.53, 0)], 0.03), 0.011, "PaintBlack", 8)


# ---------- electronics on benches ----------

def drawer_organizer(m, position, yaw=0, columns=6, rows=6):
    """Small plastic drawers for screws and chips. 0.40 m wide, 0.29 m high, 0.15 m deep."""
    w, h, d = 0.40, 0.29, 0.15
    rnd = random.Random(columns * 7 + rows)
    with m.at(position, (0, yaw, 0)):
        t = 0.005
        m.box((w, h, t), (0, h / 2, -d / 2 + t / 2), "PlasticBlue", 0)
        for side in (-1, 1):
            m.box((t, h, d), (side * (w / 2 - t / 2), h / 2, 0), "PlasticBlue", 0)
            m.box((w, t, d), (0, h / 2 + side * (h / 2 - t / 2), 0), "PlasticBlue", 0)
        m.box((w - 0.01, h - 0.01, 0.003), (0, h / 2, d / 2 - 0.030), "Void", 0)
        cw, ch = (w - 0.014) / columns, (h - 0.014) / rows
        for i in range(columns):
            for j in range(rows):
                x, y = -w / 2 + 0.007 + cw * (i + 0.5), 0.007 + ch * (j + 0.5)
                out = 0.045 if (i, j) == (4, 2) else 0
                m.box((cw - 0.004, ch - 0.004, 0.004), (x, y, d / 2 - 0.006 + out), "PlasticGrey", 0)
                m.box((cw * 0.5, 0.006, 0.010), (x, y - ch * 0.2, d / 2 + 0.001 + out), "PlasticGrey", 0)
                m.box((cw * 0.62, ch * 0.28, 0.0006), (x, y + ch * 0.18, d / 2 - 0.0037 + out), "Paper", 0)
                if out:
                    for side in (-1, 1):
                        m.box((0.002, ch * 0.7, out), (x + side * (cw / 2 - 0.004), y - 0.004, d / 2 - 0.006 + out / 2), "PlasticGrey", 0)
                    m.box((cw - 0.010, ch * 0.4, out), (x, y - ch * 0.15, d / 2 - 0.008 + out / 2), rnd.choice(("Brass", "Steel")), 0)


def soldering_station(m, position, yaw=0):
    """Base unit with rotary knob, iron in its stand, sponge."""
    with m.at(position, (0, yaw, 0)):
        m.box((0.13, 0.095, 0.17), (0, 0.004, 0), "PlasticBlue", 0.008, base=True, segments=2)
        m.box((0.118, 0.080, 0.003), (0, 0.052, 0.085), "PlasticBlack", 0.001)
        m.box((0.050, 0.022, 0.002), (-0.022, 0.072, 0.0872), "PlasticSmooth", 0)
        for i in range(3):
            m.box((0.009, 0.014, 0.0008), (-0.036 + i * 0.014, 0.072, 0.0886), "GlowRed", 0)
        m.cylinder(0.014, 0.014, (0.034, 0.040, 0.092), "PlasticGrey", "z", 18)
        m.box((0.018, 0.010, 0.006), (-0.034, 0.030, 0.088), "PlasticRed", 0.001)
        # stand with the iron
        with m.at((0.145, 0, 0.0)):
            m.box((0.085, 0.016, 0.15), (0, 0, 0), "SteelDark", 0.004, base=True)
            m.box((0.050, 0.014, 0.040), (0, 0.014, 0.045), "PlasticYellow", 0.003, base=True)
            spring = []
            start, end = Vector((0, 0.045, -0.035)), Vector((0, 0.105, 0.035))
            along = (end - start).normalized()
            across, other = Vector((1, 0, 0)), along.cross(Vector((1, 0, 0)))
            for step in range(9 * 10):
                a, t = step / 10 * 2 * math.pi, step / 90
                spring.append(start + (end - start) * t + (across * math.cos(a) + other * math.sin(a)) * (0.013 + 0.005 * t))
            m.tube(spring, 0.0014, "Steel", 4)
            m.box((0.012, 0.045, 0.012), (0, 0.035, -0.045), "SteelDark", 0)
            tip, grip = end + along * 0.015, end + along * 0.125
            m.tube([start + along * 0.01, tip], [0.0025, 0.0045], "Chrome", 8)
            m.tube([tip, tip + along * 0.012, tip + along * 0.06, grip], [0.013, 0.0105, 0.0095, 0.011], "PlasticBlue", 12)
            m.tube(curve([grip, grip + along * 0.05, grip + Vector((-0.03, -0.02, 0.09)), Vector((-0.06, 0.004, 0.20)), Vector((-0.13, 0.004, 0.17)), Vector((-0.125, 0.030, 0.09))], 7), 0.0032, "Rubber", 7)


def circuit_board(m, position, yaw=0, size=(0.17, 0.13), seed=1):
    """Loose circuit board with chips, connectors and capacitors."""
    rnd = random.Random(seed)
    w, d = size
    with m.at(position, (0, yaw, 0)):
        m.box((w, 0.0016, d), (0, 0.0045, 0), "PlasticGreen", 0)
        m.box((0.034, 0.003, 0.034), (0.01, 0.0065, -0.01), "PlasticBlack", 0)
        for i in range(4):
            m.box((0.016, 0.0025, 0.009), (-w * 0.32, 0.0062, -d * 0.32 + i * 0.022), "PlasticBlack", 0)
        for i in range(2):
            m.box((0.045, 0.011, 0.012), (w * 0.24, 0.0105, d * 0.36 - i * 0.022), "PlasticWhite" if i else "PlasticBlue", 0)
        for i in range(7):
            m.cylinder(0.004, 0.012, (w * 0.38 - rnd.uniform(0, 0.03), 0.0113, -d * 0.4 + i * 0.011), "SteelDark" if i % 3 else "PlasticBlue", "y", 10, 0)
        m.box((0.02, 0.014, 0.02), (-w * 0.40, 0.0122, d * 0.34), "Steel", 0)
        for sx in (-1, 1):
            for sz in (-1, 1):
                m.cylinder(0.003, 0.004, (sx * (w / 2 - 0.006), 0.002, sz * (d / 2 - 0.006)), "Brass", "y", 6, 0)


def multimeter(m, position, yaw=0):
    with m.at(position, (0, yaw, 0)):
        m.box((0.085, 0.034, 0.175), (0, 0.017, 0), "PlasticYellow", 0.010, segments=2)
        m.box((0.066, 0.003, 0.150), (0, 0.0335, 0), "PlasticBlack", 0.001)
        m.box((0.054, 0.002, 0.034), (0, 0.0350, -0.052), "PaintGreen", 0)
        m.cylinder(0.021, 0.008, (0, 0.038, 0.010), "PlasticBlack", "y", 20)
        m.box((0.004, 0.003, 0.030), (0, 0.0425, 0.006), "Paper", 0)
        for i, mat in enumerate(("PlasticRed", "PlasticBlack")):
            x = -0.014 + i * 0.028
            m.cylinder(0.006, 0.012, (x, 0.040, 0.062), mat, "y", 10)
            side = -1 if i == 0 else 1
            m.tube(curve([(x, 0.046, 0.064), (x + side * 0.01, 0.040, 0.090), (x + side * 0.05, 0.004, 0.13), (x + side * 0.09, 0.004, 0.06), (x + side * 0.075, 0.006, -0.02)], 7), 0.0020, mat, 6)
            m.tube([(x + side * 0.075, 0.006, -0.02), (x + side * 0.070, 0.007, -0.11), (x + side * 0.069, 0.006, -0.135)], [0.0045, 0.0045, 0.001], mat, 8)


def oscilloscope(m, position, yaw=0):
    """Measuring instrument, 0.32 x 0.17 x 0.14 m."""
    with m.at(position, (0, yaw, 0)):
        m.box((0.32, 0.165, 0.13), (0, 0.010, 0), "PlasticGrey", 0.012, base=True, segments=2)
        m.box((0.30, 0.148, 0.004), (0, 0.0925, 0.0655), "PlasticBlack", 0.001)
        m.box((0.155, 0.105, 0.003), (-0.062, 0.102, 0.068), "PlasticSmooth", 0)
        wave = [(-0.132 + i * 0.0047, 0.105 + 0.030 * math.sin(i * 0.55), 0.0702) for i in range(31)]
        m.tube(wave, 0.0010, "GlowGreen", 4, caps=False)
        for i in range(3):
            for j in range(3):
                m.cylinder(0.0085 if j else 0.011, 0.012, (0.050 + i * 0.038, 0.140 - j * 0.032, 0.073), "PlasticGrey", "z", 14)
        for i in range(4):
            m.cylinder(0.0075, 0.016, (0.035 + i * 0.030, 0.038, 0.074), "Chrome", "z", 12)
        for side in (-1, 1):
            m.box((0.03, 0.010, 0.10), (side * 0.11, 0.005, 0), "Rubber", 0)
        m.tube(rounded([(-0.10, 0.17, 0), (-0.10, 0.205, 0), (0.10, 0.205, 0), (0.10, 0.17, 0)], 0.02), 0.007, "PlasticBlack", 8)


def lab_supply(m, position, yaw=0):
    """Power supply for tests, 0.24 x 0.15 x 0.22 m."""
    with m.at(position, (0, yaw, 0)):
        m.box((0.24, 0.150, 0.22), (0, 0.006, -0.03), "PaintCream", 0.006, base=True)
        m.box((0.228, 0.138, 0.004), (0, 0.081, 0.081), "PlasticBlack", 0.001)
        for i, x in enumerate((-0.058, 0.044)):
            m.box((0.078, 0.032, 0.002), (x, 0.122, 0.0838), "PlasticSmooth", 0)
            for k in range(3):
                m.box((0.012, 0.020, 0.0008), (x - 0.020 + k * 0.018, 0.122, 0.0850), "GlowRed" if i == 0 else "GlowGreen", 0)
            m.cylinder(0.013, 0.016, (x, 0.080, 0.090), "PlasticGrey", "z", 18)
        for i, mat in enumerate(("PlasticRed", "PlasticBlack", "PlasticGreen")):
            m.cylinder(0.009, 0.020, (-0.06 + i * 0.045, 0.034, 0.092), mat, "z", 12)


def mat(m, position, size, material="PlasticBlue", yaw=0, thickness=0.004):
    """Flat mat on a bench or on the floor."""
    with m.at(position, (0, yaw, 0)):
        m.box((size[0], thickness, size[1]), (0, thickness / 2, 0), material, min(0.0018, thickness * 0.4))


# ---------- workshop ----------

def work_table(m, position, yaw=0, length=1.6, depth=0.75, top=0.85, upper=None, frame="PaintGrey", mats=(), power=True):
    """Modern bench: steel frame, light top, optional shelf above. upper = height of that shelf. mats = x positions of blue mats."""
    with m.at(position, (0, yaw, 0)):
        m.box((length, 0.034, depth), (0, top - 0.017, 0), "WoodPly", 0.004, grain="x")
        m.box((length + 0.002, 0.030, 0.003), (0, top - 0.017, depth / 2 + 0.001), "PlasticGrey", 0)
        pairs = max(2, round(length / 1.6) + 1)
        for i in range(pairs):
            x = -length / 2 + 0.05 + (length - 0.10) * i / (pairs - 1)
            for z in (-depth / 2 + 0.05, depth / 2 - 0.09):
                m.box((0.045, top - 0.034 - 0.02, 0.045), (x, 0.02, z), frame, 0.004, base=True, grain="y")
                m.cylinder(0.022, 0.022, (x, 0.011, z), "PlasticBlack", "y", 14)
            for y in (0.16, top - 0.075):
                m.box((0.040, 0.040, depth - 0.18), (x, y, -0.02), frame, 0.003, grain="z")
            if upper:
                m.box((0.045, upper + 0.22 - top, 0.040), (x, top, -depth / 2 + 0.03), frame, 0.003, base=True, grain="y")
                m.extrude([(-depth / 2 + 0.05, upper - 0.12), (-depth / 2 + 0.05, upper - 0.020), (-depth / 2 + 0.30, upper - 0.020), (-depth / 2 + 0.30, upper - 0.040)], 0.004, (x, 0, 0), frame, "x")
        for z in (-depth / 2 + 0.05, depth / 2 - 0.09):
            m.box((length - 0.14, 0.045, 0.030), (0, top - 0.060, z), frame, 0.003, grain="x")
        m.box((length - 0.14, 0.040, 0.030), (0, 0.16, -depth / 2 + 0.05), frame, 0.003, grain="x")
        if upper:
            m.box((length, 0.022, 0.32), (0, upper - 0.009, -depth / 2 + 0.19), "WoodPly", 0.003, grain="x")
            # strip with sockets below the shelf
        if power:
            m.box((length - 0.20, 0.060, 0.045), (0, top + 0.10, -depth / 2 + 0.026), "PaintWhite", 0.004, grain="x")
            for i in range(int((length - 0.4) / 0.14)):
                x = -length / 2 + 0.24 + i * 0.14
                m.cylinder(0.021, 0.003, (x, top + 0.10, -depth / 2 + 0.050), "PlasticWhite", "z", 20)
                m.cylinder(0.016, 0.0036, (x, top + 0.10, -depth / 2 + 0.050), "PlasticBlack", "z", 18)
            if not upper:
                for x in (-length / 2 + 0.15, length / 2 - 0.15):
                    m.box((0.025, 0.08, 0.02), (x, top + 0.035, -depth / 2 + 0.018), frame, 0)
        for x in mats:
            mat(m, (x, top, 0.03), (0.95, depth - 0.10), "PlasticBlue")
            m.cylinder(0.007, 0.004, (x - 0.44, top + 0.005, depth / 2 - 0.05), "Steel", "y", 10, 0)


def pallet(m, position, yaw=0):
    """Wooden pallet, 1.20 x 0.80 m, 0.144 m high."""
    with m.at(position, (0, yaw, 0)):
        for z, w in ((-0.3275, 0.145), (-0.18, 0.10), (0, 0.145), (0.18, 0.10), (0.3275, 0.145)):
            m.box((1.20, 0.022, w), (0, 0.133, z), "WoodRough", 0.002, grain="x")
        for x in (-0.5275, 0, 0.5275):
            m.box((0.145, 0.022, 0.80), (x, 0.111, 0), "WoodRough", 0.002, grain="z")
            for z in (-0.35, 0, 0.35):
                m.box((0.145, 0.078, 0.10), (x, 0.061, z), "WoodRough", 0.002)
        for z in (-0.35, 0, 0.35):
            m.box((1.20, 0.022, 0.10), (0, 0.011, z), "WoodRough", 0.002, grain="x")


def hand_truck(m, position, yaw=0, lean=-12):
    """Hand truck leaning back against a wall."""
    with m.at(position, (0, yaw, 0)):
        for side in (-1, 1):
            m.lathe([(0.07, -0.03), (0.115, -0.03), (0.125, -0.018), (0.125, 0.018), (0.115, 0.03), (0.07, 0.03)], (side * 0.235, 0.125, -0.10), "Rubber", "x", 28, closed=True)
            m.cylinder(0.075, 0.045, (side * 0.235, 0.125, -0.10), "PlasticRed", "x", 20)
        m.cylinder(0.009, 0.52, (0, 0.125, -0.10), "Steel", "x", 10)
        with m.at((0, 0.02, 0.0), (lean, 0, 0)):
            for side in (-1, 1):
                m.tube(rounded([(side * 0.16, 0.0, 0), (side * 0.16, 1.12, 0), (side * 0.16, 1.22, -0.10), (0, 1.22, -0.10)], 0.06), 0.0135, "PaintBlue", 10)
                m.tube([(side * 0.16, 0.12, 0), (side * 0.16, 0.125, -0.075)], 0.010, "PaintBlue", 8)
            for y in (0.25, 0.55, 0.85):
                m.tube(curve([(-0.16, y, 0), (0, y, -0.03), (0.16, y, 0)], 5), 0.009, "PaintBlue", 8)
            m.box((0.40, 0.006, 0.22), (0, 0.004, 0.11), "PaintBlue", 0.002, (-lean, 0, 0))


def office_chair(m, position, yaw=0):
    """Office chair, faces +z."""
    with m.at(position, (0, yaw, 0)):
        for i in range(5):
            a = i / 5 * 2 * math.pi + 0.3
            c, s = math.cos(a), math.sin(a)
            m.tube([(c * 0.03, 0.115, s * 0.03), (c * 0.29, 0.078, s * 0.29)], [0.021, 0.013], "PlasticBlack", 8)
            m.cylinder(0.026, 0.045, (c * 0.29, 0.027, s * 0.29), "PlasticBlack", "x", 14, 0.006, (0, -math.degrees(a), 0))
        m.cylinder(0.030, 0.16, (0, 0.18, 0), "PlasticBlack", "y", 18)
        m.cylinder(0.016, 0.18, (0, 0.33, 0), "Chrome", "y", 14)
        m.box((0.20, 0.035, 0.24), (0, 0.415, -0.02), "PlasticBlack", 0.008)
        m.box((0.48, 0.075, 0.47), (0, 0.470, 0.01), "FabricDark", 0.030, grain="x", segments=3)
        m.box((0.070, 0.36, 0.018), (0, 0.60, -0.262), "PlasticBlack", 0.005, (-8, 0, 0))
        m.box((0.44, 0.50, 0.060), (0, 0.80, -0.262), "FabricDark", 0.028, (-9, 0, 0), grain="x", segments=3)
        for side in (-1, 1):
            m.box((0.045, 0.026, 0.24), (side * 0.275, 0.675, 0.0), "PlasticBlack", 0.010, segments=2)
            m.tube(rounded([(side * 0.18, 0.425, -0.02), (side * 0.275, 0.425, -0.02), (side * 0.275, 0.665, -0.02)], 0.03), 0.012, "PlasticBlack", 8)


def whiteboard(m, position, yaw=0, size=(1.40, 0.90)):
    """White board with a learning curve and the plan of a network. position = middle on the wall."""
    w, h = size
    with m.at(position, (0, yaw, 0)):
        m.box((w, h, 0.012), (0, 0, 0.012), "Ceramic", 0)
        for side in (-1, 1):
            m.box((w + 0.03, 0.020, 0.024), (0, side * h / 2, 0.012), "Steel", 0.003, grain="x")
            m.box((0.020, h + 0.02, 0.024), (side * (w / 2 + 0.005), 0, 0.012), "Steel", 0.003, grain="y")
        m.box((w * 0.55, 0.012, 0.070), (0, -h / 2 - 0.004, 0.045), "Steel", 0.003, grain="x")
        for i, color in enumerate(("PlasticBlue", "PlasticRed", "PlasticBlack")):
            m.cylinder(0.008, 0.12, (-0.20 + i * 0.15, -h / 2 + 0.010, 0.050), "PlasticWhite", "x", 10)
            m.cylinder(0.0085, 0.035, (-0.155 + i * 0.15, -h / 2 + 0.010, 0.050), color, "x", 10)
        m.box((0.11, 0.030, 0.045), (0.27, -h / 2 + 0.017, 0.050), "PlasticGrey", 0.004)
        z, pen = 0.0185, 0.0026

        def line(points, color):
            m.tube([(x, y, z) for x, y in points], pen, color, 4, caps=False)

        # learning curve
        line([(-0.60, 0.34), (-0.60, -0.16), (-0.02, -0.165)], "PlasticBlack")
        line([(-0.62, 0.31), (-0.60, 0.345), (-0.58, 0.31)], "PlasticBlack")
        line([(-0.05, -0.145), (-0.015, -0.165), (-0.05, -0.185)], "PlasticBlack")
        rnd = random.Random(8)
        line([(-0.58 + i * 0.018, -0.12 + 0.42 * math.exp(-i / 7) + rnd.uniform(-0.010, 0.010)) for i in range(30)], "PlasticBlue")
        line([(-0.58 + i * 0.018, -0.06 + 0.36 * math.exp(-i / 9) + rnd.uniform(-0.008, 0.008)) for i in range(30)], "PlasticRed")
        # layers of a network
        columns = [[(0.14, y) for y in (0.26, 0.13, 0.0)], [(0.33, y) for y in (0.32, 0.19, 0.06, -0.07)], [(0.52, y) for y in (0.20, 0.06)]]
        for left, right in zip(columns, columns[1:]):
            for x1, y1 in left:
                for x2, y2 in right:
                    line([(x1 + 0.026, y1), (x2 - 0.026, y2)], "PlasticBlack")
        for color, column in zip(("PlasticBlue", "PlasticGreen", "PlasticRed"), columns):
            for x, y in column:
                m.ring(0.026, pen, (x, y, z), color, "z", 18, 4)
        # notes
        for row in range(4):
            y = -0.23 - row * 0.045
            line([(-0.60, y), (-0.585, y - 0.012), (-0.56, y + 0.018)], "PlasticGreen")
            x = -0.53
            for _ in range(5 - row % 2):
                length = rnd.uniform(0.035, 0.09)
                line([(x + length * k / 8, y + (0.009 if k % 2 else -0.006) * rnd.uniform(0.6, 1.2)) for k in range(9)], "PlasticBlack")
                x += length + 0.022
        for row in range(3):
            y = -0.22 - row * 0.05
            line([(0.16 + k * 0.012, y + (0.010 if k % 2 else -0.007) * rnd.uniform(0.6, 1.2)) for k in range(14 + 6 * (row % 2))], "PlasticBlue")


def batten_lamp(m, center, length, ceiling, along="x"):
    """Long lamp with a white cover on two steel wires. center = middle of the lower side."""
    with m.at(center, (0, 90 if along == "z" else 0, 0)):
        m.box((length + 0.03, 0.045, 0.110), (0, 0.040, 0), "PaintWhite", 0.006, grain="x")
        m.box((length, 0.022, 0.150), (0, 0.011, 0), "GlowLamp", 0.006, segments=2, grain="x")
        for side in (-1, 1):
            m.box((0.018, 0.060, 0.160), (side * (length / 2 + 0.010), 0.030, 0), "PlasticWhite", 0.004)
            x = side * length * 0.36
            up = ceiling - center[1]
            for dz in (-0.045, 0.045):
                m.tube([(x, 0.062, dz), (x, min(up - 0.01, 0.16), 0)], 0.0016, "Steel", 4)
            m.tube([(x, min(up - 0.01, 0.16), 0), (x, up, 0)], 0.0016, "Steel", 4)
            m.cylinder(0.022, 0.014, (x, up - 0.007, 0), "Galvanised", "y", 16)
        m.tube(curve([(length * 0.30, 0.062, 0), (length * 0.31, up * 0.5, 0.012), (length * 0.30, up, 0)], 6), 0.0042, "PlasticWhite", 6)


def floor_lines(m, rectangle, width=0.05, color="PaintYellow", y=0.0, open_side=None):
    """Painted frame on the floor. rectangle = (x1, z1, x2, z2), open_side = side without a line (left, right, back, front)."""
    x1, z1, x2, z2 = rectangle
    h = 0.0012
    if open_side != "back":
        m.box((x2 - x1, h, width), ((x1 + x2) / 2, y + h / 2, z1 + width / 2), color, 0, grain="x")
    if open_side != "front":
        m.box((x2 - x1, h, width), ((x1 + x2) / 2, y + h / 2, z2 - width / 2), color, 0, grain="x")
    if open_side != "left":
        m.box((width, h, z2 - z1 - 2 * width), (x1 + width / 2, y + h / 2, (z1 + z2) / 2), color, 0, grain="z")
    if open_side != "right":
        m.box((width, h, z2 - z1 - 2 * width), (x2 - width / 2, y + h / 2, (z1 + z2) / 2), color, 0, grain="z")


def extinguisher(m, position, yaw=0):
    """Fire extinguisher with its sign. position = on the wall, 0.75 m above the floor."""
    with m.at(position, (0, yaw, 0)):
        z = 0.095
        m.box((0.05, 0.36, 0.012), (0, 0, 0.006), "PaintBlack", 0.002)
        for y in (-0.10, 0.13):
            m.lathe([(0.079, -0.010), (0.082, -0.010), (0.082, 0.010), (0.079, 0.010)], (0, y, z), "Steel", "y", 28)
        m.lathe([(0, -0.27), (0.060, -0.27), (0.076, -0.255), (0.078, -0.23), (0.078, 0.17), (0.066, 0.215), (0.030, 0.240), (0.022, 0.265), (0, 0.265)], (0, 0, z), "PaintRed", "y", 28)
        m.lathe([(0.0786, -0.06), (0.0786, 0.07)], (0, 0, z), "Paper", "y", 28)
        m.cylinder(0.020, 0.045, (0, 0.28, z), "Brass", "y", 14)
        m.box((0.020, 0.012, 0.15), (0, 0.318, z + 0.03), "PlasticBlack", 0.003, (-12, 0, 0))
        m.box((0.020, 0.010, 0.13), (0, 0.292, z + 0.045), "PlasticBlack", 0.003)
        m.lathe([(0.020, 0), (0.020, 0.010), (0, 0.011)], (0.022, 0.275, z + 0.018), "Chrome", "z", 14)
        m.tube(curve([(-0.02, 0.28, z), (-0.075, 0.27, z), (-0.098, 0.18, z + 0.01), (-0.092, 0.0, z + 0.015), (-0.088, -0.14, z + 0.012)], 6), 0.008, "Rubber", 8)
        m.tube([(-0.088, -0.13, z + 0.012), (-0.088, -0.22, z + 0.012)], [0.010, 0.016], "PlasticBlack", 10)
        m.label("sign_extinguisher", (0.20, 0.20), (0, 0.62, 0.003))


# ---------- server corner ----------

TILE = 0.60
TILE_TOP = 0.030


def raised_floor(m, x1, z1, x2, z2, vents=(), openings=()):
    """Tiles 3 cm above the concrete between the walls at x2 and z1. The two open sides have a ramped edge.
    vents = tiles (column, row) with slots for air, openings = tiles with a brush opening for cables. Column 0 is at x2, row 0 at z1."""
    columns, rows = math.ceil((x2 - x1) / TILE - 0.01), math.ceil((z2 - z1) / TILE - 0.01)
    for column in range(columns):
        for row in range(rows):
            right, back = x2 - column * TILE, z1 + row * TILE
            left, front = max(x1, right - TILE), min(z2, back + TILE)
            w, d = right - left, front - back
            cx, cz = (left + right) / 2, (back + front) / 2
            m.box((w - 0.003, TILE_TOP - 0.001, d - 0.003), (cx, 0.001, cz), "PlasticGrey", 0.0018, base=True)
            if (column, row) in vents:
                for i in range(12):
                    for side in (-1, 1):
                        m.box((w * 0.38, 0.0006, 0.018), (cx + side * w * 0.225, TILE_TOP + 0.0002, cz - d * 0.40 + i * d * 0.0727), "Void", 0)
            if (column, row) in openings:
                m.box((0.26, 0.008, 0.12), (cx, TILE_TOP + 0.002, cz), "PlasticBlack", 0.003)
                m.box((0.22, 0.0010, 0.08), (cx, TILE_TOP + 0.0066, cz), "Bristle", 0)
                m.box((0.22, 0.0012, 0.004), (cx, TILE_TOP + 0.0068, cz), "Void", 0)
    ramp = [(0, 0.0), (0.075, 0.0), (0.075, 0.003), (0.004, TILE_TOP + 0.002), (0, TILE_TOP + 0.002)]
    m.extrude([(z2 + a, b) for a, b in ramp], x2 - x1 + 0.07, ((x1 + x2) / 2 - 0.035, 0, 0), "Galvanised", "x")
    m.extrude([(x1 - a, b) for a, b in ramp], z2 - z1 + 0.07, (0, 0, (z1 + z2) / 2 + 0.035), "Galvanised", "z")


def rack_place(m, x, z, y=TILE_TOP, size=(0.60, 0.90)):
    """Marked place of a server rack: tape around it, four plates for the feet."""
    w, d = size
    floor_lines(m, (x - w / 2 - 0.055, z - d / 2 - 0.055, x + w / 2 + 0.055, z + d / 2 + 0.055), 0.04, "PlasticYellow", y)
    for sx in (-1, 1):
        for sz in (-1, 1):
            m.box((0.09, 0.0015, 0.09), (x + sx * (w / 2 - 0.06), y + 0.0008, z + sz * (d / 2 - 0.06)), "SteelDark", 0)
            m.cylinder(0.008, 0.0010, (x + sx * (w / 2 - 0.06), y + 0.0018, z + sz * (d / 2 - 0.06)), "Void", "y", 8, 0)


def cable_ladder(m, start, end, width=0.30, ceiling=None, wall=None):
    """Steel cable tray like a ladder, along x or z at the height of start. Threaded rods go up to the ceiling."""
    start, end = Vector(start), Vector(end)
    along = (end - start).normalized()
    length = (end - start).length
    across = along.cross(Vector((0, 1, 0)))
    middle = (start + end) / 2
    is_x = abs(along.x) > 0.5
    for side in (-1, 1):
        size = (length, 0.055, 0.012) if is_x else (0.012, 0.055, length)
        m.box(size, middle + across * side * width / 2, "Galvanised", 0.002, grain="x" if is_x else "z")
    for i in range(int(length / 0.25) + 1):
        p = start + along * min(length - 0.02, 0.02 + i * 0.25)
        m.box((0.022, 0.012, width) if is_x else (width, 0.012, 0.022), p - Vector((0, 0.012, 0)), "Galvanised", 0)
    if ceiling:
        count = max(2, int(length / 1.3) + 1)
        for i in range(count):
            p = start + along * (0.15 + (length - 0.30) * i / (count - 1))
            for side in (-1, 1):
                q = p + across * side * (width / 2 + 0.022)
                m.tube([q - Vector((0, 0.045, 0)), Vector((q.x, ceiling, q.z))], 0.004, "Steel", 5)
            m.box((0.030, 0.022, width + 0.09) if is_x else (width + 0.09, 0.022, 0.030), p - Vector((0, 0.038, 0)), "Galvanised", 0)


def cable_bundle(m, points, colors, spread=0.10, radius=0.0036, seed=5, vertical=False):
    """Several cables lying next to each other along the same way."""
    rnd = random.Random(seed)
    points = [Vector(p) for p in points]
    for i, color in enumerate(colors):
        offset = (i / max(1, len(colors) - 1) - 0.5) * spread
        line = []
        for index, point in enumerate(points):
            along = (points[min(index + 1, len(points) - 1)] - points[max(index - 1, 0)])
            along.y = 0
            across = along.normalized().cross(Vector((0, 1, 0))) if along.length > 1e-4 else Vector((1, 0, 0))
            line.append(point + across * (offset + rnd.uniform(-0.006, 0.006)) + Vector((0, rnd.uniform(0, 0.008), 0)))
        m.tube(rounded(line, 0.09, 4), radius * rnd.uniform(0.9, 1.5), color, 6)


def spare_cable(m, position, color="PlasticBlack", radius=0.075, plug="PlasticBlack", yaw=0):
    """Coil of a ready cable that hangs from the tray. position = where it hangs on the tray."""
    with m.at(position, (0, yaw, 0)):
        points = [(0, 0.0, 0)]
        for i in range(4 * 12 + 1):
            a = i / 12 * 2 * math.pi
            points.append((math.sin(a) * radius * (0.9 + 0.04 * (i // 12)), -0.05 - radius + math.cos(a) * radius, 0.006 * (i / 12) - 0.012))
        m.tube(points, 0.0048, color, 6)
        m.box((0.016, 0.022, 0.034), (0, -0.052, 0), "PlasticWhite", 0.003)
        m.box((0.030, 0.050, 0.024), (radius * 0.9, -0.05 - radius * 1.6, 0.014), plug, 0.004)


def power_socket(m, position, yaw=0, color="PlasticBlue"):
    """Industrial socket, faces +z, slanted downwards."""
    with m.at(position, (0, yaw, 0)):
        m.box((0.10, 0.13, 0.055), (0, 0, 0.0275), "PlasticGrey", 0.008, segments=2)
        with m.at((0, -0.015, 0.055), (22, 0, 0)):
            m.cylinder(0.036, 0.055, (0, 0, 0.02), color, "z", 24, 0.004)
            m.cylinder(0.044, 0.012, (0, 0, 0.055), color, "z", 24, 0.004)
            m.box((0.040, 0.014, 0.022), (0, 0.047, 0.045), color, 0.004)


def ups(m, position, yaw=0):
    """Battery cabinet for power cuts, 0.38 x 0.90 x 0.72 m."""
    w, h, d = 0.38, 0.90, 0.72
    with m.at(position, (0, yaw, 0)):
        castors(m, w - 0.10, d - 0.12, 0.030)
        m.box((w, h - 0.08, d - 0.03), (0, 0.075, -0.015), "PaintBlack", 0.006, base=True, grain="y")
        m.box((w - 0.004, h - 0.085, 0.030), (0, 0.078, d / 2 - 0.018), "PlasticBlack", 0.008, base=True, grain="y", segments=2)
        for i in range(16):
            m.box((w - 0.08, 0.008, 0.002), (0, 0.16 + i * 0.026, d / 2 - 0.0028), "Void", 0)
        m.box((0.15, 0.075, 0.003), (0, 0.80, d / 2 - 0.002), "PlasticSmooth", 0)
        for i in range(5):
            m.box((0.014, 0.012 + i * 0.006, 0.001), (-0.045 + i * 0.020, 0.782 + i * 0.003, d / 2 + 0.0002), "GlowGreen", 0)
        m.cylinder(0.009, 0.006, (0.12, 0.80, d / 2), "GlowGreen", "z", 14)
        m.label("warning", (0.06, 0.06), (-0.12, 0.66, d / 2 - 0.0020))


def wall_cabinet(m, position, yaw=0):
    """Small network cabinet with a glass door. position = middle on the wall. 0.60 x 0.50 x 0.40 m."""
    w, h, d = 0.60, 0.50, 0.40
    with m.at(position, (0, yaw, 0)):
        t = 0.012
        for side in (-1, 1):
            m.box((t, h, d), (side * (w / 2 - t / 2), 0, d / 2), "PaintBlack", 0.003, grain="y")
            m.box((w, t, d), (0, side * (h / 2 - t / 2), d / 2), "PaintBlack", 0.003, grain="x")
            m.box((0.020, h - 0.03, 0.020), (side * 0.245, 0, d - 0.06), "Steel", 0, grain="y")
        m.box((w - 0.01, h - 0.01, 0.006), (0, 0, 0.004), "PaintBlack", 0)
        for row, y in enumerate((0.16, 0.08, -0.03, -0.13)):
            m.box((0.475, 0.042, 0.10), (0, y, d - 0.095), "PlasticBlack" if row != 1 else "PaintGrey", 0.002)
            for i in range(16):
                m.box((0.014, 0.012, 0.001), (-0.19 + i * 0.025, y + 0.004, d - 0.0445), "Void", 0)
                if row in (0, 2) and i % 3 != 1:
                    m.box((0.004, 0.003, 0.001), (-0.19 + i * 0.025, y + 0.015, d - 0.0443), "GlowGreen" if i % 4 else "GlowCyan", 0)
        colors = ("PlasticBlue", "PlasticYellow", "PlasticBlue", "PlasticGrey", "PlasticBlue", "PlasticRed")
        for i, color in enumerate(colors):
            x1, x2 = -0.19 + i * 0.05, -0.165 + (i * 3 % 8) * 0.045
            m.tube(curve([(x1, 0.164, d - 0.045), (x1, 0.150, d - 0.022), ((x1 + x2) / 2, 0.055 - i * 0.004, d - 0.018), (x2, -0.005, d - 0.022), (x2, -0.026, d - 0.045)], 5), 0.0026, color, 5)
        # frame and glass of the door
        for side in (-1, 1):
            m.box((0.035, h, 0.018), (side * (w / 2 - 0.0175), 0, d + 0.010), "PaintBlack", 0.004, grain="y")
            m.box((w - 0.07, 0.035, 0.018), (0, side * (h / 2 - 0.0175), d + 0.010), "PaintBlack", 0.004, grain="x")
        m.box((w - 0.066, h - 0.066, 0.004), (0, 0, d + 0.010), "Glass", 0)
        m.box((0.012, 0.05, 0.010), (w / 2 - 0.018, 0, d + 0.024), "Steel", 0.003)


def long_desk(m, position, length=2.4):
    """Main desk of the workshop, faces +z. Top at 0.75 m like the first desk. position = middle on the floor, the back is at -0.38."""
    top, depth = 0.75, 0.76
    with m.at(position):
        m.box((length, 0.038, depth), (0, top - 0.019, 0), "WoodDesk", 0.005, grain="x", segments=2)
        for side in (-1, 1):
            x = side * (length / 2 - 0.16)
            # legs like a T
            m.box((0.09, top - 0.10, 0.065), (x, 0.045, -0.04), "PaintBlack", 0.005, base=True, grain="y")
            m.box((0.07, 0.035, 0.68), (x, 0.012, 0), "PaintBlack", 0.008, base=True, grain="z")
            m.box((0.06, 0.028, 0.60), (x, top - 0.054, 0), "PaintBlack", 0.004, grain="z")
            for z in (-0.31, 0.31):
                m.cylinder(0.022, 0.014, (x, 0.007, z), "Rubber", "y", 14)
        m.box((length - 0.40, 0.050, 0.035), (0, top - 0.068, -0.10), "PaintBlack", 0.004, grain="x")
        # tray for the cables
        m.box((length - 0.70, 0.004, 0.13), (-0.02, 0.60, -0.27), "PaintBlack", 0)
        for z in (-0.335, -0.205):
            m.box((length - 0.70, 0.05, 0.004), (-0.02, 0.625, z), "PaintBlack", 0, grain="x")
        for x in (-0.7, 0, 0.7):
            m.box((0.02, 0.12, 0.004), (x, 0.66, -0.337), "PaintBlack", 0)
        m.box((0.52, 0.042, 0.055), (-0.25, 0.625, -0.27), "PlasticWhite", 0.004)
        # roll container on the right
        cabinet(m, (length / 2 - 0.42, 0, 0.0), 0, (0.42, 0.58, 0.58), "PlasticWhite", drawers=3)
        # outlet for cables
        m.cylinder(0.032, 0.004, (-0.36, top + 0.002, -0.30), "PlasticBlack", "y", 20)


# ---------- office ----------

def printer(m, position, yaw=0):
    with m.at(position, (0, yaw, 0)):
        m.box((0.42, 0.20, 0.34), (0, 0.008, 0), "PlasticGrey", 0.014, base=True, segments=2)
        m.box((0.40, 0.035, 0.32), (0, 0.205, -0.005), "PlasticWhite", 0.012, base=True, segments=2)
        m.box((0.32, 0.055, 0.010), (0, 0.125, 0.167), "Void", 0)
        m.box((0.29, 0.006, 0.17), (0, 0.105, 0.225), "PlasticGrey", 0.002, (-6, 0, 0))
        m.box((0.21, 0.004, 0.20), (0, 0.113, 0.205), "Paper", 0, (-6, 0, 0))
        m.box((0.36, 0.050, 0.008), (0, 0.045, 0.169), "PlasticWhite", 0.002)
        m.box((0.075, 0.032, 0.003), (0.14, 0.215, 0.158), "PlasticSmooth", 0, (-25, 0, 0))
        m.box((0.008, 0.008, 0.003), (0.05, 0.215, 0.158), "GlowGreen", 0)


def binder_shelf(m, position, yaw=0, length=1.1, seed=2):
    """Board on two brackets with binders and small boxes. position = on the wall at the upper side of the board."""
    rnd = random.Random(seed)
    with m.at(position, (0, yaw, 0)):
        m.box((length, 0.024, 0.28), (0, -0.012, 0.145), "WoodPly", 0.003, grain="x")
        for x in (-length * 0.36, length * 0.36):
            m.box((0.030, 0.20, 0.004), (x, -0.125, 0.004), "PaintBlack", 0)
            m.box((0.030, 0.004, 0.24), (x, -0.027, 0.122), "PaintBlack", 0)
            m.tube([(x, -0.20, 0.008), (x, -0.030, 0.21)], 0.005, "PaintBlack", 6)
        x = -length / 2 + 0.03
        for i in range(9):
            width = rnd.choice((0.050, 0.075, 0.075))
            color = ("PlasticBlack", "PlasticBlue", "PlasticBlack", "PlasticGrey", "PlasticRed", "PlasticBlue", "PlasticBlack", "PlasticGreen", "PlasticGrey")[i]
            lean = -9 if i == 8 else 0
            with m.at((x + width / 2 + (0.026 if lean else 0), 0, 0.15), (0, 0, -lean)):
                m.box((width - 0.003, 0.315, 0.25), (0, 0, 0), color, 0.002, base=True)
                m.box((width * 0.70, 0.12, 0.001), (0, 0.20, 0.1256), "Paper", 0)
                m.cylinder(0.010, 0.001, (0, 0.060, 0.1256), "Void", "z", 12, 0)
            x += width
        storage_box(m, (length / 2 - 0.16, 0, 0.15), 0, (0.26, 0.17, 0.24), "PlasticGrey", "PlasticBlue")


def waste_bin(m, position):
    """Black bin for paper."""
    with m.at(position):
        m.lathe([(0, 0.008), (0.115, 0.008), (0.118, 0.0), (0.122, 0.004), (0.150, 0.33), (0.156, 0.335), (0.154, 0.342), (0.145, 0.340), (0.116, 0.014), (0, 0.014)], (0, 0, 0), "PlasticBlack", "y", 28)
        rnd = random.Random(6)
        for i in range(6):
            m.box((0.07, 0.06, 0.065), (rnd.uniform(-0.06, 0.06), 0.24 + rnd.uniform(-0.03, 0.05), rnd.uniform(-0.06, 0.06)), "Paper", 0.022,
                  (rnd.uniform(0, 90), rnd.uniform(0, 90), rnd.uniform(0, 90)), segments=1)
