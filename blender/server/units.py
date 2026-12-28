"""Power unit (3 units high) and network unit (2 units high). Two brands, two generations each."""
from modules import bus_bar, power_leads
from serverlib import *

INNER = BODY - 0.0030


# ---------------------------------------------------------------- power unit

HALVES = (-0.0985, 0.0985)


def supply(brand, generation):
    """One of the two redundant supplies, can be pulled out by its handle. Origin: middle of the bottom at the front."""
    shape = geo()
    paint = PAINT[brand]
    w, h, length = 0.0945, 0.0880, 0.330
    front = 0.0020
    fan, socket = (-0.0560, h / 2), (0.0620, 0.0320)
    fan_hole = circle(0.0345, 40, fan)
    socket_hole = rect_outline(*socket, 0.0280, 0.0205)
    if brand == "stratorack":
        outline = rounded(-w, w, 0.0005, h, 0.0040, 3)
    else:
        c = 0.0080
        outline = [(-w + c, 0.0005), (w, 0.0005), (w, h - c), (w - c, h), (-w, h), (-w, 0.0005 + c)]
    shape.panel(outline, -0.0040, front, "AluminiumBlack" if brand == "stratorack" else "SteelDark", [fan_hole, socket_hole], 0.0008)
    # Guard of the fan: rings and a cross
    for r in (0.0120, 0.0195, 0.0270, 0.0340):
        shape.tube([(fan[0] + r * math.cos(a), fan[1] + r * math.sin(a), front - 0.0006) for a in np.linspace(0, math.tau, 29)], 0.0009, "Chrome" if brand == "stratorack" else "ScrewBlack", 5)
    for a in (0.785, 2.356):
        d = np.array([math.cos(a), math.sin(a), 0]) * 0.0355
        shape.tube([np.array([*fan, front - 0.0014]) - d, np.array([*fan, front - 0.0014]) + d], 0.0009, "Chrome" if brand == "stratorack" else "ScrewBlack", 5)
    fan_wall(shape, [fan], 0.0340, rounded(-w + 0.002, -0.0180, 0.0030, h - 0.0030, 0.003, 2), -0.0080, 0.0260, segments=28)
    mains_socket(shape, place(*socket, front))
    # Handle, release key, sticker
    if brand == "stratorack":
        points = [(-0.0060, 0.0640, 0), (-0.0060, 0.0640, 0.0180), (0.0000, 0.0640, 0.0240), (0.0740, 0.0640, 0.0240), (0.0800, 0.0640, 0.0180), (0.0800, 0.0640, 0)]
        shape.tube(points, 0.0036, "Aluminium", 10)
        for x in (-0.0060, 0.0800):
            shape.ring((x, 0.0640, front - 0.0002), Z, 0.0034, 0.0062, 0.0014, "Aluminium", 14, 0.0003)
        shape.box((0.0020, 0.0230, front - 0.0002), (0.0280, 0.0300, front + 0.0040), paint, 0.0012)
    else:
        m = frame((0, 0.0590, 0), X, -Z) @ place(0, 0, 0)       # local y = -z, extruded upwards
        shape.prism(m, [(-0.0120, 0), (-0.0120, -0.0160), (-0.0040, -0.0250), (0.0760, -0.0250), (0.0840, -0.0160), (0.0840, 0)], 0, 0.0125, "AluminiumGrey", [[(-0.0040, -0.0008), (-0.0040, -0.0130), (0.0000, -0.0170), (0.0720, -0.0170), (0.0760, -0.0130), (0.0760, -0.0008)]], bevel=0.0012, smooth=0)
        shape.box((0.0000, 0.0200, front - 0.0002), (0.0300, 0.0320, front + 0.0060), paint, 0.0016)
    for i in range(3):
        y = 0.0245 + i * 0.0018 if brand == "stratorack" else 0.0230 + i * 0.0026
        shape.quad((0.0150, y, front + (0.00405 if brand == "stratorack" else 0.00605)), X, Y, 0.0180, 0.0007, "SlotDark")
    # Body: frame of sheet metal, the electronics lie open below the clear lid
    metal = "Steel" if brand == "stratorack" else "SteelDark"
    shape.box((-w, 0.0006, -length), (w, 0.0018, -0.0040), metal, 0, 0.05)
    for x in (-w, w - 0.0010):
        shape.box((x, 0.0018, -length), (x + 0.0010, h - 0.0010, -0.0040), metal, 0, 0.05)
    shape.box((-w, 0.0018, -length - 0.001), (w, 0.0700, -length), metal, 0, 0.05)
    pcb = "PcbGreen" if generation == 1 else "PcbBlack"
    board(shape, -w + 0.004, w - 0.004, -length + 0.004, -0.0400, 0.0100, pcb, 3, 31)
    # Coils, capacitors, transformers and coolers
    for x, z, size in ((0.0620, -0.0700, 0.0300), (0.0220, -0.0700, 0.0300)):
        toroid(shape, x, 0.0290, z, size * 0.5, "Copper" if generation == 1 else "PlasticOldDark")
    for i in range(3):
        can(shape, -0.0700 + i * 0.0300, -0.1050, 0.0100, 0.0130, 0.0500, "PlasticBlack" if brand == "stratorack" else "ColossumPaint", 20)
    can(shape, 0.0300, -0.1150, 0.0100, 0.0130, 0.0500, "PlasticBlack" if brand == "stratorack" else "ColossumPaint", 20)
    for z in (-0.1450, -0.2550):
        shape.box((-w + 0.010, 0.0100, z - 0.0040), (w - 0.012, 0.0700, z + 0.0010), "AluminiumBlack" if generation == 2 else "Aluminium", 0.0005, 0.05)
        for i in range(17):
            x = -w + 0.013 + i * (2 * w - 0.030) / 16
            shape.box((x, 0.0240, z - 0.0150), (x + 0.0014, 0.0700, z - 0.0038), "AluminiumBlack" if generation == 2 else "Aluminium", 0)
        for i in range(6):
            x = -0.0650 + i * 0.0250
            shape.box((x - 0.0070, 0.0140, z + 0.0010), (x + 0.0070, 0.0330, z + 0.0055), "Chip", 0.0004)
            shape.screw((x, 0.0290, z + 0.0055), Z, 0.0022)
    for x in (-0.0520, 0.0120):
        transformer(shape, x, 0.0100, -0.2050, paint)
    for i in range(4):
        can(shape, 0.0560 + (i % 2) * 0.0200, -0.1900 - (i // 2) * 0.0210, 0.0100, 0.0085, 0.0360, "Aluminium", 14)
    for i in range(7):
        can(shape, -0.0720 + i * 0.0200, -0.2880, 0.0100, 0.0070, 0.0260, "Aluminium", 12)
    small_parts(shape, -w + 0.008, w - 0.008, -length + 0.008, -0.045, 0.0100, 60, 33, [(-w, w, -0.275, -0.055)])
    # Copper tongues at the back
    for x in (-0.0500, 0.0, 0.0500):
        shape.box((x - 0.0140, 0.0300, -length - 0.0180), (x + 0.0140, 0.0325, -length + 0.0100), "Copper", 0.0005)
    if generation == 2:
        # Copper pipe across the coolers and a painted cover over the input
        shape.box((-0.0100, 0.0560, -0.1000), (w - 0.0030, 0.0585, -0.0420), paint, 0.0010)
        shape.decal(brand, (0.0420, 0.0585, -0.0710), X, -Z, width=0.070)
        for x in (-0.030, 0.030):
            shape.tube([(x, 0.0735, -0.1450), (x, 0.0735, -0.2600)], 0.0034, "Copper", 8, True)
    return shape


def toroid(shape, x, y, z, radius, mat):
    """Ring coil that stands upright, wound with thick wire."""
    m = frame((x, y, z), X, Y)
    ring = [(radius * 0.72 + radius * 0.28 * math.cos(a), radius * 0.45 * math.sin(a)) for a in np.linspace(0, math.tau, 9)]
    shape.lathe(m, ring, "Ferrite", 24, 80)
    turns = 14
    for i in range(turns):
        a = i * math.tau / turns
        d = np.array([math.cos(a), math.sin(a), 0])
        centre = np.array([x, y, z]) + d * radius * 0.72
        points = [centre + d * radius * 0.34 * math.cos(b) + Z * radius * 0.52 * math.sin(b) for b in np.linspace(0, math.tau, 7)]
        shape.tube(points, radius * 0.075, mat, 5)


def transformer(shape, x, y, z, paint):
    shape.box((x - 0.0230, y, z - 0.0200), (x + 0.0230, y + 0.0460, z - 0.0100), "Ferrite", 0.0012)
    shape.box((x - 0.0230, y, z + 0.0100), (x + 0.0230, y + 0.0460, z + 0.0200), "Ferrite", 0.0012)
    shape.box((x - 0.0230, y, z - 0.0100), (x - 0.0150, y + 0.0460, z + 0.0100), "Ferrite", 0.0006)
    shape.box((x + 0.0150, y, z - 0.0100), (x + 0.0230, y + 0.0460, z + 0.0100), "Ferrite", 0.0006)
    shape.box((x - 0.0148, y + 0.0040, z - 0.0290), (x + 0.0148, y + 0.0420, z + 0.0290), "CapGold", 0.0040)
    shape.decal("chip2", (x, y + 0.0460, z + 0.0150), X, -Z, height=0.0080)


def psu(brand, generation):
    height = HEIGHTS["psu"]
    part = ServerPart(f"srv_psu_{brand}_{generation}")
    shape, lights = geo(), geo()
    paint = PAINT[brand]
    windows = [rounded(x - 0.0955, x + 0.0955, 0.0085, 0.0985, 0.002, 2) for x in HALVES]
    front_plate(shape, brand, generation, "psu", windows, height, (0.02225, 0.11115))
    # Strip above the supplies
    y = 0.1140
    if brand == "stratorack":
        shape.panel(rounded(-0.192, 0.192, y - 0.0110, y + 0.0110, 0.0030, 3), -0.0004, 0.0008, "PlasticGloss" if generation == 2 else "AluminiumBlack", bevel=0.0003)
        top = 0.0008
        shape.decal("stratorack", (-0.139, y, top), X, Y, height=0.0096)
    else:
        shape.panel([(-0.194, y - 0.0115), (0.194, y - 0.0115), (0.194, y + 0.0115), (-0.194, y + 0.0115)], -0.0004, 0.0024, "AluminiumBlack", bevel=0.0008, smooth=0)
        top = 0.0024
        shape.decal("colossum", (-0.133, y, top), X, Y, height=0.0100)
    shape.panel(rounded(-0.040, 0.100, y - 0.0085, y + 0.0085, 0.0015, 2), top - 0.0002, top + 0.0004, "PlasticBlack", bevel=0.0002)
    # Bar of lights shows the load
    for i in range(10):
        target, mat = (lights, "GlowBusy3" if i == 7 else "GlowGreen") if i < 8 else (shape, "PlasticGrey")
        target.box((0.112 + i * 0.0072, y - 0.0042, top - 0.0002), (0.117 + i * 0.0072, y + 0.0042, top + 0.0006), mat, 0.0002)
    plates = [((OUTLETS[0][0] - 0.0180, OUTLETS[-1][0] + 0.0180, OUTLETS[0][1] - 0.0140, OUTLETS[0][1] + 0.0140), [(ox, oy, 0.0232, 0.0172) for ox, oy in OUTLETS])]
    plates += [((mx - 0.0250, mx + 0.0250, my - 0.0190, my + 0.0190), [(mx, my, 0.0380, 0.0280)]) for mx, my in MAINS]
    cuts = [(a + 0.003, b - 0.003, c + 0.003, d - 0.003) for (a, b, c, d), _ in plates]
    vents = [(0.095, 0.150, 0.020, 0.066), (0.157, 0.205, 0.020, 0.066)]
    body(shape, brand, generation, "psu", height, (0.030, 0.560), cuts + vents)
    back_mesh(shape, vents, "VentSteel" if brand == "stratorack" else "VentDark")
    for rect, sockets in plates:
        socket_plate(shape, rect, sockets)
    for ox, oy in OUTLETS:
        mains_socket(shape, BACK @ place(-ox, oy, DEPTH + 0.0010), (0.0250, 0.0190), female=True)
    for mx, my in MAINS:
        mains_socket(shape, BACK @ place(-mx, my, DEPTH + 0.0010), (0.0400, 0.0300))
    shape.decal("data_psu_" + brand, (-0.165, 0.034, -DEPTH), -X, Y, width=0.082)
    shape.decal("warning_volt", (-0.020, 0.034, -DEPTH), -X, Y, width=0.052)

    part.copies("Supply", supply(brand, generation), [place(x, 0.0095, 0.0) for x in HALVES])
    part.copies("Fan", wheel(0.0335, 0.0125, 7, "hub_" + brand, height=0.015), wheel_places([(x - 0.0560, 0.0535) for x in HALVES], -0.0200))
    for x in HALVES:
        led_ring(shape, x + 0.0360, 0.0360, 0.0020)
        led(lights, x + 0.0360, 0.0360, "GlowGreen", 0.0018)
        led_ring(shape, x + 0.0360, 0.0280, 0.0020)
        led(lights, x + 0.0360, 0.0280, "GlowBusy3" if x > 0 else "GlowGreen", 0.0018)
        if generation == 2:
            lights.box((x - 0.0145, 0.0170, 0.0018), (x - 0.0125, 0.0900, 0.0028), GLOW[brand], 0.0003)

    # Distribution behind the supplies: copper bars, breakers and wires to the outlets
    pcb = "PcbGreen" if generation == 1 else "PcbBlack"
    board(shape, -INNER + 0.006, INNER - 0.006, -0.690, -0.3650, 0.0110, pcb, 4, 40)
    for y0, z in ((0.0400, -0.3560), (0.0640, -0.3800)):
        bus_bar(shape, -0.198, 0.198, y0, z, 0.020)
        for x in (-0.190, 0.190):
            shape.box((x - 0.0060, 0.0110, z - 0.0040), (x + 0.0060, y0, z + 0.0040), "PlasticWhite", 0.0006)
    for i in range(6):
        x = -0.150 + i * 0.060
        shape.box((x - 0.0170, 0.0110, -0.4900), (x + 0.0170, 0.0650, -0.4200), "PlasticBlack" if brand == "colossum" else "PlasticGrey", 0.0014)
        shape.box((x - 0.0130, 0.0650, -0.4720), (x + 0.0130, 0.0700, -0.4380), "PlasticBlack", 0.0010)
        shape.box((x - 0.0055, 0.0690, -0.4600), (x + 0.0055, 0.0790, -0.4480), paint, 0.0012)
        shape.tube([(x, 0.0600, -0.4180), (x, 0.0640, -0.4050), (x, 0.0690, -0.3900)], 0.0045, "WireBlack", 8, False, 3)
        ox, oy = OUTLETS[i]
        for k, wire in enumerate(("WireRed" if generation == 1 else "WireBlack", "WireBlue" if generation == 1 else "WireGrey", "WireYellow")):
            shift = (k - 1) * 0.0062
            shape.tube([(x + shift, 0.0400, -0.4880), (x + shift, 0.0430, -0.5050), (x * 0.6 + ox * 0.4 + shift, 0.0560, -0.5600), (ox + shift, oy - 0.006, -0.6400), (ox + shift * 0.9, oy, -0.6840)], 0.0024, wire, 6, False, 5)
    for mx, my in MAINS:
        shape.box((mx - 0.0210, my - 0.0150, -0.6860), (mx + 0.0210, my + 0.0150, -0.6640), "PlasticBlack", 0.0012)
    for i in range(6):
        can(shape, 0.120 + (i % 3) * 0.027, -0.560 - (i // 3) * 0.032, 0.0110, 0.0110, 0.0420, "Aluminium", 16)
    small_parts(shape, -0.200, 0.110, -0.660, -0.500, 0.0110, 90, 42)
    finish(part, shape, lights, (0.030, y, top + 0.0005))


def finish(part, shape, lights, label):
    part.nodes.insert(0, ("Body", shape, np.eye(4), None))
    part.node("Lights", lights)
    part.empty("Label", label)
    part.export(OUT)


# ---------------------------------------------------------------- network unit

PORTS_X = [-0.1840 + i * 0.0215 for i in range(12)]
ROWS_Y = (0.0520, 0.0290)
CORDS = [(0, 13), (2, 16), (3, 12), (5, 20), (7, 18), (9, 23), (10, 21)]          # ports joined by short cables, 12 and up is the lower row


def port_place(index):
    return PORTS_X[index % 12], ROWS_Y[index // 12]


def network(brand, generation):
    height = HEIGHTS["network"]
    part = ServerPart(f"srv_network_{brand}_{generation}")
    shape, lights = geo(), geo()
    paint = PAINT[brand]
    windows = [[(PORTS_X[0] - 0.0112, 0.0175), (PORTS_X[-1] + 0.0112, 0.0175), (PORTS_X[-1] + 0.0112, 0.0645), (PORTS_X[0] - 0.0112, 0.0645)],
               [(0.0785, 0.0175), (0.1885, 0.0175), (0.1885, 0.0645), (0.0785, 0.0645)]]
    front_plate(shape, brand, generation, "network", windows, height, (0.02225, 0.0667))
    fast = generation == 2
    # Plates with the sockets
    for number, (window, xs) in enumerate(zip(windows, (PORTS_X, [x for x, _ in NETWORK_PORTS]))):
        cuts = []
        for x in xs:
            for y in ROWS_Y:
                wide = fast and not (number == 1 and y == ROWS_Y[0])
                cuts.append(rect_outline(x, y, *((0.0172, 0.0082) if wide else (0.0130, 0.0108))))
        shape.panel(window, -0.0030, -0.0012, "AluminiumBlack" if number == 0 else "PlasticGloss", cuts, 0.0002)
        x0, x1, y0, y1 = window[0][0], window[1][0], window[0][1], window[2][1]
        edge = 0.0022
        out = 0.0012 if brand == "stratorack" else 0.0030
        shape.panel([(x0 - edge, y0 - edge), (x1 + edge, y0 - edge), (x1 + edge, y1 + edge), (x0 - edge, y1 + edge)], -0.0032, out, paint, [[(x0 + 0.0004, y0 + 0.0004), (x1 - 0.0004, y0 + 0.0004), (x1 - 0.0004, y1 - 0.0004), (x0 + 0.0004, y1 - 0.0004)]], 0.0007, 0)
        for index, x in enumerate(xs):
            for row, y in enumerate(ROWS_Y):
                wide = fast and not (number == 1 and row == 0)
                if wide:
                    cage(shape, x, y, -0.0012)
                else:
                    jack(shape, x, y, -0.0012, turned=row == 1)
                used = number == 1 and row == 0 or any(index + 12 * row in cord for cord in CORDS) and number == 0
                above = y + 0.0076 if row == 0 else y - 0.0076
                for k, dx in enumerate((-0.0042, 0.0042)):
                    if used:
                        lights.box((x + dx - 0.0016, above - 0.0008, -0.0013), (x + dx + 0.0016, above + 0.0008, -0.0006), ("GlowGreen", "GlowBusy1", "GlowBusy2", "GlowBusy3")[0 if k == 0 else 1 + (index * 3 + row) % 3], 0)
                    else:
                        shape.box((x + dx - 0.0016, above - 0.0008, -0.0013), (x + dx + 0.0016, above + 0.0008, -0.0007), "PlasticGrey", 0)
    # Upper strip
    y = 0.0765
    if brand == "stratorack":
        shape.panel(rounded(-0.192, 0.192, y - 0.0080, y + 0.0080, 0.0025, 3), -0.0004, 0.0008, "PlasticGloss" if fast else "AluminiumBlack", bevel=0.0003)
        top = 0.0008
        shape.decal("stratorack", (-0.145, y, top), X, Y, height=0.0084)
    else:
        shape.panel([(-0.194, y - 0.0080), (0.194, y - 0.0080), (0.194, y + 0.0080), (-0.194, y + 0.0080)], -0.0004, 0.0024, "AluminiumBlack", bevel=0.0008, smooth=0)
        top = 0.0024
        shape.decal("colossum", (-0.139, y, top), X, Y, height=0.0086)
    shape.decal("uplink", (0.1420, y - 0.0005, top), X, Y, height=0.0046)
    led_ring(shape, 0.180, y, top)
    led(lights, 0.180, y, "GlowGreen", top - 0.0003)
    shape.decal("ports", ((PORTS_X[0] + PORTS_X[-1]) / 2, 0.01150, 0), X, Y, width=0.0215 * 12)
    for i, (x, _) in enumerate(NETWORK_PORTS):
        shape.decal(f"number{i + 1}", (x, 0.0113, 0), X, Y, height=0.0056)

    # Short cables between the own ports
    colours = ("StratoPaint", "WireYellow", "WireGrey", "WireBlue") if brand == "stratorack" else ("ColossumPaint", "WireGrey", "WireYellow", "WireBlack")
    for number, (a, b) in enumerate(CORDS):
        (ax, ay), (bx, by) = port_place(a), port_place(b)
        colour = colours[number % 4]
        reach = 0.0290 + number * 0.0022
        for index, (x, y1) in ((a, (ax, ay)), (b, (bx, by))):
            rj_plug(shape, x, y1, -0.0012, colour, index >= 12)
        low = 0.0100 + (number % 3) * 0.0030
        path = [(ax, ay, 0.0170), (ax, ay, reach - 0.003), (ax + (bx - ax) * 0.10, ay - 0.0060, reach), (ax + (bx - ax) * 0.42, low + 0.0060, reach + 0.0010), (ax + (bx - ax) * 0.72, low, reach), (bx, by - 0.0075, reach - 0.001), (bx, by, reach - 0.0050), (bx, by, 0.0170)]
        shape.tube(path, 0.0021, colour, 7, False, 6)

    vents = [(-0.0680, 0.2030, 0.0200, 0.0640)]
    inlet = (NETWORK_INLET[0] - 0.0140, NETWORK_INLET[0] + 0.0140, NETWORK_INLET[1] - 0.0102, NETWORK_INLET[1] + 0.0102)
    body(shape, brand, generation, "network", height, (0.030, 0.560), vents + [inlet], side_windows=False)
    back_mesh(shape, vents, "VentSteel" if brand == "stratorack" else "VentDark")
    mains_socket(shape, BACK @ place(-NETWORK_INLET[0], NETWORK_INLET[1], DEPTH))
    shape.decal("data_network_" + brand, (-0.1000, 0.0400, -DEPTH), -X, Y, width=0.056)

    # Inside: switch chip with a wide cooler, row of converters, small power supply, fans at the back
    pcb = "PcbGreen" if generation == 1 else "PcbBlack"
    floor = 0.0100
    board(shape, -INNER + 0.004, INNER - 0.004, -0.6200, -0.0100, floor, pcb, 6, 50)
    blocked = []
    for i in range(6):
        x = -0.1700 + i * 0.0520
        heat_sink(shape, x - 0.0200, x + 0.0200, -0.1050, -0.0550, floor, 0.0260, "AluminiumBlack", 0.0050)
        blocked.append((x - 0.022, x + 0.022, -0.107, -0.053))
    metal = "Aluminium" if brand == "stratorack" else "AluminiumBlack"
    big = [(-0.0300, -0.2400, 0.0800)] if generation == 1 else [(-0.1000, -0.2300, 0.0620), (0.0500, -0.2300, 0.0620)]
    for x, z, half in big:
        shape.box((x - half, floor, z - half), (x + half, floor + 0.0060, z + half), "Copper" if generation == 2 else metal, 0.0008)
        fins_x(shape, x - half + 0.001, x + half - 0.001, 0.0042, floor + 0.0055, floor + 0.0560, z - half + 0.001, z + half - 0.001, metal, 0.0009)
        shape.box((x - half * 0.72, floor + 0.0555, z - 0.0200), (x + half * 0.72, floor + 0.0585, z + 0.0200), paint, 0.0010)
        shape.decal(brand, (x, floor + 0.0585, z), X, -Z, width=half * 1.25)
        for sx in (-1, 1):
            for sz in (-1, 1):
                shape.cylinder((x + sx * (half + 0.006), floor, z + sz * half * 0.8), Y, 0.0030, 0.0100, "Screw", 10)
        blocked.append((x - half - 0.010, x + half + 0.010, z - half - 0.002, z + half + 0.002))
    for i in range(8):
        x = -0.1850 + i * 0.0290
        chip(shape, x, -0.1380, 0.0150, 0.0150, floor, f"chip{(i + 1) % 4}")
        blocked.append((x - 0.009, x + 0.009, -0.147, -0.129))
    for i in range(10):
        coil(shape, -0.1800 + i * 0.0200, -0.3560, floor, 0.0125, 0.0100)
        can(shape, -0.1800 + i * 0.0200, -0.3760, floor, 0.0056, 0.0150)
    blocked.append((-0.190, 0.010, -0.385, -0.345))
    # Closed power supply on the left, cables to the board
    shape.box((-0.2050, floor, -0.6900), (-0.0900, 0.0680, -0.4200), "Steel" if brand == "stratorack" else "SteelDark", 0.0010, 0.05)
    shape.rect_mesh(frame((0, 0.0682, 0), X, -Z), -0.1950, -0.1000, 0.4350, 0.4950, "VentDark")
    shape.quad((-0.1475, 0.0681, -0.4650), X, -Z, 0.0950, 0.0600, "SlotDark")
    shape.decal("data_psu_" + brand, (-0.1475, 0.0680, -0.5600), X, -Z, width=0.090)
    blocked.append((-0.207, -0.088, -0.70, -0.41))
    power_leads(shape, [(-0.1000, 0.0350, -0.4210), (-0.0980, 0.0400, -0.4050), (-0.0700, 0.0420, -0.4000), (-0.0300, 0.0360, -0.4080), (-0.0060, 0.0240, -0.4180)], 8, "SleeveBlack", 0.0018)
    shape.box((-0.0120, floor, -0.4300), (0.0060, 0.0280, -0.4080), "PlasticBlack", 0.0006)
    blocked.append((-0.014, 0.008, -0.432, -0.406))
    # Memory and a storage card
    for i in range(2):
        shape.box((0.1500 + i * 0.0140, floor, -0.3300), (0.1560 + i * 0.0140, floor + 0.0080, -0.1950), "PlasticBlack", 0.0005)
        shape.box((0.1522 + i * 0.0140, floor + 0.0050, -0.3260), (0.1536 + i * 0.0140, floor + 0.0380, -0.1990), pcb, 0)
        for k in range(6):
            shape.box((0.1536 + i * 0.0140, floor + 0.0120, -0.3180 + k * 0.0200), (0.1550 + i * 0.0140, floor + 0.0300, -0.3060 + k * 0.0200), "Chip", 0)
    blocked.append((0.146, 0.176, -0.335, -0.190))
    # Glass fibres in loops from the uplinks to the switch
    for i, (x, _) in enumerate(NETWORK_PORTS):
        target = big[-1][0] + big[-1][2] + 0.0120
        shape.tube([(x, 0.0420, -0.0300), (x, 0.0440, -0.0600), (x * 0.55 + target * 0.45 + i * 0.002, 0.0480, -0.1150), (target + 0.010 + i * 0.005, 0.0380, -0.1700), (target + i * 0.001, 0.0220, -0.2500 + i * 0.012)], 0.0014, "WireYellow" if i % 2 else "WireOrange", 6, False, 6)
    # Second row of coolers, a processor for the settings and a card with its own chip
    for i in range(4):
        x = 0.0350 + i * 0.0440
        heat_sink(shape, x - 0.0170, x + 0.0170, -0.4600, -0.4000, floor, 0.0420, metal, 0.0050)
        blocked.append((x - 0.019, x + 0.019, -0.462, -0.398))
    shape.box((-0.0500, floor + 0.0080, -0.5850), (0.0700, floor + 0.0100, -0.4900), "PcbBlack" if generation == 1 else "PcbGreen", 0.0002)
    for x in (-0.0450, 0.0650):
        for z in (-0.5800, -0.4950):
            shape.cylinder((x, floor, z), Y, 0.0028, 0.0108, "Nickel", 6)
    heat_sink(shape, -0.0250, 0.0200, -0.5600, -0.5150, floor + 0.0100, 0.0260, "AluminiumBlack", 0.0044)
    for i in range(3):
        chip(shape, 0.0400, -0.5150 - i * 0.0200, 0.0220, 0.0130, floor + 0.0100, f"chip{i + 1}")
    blocked.append((-0.052, 0.072, -0.587, -0.488))
    for i in range(3):
        can(shape, 0.0900 + i * 0.0220, -0.5150, floor, 0.0085, 0.0300, "Aluminium", 14)
        blocked.append((0.080, 0.150, -0.526, -0.504))
    small_parts(shape, -0.205, 0.205, -0.560, -0.040, floor, 260, 51, blocked)
    spots = [(-0.0480 + i * 0.0460, 0.0410) for i in range(6)]
    z = fan_wall(shape, spots, 0.0220, rounded(-0.0800, 0.2080, 0.0120, 0.0700, 0.002, 2), -0.6300, 0.0300, segments=22)
    part.copies("Fan", wheel(0.0220, 0.0085, 7, "hub_fan", height=0.0150), wheel_places(spots, z))
    finish(part, shape, lights, (0.0400, y, top + 0.0002))


OUT = None


def run(folder, wanted):
    global OUT
    OUT = folder
    for kind, build in (("psu", psu), ("network", network)):
        for brand in BRANDS:
            for generation in (1, 2):
                if wanted(f"srv_{kind}_{brand}_{generation}"):
                    build(brand, generation)
