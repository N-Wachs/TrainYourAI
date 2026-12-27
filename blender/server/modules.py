"""The four modules for the free bays: GPU, memory, storage and processor. Two brands, two generations each.

Everything behind the front is really there, because the player sees it from above while pushing a module in.
"""
from serverlib import *

HEIGHT = HEIGHTS["free"]
WIN_Y = (0.0170, 0.2190)            # opening of the front
SCREWS = (0.02225, 0.2445)
INNER = BODY - 0.0030               # free half width inside


def start(kind, brand, generation, windows, open_top, back_windows):
    """Common pieces. windows: openings in the front plate."""
    shape, lights = geo(), geo()
    front_plate(shape, brand, generation, kind, windows + [UPLINK_CUT], HEIGHT, SCREWS)
    label = head_strip(shape, lights, brand, generation, kind, HEIGHT)
    body(shape, brand, generation, kind, HEIGHT, open_top, back_windows + REAR_CUTS)
    back_mesh(shape, back_windows, "VentSteel" if brand == "stratorack" else "VentDark")
    rear_side(shape, brand, kind)
    return shape, lights, label


def finish(part, shape, lights, label):
    part.nodes.insert(0, ("Body", shape, np.eye(4), None))
    part.node("Lights", lights)
    part.empty("Label", label)
    part.export(OUT)


def power_leads(shape, points, count, colour="SleeveBlack", radius=0.0022, seed=1):
    """Bundle of thick wires."""
    offsets = [((i % 4 - 1.5) * radius * 2.05, (i // 4 - 0.5) * radius * 2.05) for i in range(count)]
    partslib.wires(shape, points, offsets, X, radius, [colour], 7, 5, 0.85, 0.0006, seed)


def bus_bar(shape, x0, x1, y, z, width=0.016, mat="Copper"):
    """Thick bent copper bar with bolts."""
    shape.box((x0, y, z - width / 2), (x1, y + 0.0032, z + width / 2), mat, 0.0006, 0.06)
    for x in np.linspace(x0 + 0.012, x1 - 0.012, max(2, int((x1 - x0) / 0.07))):
        shape.cylinder((x, y + 0.0032, z), Y, 0.0042, 0.0030, "Screw", 6, 0.0003)


def power_stage(shape, x0, x1, z0, z1, y, seed, pcb, tall=0.105, brand=None):
    """Board with coils, capacitors and tall coolers at the back of a module."""
    board(shape, x0, x1, z0, z1, y, pcb, 3, seed)
    blocked = []
    width = x1 - x0
    count = int(width / 0.017)
    for i in range(count):
        x = x0 + 0.012 + i * (width - 0.024) / (count - 1)
        coil(shape, x, z1 - 0.012, y, 0.0125, 0.0100)
        can(shape, x, z1 - 0.030, y, 0.0066, 0.0330, "Aluminium", 10)
    blocked.append((x0, x1, z1 - 0.040, z1))
    third = width / 3
    for i in range(3):
        a = x0 + third * i + 0.008
        b = a + third - 0.016
        heat_sink(shape, a, b, z1 - 0.090, z1 - 0.046, y, tall, "AluminiumBlack" if brand != "stratorack" else "Aluminium", 0.0058)
        if brand:
            shape.box((a + 0.012, y + tall - 0.0004, z1 - 0.078), (b - 0.012, y + tall + 0.0030, z1 - 0.058), PAINT[brand], 0.0008)
        blocked.append((a, b, z1 - 0.090, z1 - 0.046))
    if z1 - z0 > 0.11:
        for i in range(4):
            x = x0 + width * (0.14 + 0.24 * i)
            chip(shape, x, z0 + 0.018, 0.018, 0.018, y, f"chip{i}")
            blocked.append((x - 0.010, x + 0.010, z0 + 0.008, z0 + 0.028))
    small_parts(shape, x0 + 0.005, x1 - 0.005, z0 + 0.004, z1 - 0.004, y, 70, seed, blocked)


# ---------------------------------------------------------------- GPU

COLUMNS = [-0.1470, -0.0490, 0.0490, 0.1470]


def cartridge_outline(brand, x, grow=0.0):
    a, y0, y1 = 0.0470 + grow, WIN_Y[0] - grow, WIN_Y[1] + grow
    if brand == "stratorack":
        return rounded(x - a, x + a, y0, y1, 0.0070 + grow, 5)
    c = 0.0130
    return [(x - a + c, y0), (x + a, y0), (x + a, y1 - c), (x + a - c, y1), (x - a, y1), (x - a, y0 + c)]


def accelerator_card(brand):
    """Long accelerator, stands upright. Origin: middle of the bottom, front end at z = 0."""
    shape = geo()
    w, length, top = 0.0425, 0.330, 0.206
    paint = PAINT[brand]
    metal = "Aluminium" if brand == "stratorack" else "AluminiumBlack"
    # Board and base
    start_ = len(shape.p)
    shape.box((-w, 0.012, -length), (w, 0.0145, 0), "PcbBlack", 0.0002, 0.05)
    for i in range(start_, len(shape.p)):
        p = shape.p[i]
        shape.uv[i] = np.stack([p[:, 0] / 0.305, p[:, 2] / 0.305], 1)
    shape.box((-0.030, 0.0145, -length + 0.02), (0.030, 0.0260, -0.02), "Copper", 0.0008)
    for z in (-0.03, -length + 0.03):
        shape.box((-0.020, 0.001, z - 0.012), (0.020, 0.0122, z + 0.012), "PlasticBlack", 0.0006)
    # Fins with heat pipes that come out at both ends
    fins_x(shape, -w + 0.0015, w - 0.0015, 0.0029, 0.0255, top - 0.006, -length + 0.014, -0.014, metal, 0.0005)
    for i in range(4):
        x = -0.027 + i * 0.018
        for end, sign in ((-0.0130, 1), (-length + 0.0130, -1)):
            path = [(x, 0.030, end - sign * 0.004), (x, 0.030, end + sign * 0.004), (x, 0.037, end + sign * 0.0085), (x, 0.060, end + sign * 0.0095), (x, 0.159, end + sign * 0.0095), (x, 0.181, end + sign * 0.0085), (x, 0.188, end + sign * 0.004), (x, 0.188, end - sign * 0.004)]
            shape.tube(path, 0.0030, "Copper" if brand == "colossum" else "Nickel", 8)
    # Cover: side walls and a top plate that leaves the fins visible
    for side in (-1, 1):
        a, b = sorted((side * w, side * (w - 0.0012)))
        shape.box((a, 0.016, -length + 0.010), (b, top, -0.010), "PlasticBlack" if brand == "stratorack" else "SteelDark", 0.0003, 0.05)
    up = frame((0, top - 0.0022, 0), X, -Z)                 # local x, y = depth, z up
    if brand == "stratorack":
        outline = rounded(-w, w, 0.010, length - 0.010, 0.0060, 4)
        cuts = [rounded(-w + 0.008, w - 0.008, 0.022, 0.086, 0.004, 3), rounded(-w + 0.008, w - 0.008, length - 0.118, length - 0.030, 0.004, 3)]
    else:
        c = 0.010
        outline = [(-w + c, 0.010), (w - c, 0.010), (w, 0.010 + c), (w, length - 0.010 - c), (w - c, length - 0.010), (-w + c, length - 0.010), (-w, length - 0.010 - c), (-w, 0.010 + c)]
        cuts = []
        for a, b in ((0.024, 0.090), (length - 0.120, length - 0.030)):
            step = (b - a) / 3
            for i in range(3):
                d = a + i * step
                cuts.append([(-w + 0.008, d + 0.010), (0, d), (w - 0.008, d + 0.010), (w - 0.008, d + step - 0.005), (0, d + step - 0.015), (-w + 0.008, d + step - 0.005)])
    shape.prism(up, outline, 0, 0.0022, paint, cuts, 0.0005)
    shape.decal("core_" + brand, (0, top, -0.150), -Z, -X, height=0.0165)
    for x in (-w + 0.0060, w - 0.0060):
        for d in (0.104, length - 0.140):
            shape.screw((x, top, -d), Y, 0.0024)
    # Power socket at the back end
    shape.box((-0.024, top - 0.0002, -length + 0.012), (0.024, top + 0.0075, -length + 0.026), "PlasticBlack", 0.0006)
    return shape


def accelerator_tower(brand):
    """Square accelerator module with a tall cooler. Origin: middle of the bottom."""
    shape = geo()
    w, d, top = 0.0455, 0.0700, 0.212
    paint = PAINT[brand]
    start_ = len(shape.p)
    shape.box((-w, 0.010, -d), (w, 0.0130, d), "PcbBlack", 0.0002, 0.05)
    for i in range(start_, len(shape.p)):
        p = shape.p[i]
        shape.uv[i] = np.stack([p[:, 0] / 0.305 + 0.3, p[:, 2] / 0.305 + 0.4], 1)
    for z in (-0.045, 0.045):
        shape.box((-0.034, 0.001, z - 0.008), (0.034, 0.0102, z + 0.008), "PlasticBlack", 0.0006)
    shape.box((-0.030, 0.0130, -0.030), (0.030, 0.0180, 0.030), "Nickel", 0.0006)
    shape.box((-w + 0.002, 0.0180, -d + 0.006), (w - 0.002, 0.0270, d - 0.006), "Copper", 0.0010)
    for z in (-d + 0.0030, d - 0.0030):
        for i in range(5):
            coil(shape, -0.034 + i * 0.017, z + (0.002 if z < 0 else -0.002), 0.0130, 0.0060, 0.0050)
    fins_x(shape, -w + 0.0012, w - 0.0012, 0.0026, 0.0268, top - 0.012, -d + 0.008, d - 0.008, "Nickel" if brand == "stratorack" else "AluminiumBlack", 0.0005)
    if brand == "stratorack":
        # Flat chamber on top with a line of light
        shape.prism(frame((0, top - 0.0120, 0), X, -Z), rounded(-w, w, -d + 0.004, d - 0.004, 0.0060, 4), 0, 0.0105, "ShellSilver", bevel=0.0010)
        shape.prism(frame((0, top - 0.0016, 0), X, -Z), rounded(-w + 0.005, w - 0.005, -0.030, 0.030, 0.0040, 4), 0, 0.0014, paint, bevel=0.0004)
        shape.decal("core_stratorack", (0, top - 0.0002, 0.001), X, -Z, width=0.070)
    else:
        for i in range(5):
            x = -0.032 + i * 0.016
            path = [(x, 0.024, d - 0.012), (x, 0.024, d - 0.0045), (x, 0.034, d - 0.0012), (x, 0.090, d - 0.0010), (x, top - 0.030, d - 0.0012), (x, top - 0.012, d - 0.006), (x, top - 0.008, d - 0.020), (x, top - 0.008, 0), (x, top - 0.008, -d + 0.020), (x, top - 0.012, -d + 0.006), (x, top - 0.030, -d + 0.0012), (x, 0.090, -d + 0.0010), (x, 0.034, -d + 0.0012), (x, 0.024, -d + 0.0045), (x, 0.024, -d + 0.012)]
            shape.tube(path, 0.0036, "Copper", 8)
        c = 0.012
        shape.prism(frame((0, top - 0.0045, 0), X, -Z), [(-w, -0.034 + c), (-w + c, -0.034), (w - c, -0.034), (w, -0.034 + c), (w, 0.034 - c), (w - c, 0.034), (-w + c, 0.034), (-w, 0.034 - c)], 0, 0.0045, paint, bevel=0.0010, smooth=0)
        shape.decal("core_colossum", (0, top, 0), X, -Z, width=0.062)
        for x in (-w + 0.0070, w - 0.0070):
            for z in (-0.020, 0.020):
                shape.screw((x, top, z), Y, 0.0026)
    return shape


def tower_light(brand):
    shape = geo()
    w = 0.0455
    if brand == "stratorack":
        for z in (-0.036, 0.036):
            shape.box((-w + 0.006, 0.2100, z - 0.0009), (w - 0.006, 0.2112, z + 0.0009), GLOW[brand], 0.0002)
    else:
        for x in (-1, 1):
            shape.box((x * 0.041 - 0.0010, 0.2112, -0.010), (x * 0.041 + 0.0010, 0.2124, 0.010), GLOW[brand], 0.0002)
    return shape


def gpu(brand, generation):
    windows = [cartridge_outline(brand, x) for x in COLUMNS]
    vents = [(-0.090 + i * 0.077, -0.021 + i * 0.077, 0.085, 0.205) for i in range(4)]
    shape, lights, label = start("gpu", brand, generation, windows, (0.052, 0.530), vents)
    part = ServerPart(f"srv_gpu_{brand}_{generation}")
    paint = PAINT[brand]

    # Four frames with upright bars, two fans behind each of them
    out = 0.0050 if brand == "stratorack" else 0.0105
    for number, x in enumerate(COLUMNS):
        outer, inner = cartridge_outline(brand, x, 0.0008), cartridge_outline(brand, x, -0.0055 if brand == "stratorack" else -0.0085)
        shape.panel(outer, -0.0060, out, paint, [inner], 0.0012 if brand == "stratorack" else 0.0022, 32 if brand == "stratorack" else 0)
        bars = (8 if brand == "stratorack" else 6) + (generation - 1)
        half = 0.0400 if brand == "stratorack" else 0.0370
        thick = 0.0011 if brand == "stratorack" else 0.0021
        for i in range(bars):
            bx = x - half + (i + 1) * 2 * half / (bars + 1)
            shape.box((bx - thick, WIN_Y[0] + 0.004, -0.0055), (bx + thick, WIN_Y[1] - 0.004, 0.0010 if brand == "stratorack" else 0.0040), "Aluminium" if brand == "stratorack" else "AluminiumGrey", 0.0005)
        middle = (WIN_Y[0] + WIN_Y[1]) / 2
        shape.box((x - half - 0.003, middle - 0.0050, -0.0050), (x + half + 0.003, middle + 0.0050, 0.0018 if brand == "stratorack" else 0.0052), paint if generation == 1 else "PlasticGloss", 0.0010)
        front = 0.0018 if brand == "stratorack" else 0.0052
        shape.decal(f"number{number + 1}", (x - 0.030, middle, front), X, Y, height=0.0066)
        if generation == 2:
            lights.box((x - 0.018, middle - 0.0012, front - 0.0002), (x + 0.034, middle + 0.0012, front + 0.0006), GLOW[brand], 0.0003)
        else:
            led(lights, x + 0.030, middle, "GlowGreen", front - 0.0002, 0.0014)
    centres = [(x, y) for x in COLUMNS for y in (0.0680, 0.1680)]
    radius = 0.0440
    z = fan_wall(shape, centres, radius, rounded(-0.2000, 0.2000, 0.0140, 0.2200, 0.003, 2), -0.0080, 0.0340, segments=28)
    part.copies("Fan", wheel(radius, 0.0160, 9 if brand == "stratorack" else 7, "hub_" + brand, height=0.020), wheel_places(centres, z))

    # Base board of the accelerators
    pcb = "PcbGreen" if generation == 1 else "PcbBlack"
    board(shape, -INNER + 0.004, INNER - 0.004, -0.4550, -0.0520, 0.0140, pcb, 5, 2)
    small_parts(shape, -0.205, 0.205, -0.450, -0.056, 0.0140, 160, 5)
    if generation == 1:
        part.copies("Card", accelerator_card(brand), [place(x, 0.0140, -0.0580) for x in (-0.1500, -0.0500, 0.0500, 0.1500)])
        # Bridges between the cards
        for x in (-0.1000, 0.0, 0.1000):
            for d in (0.208, 0.226):
                shape.box((x - 0.030, 0.2202, -d - 0.0062), (x + 0.030, 0.2260, -d + 0.0062), "PlasticBlack", 0.0010)
                shape.box((x - 0.018, 0.2258, -d - 0.0030), (x + 0.018, 0.2266, -d + 0.0030), paint, 0.0003)
        for i, x in enumerate((-0.1500, -0.0500, 0.0500, 0.1500)):
            power_leads(shape, [(x, 0.2240, -0.3830), (x, 0.2270, -0.3960), (x * 0.98, 0.2150, -0.4300), (x * 0.95, 0.1300, -0.4700), (x * 0.93, 0.0600, -0.4860), (x * 0.92, 0.0300, -0.4880)], 4, "SleeveBlack" if brand == "stratorack" else "WireBlack", 0.0032, i)
        power_stage(shape, -INNER + 0.006, INNER - 0.006, -0.690, -0.500, 0.0140, 3, pcb, brand=brand)
        bus_bar(shape, -0.180, 0.180, 0.0520, -0.5230)
        for x in (-0.170, 0.170):
            shape.box((x - 0.006, 0.0140, -0.530), (x + 0.006, 0.0522, -0.516), "Copper", 0.0004)
    else:
        spots = [(x, z) for z in (-0.1320, -0.2960) for x in (-0.1500, -0.0500, 0.0500, 0.1500)]
        part.copies("Tower", accelerator_tower(brand), [place(x, 0.0140, z) for x, z in spots])
        glow = tower_light(brand)
        for x, z in spots:
            lights.merge(glow, place(x, 0.0140, z))
        for z in (-0.2140, -0.3780):
            bus_bar(shape, -0.198, 0.198, 0.0480, z, 0.012)
            for x in (-0.190, 0.0, 0.190):
                shape.box((x - 0.005, 0.0140, z - 0.005), (x + 0.005, 0.0482, z + 0.005), "Copper", 0.0004)
        # Row of switches with one long cooler between the towers and the power stage
        heat_sink(shape, -0.180, 0.180, -0.4480, -0.3960, 0.0140, 0.052, "AluminiumBlack", 0.0052)
        for i in range(6):
            x = -0.150 + i * 0.060
            shape.tube([(x, 0.090, -0.369), (x, 0.112, -0.385), (x, 0.112, -0.420), (x, 0.075, -0.452), (x, 0.030, -0.470), (x, 0.022, -0.500)], 0.0042, "SleeveBlack" if i % 2 else ("SleeveAccentStrato" if brand == "stratorack" else "SleeveAccentColossum"), 8, False, 5)
        power_stage(shape, -INNER + 0.006, INNER - 0.006, -0.690, -0.490, 0.0140, 3, pcb, brand=brand)
    finish(part, shape, lights, label)


# ---------------------------------------------------------------- memory

STICKS = 20


def memory_stick(brand, generation):
    """One memory stick: narrow coloured cooler, chips and golden contacts are visible from the front. Origin: contacts, front end at z = 0."""
    shape = geo()
    paint = PAINT[brand]
    h, length = 0.0880, 0.128
    shape.box((-0.0009, 0, -length), (0.0009, h - 0.004, -0.0010), "PcbGreen" if generation == 1 else "PcbBlack", 0, 0.05)
    # Front face: a small board with contacts and chips
    shape.box((-0.0066, 0.0010, -0.0024), (0.0066, h - 0.002, -0.0008), "PcbGreen" if generation == 1 else "PcbBlack", 0.0002)
    for i in range(6):
        x = -0.0052 + i * 0.00208
        shape.quad((x, 0.0070, -0.00075), X, Y, 0.0014, 0.0110, "Gold")
    for y in (0.0230, 0.0350):
        shape.box((-0.0048, y - 0.0046, -0.0010), (0.0048, y + 0.0046, 0.0004), "Chip", 0.0002)
    # Contacts and chips on both sides
    for side in (-1, 1):
        shape.quad((side * 0.00095, 0.0045, -length / 2), Z * -side, Y, length * 0.96, 0.0070, "Gold")
        for i in range(6):
            z = -0.014 - i * 0.0195
            a, b = sorted((side * 0.0009, side * 0.0024))
            shape.box((a, 0.0140, z - 0.0070), (b, 0.0380, z + 0.0070), "Chip", 0)
    # Cooler
    top = h
    if brand == "stratorack":
        shape.box((-0.0062, 0.0440, -length + 0.002), (0.0062, top, 0.0022), paint, 0.0012, 0.06)
        for x in (-0.0030, 0.0030):
            shape.quad((x, top + 0.00004, -length / 2), X, -Z, 0.0016, length * 0.90, "SlotDark")
        if generation == 2:
            shape.quad((0, 0.0660, 0.00226), X, Y, 0.0018, 0.0300, "Aluminium")
    else:
        shape.box((-0.0072, 0.0430, -length + 0.002), (0.0072, top - 0.0100, 0.0030), paint, 0.0008, 0.06)
        for x in (-0.0060, -0.0020, 0.0020, 0.0060):
            shape.box((x - 0.0010, top - 0.0110, -length + 0.004), (x + 0.0010, top + 0.0010, 0.0010), paint if generation == 1 else "AluminiumBlack", 0)
        if generation == 2:
            shape.box((-0.0040, 0.0480, 0.0026), (0.0040, 0.0700, 0.0040), "AluminiumBlack", 0.0004)
    shape.decal("stick_" + brand, (0.0062 if brand == "stratorack" else 0.0072, 0.0610, -0.064), -Z, Y, width=0.082)
    return shape


def stick_socket():
    shape = geo()
    shape.box((-0.0040, 0, -0.1330), (0.0040, 0.0080, 0.0030), "PlasticBlack", 0.0004)
    for z in (0.0008, -0.1308):
        shape.box((-0.0030, 0.0060, z - 0.0030), (0.0030, 0.0150, z + 0.0012), "PlasticWhite", 0.0005)
    return shape


def ram(brand, generation):
    windows = [rounded(-WINDOW, WINDOW, *WIN_Y, 0.004, 4)] if brand == "stratorack" else [[(-WINDOW + 0.010, WIN_Y[0]), (WINDOW, WIN_Y[0]), (WINDOW, WIN_Y[1] - 0.010), (WINDOW - 0.010, WIN_Y[1]), (-WINDOW, WIN_Y[1]), (-WINDOW, WIN_Y[0] + 0.010)]]
    vents = [(-0.090 + i * 0.077, -0.021 + i * 0.077, 0.085, 0.205) for i in range(4)]
    shape, lights, label = start("ram", brand, generation, windows, (0.040, 0.530), vents)
    part = ServerPart(f"srv_ram_{brand}_{generation}")
    paint = PAINT[brand]
    pcb = "PcbGreen" if generation == 1 else "PcbBlack"

    # Frame and a slim bar between the two floors
    out = 0.0030 if brand == "stratorack" else 0.0080
    grow = lambda q: [(a * 1.012, 0.118 + (b - 0.118) * 1.024) for a, b in q]
    shrink = lambda q: [(a * 0.994, 0.118 + (b - 0.118) * 0.988) for a, b in q]
    shape.panel(grow(windows[0]), -0.0050, out, paint, [shrink(windows[0])], 0.0009, 32 if brand == "stratorack" else 0)
    pitch = 2 * (WINDOW - 0.004) / STICKS
    lower, upper = 0.0200, 0.1240
    shape.box((-WINDOW - 0.001, upper - 0.0115, -0.0060), (WINDOW + 0.001, upper - 0.0015, 0.0012), "AluminiumBlack", 0.0008, 0.06)
    shape.decal("slots", (0, upper - 0.0062, 0.0012), X, Y, width=pitch * STICKS)
    xs = [-WINDOW + 0.004 + (i + 0.5) * pitch for i in range(STICKS)]
    for i, x in enumerate(xs):
        lights.box((x - 0.0022, upper - 0.0110, 0.0011), (x + 0.0022, upper - 0.0100, 0.0016), ("GlowGreen", "GlowBusy1", "GlowGreen", "GlowBusy2")[i % 4], 0)

    # Two floors. In front both are filled, behind the first row the lower one is hidden and only a few boards are there.
    front = -0.0110
    for y, depth in ((lower, 0.150), (upper, 0.440)):
        board(shape, -INNER + 0.003, INNER - 0.003, -depth, -0.0075, y, pcb, 0, int(y * 1000))
    small_parts(shape, -0.205, 0.205, -0.436, -0.422, upper, 40, 9)
    for x in (-0.206, 0.206):
        for z in (-0.020, -0.160, -0.300, -0.425):
            shape.cylinder((x, 0.0020, z), Y, 0.0032, upper - 0.0036, "Nickel", 6, 0.0002)
    rows = [(lower, front), (upper, front), (upper, front - 0.1420), (upper, front - 0.2840)]
    socket = stick_socket()
    spots = [place(x, y, z) for y, z in rows for x in xs]
    for spot in spots:
        shape.merge(socket, spot)
    part.copies("Stick", memory_stick(brand, generation), [spot @ place(0, 0.0040, 0) for spot in spots])

    # Controller with a wide cooler and fans at the back
    board(shape, -INNER + 0.006, INNER - 0.006, -0.690, -0.462, 0.0300, pcb, 3, 8)
    for x in (-0.110, 0.0, 0.110):
        heat_sink(shape, x - 0.042, x + 0.042, -0.570, -0.480, 0.0300, 0.072, "Aluminium" if brand == "stratorack" else "AluminiumBlack", 0.0048)
        if generation == 2:
            shape.box((x - 0.030, 0.1020, -0.545), (x + 0.030, 0.1055, -0.505), paint, 0.0010)
            shape.decal(brand, (x, 0.1055, -0.525), X, -Z, width=0.050)
    for i in range(12):
        can(shape, -0.170 + i * 0.031, -0.585, 0.0300, 0.0062, 0.0190)
    small_parts(shape, -0.200, 0.200, -0.685, -0.465, 0.0300, 90, 4, [(-0.155, 0.155, -0.595, -0.478)])
    # Flat ribbon cables from the upper floor to the controller
    for x in (-0.150, -0.055, 0.055, 0.150):
        ribbon(shape, x, 0.048, [(0.1250, -0.430), (0.1290, -0.446), (0.1180, -0.462), (0.0800, -0.470), (0.0420, -0.472), (0.0330, -0.476)], "WireGrey" if brand == "stratorack" else "WireBlack")
        shape.box((x - 0.026, 0.1240, -0.434), (x + 0.026, 0.1310, -0.426), "PlasticBlack", 0.0005)
    centres = [(-0.150 + i * 0.100, 0.150) for i in range(4)]
    z = fan_wall(shape, centres, 0.0440, rounded(-0.2000, 0.2000, 0.1020, 0.1980, 0.003, 2), -0.6300, 0.0340, segments=28)
    part.copies("Fan", wheel(0.0440, 0.0160, 9, "hub_fan", height=0.020), wheel_places(centres, z))
    for x in (-0.196, 0.196):
        shape.box((x - 0.003, 0.0300, -0.664), (x + 0.003, 0.1050, -0.631), "PlasticBlack", 0.0005)
    finish(part, shape, lights, label)


def ribbon(shape, x, width, path, mat, thickness=0.0012, steps=3):
    """Flat cable along a path of (y, z)."""
    line = curve([(0, y, z) for y, z in path], steps)
    tangents = np.gradient(line, axis=0)
    tangents /= np.linalg.norm(tangents, axis=1, keepdims=True)
    up = np.cross(tangents, X)
    count = len(line)
    ridges = 5
    p, n, faces = [], [], []
    for sign in (1, -1):
        base = len(p)
        for i in range(count):
            for j in range(ridges * 2 + 1):
                bump = 0.0004 if j % 2 else 0
                p.append(line[i] + X * (x - width / 2 + width * j / (ridges * 2)) + up[i] * sign * (thickness / 2 + bump))
                n.append(up[i] * sign)
        w = ridges * 2 + 1
        faces += [[base + i * w + j, base + (i + 1) * w + j, base + (i + 1) * w + j + 1, base + i * w + j + 1] for i in range(count - 1) for j in range(w - 1)]
    shape.add(p, n, faces, mat)


# ---------------------------------------------------------------- storage

def tray_wide(brand):
    """Hot swap tray, 95 x 32 mm. Origin: middle of the front."""
    shape = geo()
    paint = PAINT[brand]
    w, h = 0.0478, 0.0158
    if brand == "stratorack":
        outline = rounded(-w, w, -h, h, 0.0020, 2)
        hole = rounded(-w + 0.0040, w - 0.0260, -h + 0.0034, h - 0.0034, 0.0015, 2)
    else:
        c = 0.004
        outline = [(-w + c, -h), (w, -h), (w, h - c), (w - c, h), (-w, h), (-w, -h + c)]
        hole = [(-w + 0.0040 + c * 0.6, -h + 0.0034), (w - 0.0260, -h + 0.0034), (w - 0.0260, h - 0.0034), (-w + 0.0040, h - 0.0034), (-w + 0.0040, -h + 0.0034 + c * 0.6)]
    shape.panel(outline, -0.0060, 0.0015, "PlasticBlack" if brand == "stratorack" else "SteelDark", [hole], 0.0007)
    shape.rect_mesh(place(0, 0, -0.0030), -w + 0.003, w - 0.025, -h + 0.003, h - 0.003, "VentSteel" if brand == "stratorack" else "VentDark")
    # Lever in front of the mesh, coloured release key
    if brand == "stratorack":
        shape.box((-w + 0.0060, -0.0042, -0.0010), (w - 0.0240, 0.0042, 0.0050), "Aluminium", 0.0012)
    else:
        side = frame((0, -0.0056, 0), X, -Z) @ place(0, 0, 0)
        shape.prism(side, [(-w + 0.005, 0.001), (-w + 0.005, -0.0040), (-w + 0.011, -0.0085), (w - 0.030, -0.0085), (w - 0.024, -0.0040), (w - 0.024, 0.001)], 0, 0.0112, "AluminiumGrey", bevel=0.0008, smooth=0)
    shape.box((w - 0.0225, -0.0100, 0.0010), (w - 0.0110, 0.0100, 0.0034 if brand == "stratorack" else 0.0052), paint, 0.0010)
    shape.box((w - 0.0205, -0.0010, 0.0030), (w - 0.0130, 0.0010, 0.0040 if brand == "stratorack" else 0.0058), "PlasticBlack", 0.0002)
    return shape


def tray_tall(brand):
    """Narrow tray for the fast drives, 23 x 97 mm."""
    shape = geo()
    paint = PAINT[brand]
    w, h = 0.0114, 0.0486
    if brand == "stratorack":
        outline = rounded(-w, w, -h, h, 0.0024, 3)
    else:
        outline = [(-w + 0.004, -h), (w, -h), (w, h - 0.004), (w - 0.004, h), (-w, h), (-w, -h + 0.004)]
    hole = rounded(-w + 0.0026, w - 0.0026, -h + 0.0200, h - 0.0150, 0.0015, 2)
    shape.panel(outline, -0.0060, 0.0018, "AluminiumBlack" if brand == "stratorack" else "SteelDark", [hole], 0.0007)
    shape.rect_mesh(place(0, 0, -0.0030), -w + 0.002, w - 0.002, -h + 0.019, h - 0.014, "VentDark")
    grip_block(shape, 0, -h + 0.0240, h - 0.0190, 0.0125, "Aluminium" if brand == "stratorack" else "AluminiumGrey", 0.0072, 0.0)
    shape.box((-w + 0.0030, -h + 0.0040, 0.0012), (w - 0.0030, -h + 0.0160, 0.0036), paint, 0.0010)
    return shape


def drive(brand, w, h, length):
    """Drive behind a tray, seen from above."""
    shape = geo()
    shape.box((-w, -h, -length), (w, h, 0), "Aluminium" if brand == "stratorack" else "AluminiumGrey", 0.0010, 0.06)
    shape.decal("drive_" + brand, (0, h, -length * 0.45), X, -Z, width=min(2 * w * 0.82, length * 1.1))
    for x in (-w + 0.004, w - 0.004):
        for z in (-0.012, -length + 0.012):
            shape.screw((x, h, z), Y, 0.0018)
    return shape


def ssd(brand, generation):
    windows = [rounded(-WINDOW, WINDOW, *WIN_Y, 0.003, 3)]
    vents = [(-0.090 + i * 0.077, -0.021 + i * 0.077, 0.085, 0.205) for i in range(4)]
    shape, lights, label = start("ssd", brand, generation, windows, (0.030, 0.530), vents)
    part = ServerPart(f"srv_ssd_{brand}_{generation}")
    paint = PAINT[brand]
    middle = (WIN_Y[0] + WIN_Y[1]) / 2
    metal = "Steel" if brand == "stratorack" else "SteelDark"
    if generation == 1:
        xs = [-0.1470 + i * 0.0980 for i in range(4)]
        ys = [WIN_Y[0] + 0.0168 + i * 0.03368 for i in range(6)]
        trays = [(x, y) for y in ys for x in xs]
        part.copies("Tray", tray_wide(brand), [place(x, y, 0.0005) for x, y in trays])
        for number, (x, y) in enumerate(trays):
            for k, mat in enumerate(("GlowGreen", ("GlowBusy1", "GlowBusy2", "GlowBusy3", "GlowBusy1", "GlowBusy2")[number * 7 % 5])):
                lights.box((x + 0.0412, y + 0.0050 - k * 0.0072, 0.0018), (x + 0.0440, y + 0.0074 - k * 0.0072, 0.0026), mat, 0.0002)
        part.copies("Drive", drive(brand, 0.0450, 0.0125, 0.150), [place(x, ys[-1], -0.0100) for x in xs])
        length = 0.150
        # Cage: shelves and walls between the trays
        for i in range(6):
            y = WIN_Y[0] - 0.0004 + i * 0.03368
            shape.box((-WINDOW - 0.002, y - 0.0005, -0.170), (WINDOW + 0.002, y + 0.0005, -0.0050), metal, 0, 0.06)
        for i in range(5):
            x = -0.1960 + i * 0.0980
            shape.box((x - 0.0005, WIN_Y[0], -0.170), (x + 0.0005, WIN_Y[1], -0.0050), metal, 0, 0.06)
    else:
        xs = [-0.1960 + 0.01225 + i * 0.0245 for i in range(16)]
        ys = [WIN_Y[0] + 0.0505, WIN_Y[1] - 0.0505]
        trays = [(x, y) for y in ys for x in xs]
        part.copies("Tray", tray_tall(brand), [place(x, y, 0.0005) for x, y in trays])
        for number, (x, y) in enumerate(trays):
            lights.box((x - 0.0078, y + 0.0388, 0.0021), (x + 0.0078, y + 0.0402, 0.0027), GLOW[brand], 0.0002)
            lights.box((x - 0.0078, y + 0.0420, 0.0021), (x - 0.0040, y + 0.0436, 0.0027), ("GlowGreen", "GlowBusy1", "GlowBusy2", "GlowBusy3")[number * 5 % 4], 0.0002)
        part.copies("Drive", drive(brand, 0.0088, 0.0420, 0.150), [place(x, ys[1], -0.0100) for x in xs])
        length = 0.150
        for y in (WIN_Y[0] - 0.0004, middle):
            shape.box((-WINDOW - 0.002, y - 0.0005, -0.170), (WINDOW + 0.002, y + 0.0005, -0.0050), metal, 0, 0.06)
        for x in xs[1:]:
            shape.box((x - 0.01225 - 0.0004, WIN_Y[0], -0.170), (x - 0.01225 + 0.0004, WIN_Y[1] - 0.010, -0.0050), metal, 0, 0.09)
    # The cage has no lid, so the drives of the upper row are visible
    for x in (-WINDOW - 0.0020, WINDOW + 0.0020):
        shape.box((x - 0.0008, 0.0060, -0.180), (x + 0.0008, 0.2360, -0.0060), metal, 0.0002, 0.06)
    # Backplane that stands upright, with sockets and cables
    pcb = "PcbGreen" if generation == 1 else "PcbBlack"
    start_ = len(shape.p)
    shape.box((-0.2060, 0.0060, -0.1865), (0.2060, 0.2300, -0.1845), pcb, 0.0002, 0.05)
    for i in range(start_, len(shape.p)):
        p = shape.p[i]
        shape.uv[i] = np.stack([p[:, 0] / 0.305, p[:, 1] / 0.305 + 0.1], 1)
    for i, x in enumerate(np.linspace(-0.165, 0.165, 8)):
        shape.box((x - 0.013, 0.1960, -0.1945), (x + 0.013, 0.2060, -0.1860), "PlasticBlack", 0.0006)
        shape.box((x - 0.0115, 0.1968, -0.2060), (x + 0.0115, 0.2052, -0.1940), "Nickel" if generation == 2 else "PlasticBlack", 0.0006)
        mat = ("WireBlue" if brand == "stratorack" else "WireRed") if generation == 1 else "WireBlack"
        target = (0.045 if x > 0 else -0.045) + x * 0.42
        ribbon_free(shape, [(x, 0.2010, -0.2050), (x, 0.2020, -0.2230), (x * 0.95 + target * 0.05, 0.2290, -0.2440), (x * 0.8 + target * 0.2, 0.2320, -0.2700), (target, 0.2050, -0.3050), (target, 0.1200, -0.3300), (target, 0.0560, -0.3560)], 0.020, mat)
    # Row of fans
    centres = [(-0.150 + i * 0.100, y) for y in (0.0700, 0.1680) for i in range(4)]
    z = fan_wall(shape, centres, 0.0440, rounded(-0.2060, 0.2060, 0.0200, 0.2170, 0.003, 2), -0.2280, 0.0340, segments=28)
    part.copies("Fan", wheel(0.0440, 0.0160, 9, "hub_fan", height=0.020), wheel_places(centres, z))
    # Controller
    board(shape, -INNER + 0.006, INNER - 0.006, -0.690, -0.290, 0.0240, pcb, 4, 12)
    blocked = []
    for x in (-0.060, 0.060):
        heat_sink(shape, x - 0.046, x + 0.046, -0.470, -0.380, 0.0240, 0.116, "Aluminium" if brand == "stratorack" else "AluminiumBlack", 0.0048)
        blocked.append((x - 0.048, x + 0.048, -0.472, -0.350))
        shape.box((x - 0.034, 0.1396, -0.445), (x + 0.034, 0.1435, -0.405), paint, 0.0010)
        shape.decal(brand, (x, 0.1435, -0.425), X, -Z, width=0.058)
    for side in (-1, 1):
        # Packs of capacitors that keep the cache alive
        x = side * 0.165
        shape.box((x - 0.026, 0.0240, -0.470), (x + 0.026, 0.0270, -0.330), "PlasticBlack", 0.0006)
        for i in range(6):
            for k in (-0.012, 0.012):
                can(shape, x + k, -0.342 - i * 0.0230, 0.0270, 0.0098, 0.0700, "PlasticBlue" if brand == "stratorack" else "AluminiumBlack", 14)
        blocked.append((x - 0.028, x + 0.028, -0.472, -0.328))
    for i in range(6):
        x = -0.125 + i * 0.050
        chip(shape, x, -0.500, 0.020, 0.016, 0.0240, f"chip{i % 4}")
        blocked.append((x - 0.012, x + 0.012, -0.510, -0.490))
    small_parts(shape, -0.200, 0.200, -0.530, -0.295, 0.0240, 150, 14, blocked)
    power_stage(shape, -INNER + 0.010, INNER - 0.010, -0.688, -0.545, 0.0270, 5, pcb, 0.120)
    finish(part, shape, lights, label)


def ribbon_free(shape, path, width, mat, steps=4):
    """Flat cable, its wide side stays along X."""
    line = curve(path, steps)
    for k in range(3):
        offset = (k - 1) * width / 3
        shape.tube(line + X * offset, 0.0028, mat, 6)


# ---------------------------------------------------------------- processor

def tower_cooler(brand, generation):
    """Big cooler on a processor. Air flows along Z. Origin: middle of the socket, on the board."""
    shape = geo()
    paint = PAINT[brand]
    w, d, top = (0.0620, 0.0520, 0.208) if generation == 1 else (0.0440, 0.0600, 0.210)
    shape.box((-0.044, 0, -0.046), (0.044, 0.0060, 0.046), "PlasticBlack", 0.0008)
    shape.box((-0.034, 0.0060, -0.034), (0.034, 0.0100, 0.034), "Nickel", 0.0006)
    shape.box((-0.030, 0.0100, -0.034), (0.030, 0.0230, 0.034), "Copper", 0.0012)
    for x in (-0.038, 0.038):
        for z in (-0.040, 0.040):
            shape.cylinder((x, 0.0060, z), Y, 0.0030, 0.0140, "Screw", 10, 0.0004)
    # Lying fins in a stack, as in a tower cooler
    fin = "Aluminium" if brand == "stratorack" else "AluminiumBlack"
    count = 30 if generation == 1 else 34
    for i in range(count):
        y = 0.0380 + i * (top - 0.0100 - 0.0380) / (count - 1)
        shape.box((-w, y, -d), (w, y + 0.0006, d), fin, 0, 0.05)
    pipes = 4 if generation == 1 else 5
    metal = "Nickel" if (brand == "stratorack" and generation == 1) else "Copper"
    end = top - (0.0095 if brand == "stratorack" else 0.0020)       # below the lid with the logo
    for i in range(pipes):
        z = -d * 0.66 + i * d * 1.32 / (pipes - 1)
        reach = w * (0.80 if i % 2 else 0.60)
        path = [(-reach, end, z), (-reach, 0.060, z), (-reach, 0.040, z), (-reach * 0.80, 0.0220, z * 0.92), (-0.020, 0.0165, z * 0.80), (0.020, 0.0165, z * 0.80), (reach * 0.80, 0.0220, z * 0.92), (reach, 0.040, z), (reach, 0.060, z), (reach, end, z)]
        shape.tube(path, 0.0034, metal, 8, True)
    lid = frame((0, top - 0.0080, 0), X, -Z)
    if brand == "stratorack":
        shape.prism(lid, rounded(-w - 0.001, w + 0.001, -d - 0.001, d + 0.001, 0.0060, 4), 0, 0.0035, "ShellSilver" if generation == 2 else "AluminiumBlack", bevel=0.0008)
        shape.prism(lid, rounded(-w + 0.008, w - 0.008, -0.013, 0.013, 0.0040, 4), 0.0034, 0.0044, paint, bevel=0.0003)
        shape.decal("stratorack", (0, top - 0.0036, 0), X, -Z, width=(w - 0.012) * 2)
        for x in (-w + 0.0080, w - 0.0080):
            for z in (-d + 0.0080, d - 0.0080):
                shape.screw((x, top - 0.0045, z), Y, 0.0026)
    else:
        c = 0.012
        shape.prism(lid, [(-w - 0.001, -d + c), (-w + c, -d - 0.001), (w - c, -d - 0.001), (w + 0.001, -d + c), (w + 0.001, d - c), (w - c, d + 0.001), (-w + c, d + 0.001), (-w - 0.001, d - c)], 0, 0.0060, paint, bevel=0.0012, smooth=0)
        shape.decal("colossum", (0, top - 0.0020, 0), X, -Z, width=(w - 0.008) * 2)
    return shape


def cpu(brand, generation):
    half = 0.0950
    centres = [(-0.0990, 0.1180), (0.0990, 0.1180)]
    y0, y1 = WIN_Y
    if brand == "stratorack":
        windows = [rounded(x - half, x + half, y0, y1, 0.008, 5) for x, _ in centres]
    else:
        c = 0.016
        windows = [[(x - half + c, y0), (x + half - c, y0), (x + half, y0 + c), (x + half, y1 - c), (x + half - c, y1), (x - half + c, y1), (x - half, y1 - c), (x - half, y0 + c)] for x, _ in centres]
    vents = [(-0.090 + i * 0.077, -0.021 + i * 0.077, 0.085, 0.205) for i in range(4)]
    shape, lights, label = start("cpu", brand, generation, windows, (0.052, 0.530), vents)
    part = ServerPart(f"srv_cpu_{brand}_{generation}")
    paint = PAINT[brand]
    radius = 0.0880
    for (x, y), window in zip(centres, windows):
        grow = lambda s: [(x + (a - x) * (1 + s / half), y + (b - y) * (1 + s / 0.101)) for a, b in window]
        out = 0.0030 if brand == "stratorack" else 0.0070
        shape.panel(grow(0.0020), -0.0050, out, "AluminiumGrey" if brand == "stratorack" else "AluminiumBlack", [grow(-0.0030)], 0.0008, 32 if brand == "stratorack" else 0)
        # Lying bars, in the middle they leave room for the ring of the fan
        ring = 0.0530
        bars = 9 if brand == "stratorack" else 7
        thick = 0.0016 if brand == "stratorack" else 0.0030
        front = 0.0010 if brand == "stratorack" else 0.0040
        for i in range(bars):
            by = y0 + (i + 1) * (y1 - y0) / (bars + 1)
            gap = math.sqrt(max(0, ring ** 2 - (by - y) ** 2))
            for a, b in (((-half + 0.002, -gap), (gap, half - 0.002)) if gap else ((-half + 0.002, half - 0.002),)):
                shape.box((x + a, by - thick, -0.0055), (x + b, by + thick, front), "Aluminium" if brand == "stratorack" else "AluminiumGrey", 0.0006)
        shape.ring((x, y, -0.0060), Z, ring - 0.0050, ring + 0.0010, front + 0.0085, paint, 48, 0.0014)
        if generation == 2:
            lights.ring((x, y, front + 0.0020), Z, ring - 0.0032, ring - 0.0012, 0.0010, GLOW[brand], 48, 0.0002)
    fan = [(x, y) for x, y in centres]
    z = fan_wall(shape, fan, radius, rounded(-0.2060, 0.2060, 0.0140, 0.2220, 0.003, 2), -0.0080, 0.0380, segments=48, spokes=5)
    part.copies("Fan", wheel(radius, 0.0290, 9 if brand == "stratorack" else 7, "hub_" + brand, "PlasticFan", 0.0270, 0.55), wheel_places(fan, z))

    # Main board with sockets, memory and coolers
    pcb = "PcbGreen" if generation == 1 else "PcbBlack"
    floor = 0.0160
    board(shape, -INNER + 0.004, INNER - 0.004, -0.690, -0.0560, floor, pcb, 6, 20)
    blocked = []
    if generation == 1:
        sockets = [(-0.1000, -0.170), (0.1000, -0.170)]
        banks = [(x + s, -0.128) for x in (-0.1000, 0.1000) for s in (-0.0920, -0.0780, 0.0780, 0.0920)]
        behind = -0.330
    else:
        sockets = [(-0.1080, -0.140), (0.1080, -0.140), (-0.1080, -0.300), (0.1080, -0.300)]
        banks = [(x + s, z0) for z0 in (-0.0780, -0.2380) for x in (-0.1080, 0.1080) for s in (-0.0830, -0.0660, 0.0660, 0.0830)]
        behind = -0.410
    part.copies("Cooler", tower_cooler(brand, generation), [place(x, floor, z) for x, z in sockets])
    socket = stick_socket()
    for x, z0 in banks:
        shape.merge(socket, place(x, floor, z0))
        blocked.append((x - 0.006, x + 0.006, z0 - 0.135, z0 + 0.004))
    part.copies("Stick", memory_stick(brand, generation), [place(x, floor + 0.0040, z0) for x, z0 in banks])
    blocked += [(x - 0.048, x + 0.048, z - 0.050, z + 0.050) for x, z in sockets]
    # Voltage regulators behind the sockets
    for x in (-0.105, 0.105):
        heat_sink(shape, x - 0.060, x + 0.060, behind + 0.006, behind + 0.030, floor, 0.030, "AluminiumBlack", 0.0048)
        blocked.append((x - 0.062, x + 0.062, behind, behind + 0.032))
        for i in range(8):
            can(shape, x - 0.056 + i * 0.016, behind - 0.012, floor, 0.0052, 0.0150)
        blocked.append((x - 0.064, x + 0.064, behind - 0.020, behind))
    # Chipset, cards and a battery
    heat_sink(shape, -0.030, 0.030, behind - 0.090, behind - 0.030, floor, 0.034, "Aluminium" if brand == "stratorack" else "AluminiumBlack", 0.0052)
    shape.box((-0.020, floor + 0.0340, behind - 0.074), (0.020, floor + 0.0370, behind - 0.046), paint, 0.0008)
    shape.decal(brand, (0, floor + 0.0370, behind - 0.060), X, -Z, width=0.034)
    blocked.append((-0.034, 0.034, behind - 0.094, behind - 0.026))
    shape.cylinder((-0.070, floor, behind - 0.050), Y, 0.0100, 0.0040, "Nickel", 24, 0.0005)
    blocked.append((-0.082, -0.058, behind - 0.062, behind - 0.038))
    for i, x in enumerate((0.080, 0.110, 0.140, 0.170)):
        shape.box((x - 0.0040, floor, behind - 0.220), (x + 0.0040, floor + 0.0110, behind - 0.050), "PlasticBlack", 0.0006, 0.06)
        blocked.append((x - 0.006, x + 0.006, behind - 0.222, behind - 0.048))
        if i in (0, 2):
            begin = len(shape.p)
            shape.box((x - 0.0008, floor + 0.0080, behind - 0.215), (x + 0.0008, floor + 0.1560, behind - 0.055), "PcbBlack" if generation == 2 else "PcbGreen", 0.0001, 0.05)
            for k in range(begin, len(shape.p)):
                p = shape.p[k]
                shape.uv[k] = np.stack([p[:, 2] / 0.305, p[:, 1] / 0.305 + 0.4], 1)
            shape.box((x - 0.0150, floor + 0.0300, behind - 0.180), (x - 0.0008, floor + 0.1400, behind - 0.100), "AluminiumBlack", 0.0008)
            for k in range(15):
                shape.box((x - 0.0150, floor + 0.0320 + k * 0.0072, behind - 0.178), (x - 0.0180, floor + 0.0344 + k * 0.0072, behind - 0.102), "AluminiumBlack", 0)
    small_parts(shape, -0.205, 0.205, -0.560, -0.062, floor, 260, 21, blocked)
    # Closed converter that feeds the board
    top = 0.1650
    shape.box((-0.2060, floor + 0.0060, -0.6900), (-0.0450, top, -0.5000), "Aluminium" if brand == "stratorack" else "AluminiumBlack", 0.0014, 0.05)
    shape.quad((-0.1255, top + 0.0001, -0.5300), X, -Z, 0.1300, 0.0420, "SlotDark")
    shape.rect_mesh(frame((0, top + 0.0003, 0), X, -Z), -0.1905, -0.0605, 0.5090, 0.5510, "VentSteel" if brand == "stratorack" else "VentDark")
    shape.box((-0.1905, 0.0500, -0.5000), (-0.0605, 0.0580, -0.4984), paint, 0.0006)
    shape.decal("warning_volt", (-0.1600, 0.1100, -0.5000), X, Y, width=0.060)
    shape.decal("data_psu_" + brand, (-0.1255, top, -0.6000), X, -Z, width=0.100)
    power_leads(shape, [(-0.0850, 0.1300, -0.4990), (-0.0850, 0.1320, -0.4880), (-0.0900, 0.1100, -0.4640), (-0.1400, 0.0700, -0.4420), (-0.1700, 0.0400, -0.4320), (-0.1720, 0.0260, -0.4300)], 8, "SleeveBlack", 0.0028)
    shape.box((-0.0980, 0.1210, -0.5010), (-0.0720, 0.1390, -0.4930), "PlasticBlack", 0.0006)
    shape.box((-0.188, floor, -0.440), (-0.154, 0.0290, -0.420), "PlasticBlack", 0.0006)
    # Clear shroud over the coolers
    for x in (-0.2040, 0.2040):
        shape.box((x - 0.0010, 0.0500, -0.330), (x + 0.0010, 0.2150, -0.052), "PlasticBlack", 0.0003, 0.06)
    finish(part, shape, lights, label)


OUT = None


def run(folder, wanted):
    global OUT
    OUT = folder
    for kind, build in (("gpu", gpu), ("ram", ram), ("ssd", ssd), ("cpu", cpu)):
        for brand in BRANDS:
            for generation in (1, 2):
                if wanted(f"srv_{kind}_{brand}_{generation}"):
                    build(brand, generation)
