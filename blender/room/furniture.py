"""Shell, door, desks, racks and technology of the garage, all at their final place. Used by make_room.py."""
import math
import random

from mathutils import Vector

from roomlib import Model, curve, rounded

W, D, H = 3.0, 3.5, 2.7   # half width, half depth, height
DOOR_HALF = 1.45
DOOR_HEIGHT = 2.2
HATCH = (-0.75, 0.09, 0.60, 0.40)  # middle x, bottom, width, height
DOOR_Z = 3.465  # inner surface of the door


# ---------- shell ----------

def shell():
    m = Model()

    def wall(mat, start, along, length, normal_up=False):
        """Rectangle with texture coordinates in metres, u from the left as seen from inside, v from the floor."""
        parts = 8
        for i in range(parts):
            u1, u2 = length * i / parts, length * (i + 1) / parts
            for j in range(3):
                v1, v2 = H * j / 3, H * (j + 1) / 3
                corner = [Vector(start) + Vector(along) * u + Vector((0, v, 0)) for u, v in ((u1, v1), (u2, v1), (u2, v2), (u1, v2))]
                m.quad(corner, mat, [(u1, v1), (u2, v1), (u2, v2), (u1, v2)])

    wall("Wall_Back", (-W, 0, -D), (1, 0, 0), 2 * W)
    wall("Wall_Left", (-W, 0, D), (0, 0, -1), 2 * D)
    wall("Wall_Right", (W, 0, -D), (0, 0, 1), 2 * D)
    wall("Wall_Door", (W, 0, D), (-1, 0, 0), 2 * W)
    for i in range(6):
        for j in range(7):
            x1, z1 = -W + i, -D + j
            # floor: u = x from the left, v = 0 at the door
            m.quad([(x1, 0, z1 + 1), (x1 + 1, 0, z1 + 1), (x1 + 1, 0, z1), (x1, 0, z1)], "Floor",
                   [(i, 6 - j), (i + 1, 6 - j), (i + 1, 7 - j), (i, 7 - j)])
            m.quad([(x1, H, z1), (x1 + 1, H, z1), (x1 + 1, H, z1 + 1), (x1, H, z1 + 1)], "Ceiling",
                   [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)])

    # steel beams under the ceiling
    for z in (-1.55, 1.25):
        t, b, h, web = 0.012, 0.075, 0.15, 0.007
        top = H + 0.002
        outline = [(-b, top), (-b, top - t), (-web, top - t - 0.006), (-web, top - h + t + 0.006), (-b, top - h + t), (-b, top - h),
                   (b, top - h), (b, top - h + t), (web, top - h + t + 0.006), (web, top - t - 0.006), (b, top - t), (b, top)]
        m.extrude(outline, 2 * W, (0, 0, z), "PaintBeam", "x")
        for x in (-W + 0.006, W - 0.006):
            m.box((0.012, 0.24, 0.22), (x, H - 0.10, z), "PaintBeam", 0.002)
            for dy in (-0.19, -0.01):
                for dz in (-0.085, 0.085):
                    m.screw((x - math.copysign(0.006, x), H + dy - 0.005, z + dz), (0, -90 if x > 0 else 90, 0), 0.009, "RustySteel", True)

    # skirting of cement along the walls, slightly uneven
    outline = [(0, 0), (0.014, 0), (0.012, 0.07), (0.004, 0.082), (0, 0.083)]
    m.extrude([(-D + a, b) for a, b in outline], 2 * W, (0, 0, 0), "Concrete", "x")
    m.extrude([(-W + a, b) for a, b in outline], 2 * D, (0, 0, 0), "Concrete", "z")
    m.extrude([(W - a, b) for a, b in outline], 2 * D, (0, 0, 0), "Concrete", "z")
    for side in (-1, 1):
        m.extrude([(D - a, b) for a, b in outline], W - DOOR_HALF - 0.13, (side * (W + DOOR_HALF + 0.13) / 2, 0, 0), "Concrete", "x")
    return m


# ---------- pipes, cables, sockets ----------

def clamp(m, center, radius, wall_direction, distance, axis):
    """Pipe clamp with a threaded rod to the wall."""
    m.lathe([(radius + 0.001, -0.009), (radius + 0.005, -0.009), (radius + 0.005, 0.009), (radius + 0.001, 0.009)], center, "Galvanised", axis, 20)
    c, d = Vector(center), Vector(wall_direction)
    m.tube([c + d * radius, c + d * distance], 0.004, "Steel", 6)
    across = Vector((0, 1, 0)) if axis != "y" else d.cross(Vector((0, 1, 0)))
    for sign in (-1, 1):
        m.box((0.014, 0.014, 0.014), c + across * sign * (radius + 0.009), "Galvanised", 0.002)


def socket(m, center, rotation=(0, 0, 0), count=2, plugs=()):
    """Surface mounted sockets, faces +z."""
    with m.at(center, rotation):
        width = 0.075 * count + 0.01
        m.box((width, 0.085, 0.042), (0, 0, 0.021), "PlasticWhite", 0.006, segments=3)
        for i in range(count):
            x = (i - (count - 1) / 2) * 0.075
            m.box((0.066, 0.066, 0.006), (x, 0, 0.043), "PlasticWhite", 0.0025)
            m.lathe([(0.0, 0.004), (0.0195, 0.004), (0.0195, 0.0185), (0.0225, 0.0205), (0.0235, 0.018)], (x, 0, 0.0275), "PlasticWhite", "z", 28)
            for dx in (-0.0095, 0.0095):
                m.cylinder(0.0025, 0.0006, (x + dx, 0, 0.0320), "Void", "z", 10, 0)
            for dy in (-0.0185, 0.0185):
                m.box((0.005, 0.002, 0.012), (x, dy, 0.038), "Brass", 0.0004)
            if i in plugs:
                m.lathe([(0.019, 0), (0.019, 0.02), (0.017, 0.032), (0.010, 0.040), (0, 0.041)], (x, 0, 0.033), "PlasticBlack", "z", 24)


def conduit(m, points, radius=0.010, mat="PvcGrey"):
    m.tube(rounded(points, 0.05), radius, mat, 10)


def waste_pipe(m, px, pz):
    m.lathe([(0.055, 0), (0.055, H)], (px, 0, pz), "PvcGrey", "y", 28)
    for y in (0.75, 2.05):
        m.lathe([(0.055, -0.06), (0.063, -0.058), (0.063, 0.03), (0.066, 0.034), (0.066, 0.052), (0.063, 0.056), (0.055, 0.058)], (px, y, pz), "PvcGrey", "y", 28)
    for y in (0.4, 1.5, 2.4):
        clamp(m, (px, y, pz), 0.056, (0, 0, -1), 0.075, "y")


def light_switch(m, center):
    """At the door wall, faces -z."""
    with m.at(center, (0, 180, 0)):
        m.box((0.08, 0.08, 0.035), (0, 0, 0.0175), "PlasticWhite", 0.005, segments=3)
        m.box((0.052, 0.052, 0.012), (0, 0, 0.037), "PlasticWhite", 0.003, (5, 0, 0))


def emergency_lamp(m, center):
    """At the door wall, faces -z."""
    with m.at(center, (0, 180, 0)):
        m.lathe([(0.075, 0), (0.078, 0.008), (0.078, 0.035), (0.068, 0.045), (0.066, 0.045)], (0, 0, 0), "PaintGrey", "z", 28)
        m.lathe([(0.062, 0.03), (0.062, 0.06), (0.052, 0.085), (0.030, 0.10), (0, 0.105)], (0, 0, 0), "GlowEmergency", "z", 28)
        for angle in (0, 60, 120):
            c, s = math.cos(math.radians(angle)), math.sin(math.radians(angle))
            m.tube(curve([(c * r, s * r, z) for r, z in ((0.072, 0.04), (0.070, 0.075), (0.048, 0.105), (0, 0.114), (-0.048, 0.105), (-0.070, 0.075), (-0.072, 0.04))], 4), 0.0025, "Steel", 6)
        m.ring(0.0715, 0.0025, (0, 0, 0.07), "Steel", "z", 32, 6)


def pipes(rack_sockets=(-2.05, -1.0, 0.05)):
    """rack_sockets: places of the sockets above the steel rack at the right wall."""
    m = Model()
    # copper heating pipes along the left wall, partly insulated
    for index, height in enumerate((2.60, 2.52)):
        x = -W + 0.055
        m.tube(rounded([(x, height, D - 0.02), (x, height, -D + 0.10 + index * 0.06), (x + 0.10 + index * 0.02, height, -D + 0.045 + index * 0.0),
                        (x + 0.25 - index * 0.09, height, -D + 0.045), (x + 0.25 - index * 0.09, 0.0, -D + 0.045)], 0.05), 0.011, "Copper", 12)
        for z in (3.1, 2.1, 1.1, 0.1, -0.9, -1.9, -2.9):
            clamp(m, (x, height, z), 0.011, (-1, 0, 0), 0.055, "z")
        for z in (2.6, -0.4):
            m.lathe([(0.0115, -0.018), (0.0135, -0.016), (0.0135, 0.016), (0.0115, 0.018)], (x, height, z + index * 0.05), "Copper", "z", 16)
        for y in (0.4, 1.3, 2.1):
            clamp(m, (x + 0.25 - index * 0.09, y, -D + 0.045), 0.011, (0, 0, -1), 0.045, "y")
    # insulation on the upper pipe
    m.lathe([(0.012, -0.75), (0.032, -0.75), (0.032, 0.75), (0.012, 0.75)], (-W + 0.055, 2.60, 1.35), "Foam", "z", 18)
    for z in (0.61, 1.1, 1.6, 2.09):
        m.lathe([(0.0325, -0.02), (0.0332, -0.019), (0.0332, 0.019), (0.0325, 0.02)], (-W + 0.055, 2.60, z), "PlasticBlack", "z", 18)
    # valve with red wheel
    x = -W + 0.055 + 0.16
    m.cylinder(0.018, 0.05, (x, 1.05, -D + 0.045), "Brass", "y", 6, 0.003)
    m.cylinder(0.008, 0.05, (x, 1.05, -D + 0.075), "Brass", "z", 12)
    m.ring(0.026, 0.0045, (x, 1.05, -D + 0.10), "PlasticRed", "z", 24, 8)
    for angle in (0, 60, 120):
        m.box((0.05, 0.006, 0.005), (x, 1.05, -D + 0.10), "PlasticRed", 0.001, (0, 0, angle))

    # waste water pipe in the corner back right
    waste_pipe(m, W - 0.075, -D + 0.075)

    # cable duct along the right wall to the bench, conduits from the fuse box
    m.box((0.04, 0.06, 5.75), (W - 0.02, 2.42, 0.42), "PlasticWhite", 0.002, grain="z")
    m.box((0.003, 0.05, 5.74), (W - 0.0415, 2.42, 0.42), "PlasticWhite", 0.001, grain="z")
    for z in (-0.7, 1.35, 3.25):
        m.box((0.0445, 0.064, 0.05), (W - 0.0222, 2.42, z), "PlasticWhite", 0.002)
    conduit(m, [(2.30, 1.80, D - 0.02), (2.30, 2.42, D - 0.02), (W - 0.02, 2.42, D - 0.02), (W - 0.02, 2.42, D - 0.25)])
    conduit(m, [(2.20, 1.80, D - 0.02), (2.20, 2.58, D - 0.02), (2.20, 2.67, D - 0.10), (0.35, 2.67, D - 0.10), (0.35, 2.67, 1.36)])
    conduit(m, [(0.35, 2.67, 1.14), (0.35, 2.67, 0.3), (0.10, 2.67, 0.3)])
    for x in (1.7, 1.0, 0.45):
        m.box((0.02, 0.022, 0.018), (x, 2.68, D - 0.10), "PvcGrey", 0.002)
    for z in (2.6, 1.8, 0.7):
        m.box((0.018, 0.022, 0.02), (0.35, 2.68, z), "PvcGrey", 0.002)
    for z in rack_sockets:
        conduit(m, [(W - 0.02, 2.40, z), (W - 0.02, 1.52, z)])
        socket(m, (W, 1.48, z), (0, -90, 0), 2)
    # junction box
    m.box((0.05, 0.11, 0.11), (W - 0.025, 2.20, 0.62), "PvcGrey", 0.006)
    m.cylinder(0.04, 0.006, (W - 0.052, 2.20, 0.62), "PvcGrey", "x", 24)
    conduit(m, [(W - 0.02, 2.40, 0.62), (W - 0.02, 2.25, 0.62)])

    # along the back wall to the main desk and to the left workbench
    conduit(m, [(W - 0.02, 2.42, -D + 0.30), (W - 0.02, 2.42, -D + 0.018), (-1.22, 2.42, -D + 0.018), (-1.22, 1.06, -D + 0.018)])
    for x in (2.3, 1.4, 0.5, -0.4, -1.0):
        m.box((0.018, 0.026, 0.03), (x, 2.42, -D + 0.015), "PvcGrey", 0.002)
    for y in (2.0, 1.4):
        m.box((0.026, 0.018, 0.03), (-1.22, y, -D + 0.015), "PvcGrey", 0.002)
    socket(m, (-1.22, 1.02, -D), (0, 0, 0), 2, (0,))
    conduit(m, [(-1.22, 0.98, -D + 0.018), (-1.22, 0.55, -D + 0.018), (-0.72, 0.55, -D + 0.018)])
    socket(m, (-0.64, 0.55, -D), (0, 0, 0), 3, (0, 1))
    conduit(m, [(-1.26, 2.42, -D + 0.018), (-W + 0.40, 2.42, -D + 0.018), (-W + 0.40, 2.35, -D + 0.018)])
    m.box((0.09, 0.09, 0.045), (-W + 0.40, 2.31, -D + 0.022), "PvcGrey", 0.005)
    for z in (-1.75, -0.9):
        socket(m, (-W, 1.02, z), (0, 90, 0), 3, (1,) if z > -1 else ())
    conduit(m, [(-W + 0.018, 1.02, -1.62), (-W + 0.018, 1.02, -1.03)])
    conduit(m, [(-W + 0.018, 1.02, -1.88), (-W + 0.018, 1.02, -2.4), (-W + 0.018, 2.31, -2.4), (-W + 0.018, 2.31, -D + 0.02), (-W + 0.36, 2.31, -D + 0.02)])

    # light switch next to the door
    light_switch(m, (1.80, 1.12, D))
    conduit(m, [(1.80, 1.16, D - 0.018), (1.80, 2.58, D - 0.018), (1.80, 2.67, D - 0.08)])

    # emergency lamp above the fuse box
    emergency_lamp(m, (2.72, 2.12, D))
    conduit(m, [(2.72, 2.19, D - 0.018), (2.72, 2.42, D - 0.018)])
    return m


# ---------- garage door ----------

def door():
    m = Model()
    count, height = 4, DOOR_HEIGHT / 4
    z = DOOR_Z

    def panel_outline(bottom, top):
        """Section of a panel: flat with three flat grooves, rounded lips. a = z (inner side is smaller), b = y."""
        points = [(z + 0.035, bottom + 0.004), (z + 0.004, bottom + 0.004), (z, bottom + 0.010)]
        h = top - bottom
        for share in (0.25, 0.5, 0.75):
            y = bottom + h * share
            points += [(z, y - 0.012), (z + 0.006, y - 0.007), (z + 0.006, y + 0.007), (z, y + 0.012)]
        points += [(z, top - 0.010), (z + 0.004, top - 0.004), (z + 0.035, top - 0.004)]
        return points

    hx, hy, hw, hh = HATCH
    for index in range(count):
        bottom, top = index * height + 0.02, (index + 1) * height + 0.02
        outline = panel_outline(bottom, top)
        if index == 0:
            left_length = hx - hw / 2 + DOOR_HALF
            right_length = DOOR_HALF - (hx + hw / 2)
            m.extrude(outline, left_length, (-DOOR_HALF + left_length / 2, 0, 0), "PaintDoor", "x")
            m.extrude(outline, right_length, (DOOR_HALF - right_length / 2, 0, 0), "PaintDoor", "x")
            m.box((hw, hy - bottom - 0.002, 0.03), (hx, (hy + bottom) / 2, z + 0.018), "PaintDoor", 0.003, grain="x")
            m.box((hw, top - hy - hh - 0.006, 0.03), (hx, (hy + hh + top) / 2 - 0.002, z + 0.018), "PaintDoor", 0.003, grain="x")
        elif index == 3:
            # panel with four windows: frame strips around the openings
            y1, y2 = bottom + 0.15, top - 0.15
            m.box((2 * DOOR_HALF, y1 - bottom - 0.004, 0.032), (0, (bottom + y1) / 2, z + 0.018), "PaintDoor", 0.004, grain="x")
            m.box((2 * DOOR_HALF, top - y2 - 0.004, 0.032), (0, (top + y2) / 2, z + 0.018), "PaintDoor", 0.004, grain="x")
            window = 0.50
            centers = [-1.02, -0.34, 0.34, 1.02]
            edges = [-DOOR_HALF] + [c + s * window / 2 for c in centers for s in (-1, 1)] + [DOOR_HALF]
            for left, right in zip(edges[::2], edges[1::2]):
                m.box((right - left, y2 - y1 + 0.004, 0.032), ((left + right) / 2, (y1 + y2) / 2, z + 0.018), "PaintDoor", 0.002, grain="x")
            for c in centers:
                cy, wy = (y1 + y2) / 2, y2 - y1
                for side in (-1, 1):
                    m.box((window + 0.05, 0.028, 0.012), (c, cy + side * (wy / 2 + 0.004), z - 0.001), "PlasticBlack", 0.003)
                    m.box((0.028, wy + 0.03, 0.012), (c + side * (window / 2 + 0.004), cy, z - 0.001), "PlasticBlack", 0.003)
                m.box((window, wy, 0.004), (c, cy, z + 0.014), "GlowWindow", 0)
                for side in (-1, 1):
                    for sy in (-1, 1):
                        m.screw((c + side * (window / 2 + 0.006), cy + sy * (wy / 2 + 0.004), z - 0.007), (0, 180, 0), 0.0035)
        else:
            m.extrude(outline, 2 * DOOR_HALF, (0, 0, 0), "PaintDoor", "x")
        # steel strips at the ends and hinges
        for x in (-DOOR_HALF + 0.035, DOOR_HALF - 0.035):
            m.box((0.07, height - 0.012, 0.004), (x, (bottom + top) / 2, z - 0.001), "Galvanised", 0.001, grain="y")
        for x in (-DOOR_HALF + 0.04, -0.48, 0.48, DOOR_HALF - 0.04):
            if index < count - 1:
                if index == 0 and x == -0.48:
                    x = -0.40
                hinge(m, (x, top, z - 0.003))
        # rollers
        for side in (-1, 1):
            y = bottom + 0.05
            m.box((0.055, 0.07, 0.004), (side * (DOOR_HALF - 0.035), y, z - 0.005), "Galvanised", 0.001)
            m.box((0.04, 0.03, 0.03), (side * (DOOR_HALF - 0.02), y, z - 0.02), "Galvanised", 0.003)
            m.cylinder(0.005, 0.09, (side * (DOOR_HALF + 0.02), y, z - 0.03), "Steel", "x", 10)
            m.cylinder(0.021, 0.014, (side * (DOOR_HALF + 0.058), y, z - 0.03), "PlasticWhite", "x", 20, 0.003)

    # rubber at the bottom
    m.extrude([(z + 0.034, 0.024), (z + 0.002, 0.024), (z - 0.004, 0.010), (z + 0.006, 0.001), (z + 0.028, 0.001), (z + 0.036, 0.012)], 2 * DOOR_HALF, (0, 0, 0), "Rubber", "x")
    # frame of the door: steel angles, rails
    for side in (-1, 1):
        x = side * (DOOR_HALF + 0.055)
        m.box((0.11, DOOR_HEIGHT + 0.12, 0.004), (side * (DOOR_HALF + 0.05), (DOOR_HEIGHT + 0.12) / 2, D - 0.003), "Galvanised", 0.001, grain="y")
        m.box((0.004, DOOR_HEIGHT + 0.10, 0.075), (side * (DOOR_HALF + 0.095), (DOOR_HEIGHT + 0.10) / 2, D - 0.04), "Galvanised", 0.001, grain="y")
        for y in [0.12 + 0.24 * i for i in range(10)]:
            m.screw((side * (DOOR_HALF + 0.075), y, D - 0.005), (0, 180, 0), 0.008, "Steel", True)
        rail(m, x, side)
    # torsion spring above the door
    y = 2.42
    m.cylinder(0.0125, 3.02, (0, y, D - 0.11), "Steel", "x", 14)
    for side in (-1, 1):
        points = []
        turns, length, radius = 46, 1.0, 0.028
        for step in range(turns * 12 + 1):
            angle = step / 12 * 2 * math.pi
            points.append((side * (0.10 + length * step / (turns * 12)), y + math.sin(angle) * radius, D - 0.11 + math.cos(angle) * radius))
        m.tube(points, 0.0036, "SteelDark", 5)
        m.cylinder(0.034, 0.06, (side * 1.13, y, D - 0.11), "Galvanised", "x", 24)
        m.lathe([(0.013, -0.03), (0.060, -0.03), (0.060, -0.024), (0.050, -0.018), (0.050, 0.018), (0.060, 0.024), (0.060, 0.03), (0.013, 0.03)], (side * 1.44, y, D - 0.11), "Galvanised", "x", 30)
        m.box((0.006, 0.12, 0.13), (side * 1.52, y - 0.01, D - 0.065), "Galvanised", 0.002)
        m.tube([(side * 1.44, y, D - 0.16), (side * 1.435, 0.10, DOOR_Z - 0.012)], 0.0018, "Steel", 5)
    m.box((0.05, 0.13, 0.09), (0, y, D - 0.045), "Galvanised", 0.004)
    m.cylinder(0.036, 0.03, (0.055, y, D - 0.11), "Galvanised", "x", 24)
    m.cylinder(0.036, 0.03, (-0.055, y, D - 0.11), "Galvanised", "x", 24)

    # lock and handle, locked with a chain
    with m.at((0.05, 0.86, z), (0, 180, 0)):
        m.box((0.09, 0.20, 0.008), (0, 0, 0.004), "Galvanised", 0.002)
        m.lathe([(0.022, 0), (0.022, 0.012), (0.014, 0.018), (0.014, 0.045), (0, 0.045)], (0, 0.03, 0.006), "Steel", "z", 20)
        m.box((0.028, 0.16, 0.016), (0, 0.03, 0.055), "PlasticBlack", 0.006, (0, 0, 90), segments=3)
        m.cylinder(0.013, 0.012, (0, -0.055, 0.010), "Brass", "z", 20)
        m.box((0.003, 0.010, 0.002), (0, -0.055, 0.0165), "Void", 0)
        for sx in (-1, 1):
            for sy in (-1, 1):
                m.screw((sx * 0.035, sy * 0.09, 0.008), None, 0.005)
    for side in (-1, 1):
        m.box((1.30, 0.022, 0.006), (side * 0.72 + 0.05 * (1 - side) / 2, 0.86, z - 0.008), "Galvanised", 0.001, grain="x")
        m.box((0.03, 0.05, 0.03), (side * 1.30, 0.86, z - 0.012), "Galvanised", 0.003)
    # hatch: steel frame and tunnel
    m_frame = 0.035
    with m.at((hx, hy + hh / 2, z)):
        for side in (-1, 1):
            m.box((hw + 2 * m_frame, m_frame, 0.008), (0, side * (hh / 2 + m_frame / 2 - 0.004), -0.003), "PaintGrey", 0.002, grain="x")
            m.box((m_frame, hh, 0.008), (side * (hw / 2 + m_frame / 2 - 0.004), 0, -0.003), "PaintGrey", 0.002, grain="y")
            for sy in (-1, 0, 1):
                m.screw((side * (hw / 2 + 0.018), sy * (hh / 2 + 0.01), -0.007), (0, 180, 0), 0.005)
        t = 0.004
        depth = 0.26
        for side in (-1, 1):
            m.box((t, hh, depth), (side * (hw / 2 - t / 2), 0, depth / 2), "Galvanised", 0, grain="z")
            m.box((hw, t, depth), (0, side * (hh / 2 - t / 2), depth / 2), "Galvanised", 0, grain="z")
        m.box((hw, hh, t), (0, 0, depth), "PaintGrey", 0)
        for sx in (-0.18, 0, 0.18):
            m.box((0.02, hh - 0.04, 0.012), (sx, 0, depth - 0.008), "PaintGrey", 0.003, grain="y")
        m.label("shipping", (0.14, 0.10), (0.12, 0.05, 0.0), None)
    return m


def hinge(m, center):
    with m.at(center, (0, 180, 0)):
        for side in (-1, 1):
            m.box((0.055, 0.045, 0.0035), (0, side * 0.030, 0.0017), "Galvanised", 0.001)
            for sx in (-0.016, 0.016):
                m.screw((sx, side * 0.034, 0.0035), None, 0.0055, "Steel", True)
        for i in range(5):
            m.cylinder(0.0065, 0.0102, ((i - 2) * 0.011, 0, 0.006), "Galvanised", "x", 14, 0.0008)


def rail(m, x, side):
    """C shaped rail: vertical, curve, along the ceiling."""
    z0 = DOOR_Z - 0.030
    path = [Vector((x, 0.02, z0))]
    radius, top = 0.30, 2.36
    path.append(Vector((x, top - radius, z0)))
    for step in range(1, 13):
        angle = step / 12 * math.pi / 2
        path.append(Vector((x, top - radius + math.sin(angle) * radius, z0 - radius + math.cos(angle) * radius)))
    path.append(Vector((x, top + 0.02, 1.02)))
    section = [(-0.012, -0.018), (-0.012, -0.027), (0.016, -0.027), (0.016, 0.027), (-0.012, 0.027), (-0.012, 0.018),
               (-0.0095, 0.018), (-0.0095, 0.0245), (0.0135, 0.0245), (0.0135, -0.0245), (-0.0095, -0.0245), (-0.0095, -0.018)]
    vertices, faces = [], []
    n = len(section)
    for index, point in enumerate(path):
        direction = (path[min(index + 1, len(path) - 1)] - path[max(index - 1, 0)]).normalized()
        across = Vector((0, 0, 1)) if abs(direction.y) > 0.999 else Vector((0, -direction.z, direction.y)).normalized()
        if across.z < 0 or (abs(across.z) < 1e-6 and across.y < 0):
            across = -across
        for a, b in section:
            vertices.append(point + Vector((side, 0, 0)) * a + across * b)
    for index in range(len(path) - 1):
        for i in range(n):
            j = (i + 1) % n
            face = [index * n + i, index * n + j, (index + 1) * n + j, (index + 1) * n + i]
            faces.append(face if side > 0 else face[::-1])
    m.raw(vertices, faces, "Galvanised", None, None, None, None, "y", True)
    # hangers to the ceiling
    for z in (2.55, 1.08):
        m.box((0.004, H - 2.39, 0.03), (x + side * 0.018, (H + 2.38) / 2, z), "Galvanised", 0.0005, grain="y")
        m.box((0.05, 0.004, 0.03), (x + side * 0.038, H - 0.002, z), "Galvanised", 0.0005)


def hatch_flap():
    """Origin at the hinge axis at the top, hangs down, visible side is -z (towards the room)."""
    m = Model()
    hx, hy, hw, hh = HATCH
    w, h = hw - 0.012, hh - 0.010
    m.box((w, h, 0.012), (0, -h / 2 - 0.004, 0.004), "PaintGrey", 0.003, grain="x")
    # pressed field
    for y in (-0.045, -h + 0.035):
        m.box((w - 0.09, 0.006, 0.006), (0, y, -0.003), "PaintGrey", 0.0025, grain="x")
    for side in (-1, 1):
        m.box((0.006, h - 0.085, 0.006), (side * (w / 2 - 0.045), -h / 2 - 0.004, -0.003), "PaintGrey", 0.0025, grain="y")
        m.cylinder(0.007, 0.12, (side * 0.19, 0, -0.004), "Steel", "x", 14)
        m.box((0.10, 0.05, 0.003), (side * 0.19, -0.028, -0.0035), "Galvanised", 0.0008)
        for dx in (-0.03, 0.03):
            m.screw((side * 0.19 + dx, -0.035, -0.005), (0, 180, 0), 0.005)
    m.tube(rounded([(-0.055, -h + 0.075, -0.002), (-0.055, -h + 0.075, -0.032), (0.055, -h + 0.075, -0.032), (0.055, -h + 0.075, -0.002)], 0.015), 0.005, "Steel", 10)
    m.label("fragile", (0.20, 0.057), (0, -0.16, -0.0026), (0, 180, 0))
    m.box((w, 0.014, 0.010), (0, -h - 0.002, 0.004), "Rubber", 0.003, grain="x")
    # moves to its place when finished
    with_offset = Model()
    with_offset.vertices = [v + Vector((hx, hy + hh - 0.004, DOOR_Z - 0.004)) for v in m.vertices]
    for key in ("faces", "uvs", "mats", "wear", "sharp"):
        setattr(with_offset, key, getattr(m, key))
    return with_offset, (hx, hy + hh - 0.004, DOOR_Z - 0.004)


# ---------- lamp ----------

LAMP_Y = 2.47


def lamp():
    """Strip lamp on two chains, two tubes under a white reflector."""
    m = Model()
    y, z, length = LAMP_Y, 0.3, 1.30
    outline = [(-0.030, 0.030), (0.030, 0.030), (0.034, 0.0), (0.095, -0.028), (0.0945, -0.031), (0.032, -0.004), (-0.032, -0.004), (-0.0945, -0.031), (-0.095, -0.028), (-0.034, 0.0)]
    m.extrude([(z + a, y + 0.02 + b) for a, b in outline], length, (0, 0, 0), "PaintWhite", "x")
    for side in (-1, 1):
        m.box((0.004, 0.066, 0.19), (side * length / 2, y + 0.018, z), "PaintWhite", 0.001)
        for dz in (-0.042, 0.042):
            m.box((0.022, 0.034, 0.024), (side * (length / 2 - 0.020), y - 0.004, z + dz), "PlasticWhite", 0.003)
            m.cylinder(0.0132, 0.03, (side * (length / 2 - 0.046), y - 0.012, z + dz), "Steel", "x", 18)
    for dz in (-0.042, 0.042):
        m.cylinder(0.013, length - 0.11, (0, y - 0.012, z + dz), "GlowLamp", "x", 18, 0.001)
    for x in (-0.45, 0.45):
        top = H
        link, count = 0.022, int((top - y - 0.055) / 0.017)
        for i in range(count):
            cy = y + 0.058 + i * 0.017
            flat = i % 2 == 0
            points = []
            for step in range(12):
                a = step / 12 * 2 * math.pi
                u, v = math.cos(a) * 0.0055, math.sin(a) * link / 2
                points.append((x + (u if flat else 0), cy + v, z + (0 if flat else u)))
            m.tube(points, 0.0013, "Steel", 5, True)
        m.cylinder(0.018, 0.012, (x, H - 0.006, z), "Galvanised", "y", 18)
    m.tube(curve([(0.05, y + 0.05, z), (0.06, y + 0.12, z + 0.01), (0.09, H - 0.08, z), (0.10, H - 0.03, z)], 8), 0.004, "PlasticWhite", 8)
    m.box((0.075, 0.035, 0.075), (0.10, H - 0.0175, z), "PvcGrey", 0.005)
    return m


# ---------- desks ----------

def main_desk():
    m = Model()
    z = -D + 0.375 + 0.004
    top = 0.75
    m.box((2.0, 0.038, 0.742), (0, top - 0.019, z), "WoodDesk", 0.004, grain="x", segments=3)
    s = 0.045
    for side in (-1, 1):
        x = side * 0.93
        for dz in (-0.31, 0.31):
            m.box((s, top - 0.038 - 0.012, s), (x, 0.012, z + dz), "PaintBlack", 0.0025, base=True, grain="y")
            m.cylinder(0.019, 0.012, (x, 0.0065, z + dz), "PlasticBlack", "y", 18)
        m.box((s, s, 0.575), (x, 0.13, z), "PaintBlack", 0.0025, grain="z")
        m.box((s, s, 0.575), (x, top - 0.038 - s / 2, z), "PaintBlack", 0.0025, grain="z")
        for dz in (-0.24, 0.24):
            m.box((0.05, 0.004, 0.05), (x - side * 0.045, top - 0.040, z + dz), "PaintBlack", 0.0008)
    for dz in (-0.31, 0.31):
        m.box((1.86 - s, 0.04, 0.025), (0, top - 0.038 - 0.02, z + dz), "PaintBlack", 0.0025, grain="x")
    m.box((1.86 - s, 0.04, 0.025), (0, 0.13, z - 0.31), "PaintBlack", 0.0025, grain="x")
    # cable tray under the top with power strip
    m.extrude([(-0.24, 0.60), (-0.24, 0.655), (-0.2385, 0.655), (-0.2385, 0.6015), (-0.1415, 0.6015), (-0.1415, 0.655), (-0.14, 0.655), (-0.14, 0.60)],
              1.1, (-0.1, 0, z), "PaintBlack", "x")
    m.box((0.42, 0.040, 0.055), (-0.2, 0.623, z - 0.19), "PlasticWhite", 0.004)
    # drawers on the right
    cx, cw, ch, cd = 0.665, 0.42, 0.50, 0.56
    bottom = 0.70 - ch - 0.012
    with m.at((cx, bottom, z + 0.02)):
        m.box((cw, ch, cd), (0, ch / 2, 0), "PaintGrey", 0.003, grain="y")
        for i, (low, high) in enumerate(((0.012, 0.17), (0.182, 0.33), (0.342, 0.488))):
            m.box((cw - 0.022, high - low, 0.018), (0, (low + high) / 2, cd / 2 + 0.008), "PaintGrey", 0.003, grain="x")
            m.tube(rounded([(-0.07, high - 0.045, cd / 2 + 0.014), (-0.07, high - 0.045, cd / 2 + 0.042), (0.07, high - 0.045, cd / 2 + 0.042), (0.07, high - 0.045, cd / 2 + 0.014)], 0.012), 0.0045, "Steel", 10)
        m.cylinder(0.008, 0.006, (cw / 2 - 0.04, 0.465, cd / 2 + 0.018), "Steel", "z", 16)
        m.label("box_fan", (0.05, 0.05), (-0.14, 0.09, cd / 2 + 0.0178))
    # cables behind the desk
    m.tube(curve([(-0.02, top + 0.02, -D + 0.02), (-0.05, top - 0.08, -D + 0.012), (-0.10, 0.66, z - 0.25), (-0.12, 0.645, z - 0.19)], 8), 0.0035, "Rubber", 8)
    m.tube(curve([(-0.40, 0.63, z - 0.19), (-0.47, 0.60, z - 0.24), (-0.55, 0.42, -D + 0.05), (-0.62, 0.40, -D + 0.09), (-0.640, 0.50, -D + 0.085), (-0.640, 0.55, -D + 0.073)], 8), 0.0042, "Rubber", 8)
    m.tube(curve([(0.68, top + 0.03, -D + 0.02), (0.60, 0.70, -D + 0.012), (0.3, 0.52, -D + 0.035), (0.0, 0.50, -D + 0.05), (-0.05, 0.60, z - 0.26), (-0.05, 0.645, z - 0.19)], 10), 0.0042, "Rubber", 8)
    m.tube(curve([(-0.86, top + 0.03, -D + 0.02), (-0.80, 0.66, -D + 0.012), (-0.75, 0.46, -D + 0.05), (-0.715, 0.48, -D + 0.09), (-0.715, 0.55, -D + 0.073)], 10), 0.003, "PlasticBlack", 8)
    # stool under the desk
    with m.at((-0.42, 0, z + 0.30), (0, 25, 0)):
        m.lathe([(0, 0.430), (0.150, 0.430), (0.160, 0.440), (0.162, 0.452), (0.155, 0.462), (0.120, 0.466), (0, 0.462)], (0, 0, 0), "WoodPly", "y", 36)
        m.ring(0.13, 0.007, (0, 0.424, 0), "PaintBlack", "y", 32, 8)
        for i in range(4):
            a = math.radians(45 + 90 * i)
            c, s2 = math.cos(a), math.sin(a)
            m.tube([(c * 0.12, 0.425, s2 * 0.12), (c * 0.185, 0.012, s2 * 0.185)], 0.010, "PaintBlack", 10)
            m.cylinder(0.013, 0.02, (c * 0.186, 0.010, s2 * 0.186), "Rubber", "y", 12)
        m.ring(0.166, 0.006, (0, 0.14, 0), "PaintBlack", "y", 36, 8)
    desk_things(m, z, top)
    return m


def desk_things(m, z, top):
    # lamp with two arms, bulb head pointing to the desk
    with m.at((-0.80, top, z - 0.16), (0, 25, 0)):
        m.lathe([(0, 0), (0.085, 0), (0.088, 0.004), (0.086, 0.016), (0.070, 0.024), (0, 0.026)], (0, 0, 0), "PaintGreen", "y", 36)
        m.cylinder(0.010, 0.05, (0, 0.045, 0), "Steel", "y", 14)
        joint1, joint2, head = Vector((0, 0.07, 0)), Vector((-0.10, 0.36, -0.02)), Vector((0.10, 0.53, 0.10))
        for dx in (-0.011, 0.011):
            offset = Vector((0, 0, dx))
            m.tube([joint1 + offset, joint2 + offset], 0.0045, "Steel", 8)
            m.tube([joint2 + offset, head + offset], 0.0045, "Steel", 8)
        for joint in (joint1, joint2, head):
            m.cylinder(0.014, 0.042, joint, "PaintGreen", "z", 18)
        spring = []
        direction = (joint2 - joint1)
        for step in range(22 * 8):
            t = step / (22 * 8)
            a = step / 8 * 2 * math.pi
            spring.append(joint1 + direction * (0.15 + 0.5 * t) + Vector((math.cos(a) * 0.006 + 0.012, 0, math.sin(a) * 0.006)))
        m.tube(spring, 0.001, "Steel", 4)
        with m.at(head + Vector((0.025, -0.012, 0.02)), (-28, 0, 18)):
            m.lathe([(0.078, -0.085), (0.0795, -0.085), (0.074, -0.052), (0.052, -0.012), (0.030, 0.006), (0.024, 0.040), (0.014, 0.048), (0, 0.048)], (0, 0, 0), "PaintGreen", "y", 36)
            m.lathe([(0, 0.0), (0.030, 0.002), (0.050, -0.014), (0.072, -0.053), (0.078, -0.085)], (0, 0, 0), "PaintWhite", "y", 36)
            m.lathe([(0, -0.074), (0.014, -0.071), (0.024, -0.060), (0.027, -0.046), (0.023, -0.031), (0.013, -0.016), (0.012, 0.0)], (0, 0, 0), "GlowDesk", "y", 24)
        m.tube(curve([joint1 + Vector((0, 0, -0.02)), joint1 + Vector((-0.05, 0.10, -0.03)), joint2 + Vector((-0.02, -0.02, -0.03)), joint2 + Vector((0.05, 0.06, -0.01)), head + Vector((-0.01, 0.02, -0.01))], 6), 0.0025, "PlasticBlack", 6)
    # mug with coffee
    with m.at((-0.50, top, z + 0.05), (0, 200, 0)):
        m.lathe([(0, 0.001), (0.034, 0.001), (0.038, 0.005), (0.0405, 0.030), (0.041, 0.092), (0.0395, 0.095), (0.0375, 0.092), (0.0365, 0.030), (0.034, 0.008), (0, 0.007)], (0, 0, 0), "Ceramic", "y", 32)
        m.cylinder(0.0372, 0.001, (0, 0.074, 0), "Oil", "y", 32, 0)
        m.tube(curve([(0.039, 0.078, 0), (0.058, 0.080, 0), (0.070, 0.062, 0), (0.064, 0.038, 0), (0.039, 0.024, 0)], 6), 0.0055, "Ceramic", 10)
    # notebook, pen, screwdriver, notes on the wall
    with m.at((-0.62, top, z + 0.22), (0, 14, 0)):
        m.box((0.15, 0.002, 0.21), (0, 0.001, 0), "PlasticBlue", 0.0005)
        m.box((0.146, 0.010, 0.206), (0.001, 0.007, 0), "Paper", 0.0006)
        m.box((0.15, 0.002, 0.21), (0, 0.013, 0), "PlasticBlue", 0.0005)
        m.box((0.004, 0.0005, 0.21), (0.058, 0.0142, 0), "PlasticBlack", 0)
        m.cylinder(0.0045, 0.13, (0.01, 0.019, 0.01), "PlasticBlack", "z", 10, 0.001, (0, 35, 0))
    with m.at((0.46, top + 0.0135, z + 0.27), (0, 70, 0)):
        screwdriver(m, "PlasticRed")
    with m.at((-0.88, top, z + 0.12), (0, -12, 0)):
        for i, mat in enumerate(("PlasticGreen", "PaintCream", "PlasticRed")):
            m.box((0.155, 0.022, 0.215), (0.003 * (i - 1), 0.011 + i * 0.0225, 0.004 * i), mat, 0.002, (0, 4 * i - 3, 0))
            m.box((0.003, 0.018, 0.209), (0.003 * (i - 1) + 0.0765, 0.011 + i * 0.0225, 0.004 * i), "Paper", 0, (0, 4 * i - 3, 0))


def screwdriver(m, mat, length=0.11):
    """Lies along x, middle of the handle at the origin."""
    m.lathe([(0, -0.050), (0.009, -0.049), (0.0125, -0.043), (0.0125, 0.018), (0.009, 0.030), (0.0105, 0.044), (0.007, 0.050), (0, 0.050)], (0, 0, 0), mat, "x", 6)
    m.cylinder(0.003, length, (0.05 + length / 2, 0, 0), "Chrome", "x", 10)
    m.box((0.010, 0.0012, 0.006), (0.05 + length + 0.003, 0, 0), "Chrome", 0.0003)


def workbench():
    """Left wall: place for two PCs. Pegboard with tools above."""
    m = Model()
    length, depth, top = 2.35, 0.68, 0.85
    cx, cz = -W + 0.015 + depth / 2, -0.80
    with m.at((cx, 0, cz)):
        # boards of the top
        for i in range(4):
            w = depth / 4
            m.box((w - 0.003, 0.048, length + (0.004 if i % 2 else 0)), (-depth / 2 + w * (i + 0.5), top - 0.024, 0), "WoodRough", 0.004, grain="z", segments=2)
        m.box((0.022, 0.09, length - 0.04), (depth / 2 - 0.045, top - 0.048 - 0.045, 0), "PaintGreen", 0.002, grain="z")
        m.box((0.022, 0.09, length - 0.04), (-depth / 2 + 0.045, top - 0.048 - 0.045, 0), "PaintGreen", 0.002, grain="z")
        for z in (-length / 2 + 0.06, 0, length / 2 - 0.06):
            for x in (-depth / 2 + 0.05, depth / 2 - 0.05):
                m.box((0.055, top - 0.048 - 0.006, 0.055), (x, 0.006, z), "PaintGreen", 0.003, base=True, grain="y")
                m.box((0.09, 0.006, 0.09), (x, 0.003, z), "PaintGreen", 0.0015)
            m.box((depth - 0.14, 0.05, 0.03), (0, 0.20, z), "PaintGreen", 0.0025, grain="x")
            m.box((depth - 0.14, 0.05, 0.03), (0, top - 0.085, z), "PaintGreen", 0.0025, grain="x")
            for dy in (0.06, 0.12):
                m.screw((depth / 2 - 0.033, top - dy - 0.004, z + 0.0), (0, 90, 0), 0.007, "Steel", True)
        # shelf below
        for i in range(3):
            w = (depth - 0.12) / 3
            m.box((w - 0.004, 0.020, length - 0.06), (-depth / 2 + 0.06 + w * (i + 0.5), 0.236, 0), "WoodRough", 0.002, grain="z")
        vise(m, (depth / 2 - 0.10, top, length / 2 - 0.16))
    # pegboard
    bx, by, bz, bw, bh = -W + 0.030, 1.60, -0.80, 2.2, 0.78
    m.box((0.006, bh, bw), (bx, by, bz), "Pegboard", 0.001, grain="z")
    for y in (by - bh / 2 + 0.03, by + bh / 2 - 0.03):
        m.box((0.024, 0.04, bw), (bx - 0.016, y, bz), "WoodRough", 0.001, grain="z")
    # holes as small dark discs, 5 cm grid
    for i in range(int(bw / 0.05) - 1):
        for j in range(int(bh / 0.05) - 1):
            m.cylinder(0.0028, 0.0004, (bx + 0.0032, by - bh / 2 + 0.05 * (j + 1), bz - bw / 2 + 0.05 * (i + 1)), "Void", "x", 6, 0)
    for z in (bz - bw / 2 + 0.03, bz, bz + bw / 2 - 0.03):
        for y in (by - bh / 2 + 0.03, by + bh / 2 - 0.03):
            m.screw((bx + 0.003, y, z), (0, 90, 0), 0.006)
    wall_tools(m, bx + 0.003, by, bz)
    return m


def vise(m, position):
    with m.at(position, (0, 90, 0)):
        m.lathe([(0.062, 0), (0.065, 0.004), (0.065, 0.014), (0.050, 0.022), (0.042, 0.045), (0, 0.045)], (0, 0, 0), "PaintBlue", "y", 28)
        for a in (0, 120, 240):
            m.screw((math.cos(math.radians(a)) * 0.056, 0.014, math.sin(math.radians(a)) * 0.056), (-90, 0, 0), 0.007, "Steel", True)
        m.box((0.085, 0.050, 0.13), (0, 0.068, -0.02), "PaintBlue", 0.010, segments=3)
        m.box((0.11, 0.055, 0.035), (0, 0.115, 0.022), "PaintBlue", 0.008, segments=3)
        m.box((0.11, 0.020, 0.010), (0, 0.137, 0.043), "Steel", 0.001)
        m.box((0.05, 0.040, 0.17), (0, 0.072, 0.09), "PaintBlue", 0.005)
        m.box((0.11, 0.085, 0.035), (0, 0.100, 0.088), "PaintBlue", 0.010, segments=3)
        m.box((0.11, 0.020, 0.010), (0, 0.137, 0.066), "Steel", 0.001)
        m.cylinder(0.014, 0.07, (0, 0.072, 0.195), "Steel", "z", 18)
        m.cylinder(0.006, 0.20, (0.03, 0.072, 0.215), "Steel", "x", 10, rotation=None)
        for x in (-0.07, 0.13):
            m.cylinder(0.009, 0.012, (x, 0.072, 0.215), "Steel", "x", 12)


def hook(m, x, y, z):
    m.tube(rounded([(x - 0.002, y + 0.012, z), (x + 0.005, y + 0.012, z), (x + 0.005, y, z), (x + 0.036, y, z), (x + 0.036, y + 0.012, z)], 0.004, 3), 0.0018, "Steel", 6)


def spanner(m, length):
    """Combination spanner hanging from its ring at the origin, in the y-z plane facing +x."""
    s = length / 0.20
    m.lathe([(0.0075 * s, -0.004), (0.0125 * s, -0.004), (0.0125 * s, 0.004), (0.0075 * s, 0.004)], (0, 0, 0), "Chrome", "x", 20, closed=True)
    m.box((0.004, length * 0.80, 0.0095 * s), (0, -length * 0.46, 0), "Chrome", 0.0014)
    outline = [(-0.007, 0.012), (0.007, 0.012), (0.015, 0.0), (0.014, -0.014), (0.0068, -0.018), (0.0062, -0.002), (-0.0062, -0.002), (-0.0068, -0.018), (-0.014, -0.014), (-0.015, 0.0)]
    m.extrude([(a * s, b * s) for a, b in outline], 0.006, (0, -length * 0.93, 0), "Chrome", "x", (12, 0, 0))


def wall_tools(m, x, cy, cz):
    top = cy + 0.28
    # spanners
    for i in range(8):
        length = 0.13 + 0.016 * i
        z = cz - 0.95 + i * 0.05
        hook(m, x, top - 0.002, z)
        with m.at((x + 0.014, top + 0.0, z), ((i * 7 % 5) - 2, 0, 0)):
            spanner(m, length)
    # hammers
    for i, (z, head) in enumerate(((cz - 0.48, 0.10), (cz - 0.35, 0.12))):
        hook(m, x, top - 0.02, z - 0.02)
        hook(m, x, top - 0.02, z + 0.02)
        with m.at((x + 0.02, top, z), (2 - i * 4, 0, 0)):
            m.box((0.024, 0.027, head), (0, 0, 0), "SteelDark", 0.004)
            m.cylinder(0.014, 0.022, (0, 0, head / 2 + 0.006), "SteelDark", "z", 18)
            m.box((0.018, 0.30, 0.026), (0, -0.14, 0), "WoodHandle", 0.007, segments=3)
    # screwdrivers in a rack
    m.box((0.035, 0.014, 0.40), (x + 0.02, top - 0.04, cz - 0.03), "WoodRough", 0.002, grain="z")
    for i, mat in enumerate(("PlasticRed", "PlasticYellow", "PlasticRed", "PlasticBlue", "PlasticBlack", "PlasticYellow", "PlasticGreen")):
        with m.at((x + 0.022, top + 0.017, cz - 0.20 + i * 0.056), (0, 0, -90)):
            screwdriver(m, mat, 0.08 + 0.018 * (i * 3 % 5))
    # pliers
    for i, mat in enumerate(("PlasticRed", "PlasticBlue", "PlasticYellow")):
        z = cz + 0.30 + i * 0.12
        hook(m, x, top - 0.075, z)
        with m.at((x + 0.012, top - 0.04, z)):
            for side in (-1, 1):
                m.box((0.009, 0.055, 0.011), (0, 0.012, side * 0.006), "SteelDark", 0.003, (side * -5, 0, 0))
                m.tube(curve([(0, -0.012, side * 0.004), (0, -0.04, side * 0.018), (0, -0.09, side * 0.024), (0, -0.14, side * 0.015)], 5), 0.0065, mat, 8)
            m.cylinder(0.010, 0.012, (0, -0.012, 0), "SteelDark", "x", 16)
    # saw
    with m.at((x + 0.012, top - 0.02, cz + 0.70)):
        m.extrude([(-0.02, 0.0), (0.0, -0.09), (0.33, -0.055), (0.33, -0.02)], 0.0016, (0, 0, 0), "Steel", "x")
        m.extrude([(-0.12, 0.035), (-0.03, 0.035), (0.01, 0.012), (0.02, -0.085), (-0.02, -0.100), (-0.03, -0.055), (-0.075, -0.06), (-0.10, -0.105), (-0.135, -0.09), (-0.115, -0.03)], 0.020, (0, 0, 0), "WoodHandle", "x")
        for a, b in ((-0.02, 0.015), (0.0, -0.06)):
            m.cylinder(0.006, 0.022, (0, b, a), "Brass", "x", 12)
    hook(m, x, top - 0.005, cz + 0.62)
    # lower row: tape rolls, cable coil, level, extension lead
    low = cy - 0.10
    for i, (z, mat) in enumerate(((cz - 0.92, "PlasticBlack"), (cz - 0.79, "Tape"), (cz - 0.67, "PlasticRed"))):
        hook(m, x, low + 0.02, z)
        m.lathe([(0.026, -0.011), (0.048, -0.011), (0.048, 0.011), (0.026, 0.011)], (x + 0.014, low - 0.008, z), mat, "x", 28, closed=True)
    coil(m, (x + 0.035, low - 0.06, cz - 0.42), "PlasticYellow", 0.09, 7, 0.0045)
    hook(m, x, low + 0.02, cz - 0.42)
    coil(m, (x + 0.035, low - 0.07, cz - 0.16), "PlasticBlue", 0.10, 6, 0.0035)
    hook(m, x, low + 0.02, cz - 0.16)
    m.box((0.022, 0.05, 0.60), (x + 0.013, low - 0.02, cz + 0.42), "PlasticYellow", 0.003, grain="z")
    for z in (-0.22, 0, 0.22):
        m.cylinder(0.007, 0.03, (x + 0.0245, low - 0.02 if z else low - 0.004, cz + 0.42 + z), "PlasticGreen", "y" if z else "z", 12)
    m.box((0.0015, 0.30, 0.215), (x + 0.0012, cy - 0.17, cz + 0.90), "Paper", 0)
    m.label("calendar", (0.21, 0.30), (x + 0.0024, cy - 0.17, cz + 0.90), (0, 90, 0))


def coil(m, center, mat, radius, turns, thickness):
    """Cable coil hanging on the wall at the left, open to +x."""
    rnd = random.Random(int(radius * 1000) + turns)
    points = []
    cx, cy, cz = center
    for i in range(turns * 9):
        a = i / 9 * 2 * math.pi
        r = radius * (1 + rnd.uniform(-0.07, 0.07))
        points.append((cx + rnd.uniform(-0.013, 0.013), cy - radius * 0.12 * (1 - math.cos(a)) + math.cos(a) * r, cz + math.sin(a) * r * 0.86))
    m.tube(curve(points, 3), thickness, mat, 7)
    for a in (0.9, -0.9):
        m.box((0.035, 0.012, 0.03), (cx, cy + math.cos(a) * radius, cz + math.sin(a) * radius * 0.86), "PlasticBlack", 0.004, (a * 57, 0, 0))


def right_bench():
    """Heavy steel rack at the right wall, place for three PCs at 0.80 m."""
    m = Model()
    length, depth, top = 2.60, 0.64, 0.80
    cx, cz = W - 0.050 - depth / 2, -0.98
    with m.at((cx, 0, cz)):
        for z in (-length / 2, length / 2):
            for x in (-depth / 2 + 0.03, depth / 2 - 0.03):
                m.box((0.055, 2.0, 0.045), (x, 0.004, z), "PaintBlue", 0.003, base=True, grain="y")
                m.box((0.10, 0.006, 0.09), (x, 0.003, z), "PaintBlue", 0.0015)
                m.screw((x + 0.035, 0.006, z + 0.03), (-90, 0, 0), 0.006, "Steel", True)
                for i in range(26):
                    m.box((0.014, 0.024, 0.0005), (x, 0.09 + i * 0.073, z + 0.0227), "Void", 0)
                    m.box((0.014, 0.024, 0.0005), (x, 0.09 + i * 0.073, z - 0.0227), "Void", 0)
            for i in range(4):
                y1, y2 = 0.12 + i * 0.46, 0.12 + (i + 1) * 0.46
                a, b = -depth / 2 + 0.04, depth / 2 - 0.04
                m.tube([(a if i % 2 else b, y1, z), (b if i % 2 else a, y2, z)], 0.010, "Galvanised", 6)
        for y, thick in ((0.16, 0.09), (top - 0.028, 0.11), (1.72, 0.09)):
            for x in (-depth / 2 + 0.03, depth / 2 - 0.03):
                m.box((0.045, thick, length - 0.047), (x, y - thick / 2, 0), "PaintOrange", 0.004, grain="z", segments=3)
                for z in (-length / 2 + 0.035, length / 2 - 0.035):
                    m.box((0.050, thick + 0.05, 0.028), (x, y - thick / 2, z), "PaintOrange", 0.002)
                    for dy in (-0.025, 0.025):
                        m.screw((x - 0.025, y - thick / 2 + dy, z), (0, -90, 0), 0.006, "Steel", True)
        # deck of the middle level: steel sheet with rubber mat, others: chipboard
        m.box((depth - 0.01, 0.028, length - 0.055), (0, top - 0.014, 0), "WoodRough", 0.003, grain="z")
        for y in (0.16, 1.72):
            m.box((depth - 0.02, 0.019, length - 0.055), (0, y + 0.0095, 0), "WoodPly", 0.0015, grain="z")
        # power strip at the back of the top
        m.box((0.05, 0.04, 1.6), (depth / 2 - 0.045, top + 0.02, -0.1), "PlasticBlack", 0.004, grain="z")
        for i in range(8):
            m.cylinder(0.020, 0.003, (depth / 2 - 0.0715, top + 0.02, -0.78 + i * 0.18), "PlasticWhite", "x", 24)
            m.cylinder(0.016, 0.0036, (depth / 2 - 0.0715, top + 0.02, -0.78 + i * 0.18), "PlasticBlack", "x", 24)
        m.box((0.003, 0.018, 0.026), (depth / 2 - 0.0705, top + 0.02, 0.67), "GlowRed", 0.001)
        m.tube(curve([(depth / 2 - 0.045, top + 0.02, 0.70), (depth / 2 - 0.035, top + 0.04, 0.80), (depth / 2 - 0.01, top + 0.30, 0.98), (depth / 2 + 0.0, 1.40, 1.02), (depth / 2 - 0.02, 1.48, 1.02)], 8), 0.0045, "Rubber", 8)
        m.label("warning", (0.045, 0.045), (-depth / 2 + 0.03 - 0.0277, 1.42, length / 2), (0, -90, 0))
        # load plate
        m.box((0.001, 0.05, 0.16), (-depth / 2 + 0.03 - 0.0231, top - 0.083, -0.6), "PaintYellow", 0)
    return m


def left_shelf():
    """Shelf for the clutter at the left wall near the door."""
    m = Model()
    length, depth = 1.50, 0.42
    cx, cz = -W + 0.02 + depth / 2, 1.70
    levels = (0.12, 0.66, 1.16, 1.62)
    with m.at((cx, 0, cz)):
        for x in (-depth / 2 + 0.001, depth / 2 - 0.001):
            for z in (-length / 2, length / 2):
                sx, sz = math.copysign(1, x), math.copysign(1, z)
                m.box((0.002, 2.0, 0.036), (x, 1.0, z - sz * 0.017), "Galvanised", 0.0005, grain="y")
                m.box((0.036, 2.0, 0.002), (x - sx * 0.017, 1.0, z), "Galvanised", 0.0005, grain="y")
                for i in range(38):
                    m.cylinder(0.0038, 0.0026, (x, 0.06 + i * 0.05, z - sz * 0.018), "Void", "x", 8, 0)
                    m.cylinder(0.0038, 0.0026, (x - sx * 0.018, 0.06 + i * 0.05, z), "Void", "z", 8, 0)
                m.box((0.045, 0.006, 0.045), (x - sx * 0.017, 0.003, z - sz * 0.017), "PlasticBlack", 0.002)
        for y in levels:
            m.box((depth - 0.006, 0.022, length - 0.006), (0, y - 0.011, 0), "WoodRough", 0.002, grain="z")
            for x in (-depth / 2 + 0.004, depth / 2 - 0.004):
                m.box((0.002, 0.035, length - 0.075), (x, y - 0.0275, 0), "Galvanised", 0.0005, grain="z")
                for z in (-length / 2 + 0.05, length / 2 - 0.05):
                    m.screw((x + math.copysign(0.001, x), y - 0.026, z), (0, math.copysign(90, x), 0), 0.006, "Steel", True)
        m.tube([(-depth / 2 + 0.002, 0.30, -length / 2 + 0.01), (-depth / 2 + 0.002, 1.55, length / 2 - 0.01)], 0.004, "Galvanised", 6)
    return m, (cx, cz, levels, length, depth)


# ---------- fuse box, thermometer, LED board ----------

FUSE = (2.30, 1.50, D)


def fuse_box():
    """At the door wall, faces -z. Built facing +z and turned."""
    m = Model()
    with m.at(FUSE, (0, 180, 0)):
        w, h, d = 0.40, 0.55, 0.12
        t = 0.006
        for side in (-1, 1):
            m.box((t, h, d), (side * (w / 2 - t / 2), 0, d / 2), "PaintGrey", 0.0015, grain="y")
            m.box((w, t, d), (0, side * (h / 2 - t / 2), d / 2), "PaintGrey", 0.0015, grain="x")
        m.box((w - 0.01, h - 0.01, 0.004), (0, 0, 0.003), "PaintGrey", 0)
        # inner cover with two rows of fuses
        m.box((w - 0.016, 0.075, 0.004), (0, h / 2 - 0.045, d - 0.036), "PlasticGrey", 0.001)
        m.box((w - 0.016, 0.100, 0.004), (0, 0.030, d - 0.036), "PlasticGrey", 0.001)
        m.box((w - 0.016, 0.205, 0.004), (0, -h / 2 + 0.110, d - 0.036), "PlasticGrey", 0.001)
        for sx in (-1, 1):
            m.box((0.030, h - 0.02, 0.0038), (sx * (w / 2 - 0.022), 0, d - 0.0362), "PlasticGrey", 0.0005)
        for row, y in enumerate((0.125, -0.0425)):
            for i in range(17):
                x = -0.152 + i * 0.019
                if row == 1 and i > 11:
                    m.box((0.018, 0.043, 0.030), (x, y, d - 0.045), "PlasticGrey", 0.001)
                    continue
                m.box((0.0178, 0.070, 0.030), (x, y, d - 0.052), "PlasticWhite", 0.001)
                m.box((0.0178, 0.043, 0.010), (x, y, d - 0.034), "PlasticWhite", 0.001)
                m.box((0.010, 0.012, 0.012), (x, y + 0.006, d - 0.025), "PlasticBlue" if (i + row) % 6 == 0 else "PlasticBlack", 0.0015, (-28, 0, 0))
            m.label("fuses", (0.30, 0.018), (0.0, y - 0.052 if row == 0 else y - 0.045, d - 0.0335))
        # main switch: base plate, the lever itself is Fuse_Switch
        m.box((0.090, 0.13, 0.016), (0, -0.165, d - 0.027), "PlasticYellow", 0.003)
        m.box((0.030, 0.095, 0.004), (0, -0.165, d - 0.0185), "PlasticBlack", 0.001)
        m.cylinder(0.006, 0.0015, (-0.030, -0.120, d - 0.0185), "GlowGreen", "z", 14, 0.0003)
        m.label("warning", (0.06, 0.06), (0.125, -0.165, d - 0.0335))
        # open door, hinge on the left as seen from the front
        with m.at((-w / 2 - 0.002, 0, d + 0.001), (0, -112, 0)):
            m.box((w - 0.004, h - 0.004, 0.004), (w / 2, 0, 0.004), "PaintGrey", 0.0015, grain="y")
            for side in (-1, 1):
                m.box((w - 0.008, 0.003, 0.016), (w / 2, side * (h / 2 - 0.006), -0.002), "PaintGrey", 0.0005)
                m.box((0.003, h - 0.008, 0.016), (w / 2 + side * (w / 2 - 0.006), 0, -0.002), "PaintGrey", 0.0005)
            m.label("warning", (0.11, 0.11), (w / 2, 0.08, 0.0068))
            m.cylinder(0.012, 0.012, (w - 0.045, 0, 0.010), "Steel", "z", 18)
            m.label("plan", (0.25, 0.281), (w / 2, -0.02, 0.0012), (0, 180, 0))
        for y in (-0.19, 0.19):
            m.cylinder(0.005, 0.05, (-w / 2 - 0.003, y, d + 0.001), "Steel", "y", 12)
        for x in (-0.10, 0.0):
            m.cylinder(0.014, 0.03, (-x, h / 2 + 0.012, 0.02), "PvcGrey", "y", 6, 0.002)
    return m


def fuse_switch():
    """Red lever, origin at its axis. Built for facing -z, up = on."""
    local = Model()
    with local.at((0, 0, 0), (0, 180, 0)):
        local.cylinder(0.011, 0.028, (0, 0, 0), "PlasticBlack", "x", 20)
        with local.at((0, 0, 0), (-35, 0, 0)):
            local.box((0.018, 0.016, 0.045), (0, 0, 0.022), "PlasticRed", 0.004, segments=3)
            local.box((0.052, 0.020, 0.018), (0, 0, 0.050), "PlasticRed", 0.007, segments=3)
    origin = Vector((FUSE[0], FUSE[1] - 0.165, FUSE[2] - 0.12 + 0.018))
    local.vertices = [v + origin for v in local.vertices]
    return local, tuple(origin)


THERMOMETER = (-1.62, 1.62, -D)


def thermometer():
    m = Model()
    with m.at(THERMOMETER):
        m.box((0.145, 0.42, 0.018), (0, 0, 0.009), "WoodDesk", 0.004, grain="y", segments=3)
        m.box((0.112, 0.372, 0.002), (0, 0, 0.0188), "Steel", 0.0006, grain="y")
        m.label("thermometer", (0.106, 0.3407), (0, 0, 0.0200))
        for y in (-0.196, 0.196):
            m.screw((0, y, 0.018), None, 0.0035, "Brass")
        for y in (-0.08, 0.125):
            m.box((0.018, 0.004, 0.009), (0, y, 0.0235), "Steel", 0.001)
        m.lathe([(0, 0), (0.0075, 0.003), (0.010, 0.010), (0.0075, 0.018), (0.0028, 0.021), (0, 0.021)], (0, -0.128, 0.026), "FluidRed", "y", 20)
    return m


def thermometer_fluid():
    """Red column, origin at 0 degrees, in full length it shows 60 degrees."""
    m = Model()
    # label is 900 px for 0.3407 m: 0 degrees at 750 px from the top, 60 degrees at 90 px
    scale = 0.3407 / 900
    zero = 0.17035 - 750 * scale
    height = (750 - 90) * scale
    m.lathe([(0.0021, -0.022), (0.0021, height), (0.001, height + 0.001), (0, height + 0.001)], (0, 0, 0), "FluidRed", "y", 10)
    origin = Vector(THERMOMETER) + Vector((0, zero, 0.026))
    m.vertices = [v + origin for v in m.vertices]
    return m, tuple(origin)


LED = (0, 1.93, -D)


def led_board():
    m = Model()
    with m.at(LED):
        m.box((1.50, 0.32, 0.045), (0, 0, 0.0325), "PaintBlack", 0.004, grain="x", segments=3)
        for side in (-1, 1):
            m.box((1.50, 0.022, 0.012), (0, side * 0.149, 0.058), "SteelDark", 0.003, grain="x")
            m.box((0.022, 0.32, 0.012), (side * 0.739, 0, 0.058), "SteelDark", 0.003, grain="y")
            m.box((0.03, 0.05, 0.02), (side * 0.6, 0.17, 0.008), "Galvanised", 0.002)
            for sy in (-1, 1):
                m.screw((side * 0.739, sy * 0.149, 0.064), None, 0.004)
        m.box((1.456, 0.276, 0.004), (0, 0, 0.056), "LedField", 0)
        m.label("led", (0.52, 0.039), (0, -0.114, 0.0585))
        m.tube(rounded([(0.70, 0.16, 0.03), (0.70, 0.22, 0.012), (0.70, 0.485, 0.012)], 0.02), 0.004, "PlasticBlack", 8)
    return m
