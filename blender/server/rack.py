"""The rack: one server with five free bays, below them the bays for power and network.

Origin: middle of the bottom, the front faces +Z. The slots are where the origin of a module belongs.
"""
from serverlib import *

RAIL_Z = FRONT_Z - PLATE - 0.0003       # front side of the rails, the front plates lie on it
HALF_W = RACK_W / 2
POST = (0.2800, 0.2984)                  # x of the corner posts
FRAME_Y = (0.0750, 1.8800)
REAR_RAIL = -0.3130
OPEN_Y = (UNIT_BASE, UNIT_BASE + UNITS * UNIT)


def rails(shape):
    """Four upright rails with square holes and the numbers of the units."""
    holes = []
    for unit_number in range(UNITS):
        for hole in (0.00635, 0.02225, 0.03810):
            y = unit_number * UNIT + hole
            holes.append((HOLE_X - 0.00475, HOLE_X + 0.00475, y - 0.00475, y + 0.00475))
    height = UNITS * UNIT
    for z, sign, step in ((RAIL_Z, 1, 1), (REAR_RAIL, -1, 3)):
        for side in (-1, 1):
            turned = sign * side
            base = frame((0, UNIT_BASE, z), X * sign, Y)
            cuts = [(min(turned * h[0], turned * h[1]), max(turned * h[0], turned * h[1]), h[2], h[3]) for h in holes[(step - 1) // 2::step]]
            a, b = sorted((turned * 0.2255, turned * 0.2530))
            shape.sheet(base @ place(0, 0, -0.0020), a, b, 0, height, 0.0020, "SteelDark", cuts, 0.2)
            # Bent edge that reaches back
            x0, x1 = sorted((side * 0.2255, side * 0.2275))
            shape.box((x0, UNIT_BASE, z - sign * 0.0020), (x1, UNIT_BASE + height, z - sign * 0.0480), "SteelDark", 0, 0.12)
            x0, x1 = sorted((side * 0.2510, side * 0.2530))
            shape.box((x0, UNIT_BASE, z - sign * 0.0020), (x1, UNIT_BASE + height, z - sign * 0.0300), "SteelDark", 0, 0.12)
    # Number of every unit next to the front plates. The numbers lie on their side on the sheet, 19 in a strip.
    for side in (-1, 1):
        for number in range(1, UNITS + 1):
            name, place_in_strip = ("units_low", number) if number <= 19 else ("units_high", number - 19)
            share = ((19 - place_in_strip + 0.06) / 19, (20 - place_in_strip) / 19)
            shape.part_of_decal(name, share, (side * 0.2472, UNIT_BASE + (number - 0.5) * UNIT, RAIL_Z), -Y, X, 0.0088, 0.0094)


def slide_rails(shape):
    """Outer half of the slide rails for every bay."""
    bays = [(y, "free") for y in BAY_Y] + [(PSU_Y, "psu"), (NETWORK_Y, "network")]
    for bottom, kind in bays:
        y = bottom + SLIDE_Y[kind]
        for side in (-1, 1):
            def slab(x0, x1, y0, y1, mat="Steel", z0=-0.3100, z1=RAIL_Z - 0.0500):
                a, b = sorted((side * x0, side * x1))
                shape.box((a, y0, z0), (b, y1, z1), mat, 0, 0.12)
            slab(0.2225, 0.2243, y - 0.0205, y + 0.0205)
            slab(0.2180, 0.2225, y + 0.0187, y + 0.0205, "Chrome")
            slab(0.2180, 0.2225, y - 0.0205, y - 0.0187, "Chrome")
            # Row of balls between the halves, brackets and screws
            for z in np.linspace(-0.27, RAIL_Z - 0.09, 9):
                shape.lathe(frame_axis((side * 0.2225, y, z), X * -side), [(0.0030, 0), (0.0030, 0.0006), (0, 0.0009)], "SlotDark", 8, 60)
            for z in (REAR_RAIL + 0.004, RAIL_Z - 0.0520):
                a, b = sorted((side * 0.2243, side * 0.2256))
                shape.box((a, y - 0.0150, z - 0.016), (b, y + 0.0150, z + 0.016), "Steel", 0.0002)


def ring_hook(shape, side, y, z0, z1, x0=0.2560, x1=0.2765):
    """Open metal loop that guides cables. z0: plate it is screwed on, z1: outer end."""
    a, b = side * x0, side * x1
    r = 0.004
    direction = 1 if z1 > z0 else -1
    points = [(a, y, z0), (a, y, z1 - direction * r), (a + side * r * 0.3, y, z1 - direction * r * 0.3), (a + side * r, y, z1), (b - side * r, y, z1), (b - side * r * 0.3, y, z1 - direction * r * 0.3), (b, y, z1 - direction * r), (b, y, z0)]
    shape.tube(points, 0.0015, "ScrewBlack", 7)
    for x in (a, b):
        shape.box((x - 0.0035, y - 0.0045, z0), (x + 0.0035, y + 0.0045, z0 + direction * 0.0014), "ScrewBlack", 0.0003)


def body_frame(shape):
    y0, y1 = FRAME_Y
    paint = "RackPaint"
    # Corner posts, folded from sheet metal
    for side in (-1, 1):
        for z0, z1 in ((0.3930, 0.4250), (-0.4480, -0.4200)):
            a, b = sorted((side * POST[0], side * POST[1]))
            shape.box((a, y0, z0), (b, y1 - 0.004, z1), paint, 0.0020, 0.12)
    # Closing plates between the rails and the posts, with loops for the cables
    for side in (-1, 1):
        a, b = sorted((side * 0.2525, side * 0.2980))
        shape.box((a, OPEN_Y[0] - 0.03, RAIL_Z - 0.0034), (b, OPEN_Y[1] + 0.03, RAIL_Z - 0.0020), "RackInside", 0, 0.08)
        a, b = sorted((side * 0.2790, side * 0.2802))
        shape.box((a, OPEN_Y[0], RAIL_Z - 0.002), (b, OPEN_Y[1], 0.3940), "RackInside", 0, 0.12)
        for unit_number in range(1, UNITS, 3):
            ring_hook(shape, side, UNIT_BASE + (unit_number + 0.5) * UNIT, RAIL_Z - 0.0020, FRONT_Z + 0.0520)
    # Side walls with pressed fields, slits and a lock
    for side in (-1, 1):
        x0, x1 = sorted((side * 0.2984, side * 0.2996))
        base = side_frame(x0)
        slits = [(d, d + 0.0045, y, y + 0.0600) for y in (0.150, 1.720) for d in np.arange(-0.300, 0.300, 0.0200)]
        slits = [(round(a, 4), round(b, 4), c, d) for a, b, c, d in slits]
        shape.sheet(base, -0.4240, 0.4470, 0.0800, y1 - 0.014, x1 - x0, paint, slits, 0.12)
        outer = frame((side * 0.2996, 0, 0), -Z * side, Y)
        for c0, c1 in ((0.2300, 0.9450), (0.9750, 1.6900)):
            for k0, k1 in ((-0.3950, -0.0100), (0.0100, 0.3950)):
                a, b = sorted((k0 * side, k1 * side))
                shape.prism(outer, rounded(a, b, c0, c1, 0.018, 5), -0.0003, 0.0004, paint, bevel=0.00035)
        shape.box((side * 0.2996, 1.6980, 0.2700), (side * 0.2999, 1.7100, 0.3300), "PlasticBlack", 0.0001)
        shape.cylinder((side * 0.2990, 1.7040, 0.3000), X * side, 0.0045, 0.0010, "Chrome", 16, 0.0002)
    # Bottom: frame, floor plate with an opening for cables, wheels and feet
    for z0, z1 in ((0.3930, 0.4250), (-0.4480, -0.4200)):
        shape.box((-0.2985, y0, z0), (0.2985, 0.1060, z1), paint, 0.0020, 0.1)
    for side in (-1, 1):
        a, b = sorted((side * 0.2600, side * 0.2980))
        shape.box((a, y0, -0.4200), (b, 0.1000, 0.3930), paint, 0.0015, 0.12)
    shape.sheet(floor_frame(0.0960), -0.2700, 0.2700, -0.3930, 0.4200, 0.0014, "RackInside", [(-0.1400, 0.1000, 0.3350, 0.4100)], 0.08)
    brush(shape, -0.1400, 0.1000, -0.3725, 0.0974)
    shape.box((-0.2985, 0.0190, 0.4150), (0.2985, 0.0760, 0.4240), paint, 0.0012, 0.1)
    for i in range(24):
        x = -0.2300 + i * 0.0200
        shape.box((x - 0.0068, 0.0340, 0.4239), (x + 0.0068, 0.0400, 0.42412), "SlotDark", 0)
        shape.box((x - 0.0068, 0.0500, 0.4239), (x + 0.0068, 0.0560, 0.42412), "SlotDark", 0)
    for sx in (-1, 1):
        for sz in (0.3300, -0.3700):
            caster(shape, sx * 0.2450, sz)
            x, z = sx * 0.2780, 0.3960 if sz > 0 else -0.4280
            shape.cylinder((x, 0.0, z), Y, 0.0190, 0.0080, "Rubber", 24, 0.0015)
            shape.cylinder((x, 0.0080, z), Y, 0.0170, 0.0050, "Steel", 6, 0.0005)
            shape.cylinder((x, 0.0130, z), Y, 0.0055, 0.0640, "Screw", 12, 0.0004)
    # Roof with two fan grilles and a brush for cables
    roof = frame((0, y1 - 0.0140, 0), X, -Z)
    grilles = [(-0.1450, 0.0), (0.1450, 0.0)]
    shape.prism(roof, rounded(-0.2998, 0.2998, -0.4260, 0.4485, 0.0060, 3), 0, 0.0140, paint, [circle(0.0880, 40, c) for c in grilles] + [rounded(-0.1400, 0.1400, 0.3300, 0.3900, 0.006, 3)], 0.0025)
    for x, z in grilles:
        for r in (0.0200, 0.0370, 0.0540, 0.0710, 0.0870):
            shape.tube([(x + r * math.cos(a), y1 - 0.0020, z + r * math.sin(a)) for a in np.linspace(0, math.tau, 33)], 0.0013, "ScrewBlack", 5)
        for k in range(4):
            d = np.array([math.cos(k * math.pi / 4), 0, math.sin(k * math.pi / 4)]) * 0.0890
            shape.tube([np.array([x, y1 - 0.0035, z]) - d, np.array([x, y1 - 0.0035, z]) + d], 0.0013, "ScrewBlack", 5)
        shape.cylinder((x, y1 - 0.0300, z), Y, 0.0300, 0.0150, "PlasticBlack", 24)
        shape.ring((x, y1 - 0.0390, z), Y, 0.0880, 0.0930, 0.0250, "PlasticBlack", 40)
    brush(shape, -0.1400, 0.1400, -0.3600, y1 - 0.0080)
    # Beam below the roof with the name of the maker
    shape.box((-0.2800, OPEN_Y[1] + 0.0020, 0.3950), (0.2800, y1 - 0.0130, 0.4230), paint, 0.0015, 0.1)
    shape.decal("stellage", (0, (OPEN_Y[1] + y1 - 0.011) / 2, 0.4230), X, Y, height=0.0170)
    shape.box((-0.2800, OPEN_Y[1] + 0.0020, -0.4460), (0.2800, y1 - 0.0130, -0.4220), paint, 0.0015, 0.1)
    # Crossbars behind the rails
    for y in (UNIT_BASE - 0.0060, OPEN_Y[1] + 0.0040):
        for z in (RAIL_Z - 0.0300, REAR_RAIL + 0.0300):
            shape.box((-0.2800, y - 0.0040, z - 0.0100), (0.2800, y + 0.0040, z + 0.0100), "SteelDark", 0.0006, 0.1)
    for side in (-1, 1):
        for y in (0.45, 0.95, 1.45):
            a, b = sorted((side * 0.2830, side * 0.2970))
            shape.box((a, y - 0.0125, -0.4200), (b, y + 0.0125, 0.3640), "SteelDark", 0.0008, 0.12)


def brush(shape, x0, x1, z, y):
    """Brush that closes an opening in a plate, 6 cm deep."""
    rnd = random.Random(5)
    for side in (-1, 1):
        shape.box((x0, y - 0.0030, z + side * 0.0290), (x1, y + 0.0016, z + side * 0.0350), "Aluminium", 0.0004, 0.1)
        count = int((x1 - x0) / 0.0050)
        for i in range(count):
            x = x0 + (i + 0.5) * 0.0050
            shape.add([(x - 0.0030, y - 0.0005, z + side * 0.0300), (x + 0.0030, y - 0.0005, z + side * 0.0300), (x + 0.0026 + rnd.uniform(-1, 1) * 0.001, y - rnd.uniform(0, 0.0030), z - side * 0.0020), (x - 0.0026 + rnd.uniform(-1, 1) * 0.001, y - rnd.uniform(0, 0.0030), z - side * 0.0020)], [Y] * 4, [[0, 1, 2, 3]], "Rubber")


def caster(shape, x, z):
    radius = 0.0290
    shape.box((x - 0.0260, 0.0700, z - 0.0300), (x + 0.0260, 0.0752, z + 0.0300), "Steel", 0.0008)
    shape.cylinder((x, 0.0600, z), Y, 0.0200, 0.0100, "Steel", 20, 0.0010)
    for side in (-1, 1):
        m = frame((x + side * 0.0150 - 0.0010, 0, 0), -Z, Y)
        shape.prism(m, [(-z - 0.0200, 0.0610), (-z + 0.0200, 0.0610), (-z + 0.0230, 0.0290), (-z + 0.0110, 0.0200), (-z + 0.0010, 0.0290)], 0, 0.0020, "Steel", bevel=0.0004)
    shape.lathe(frame_axis((x - 0.0120, radius, z - 0.0110), X), [(0, 0.0015), (0.0200, 0.0015), (0.0205, 0), (radius - 0.003, 0), (radius, 0.0030), (radius, 0.0210), (radius - 0.003, 0.0240), (0.0205, 0.0240), (0.0200, 0.0225), (0, 0.0225)], "Rubber", 28, 40)
    shape.cylinder((x - 0.0190, radius, z - 0.0110), X, 0.0050, 0.0380, "Screw", 10)


def rear(shape):
    """Behind the modules: lacing bars for the power cables, copper bar for the earth."""
    for y in [UNIT_BASE + 0.030 + i * 0.1333 for i in range(12)]:
        ring_hook(shape, -1, y, REAR_RAIL - 0.0010, -0.4335, 0.2500, 0.2740)
    for side in (-1, 1):
        a, b = sorted((side * 0.2525, side * 0.2985))
        shape.box((a, OPEN_Y[0], REAR_RAIL + 0.0008), (b, OPEN_Y[1], REAR_RAIL + 0.0022), "RackInside", 0, 0.08)
    # Copper bar with green and yellow wires to the frame
    shape.box((0.2590, 0.2500, REAR_RAIL - 0.0200), (0.2630, 1.6500, REAR_RAIL - 0.0050), "Copper", 0.0006, 0.1)
    for y in np.arange(0.28, 1.65, 0.0889):
        shape.cylinder((0.2590, y, REAR_RAIL - 0.0125), -X, 0.0042, 0.0032, "Screw", 6, 0.0003)
    for y in (0.3000, 0.9500, 1.6200):
        shape.box((0.2630, y - 0.0100, REAR_RAIL - 0.0190), (0.2750, y + 0.0100, REAR_RAIL + 0.0008), "PlasticWhite", 0.0010)
        shape.tube([(0.2570, y + 0.0300, REAR_RAIL - 0.0125), (0.2480, y + 0.0310, REAR_RAIL - 0.0160), (0.2440, y + 0.0500, REAR_RAIL - 0.0220), (0.2560, y + 0.0850, REAR_RAIL - 0.0400), (0.2860, y + 0.1000, REAR_RAIL - 0.0540), (0.2955, y + 0.1000, REAR_RAIL - 0.0560)], 0.0024, "CableGreen", 7, False, 6)
        shape.box((0.2950, y + 0.0940, REAR_RAIL - 0.0620), (0.2970, y + 0.1060, REAR_RAIL - 0.0500), "Copper", 0.0004)
        shape.screw((0.2950, y + 0.1000, REAR_RAIL - 0.0520), -X, 0.0028)
    shape.decal("warning_volt", (-0.2350 - 0.0540, 1.2000, -0.4480), -X, Y, width=0.017)
    shape.decal("inventory", (0, 0.0905, -0.4480), -X, Y, height=0.0240)


def cover(kind, height, number=None):
    """Blind plate of an empty bay. Same place as the front plate of a module."""
    shape = geo()
    y0, y1 = 0.0006, height
    paint = "RackPaint"
    big = kind == "free"
    slits = []
    if big:
        for side in (-1, 1):
            for i in range(9):
                y = 0.0480 + i * 0.0215
                slits.append(rounded(min(side * 0.0550, side * 0.1850), max(side * 0.0550, side * 0.1850), y - 0.0028, y + 0.0028, 0.0024, 1))
    else:
        for side in (-1, 1):
            count = 3 if kind == "psu" else 2
            for i in range(count):
                y = height / 2 + (i - (count - 1) / 2) * 0.0215
                slits.append(rounded(min(side * 0.0550, side * 0.1850), max(side * 0.0550, side * 0.1850), y - 0.0028, y + 0.0028, 0.0024, 1))
    shape.panel(rounded(-FRONT, FRONT, y0, y1, 0.0025, 3), -PLATE, -0.0018, paint, slits, 0.0006)
    # Raised field with a rim around the slits
    a0, a1 = 0.0120, height - 0.0120
    shape.panel(rounded(-0.2060, 0.2060, a0, a1, 0.0080, 5), -0.0020, 0.0, paint, [rounded(-0.2010, 0.2010, a0 + 0.0050, a1 - 0.0050, 0.0060, 5)], 0.0008)
    # Bent edges at the back give depth, dark foam behind the slits
    for y in (0.0040, height - 0.0055):
        shape.box((-0.2160, y, -0.0180), (0.2160, y + 0.0015, -PLATE), paint, 0, 0.06)
    shape.box((-0.2160, 0.0040, -0.0120), (0.2160, height - 0.0040, -0.0105), "SlotDark", 0)
    # Holder with a card, quarter turn locks
    m = height / 2
    shape.panel(rounded(-0.0400, 0.0400, m - 0.0130, m + 0.0130, 0.0020, 3), -0.0020, 0.0008, "PlasticBlack", bevel=0.0005)
    if number:
        shape.decal(f"number{number}", (0, m, 0.0008), X, Y, height=0.0135)
    elif kind == "psu":
        shape.decal("warning_volt", (0, m, 0.0008), X, Y, height=0.0220)
    else:
        shape.decal("uplink", (0, m, 0.0008), X, Y, height=0.0068)
    for side in (-1, 1):
        for y in ((0.02225, 0.2445) if big else (0.02225, 0.11115) if kind == "psu" else (0.02225, 0.0667)):
            shape.push(place(side * HOLE_X, y, -0.0018))
            washer(shape)
            shape.pop()
            shape.screw((side * HOLE_X, y, -0.0014), Z, 0.0046, "Screw", 0.0036)
        shape.cylinder((side * 0.2170, m, -0.0020), Z, 0.0080, 0.0030, "PlasticGrey", 24, 0.0008)
        shape.box((side * 0.2170 - 0.0060, m - 0.0011, 0.0008), (side * 0.2170 + 0.0060, m + 0.0011, 0.0024), "PlasticBlack", 0.0004)
    return shape


def display_panel(shape, lights):
    """Upper plate, two units high: display, state of the bays, switch."""
    y0, y1 = DISPLAY_Y + 0.0006, DISPLAY_Y + 2 * UNIT - GAP
    m = (y0 + y1) / 2
    z = FRONT_Z
    shape.push(place(0, 0, z))
    screen = rounded(-0.1500, 0.0800, m - 0.0270, m + 0.0270, 0.0040, 4)
    shape.panel(rounded(-FRONT, FRONT, y0, y1, 0.0025, 3), -PLATE, 0, "RackPaint", [screen], 0.0008)
    shape.panel(rounded(-0.1540, 0.0840, m - 0.0310, m + 0.0310, 0.0060, 5), -0.0004, 0.0020, "AluminiumBlack", [rounded(-0.1490, 0.0790, m - 0.0260, m + 0.0260, 0.0035, 4)], 0.0008)
    shape.panel(rounded(-0.1510, 0.0810, m - 0.0280, m + 0.0280, 0.0040, 4), -0.0040, -0.0002, "Display", bevel=0.0002)
    # Lights of the bays 1 to 5
    for i in range(5):
        x = 0.1010 + i * 0.0125
        led_ring(shape, x, m + 0.0140, 0, 0.0022)
        led(lights, x, m + 0.0140, "GlowGreen", z - 0.0002, 0.0022)
        shape.decal(f"number{i + 1}", (x, m + 0.0060, 0), X, Y, height=0.0052)
    # Two sockets for a service computer
    for x in (0.1080, 0.1280):
        shape.panel(rounded(x - 0.0074, x + 0.0074, m - 0.0195, m - 0.0125, 0.0008, 2), -0.0002, 0.0008, "Chrome", bevel=0.0002)
        shape.quad((x, m - 0.0160, 0.00085), X, Y, 0.0124, 0.0048, "SlotDark")
        shape.box((x - 0.0056, m - 0.0156, 0.0006), (x + 0.0056, m - 0.0142, 0.0011), "WireBlue", 0)
    shape.decal("serial", (0.1480, m - 0.0160, 0), X, Y, height=0.0100)
    # Place of the switch
    shape.ring((0.1890, m, -0.0004), Z, 0.0140, 0.0185, 0.0030, "AluminiumBlack", 40, 0.0008)
    lights.ring((0.1890, m, z + 0.0016), Z, 0.0122, 0.0141, 0.0008, "GlowRing", 40, 0.0002)
    for side in (-1, 1):
        for dy in (0.02225, 0.0667):
            shape.push(place(side * HOLE_X, DISPLAY_Y + dy))
            washer(shape)
            shape.pop()
            shape.screw((side * HOLE_X, DISPLAY_Y + dy, 0.0004), Z, 0.0046, "Screw", 0.0036)
    # Box of the electronics behind the plate
    shape.box((-0.2000, y0 + 0.0060, -0.0900), (0.2000, y1 - 0.0060, -PLATE), "SteelDark", 0.0010, 0.08)
    shape.pop()
    button = geo()
    button.cylinder((0, 0, 0), Z, 0.0120, 0.0040, "Aluminium", 40, 0.0010)
    button.decal("power", (0, 0, 0.0040), X, Y, height=0.0125)
    return button, frame((0.1890, m, z + 0.0002)), (-0.0350, m, z - 0.0001)


def comb(shape):
    """Plate with a brush between the free bays and the power unit, takes surplus cables."""
    y0, y1 = COMB_Y + 0.0006, COMB_Y + UNIT - GAP
    m = (y0 + y1) / 2
    shape.push(place(0, 0, FRONT_Z))
    shape.panel(rounded(-FRONT, FRONT, y0, y1, 0.0025, 3), -PLATE, 0, "RackPaint", [rounded(-0.2000, 0.2000, m - 0.0100, m + 0.0100, 0.0040, 4)], 0.0008)
    rnd = random.Random(9)
    for i in range(132):
        x = -0.2000 + (i + 0.5) * 0.4 / 132
        for side in (-1, 1):
            tip = rnd.uniform(-0.0012, 0.0008)
            shape.add([(x - 0.0018, m + side * 0.0115, -0.0030), (x + 0.0018, m + side * 0.0115, -0.0030), (x + 0.0015 + tip * 0.6, m - side * 0.0004, -0.0024 + tip), (x - 0.0015 + tip * 0.6, m - side * 0.0004, -0.0024 + tip)], [Z] * 4, [[0, 1, 2, 3]], "PlasticBlack" if i % 2 else "Rubber")
    shape.quad((0, m, -0.0046), X, Y, 0.4040, 0.0240, "SlotDark")
    for side in (-1, 1):
        shape.push(place(side * HOLE_X, COMB_Y + 0.02225))
        washer(shape)
        shape.pop()
        shape.screw((side * HOLE_X, COMB_Y + 0.02225, 0.0004), Z, 0.0046, "Screw", 0.0036)
    shape.pop()


HINGE = (-0.2985, 0, 0.4520)


def door():
    """Glass door. Origin: axis of the hinges at the left edge, it opens by turning around Y (negative angle)."""
    shape = geo()
    x0, x1, y0, y1 = 0.0005, 0.5965, 0.0820, 1.8640
    front, back = -0.0020, -0.0230
    stile, bar = 0.0330, 0.0400
    window = rounded(x0 + stile, x1 - stile, y0 + bar, y1 - bar, 0.0060, 4)
    shape.prism(np.eye(4), rounded(x0, x1, y0, y1, 0.0040, 3), back, front, "RackPaint", [window], 0.0022)
    # Rubber edge and glass
    shape.prism(np.eye(4), rounded(x0 + stile - 0.001, x1 - stile + 0.001, y0 + bar - 0.001, y1 - bar + 0.001, 0.0070, 4), -0.0165, -0.0085, "Rubber", [rounded(x0 + stile + 0.0040, x1 - stile - 0.0040, y0 + bar + 0.0040, y1 - bar - 0.0040, 0.0040, 4)], 0.0008)
    shape.quad(((x0 + x1) / 2, (y0 + y1) / 2, -0.0125), X, Y, x1 - x0 - 2 * stile, y1 - y0 - 2 * bar, "DoorGlass")
    # Swing handle with a lock
    x, y = x1 - stile / 2 - 0.0005, 0.9800
    shape.panel(rounded(x - 0.0115, x + 0.0115, y - 0.0850, y + 0.0850, 0.0060, 4), front - 0.0003, front + 0.0030, "PlasticBlack", bevel=0.0010)
    shape.panel(rounded(x - 0.0080, x + 0.0080, y - 0.0780, y + 0.0480, 0.0050, 4), front + 0.0029, front + 0.0120, "AluminiumGrey", bevel=0.0022)
    shape.cylinder((x, y + 0.0640, front + 0.0028), Z, 0.0090, 0.0030, "Chrome", 24, 0.0006)
    shape.quad((x, y + 0.0640, front + 0.0059), X, Y, 0.0014, 0.0080, "SlotDark")
    # Hinges
    for y in (0.2600, 0.9700, 1.6900):
        shape.cylinder((0, y - 0.0250, 0), Y, 0.0040, 0.0500, "ScrewBlack", 14, 0.0006)
        shape.box((0.0010, y - 0.0220, -0.0030), (0.0260, y + 0.0220, -0.0004), "ScrewBlack", 0.0006)
    shape.decal("stellage", ((x0 + x1) / 2, y0 + bar / 2, front), X, Y, height=0.0095)
    return shape


def build():
    shape, lights = geo(), geo()
    rails(shape)
    slide_rails(shape)
    body_frame(shape)
    rear(shape)
    comb(shape)
    button, button_place, label = display_panel(shape, lights)
    part = ServerPart("rack")
    part.node("Body", shape)
    part.node("Lights", lights)
    part.node("Power_Button", button, button_place)
    part.empty("Label", label)
    for number, y in enumerate(BAY_Y, 1):
        part.empty(f"Slot_Bay{number}", (0, y, FRONT_Z))
        part.node(f"Cover_{number}", cover("free", HEIGHTS["free"], number), place(0, y, FRONT_Z))
    for name, y in (("Psu", PSU_Y), ("Network", NETWORK_Y)):
        part.empty(f"Slot_{name}", (0, y, FRONT_Z))
        part.node(f"Cover_{name}", cover(name.lower(), HEIGHTS[name.lower()]), place(0, y, FRONT_Z))
    part.node("Door", door(), place(*HINGE))
    part.export(OUT, distance=0.16)


OUT = None


def run(folder, wanted):
    global OUT
    OUT = folder
    if wanted("rack"):
        build()
