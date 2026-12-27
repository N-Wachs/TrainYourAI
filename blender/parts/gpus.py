"""Graphics cards: Voltara (blue, lightning), Pyrrhon (orange, embers), Boreon (silver and teal, calm), Obsidra (black cut stone).

Generation 1: small bare board with one fan, 2: two fans, 3: three fans, 4: flagship. Shared pieces and measurements: gpu_kit.py.
Every function returns (place of the name, size of the name, [fan wheels with their matrix]).
"""
from gpu_kit import *

LENGTH = L.GPU_LENGTH
LOW, TOP = -0.0331, 0.0034                    # y of the long side: next to the fan side, next to the back plate


def turning(geo, z, h, face=FACE):
    return geo, frame((-h, -(face - 0.0055), z), X, -Y)


def full_side(z0, z1, cut=0.004, low=LOW, top=TOP):
    """Long side over the whole height with the gap for the power plug."""
    return [(z0, low), (z1 - cut, low), (z1, low + cut), (z1, top - cut), (z1 - cut, top), (0.1625, top), (0.1625, -0.0130), (0.1375, -0.0130), (0.1375, top), (z0, top)]


def grow(outline, amount):
    """Moves all points away from the middle, for frames around another shape."""
    middle = np.mean(np.array(outline), axis=0)
    size = np.ptp(np.array(outline), axis=0)
    return [tuple(middle + (np.array(p) - middle) * (1 + 2 * amount / size)) for p in outline]


# ---------------------------------------------------------------- generation 1: bare boards

def old_board(geo, pcb, last=0.1700):
    """Parts of a simple card on both sides of its board. The cooler covers the area around z 82, h 62 mm."""
    ports(geo)
    circuit(geo, last, pcb)
    chip_block(geo)
    socket(geo, "PlasticWhite")
    y = -0.0008
    for h in (0.0225, 0.0385, 0.0850):        # memory next to the cooler
        part_box(geo, 0.0110, 0.0215, h, h + 0.0125, y - 0.0012, y, "Chip", 0.0002)
    for i in range(4):                         # voltage converters at the end
        part_box(geo, 0.1445, 0.1530, 0.0220 + i * 0.0150, 0.0305 + i * 0.0150, y - 0.0068, y, "Ferrite", 0.0007)
        geo.cylinder((-(0.0262 + i * 0.0150), y, 0.1612), -Y, 0.0036, 0.0105, "AluminiumBlack" if i % 2 else "Aluminium", 14)
    for i in range(5):
        geo.cylinder((-0.0160, y, 0.0300 + i * 0.0090), -Y, 0.0026, 0.0070, "Aluminium", 12)
    # Upper side: spring cross behind the chip, small parts
    chip_spring(geo, "Steel", 0.0013)
    rnd = random.Random(8)
    for _ in range(34):
        z, h = rnd.uniform(0.012, last - 0.012), rnd.uniform(0.020, 0.103)
        if abs(z - 0.092) < 0.031 and abs(h - 0.075) < 0.031:
            continue
        w, d = rnd.choice(((0.0020, 0.0012), (0.0032, 0.0016), (0.0012, 0.0020)))
        part_box(geo, z, z + w, h, h + d, 0.0008, 0.0018, rnd.choice(("Ceramic", "Chip")), 0)


def voltara_1(geo):
    """Blue board, plain black plastic cover."""
    old_board(geo, "PcbBlue")
    fins(geo, 0.0330, 0.1300, 0.0205, 0.1025, y0=-0.0235, y1=-0.0058, pitch=0.0030, board_end=1)
    z, h, r = 0.0815, 0.0615, 0.0395
    cover = [(0.0340, 0.0180), (0.1270, 0.0180), (0.1340, 0.0250), (0.1340, 0.0980), (0.1270, 0.1050), (0.0340, 0.1050), (0.0290, 0.1000), (0.0290, 0.0230)]
    down(geo, cover, 0.0331, FACE, "PlasticBlack", [circle(r + 0.0012, 48, (z, h))], 0.0009)
    down(geo, cover, 0.0240, 0.0335, "PlasticBlack", [grow(cover, -0.0020)], 0.0004)
    funnel(geo, z, h, r, "PlasticBlack")
    for sz, sh in ((0.0360, 0.0250), (0.1270, 0.0250), (0.1270, 0.0980), (0.0360, 0.0980)):
        geo.screw((-sh, -FACE, sz), -Y, 0.0024, "Screw", 0.0005)
    down(geo, [(0.1010, 0.0200), (0.1240, 0.0200), (0.1320, 0.0280), (0.1320, 0.0360)], FACE - 0.0002, FACE + 0.0002, "AccentBlue", bevel=0.0001)
    side(geo, [(0.0350, LOW - 0.0010), (0.1280, LOW - 0.0010), (0.1280, -0.0130), (0.1220, -0.0075), (0.0350, -0.0075)], 0.1030, 0.1062, "PlasticBlack", bevel=0.0007)
    side(geo, [(0.0350, -0.0325), (0.1280, -0.0325), (0.1280, -0.0300), (0.0350, -0.0300)], 0.1060, 0.1065, "AccentBlue", bevel=0.0001)
    geo.decal("voltara", (-0.1062, -0.0192, 0.0575), Z, Y, height=0.0066)
    return (-0.1063, -0.0194, 0.1030), 0.74, [turning(wheel(r, 7, 0.45, False, "hub_plain"), z, h)]


def pyrrhon_1(geo):
    """Red board, open round cooler like a flower, steel rail against bending."""
    old_board(geo, "PcbRed")
    z, h = 0.0820, 0.0615
    geo.cylinder((-h, -0.0058, z), -Y, 0.0145, 0.0170, "Copper", 28)
    for i in range(46):
        a = i * math.tau / 46
        d = np.array([-math.sin(a), 0, math.cos(a)])
        geo.push(frame((-h, 0, z), d, Y))
        geo.box((0.0120, -0.0225, -0.0003), (0.0440, -0.0060, 0.0003), "Aluminium", 0)
        geo.box((0.0365, -0.0345, -0.0003), (0.0440, -0.0224, 0.0003), "Aluminium", 0)
        geo.pop()
    r = 0.0340
    m = DOWN @ frame((z, h, 0))
    geo.lathe(m, [(0.0362, 0.0240), (0.0362, 0.0350), (0.0372, 0.0356), (0.0388, 0.0356), (0.0392, 0.0350), (0.0392, 0.0330)], "AccentOrange", 48, 40)
    geo.cylinder((-h, -0.0226, z), -Y, 0.0120, 0.0020, "PlasticBlack", 24)
    for k in range(4):                         # arms that hold the motor
        a = k * math.tau / 4 + 0.6
        d = np.array([-math.sin(a), 0, math.cos(a)])
        geo.push(frame((-h, -0.0236, z), d, np.cross(Y, d)))
        geo.box((0.0100, -0.0018, -0.0008), (0.0375, 0.0018, 0.0006), "PlasticBlack", 0.0003)
        geo.pop()
    for sign in (-1, 1):                       # spring feet of the cooler
        part_box(geo, z - 0.0040 + sign * 0.0360, z + 0.0040 + sign * 0.0360, 0.0215, 0.1015, -0.0060, -0.0040, "Steel", 0.0004)
    side(geo, [(0.0060, -0.0165), (0.1330, -0.0165), (0.1360, -0.0135), (0.1360, 0.0016), (0.0060, 0.0016)], 0.1080, 0.1096, "PaintBlack", bevel=0.0004)
    side(geo, [(0.0060, -0.0165), (0.0085, -0.0165), (0.0125, 0.0016), (0.0060, 0.0016)], 0.1094, 0.1100, "AccentOrange", bevel=0.0001)
    geo.decal("pyrrhon", (-0.1096, -0.0074, 0.0390), Z, Y, height=0.0070)
    return (-0.1097, -0.0076, 0.0985), 0.76, [turning(wheel(r, 9, 0.7, False, "hub_pyrrhon", "PlasticBlack"), z, h, 0.0350)]


def boreon_1(geo):
    """Green board under a block of cast aluminium, a tiny fan sits in the middle."""
    old_board(geo, "PcbGreen")
    z, h, r = 0.0790, 0.0610, 0.0300
    z0, z1 = 0.0240, 0.1340
    part_box(geo, z0, z1, 0.0195, 0.1025, -0.0100, -0.0058, "AluminiumSilver", 0.0005, 0.012)
    count = 17
    for i in range(count):
        q = 0.0200 + i * (0.0825 - 0.0020) / (count - 1)
        distance = abs(q + 0.0010 - h)
        rows = [(z0, z1)]
        if distance < r + 0.0030:
            half = math.sqrt((r + 0.0030) ** 2 - distance ** 2)
            rows = [(z0, z - half), (z + half, z1)]
        for a, b in rows:
            part_box(geo, a, b, q, q + 0.0020, -0.0340, -0.0098, "AluminiumSilver", 0.0005, 0.025)
    m = DOWN @ frame((z, h, 0))
    geo.lathe(m, [(r + 0.0010, 0.0110), (r + 0.0010, 0.0346), (r + 0.0016, 0.0352), (r + 0.0044, 0.0352), (r + 0.0050, 0.0346), (r + 0.0050, 0.0110)], "PlasticGrey", 48, 40)
    geo.cylinder((-h, -0.0246, z), -Y, 0.0110, 0.0012, "PlasticGrey", 24)
    for k in range(3):
        a = k * math.tau / 3 + 0.5
        d = np.array([math.cos(a), 0, math.sin(a)])
        geo.push(frame((-h, -0.0252, z), d, np.cross(Y, d)))
        geo.box((0.0090, -0.0020, -0.0008), (r + 0.002, 0.0020, 0.0006), "PlasticGrey", 0.0003)
        geo.pop()
    side(geo, rounded(z0 - 0.0010, z1 + 0.0010, -0.0344, -0.0066, 0.0030, 4), 0.1015, 0.1046, "AluminiumSilver", bevel=0.0008, smooth=32)
    side(geo, rounded(z0 + 0.0040, z1 - 0.0040, -0.0312, -0.0300, 0.0005, 2), 0.1044, 0.1050, "AccentTeal", bevel=0.0001, smooth=32)
    geo.decal("boreon_dark", (-0.1046, -0.0186, 0.0470), Z, Y, height=0.0080)
    return (-0.1047, -0.0190, 0.0985), 0.78, [turning(wheel(r, 7, 0.4, False, "hub_light", "PlasticFanGrey"), z, h, 0.0350)]


def obsidra_1(geo):
    """Closed black case with a radial fan at the end, the front is cut like a stone."""
    old_board(geo, "PcbBlack")
    fins(geo, 0.0120, 0.1660, 0.0200, 0.1000, "AluminiumBlack", -0.0130, -0.0040, 0.0035, 1)
    z, h, r = 0.1220, 0.0610, 0.0345
    outline = [(0.0050, 0.0170), (0.0100, 0.0130), (0.1500, 0.0130), (0.1700, 0.0310), (0.1700, 0.0900), (0.1540, 0.1060), (0.0100, 0.1060), (0.0050, 0.1020)]
    hole = circle(r + 0.0020, 40, (z, h))
    down(geo, outline, 0.0125, 0.0332, "ShellObsidianMatt", [hole], 0.0006)
    down(geo, polygon(z, h, r + 0.0030, 32), 0.0130, 0.0145, "PlasticBlack", bevel=0)
    facets(geo, DOWN, grow(outline, -0.0008), 0.0331, (0.0334, 0.0356), ("ShellObsidianMatt", "ShellObsidianLight", "ShellObsidian"), 4, 22, [hole], 0.0338, 0.013, 0.05)
    geo.lathe(DOWN @ frame((z, h, 0)), [(r + 0.0014, 0.0300), (r + 0.0014, 0.0348), (r + 0.0020, 0.0354), (r + 0.0036, 0.0354), (r + 0.0042, 0.0334)], "AccentViolet", 40, 40)
    side(geo, [(0.0110, -0.0322), (0.1500, -0.0322), (0.1500, -0.0140), (0.0110, -0.0140)], 0.1050, 0.1072, "ShellObsidianMatt", bevel=0.0009)
    side(geo, [(0.0125, -0.0308), (0.0150, -0.0308), (0.0195, -0.0154), (0.0170, -0.0154)], 0.1070, 0.1076, "AccentViolet", bevel=0.0001)
    geo.decal("obsidra", (-0.1072, -0.0230, 0.0470), Z, Y, height=0.0062)
    return (-0.1073, -0.0232, 0.1130), 0.78, [(blower(r, 0.0235, 0.0170, 34, "hub_obsidra"), frame((-h, -0.0240, z), X, -Y))]


# ---------------------------------------------------------------- generation 2: two fans

EDGE_2 = 0.1220


def modern_inside(geo, length, edge, blocks, board, pipe_count, fin="Aluminium", pipe="Nickel", y0=-0.0245, outline=None):
    """outline: of the cover, if it is much smaller than the fins at the corners."""
    ports(geo)
    circuit(geo, board)
    edge_parts(geo, board)
    for a, b in blocks:
        fins(geo, a, b, 0.0175, edge - 0.0055, fin, y0, outline=outline)
    chip_block(geo)
    pipes(geo, pipe_count, 0.0300, 0.0955, length - 0.0140, pipe, outline=outline)
    socket(geo)


def voltara_2(geo):
    """Black cover with chamfers, blue stripes and a half high side that shows the fins."""
    length, edge = LENGTH[2], EDGE_2
    modern_inside(geo, length, edge, [(0.010, 0.1130), (0.1190, length - 0.0140)], 0.226, 5)
    r, middle, shell = 0.0490, (0.0150 + edge) / 2, "PlasticBlack"
    centres = (0.0085 + r + 0.0020, length - r - 0.0075)
    a, lo, b, c = 0.0045, 0.0150, length, 0.010
    outline = [(a, lo + 0.004), (a + 0.004, lo), (b - 0.022, lo), (b, lo + 0.022), (b, edge - c), (b - c, edge), (a + 0.024, edge), (a + 0.018, edge - 0.0035), (a, edge - 0.0035)]
    down(geo, outline, 0.0331, FACE, shell, [circle(r + 0.0012, 56, (z, middle)) for z in centres], 0.0009, 32)
    for z in centres:
        funnel(geo, z, middle, r, shell, "AluminiumGrey")
    stop, mid = length - 0.012, -0.0132
    side(geo, [(0.0290, LOW), (stop, LOW), (stop, TOP - 0.004), (stop - 0.004, TOP), (stop - 0.026, TOP), (stop - 0.038, mid), (0.056, mid), (0.044, TOP), (0.0290, TOP)], edge - 0.0022, edge, shell, bevel=0.0008, smooth=32)
    h_box(geo, 0.008, length - 0.026, LOW, -0.0200, 0.0152, 0.0168, shell, 0.0004)
    end(geo, [(0.040, LOW), (edge - 0.030, LOW), (edge - 0.030, -0.0200), (edge - 0.038, -0.0140), (0.048, -0.0140), (0.040, -0.0200)], length - 0.0001, 0.0021, shell, smooth=32)
    z = sum(centres) / 2
    for sign in (-1, 1):                       # wedges between the fans
        y1, y2 = middle + sign * 0.030, middle + sign * (min(edge - middle, middle - 0.015) - 0.004)
        w = 0.0045
        down(geo, [(z - w, y1 + sign * 0.006), (z, y1), (z + w, y1 + sign * 0.006), (z + w * 1.6, y2), (z - w * 1.6, y2)], 0.0350, 0.0360, "AluminiumGrey", bevel=0.0004, smooth=32)
        down(geo, [(z - 0.0009, y1 + sign * 0.009), (z + 0.0009, y1 + sign * 0.009), (z + 0.0009, y2 - sign * 0.003), (z - 0.0009, y2 - sign * 0.003)], 0.0358, 0.0362, "AccentBlue", bevel=0.0001)
    side(geo, [(0.060, -0.0318), (length - 0.055, -0.0318), (length - 0.058, -0.0302), (0.063, -0.0302)], edge - 0.0003, edge + 0.0005, "GlowBlue", bevel=0.0002)
    side(geo, [(0.0315, -0.0305), (0.043, -0.0305), (0.043, -0.0060), (0.0365, 0.0012), (0.0315, 0.0012)], edge - 0.0002, edge + 0.0007, "AluminiumGrey", bevel=0.0004, smooth=32)
    geo.decal("voltara", (-edge, -0.0222, 0.0840), Z, Y, height=0.0086)
    # Back plate
    z0, z1, top = 0.0040, length - 0.0040, edge - 0.0030
    slits = [[(q, 0.0380), (q + 0.0026, 0.0380), (q + 0.0026, 0.0850), (q, 0.0850)] for q in (0.1790 + i * 0.0050 for i in range(10))]
    up(geo, [(z0, 0.0150), (z1 - 0.016, 0.0150), (z1, 0.0310), (z1, top - 0.008), (z1 - 0.008, top), (z0, top)], 0.0021, 0.0035, "AluminiumBlack", slits, smooth=32)
    chip_spring(geo)
    back_screws(geo, ((0.0110, 0.0210), (0.0110, edge - 0.0095), (length * 0.60, 0.0210), (length * 0.52, edge - 0.0095)))
    geo.decal("voltara", (-(edge - 0.021), 0.0035, 0.160), Z, X, height=0.0100)
    up(geo, [(0.012, top - 0.0035), (length * 0.45, top - 0.0035), (length * 0.45 - 0.003, top - 0.0062), (0.012, top - 0.0062)], 0.0034, 0.0038, "AccentBlue", bevel=0.0001)
    return (-edge - 0.0004, -0.0242, 0.1580), 1.0, [turning(wheel(r, 11, 0.55, True, "hub_voltara", direction=-1 if i else 1), z, middle) for i, z in enumerate(centres)]


def pyrrhon_2(geo):
    """Angular black cover with orange claws."""
    length, edge = LENGTH[2], EDGE_2
    modern_inside(geo, length, edge, [(0.010, 0.1130), (0.1190, length - 0.0140)], 0.226, 5)
    r, middle, shell = 0.0490, (0.0150 + edge) / 2, "PlasticBlack"
    centres = (0.0085 + r + 0.0020, length - r - 0.0125)
    a, lo, b = 0.0045, 0.0150, length
    outline = [(a, lo), (b - 0.030, lo), (b - 0.012, lo + 0.018), (b - 0.012, middle - 0.016), (b, middle - 0.004), (b, edge - 0.026), (b - 0.026, edge), (length * 0.62, edge), (length * 0.62 - 0.006, edge - 0.005), (length * 0.30, edge - 0.005), (length * 0.30 - 0.006, edge), (a, edge)]
    down(geo, outline, 0.0331, FACE, shell, [circle(r + 0.0012, 56, (z, middle)) for z in centres], 0.0009, 32)
    for z in centres:
        funnel(geo, z, middle, r, shell, shell)
    mid = -0.0132
    stop, split_z = length - 0.027, length * 0.62
    side(geo, [(split_z + 0.002, LOW), (stop, LOW), (stop - 0.010, TOP - 0.006), (stop - 0.022, TOP - 0.006), (stop - 0.034, mid - 0.004), (split_z + 0.018, mid - 0.004), (split_z + 0.015, mid - 0.001), (split_z + 0.002, mid - 0.001)], edge - 0.0022, edge, shell, bevel=0.0008, smooth=32)
    h_box(geo, 0.008, length - 0.026, LOW, -0.0200, 0.0152, 0.0168, shell, 0.0004)
    end(geo, [(0.040, LOW), (edge - 0.030, LOW), (edge - 0.030, -0.0200), (edge - 0.038, -0.0140), (0.048, -0.0140), (0.040, -0.0200)], length - 0.0001, 0.0021, shell, smooth=32)
    for i, z in enumerate((sum(centres) / 2, 0.011)):
        for sign in (-1, 1):
            limit = edge - 0.007 if sign > 0 else 0.0185
            y1 = middle + sign * 0.022
            down(geo, [(z, y1), (z + 0.006, y1 + sign * 0.012), (z + 0.015, limit), (z + 0.004, limit), (z - 0.003, y1 + sign * 0.014)], 0.0350, 0.0362, "AluminiumGrey" if i == 0 else shell, bevel=0.0005)
            down(geo, [(z - 0.0045, y1 + sign * 0.015), (z + 0.0025, limit), (z - 0.0010, limit), (z - 0.0070, y1 + sign * 0.017)], 0.0350, 0.0361, "AccentOrange", bevel=0.0004)
    e = length
    down(geo, [(e - 0.003, middle), (e - 0.003, edge - 0.030), (e - 0.029, edge - 0.004), (e - 0.034, edge - 0.004), (e - 0.007, edge - 0.032)], 0.0350, 0.0361, "AccentOrange", bevel=0.0004)
    # Long side in two layers
    inner = edge - 0.0050
    z1, z0 = split_z - 0.001, length * 0.30 - 0.008
    side(geo, [(0.007, LOW), (z1, LOW), (z1, -0.0135), (0.056, -0.0135), (0.038, TOP), (0.007, TOP)], inner - 0.0020, inner, shell)
    side(geo, [(0.007, LOW), (z0, LOW), (z0 - 0.012, -0.0130), (0.050, -0.0130), (0.036, 0.0030), (0.007, 0.0030)], inner - 0.0005, edge, shell, bevel=0.0008)
    side(geo, [(z0 + 0.003, -0.0320), (z0 + 0.007, -0.0320), (z0 - 0.0045, -0.0150), (z0 - 0.0085, -0.0150)], inner, inner + 0.0009, "GlowOrange", bevel=0.0002)
    side(geo, [(0.010, -0.0305), (0.022, -0.0305), (0.0385, -0.0040), (0.033, 0.0008), (0.010, 0.0008)], edge - 0.0002, edge + 0.0008, "AccentOrange", bevel=0.0004)
    geo.decal("pyrrhon", (-inner, -0.0238, z0 + 0.043), Z, Y, height=0.0092)
    side(geo, [(split_z + 0.004, -0.0318), (length - 0.030, -0.0318), (length - 0.0305, -0.0302), (split_z + 0.004, -0.0302)], edge - 0.0003, edge + 0.0005, "GlowOrange", bevel=0.0002)
    z0, z1, top = 0.0040, length - 0.0040, edge - 0.0030
    slits = [[(q, 0.0380), (q + 0.0026, 0.0380), (q + 0.0106, 0.0850), (q + 0.0080, 0.0850)] for q in (0.1790 + i * 0.0050 for i in range(10))]
    up(geo, [(z0, 0.0150), (z1 - 0.030, 0.0150), (z1 - 0.012, 0.0330), (z1 - 0.012, 0.055), (z1, 0.067), (z1, top - 0.024), (z1 - 0.024, top), (z0, top)], 0.0021, 0.0035, "AluminiumBlack", slits, smooth=32)
    chip_spring(geo)
    back_screws(geo, ((0.0110, 0.0210), (0.0110, edge - 0.0095), (length * 0.60, 0.0210), (length * 0.52, edge - 0.0095)))
    geo.decal("pyrrhon", (-(edge - 0.021), 0.0035, 0.160), Z, X, height=0.0100)
    return (-edge - 0.0004, -0.0246, split_z + 0.0320), 0.66, [turning(wheel(r, 9, 0.85, False, "hub_pyrrhon", direction=-1 if i else 1), z, middle) for i, z in enumerate(centres)]


def boreon_2(geo):
    """Silver cover with round corners."""
    length, edge = LENGTH[2], EDGE_2
    modern_inside(geo, length, edge, [(0.010, 0.1130), (0.1190, length - 0.0140)], 0.226, 5)
    r, middle, shell = 0.0490, (0.0150 + edge) / 2, "ShellSilver"
    centres = (0.0085 + r + 0.0020, length - r - 0.0075)
    down(geo, rounded(0.0045, length, 0.0150, edge, 0.020, 8), 0.0331, FACE, shell, [circle(r + 0.0012, 56, (z, middle)) for z in centres], 0.0009, 32)
    for z in centres:
        funnel(geo, z, middle, r, shell, "PlasticBlack")
    stop, top_edge = length - 0.021, -0.0122
    side(geo, [(0.0260, LOW), (stop, LOW), (stop, top_edge - 0.006), (stop - 0.002, top_edge - 0.002), (stop - 0.006, top_edge), (0.032, top_edge), (0.028, top_edge - 0.002), (0.0260, top_edge - 0.006)], edge - 0.0022, edge, shell, bevel=0.0008, smooth=32)
    h_box(geo, 0.008, length - 0.026, LOW, -0.0200, 0.0152, 0.0168, shell, 0.0004)
    end(geo, [(0.036, LOW), (edge - 0.021, LOW), (edge - 0.021, -0.0180), (edge - 0.026, -0.0130), (0.041, -0.0130), (0.036, -0.0180)], length + 0.0001, 0.0021, shell, smooth=32)
    round_corners(geo, length, edge, shell, -0.0185)
    z = sum(centres) / 2
    for sign in (-1, 1):
        y2 = edge - 0.006 if sign > 0 else 0.0205
        down(geo, rounded(z - 0.0011, z + 0.0011, *sorted((middle + sign * 0.036, y2)), 0.0010, 3), 0.0350, 0.0358, "AccentTeal", bevel=0.0002, smooth=32)
    z0, z1 = 0.034, length - 0.029
    side(geo, rounded(z0, z1, -0.0306, -0.0292, 0.0006, 3), edge - 0.0003, edge + 0.0004, "GlowTeal", bevel=0.0002, smooth=32)
    side(geo, rounded(z0, z0 + 0.052, -0.0268, -0.0148, 0.0030, 4), edge - 0.0003, edge + 0.0005, "PlasticGloss", bevel=0.0003, smooth=32)
    geo.decal("boreon", (-edge - 0.0005, -0.0208, z0 + 0.026), Z, Y, height=0.0092)
    slits = [[(q, 0.0380), (q + 0.0026, 0.0380), (q + 0.0026, 0.0850), (q, 0.0850)] for q in (0.1790 + i * 0.0050 for i in range(10))]
    up(geo, rounded(0.0040, length - 0.0040, 0.0150, edge - 0.0030, 0.0170, 8), 0.0021, 0.0035, shell, slits, smooth=32)
    chip_spring(geo, shell)
    back_screws(geo, ((0.0140, 0.0270), (0.0140, edge - 0.0155), (length * 0.60, 0.0210), (length * 0.52, edge - 0.0095)))
    up(geo, rounded(0.018, length - 0.024, edge - 0.0092, edge - 0.0080, 0.0005, 3), 0.0034, 0.0037, "AccentTeal", bevel=0.0001, smooth=32)
    return (-edge - 0.0004, -0.0208, z0 + 0.0970), 1.0, [turning(wheel(r, 7, 0.4, True, "hub_boreon", direction=-1 if i else 1), z, middle) for i, z in enumerate(centres)]


def round_corners(geo, length, edge, mat, top, radius=0.0205):
    """Round corners next to the long side."""
    for z, turn in ((length - radius, 0), (radius + 0.0045, 1)):
        arc = [math.radians(a) for a in ((90, 67, 45, 22, 0) if not turn else (90, 115, 140, 170))]
        p, n = [], []
        for a in arc:
            for y in (LOW, top):
                p.append((-(edge - radius + radius * math.sin(a)), y, z + radius * math.cos(a)))
                n.append((-math.sin(a), 0, math.cos(a)))
        geo.add(p, n, [[i, i + 1, i + 3, i + 2] for i in range(0, 2 * len(arc) - 2, 2)], mat)


def obsidra_2(geo):
    """Black stone with large facets and a violet edge."""
    length, edge = LENGTH[2], EDGE_2
    r, h, centres = 0.0465, 0.0680, (0.0590, 0.1690)
    outline = [(0.0045, 0.0150), (0.1960, 0.0150), (0.2400, 0.0400), (0.2480, 0.0780), (0.2240, 0.1220), (0.1240, 0.1220), (0.1140, 0.1180), (0.0045, 0.1180)]
    modern_inside(geo, length, edge, [(0.010, 0.1130), (0.1190, 0.2310)], 0.226, 5, "AluminiumBlack", outline=outline)
    rims = [polygon(z, h, r + 0.0036, 10, 0.2) for z in centres]
    down(geo, outline, 0.0315, 0.0333, "ShellObsidianMatt", [circle(r + 0.0012, 40, (z, h)) for z in centres], 0.0005)
    facets(geo, DOWN, outline, 0.0331, (0.0338, 0.0360), ("ShellObsidianMatt", "ShellObsidianLight", "ShellObsidian"), 9, 26, rims, 0.0356, 0.012, 0.045)
    for z in centres:
        funnel(geo, z, h, r, "PlasticBlack", None, 0.0350)
        down(geo, polygon(z, h, r + 0.0038, 10, 0.2), 0.0330, 0.0358, "AccentViolet", [circle(r + 0.0012, 40, (z, h))], 0.0003, 0)
    # Long side: facets around a flat field for the name
    field = [(0.0560, -0.0318), (0.1980, -0.0318), (0.1940, -0.0142), (0.0620, -0.0142)]
    line = [(0.0100, LOW), (0.2180, LOW), (0.2260, -0.0200), (0.2140, 0.0020), (0.1800, 0.0020), (0.1680, -0.0128), (0.0680, -0.0128), (0.0480, 0.0030), (0.0100, 0.0030)]
    side(geo, line, edge - 0.0050, edge - 0.0022, "ShellObsidianMatt", bevel=0.0004)
    facets(geo, SIDE, line, edge - 0.0023, (edge - 0.0016, edge + 0.0012), ("ShellObsidianMatt", "ShellObsidianLight", "ShellObsidian"), 6, 12, [field], edge - 0.0004, 0.008, 0.03)
    side(geo, field, edge - 0.0030, edge - 0.0002, "ShellObsidianMatt", bevel=0.0003)
    side(geo, [(0.0600, -0.0311), (0.1950, -0.0311), (0.1948, -0.0299), (0.0604, -0.0299)], edge - 0.0003, edge + 0.0003, "GlowVioletSoft", bevel=0.0001)
    geo.decal("obsidra", (-edge + 0.0002, -0.0222, 0.0930), Z, Y, height=0.0072)
    end(geo, [(0.0440, LOW), (0.0900, LOW), (0.0860, -0.0100), (0.0520, -0.0100)], 0.2440, 0.0020, "ShellObsidianMatt")
    h_box(geo, 0.008, 0.1960, LOW, -0.0200, 0.0152, 0.0168, "ShellObsidianMatt", 0.0004)
    plate = [(0.0040, 0.0150), (0.1940, 0.0150), (0.2360, 0.0400), (0.2430, 0.0780), (0.2210, 0.1190), (0.0040, 0.1190)]
    vents = [[(q, 0.0400), (q + 0.0070, 0.0400), (q + 0.0035, 0.0480)] for q in (0.1780 + i * 0.0095 for i in range(5))] + [[(q + 0.0047, 0.0560), (q + 0.0082, 0.0480), (q + 0.0117, 0.0560)] for q in (0.1780 + i * 0.0095 for i in range(4))]
    up(geo, plate, 0.0021, 0.0035, "ShellObsidianMatt", vents)
    chip_spring(geo, "ShellObsidianLight")
    back_screws(geo, ((0.0110, 0.0210), (0.0110, 0.1110), (0.1500, 0.0210), (0.1300, 0.1110)))
    geo.decal("obsidra", (-0.1000, 0.0035, 0.1720), Z, X, height=0.0084)
    return (-edge + 0.0001, -0.0224, 0.1580), 0.86, [turning(wheel(r, 9, 0.6, False, "hub_obsidra", direction=-1 if i else 1), z, h, 0.0350) for i, z in enumerate(centres)]


# ---------------------------------------------------------------- generation 3: three fans

EDGE_3 = 0.1300
BLOCKS_3 = [(0.010, 0.1130), (0.1190, 0.2160), (0.2220, 0.2940)]


def voltara_3(geo):
    """Frame of silver struts around a black cover, like a pylon."""
    length, edge = LENGTH[3], EDGE_3
    r, h, centres = 0.0452, 0.0725, (0.0565, 0.1540, 0.2515)
    gaps = (0.10525, 0.20275)
    low, high = [(0.0045, 0.0190), (0.0085, 0.0150)], []
    for g in gaps:
        low += [(g - 0.0110, 0.0150), (g - 0.0040, 0.0225), (g + 0.0040, 0.0225), (g + 0.0110, 0.0150)]
        high = [(g + 0.0110, 0.1300), (g + 0.0040, 0.1225), (g - 0.0040, 0.1225), (g - 0.0110, 0.1300)] + high
    outline = low + [(0.2840, 0.0150), (0.3080, 0.0390), (0.3080, 0.1060), (0.2840, 0.1300)] + high + [(0.0085, 0.1300), (0.0045, 0.1260)]
    modern_inside(geo, length, edge, BLOCKS_3, 0.226, 6, "AluminiumBlack", outline=outline)
    holes = [circle(r + 0.0012, 48, (z, h)) for z in centres]
    down(geo, outline, 0.0315, 0.0340, "PlasticBlack", holes, 0.0006)
    for z in centres:
        funnel(geo, z, h, r, "PlasticBlack", None, 0.0340)
    # Struts: rails above and below, crosses between the fans, a pointed end
    silver = "AluminiumSilver"
    for sign in (-1, 1):
        rail = lambda q: h + sign * q
        points = [(0.0060, rail(0.0535)), (gaps[0] - 0.0118, rail(0.0535)), (gaps[0], rail(0.0425)), (gaps[0] + 0.0118, rail(0.0535)), (gaps[1] - 0.0118, rail(0.0535)), (gaps[1], rail(0.0425)), (gaps[1] + 0.0118, rail(0.0535)), (0.2826, rail(0.0535)), (0.3045, rail(0.0320))]
        down(geo, band(points, 0.0056), 0.0338, 0.0360, silver, bevel=0.0007)
        down(geo, band([(0.3045, rail(0.0340)), (0.3045, rail(0.0170)), (0.2990, rail(0.0115)), (0.2990, 0)][:3], 0.0050), 0.0338, 0.0359, silver, bevel=0.0006)
        for g in gaps:                         # lightning coloured wedge in every cross
            down(geo, [(g - 0.0075, rail(0.0478)), (g + 0.0075, rail(0.0478)), (g + 0.0009, rail(0.0265)), (g - 0.0009, rail(0.0265))], 0.0336, 0.0350, "AluminiumBlue", bevel=0.0005)
    # Long side: closed part with the logo, open truss that shows the fins
    side(geo, [(0.0080, LOW), (0.2880, LOW), (0.2960, -0.0250), (0.2960, -0.0215), (0.2320, -0.0215), (0.2260, -0.0140), (0.1560, -0.0140), (0.1375, -0.0140), (0.1375, TOP), (0.0080, TOP)], edge - 0.0045, edge - 0.0020, "PlasticBlack", bevel=0.0006)
    for points in ([(0.0080, -0.0312), (0.2930, -0.0312)], [(0.1690, 0.0016), (0.2940, 0.0016)], [(0.0080, 0.0016), (0.1340, 0.0016), (0.1360, -0.0090)]):
        side(geo, band(points, 0.0036), edge - 0.0022, edge, silver, bevel=0.0006)
    zigzag = [(0.2300, -0.0300)] + [(0.2390 + i * 0.0110, 0.0005 if i % 2 == 0 else -0.0300) for i in range(6)]
    side(geo, band(zigzag, 0.0032), edge - 0.0026, edge - 0.0004, silver, bevel=0.0005)
    side(geo, band([(0.1700, 0.0005), (0.1800, -0.0120)], 0.0032), edge - 0.0026, edge - 0.0004, silver, bevel=0.0005)
    side(geo, [(0.0120, -0.0285), (0.1340, -0.0285), (0.1325, -0.0272), (0.0120, -0.0272)], edge - 0.0021, edge - 0.0012, "GlowBlue", bevel=0.0002)
    side(geo, [(0.1660, -0.0285), (0.2260, -0.0285), (0.2250, -0.0272), (0.1660, -0.0272)], edge - 0.0021, edge - 0.0012, "GlowBlue", bevel=0.0002)
    geo.decal("voltara", (-edge + 0.0020, -0.0145, 0.0720), Z, Y, height=0.0150)
    end(geo, [(0.0420, LOW), (0.1040, LOW), (0.1000, -0.0120), (0.0460, -0.0120)], length - 0.0002, 0.0024, silver)
    h_box(geo, 0.008, 0.2840, LOW, -0.0200, 0.0152, 0.0168, "PlasticBlack", 0.0004)
    # Back plate: open grid at the end
    grid = []
    for i in range(5):
        a = 0.2400 + i * 0.0120
        for b0, b1 in ((0.0260, 0.0700), (0.0740, 0.1180)):
            grid += [[(a, b0), (a + 0.0098, b0), (a, b1)], [(a + 0.0104, b0 + 0.002), (a + 0.0104, b1), (a + 0.0006, b1)]]
    up(geo, [(0.0040, 0.0150), (0.2850, 0.0150), (0.3050, 0.0360), (0.3050, 0.1080), (0.2850, 0.1270), (0.0040, 0.1270)], 0.0021, 0.0035, "AluminiumBlack", grid, 0.0002)
    up(geo, band([(0.1250, 0.1200), (0.2150, 0.1200), (0.2290, 0.1060), (0.2290, 0.0380), (0.2150, 0.0240), (0.1250, 0.0240)], 0.0040), 0.0034, 0.0042, silver, bevel=0.0003)
    chip_spring(geo)
    geo.decal("voltara", (-0.0720, 0.0035, 0.1740), Z, X, height=0.0130)
    back_screws(geo, ((0.0110, 0.0210), (0.0110, 0.1200), (0.1100, 0.0210), (0.1100, 0.1200)))
    return (-edge + 0.0019, -0.0208, 0.1960), 1.0, [turning(wheel(r, 11, 0.55, True, "hub_voltara", direction=-1 if i == 1 else 1), z, h, 0.0340) for i, z in enumerate(centres)]


def pyrrhon_3(geo):
    """Teeth and claws, small fan in the middle, glowing gills on the long side."""
    length, edge = LENGTH[3], EDGE_3
    h, fans = 0.0725, ((0.0570, 0.0470), (0.1500, 0.0395), (0.2430, 0.0470))
    shell = "PlasticBlack"
    outline = [(0.0045, 0.0150), (0.0960, 0.0150), (0.1080, 0.0245), (0.1920, 0.0245), (0.2040, 0.0150), (0.2640, 0.0150), (0.2900, 0.0300), (0.3060, 0.0520), (0.2960, 0.0600), (0.3080, 0.0780), (0.2970, 0.0860), (0.3060, 0.1040), (0.2800, 0.1300),
               (0.2300, 0.1300), (0.2150, 0.1215), (0.1840, 0.1215), (0.1740, 0.1300), (0.1260, 0.1300), (0.1160, 0.1215), (0.0720, 0.1215), (0.0600, 0.1300), (0.0045, 0.1300)]
    modern_inside(geo, length, edge, BLOCKS_3, 0.226, 6, "AluminiumBlack", "Copper", outline=outline)
    down(geo, outline, 0.0320, 0.0342, shell, [circle(r + 0.0012, 48, (z, h)) for z, r in fans], 0.0007)
    for z, r in fans:
        funnel(geo, z, h, r, shell, None, 0.0342, light="GlowOrange")
        down(geo, circle(r + 0.0040, 48, (z, h)), 0.0340, 0.0350, "AluminiumGrey" if r > 0.04 else "AccentOrange", [circle(r + 0.0012, 48, (z, h))], 0.0003, 32)
    # Claws between the fans, with an ember line in between
    for g, turn in ((0.1070, 1), (0.1930, -1)):
        for sign in (-1, 1):
            far = 0.0470
            q = lambda a, b: (g + turn * a, h + sign * b)
            down(geo, [q(-0.0060, far + 0.006), q(0.0010, far + 0.006), q(0.0030, 0.0300), q(-0.0008, 0.0170), q(-0.0026, 0.0330)], 0.0340, 0.0360, "ShellGraphite", bevel=0.0007)
            down(geo, [q(0.0026, far + 0.003), q(0.0046, far + 0.003), q(0.0050, 0.0350), q(0.0036, 0.0300)], 0.0341, 0.0350, "GlowOrange", bevel=0.0002)
            down(geo, [q(0.0062, far + 0.003), q(0.0170, far + 0.003), q(0.0100, 0.0440), q(0.0068, 0.0370)], 0.0340, 0.0358, "AccentOrange", bevel=0.0006)
    for k, (z0, h0) in enumerate(((0.2990, 0.0950), (0.3000, 0.0690), (0.2960, 0.0450))):
        down(geo, [(z0 + 0.0030, h0 + 0.0045), (z0 - 0.0060, h0 + 0.0060), (z0 - 0.0045, h0 - 0.0040)], 0.0340, 0.0356, "AccentOrange", bevel=0.0004)
    # Long side
    side(geo, [(0.0070, LOW), (0.1500, LOW), (0.1375, -0.0140), (0.0900, -0.0140), (0.0700, TOP), (0.0070, TOP)], edge - 0.0028, edge, shell, bevel=0.0009)
    side(geo, [(0.0100, -0.0305), (0.0240, -0.0305), (0.0460, -0.0030), (0.0400, 0.0010), (0.0100, 0.0010)], edge - 0.0002, edge + 0.0010, "AccentOrange", bevel=0.0005)
    side(geo, [(0.0270, -0.0305), (0.0300, -0.0305), (0.0530, 0.0010), (0.0490, 0.0010)], edge - 0.0002, edge + 0.0008, "GlowOrange", bevel=0.0002)
    geo.decal("pyrrhon", (-edge, -0.0228, 0.0890), Z, Y, height=0.0120)
    side(geo, [(0.1530, LOW), (0.2300, LOW), (0.2300, -0.0145), (0.1420, -0.0145)], edge - 0.0048, edge - 0.0020, shell)
    part_box(geo, 0.2280, 0.2920, edge - 0.0120, edge - 0.0110, LOW, 0.0010, "GlowOrange", 0)
    for i in range(9):                         # gills
        z = 0.2300 + i * 0.0078
        top = 0.0030 - 0.0014 * i
        geo.prism(frame((-(edge - 0.0112), 0, 0), Z, Y), [(z - 0.0040, LOW), (z + 0.0020, LOW), (z + 0.0075, top), (z + 0.0015, top)], 0, 0.0112 - 0.0008 * i, "ShellGraphite", bevel=0.0009, smooth=0)
    h_box(geo, 0.008, 0.2640, LOW, -0.0200, 0.0152, 0.0168, shell, 0.0004)
    end(geo, [(0.0520, LOW), (0.1040, LOW), (0.0980, -0.0100), (0.0600, -0.0100)], 0.2990, 0.0022, shell)
    slits = [[(q, 0.0300), (q + 0.0060, 0.0300), (q + 0.0120, 0.0680), (q + 0.0060, 0.1100), (q, 0.1100), (q + 0.0060, 0.0680)] for q in (0.2360 + i * 0.0105 for i in range(5))]
    up(geo, [(0.0040, 0.0150), (0.2620, 0.0150), (0.2880, 0.0310), (0.3030, 0.0520), (0.2930, 0.0600), (0.3050, 0.0780), (0.2940, 0.0860), (0.3030, 0.1030), (0.2780, 0.1270), (0.0040, 0.1270)], 0.0021, 0.0035, "AluminiumBlack", slits, 0.0004)
    for k in range(4):
        q = 0.1450 + k * 0.0170
        up(geo, [(q, 0.0230), (q + 0.0070, 0.0230), (q + 0.0190, 0.0600), (q + 0.0120, 0.0600)], 0.0034, 0.0040, "AccentOrange" if k == 0 else "AluminiumGrey", bevel=0.0002)
    chip_spring(geo)
    geo.decal("pyrrhon", (-0.1010, 0.0035, 0.1760), Z, X, height=0.0130)
    return (-edge + 0.0019, -0.0240, 0.1880), 0.92, [turning(wheel(r, 9 if r > 0.04 else 11, 0.85, False, "hub_pyrrhon", direction=-1 if i == 1 else 1), z, h, 0.0342) for i, (z, r) in enumerate(fans)]


def boreon_3(geo):
    """White shell, all fans lie in one long dark bay with a ring of light."""
    length, edge = LENGTH[3], EDGE_3
    modern_inside(geo, length, edge, BLOCKS_3, 0.226, 6)
    r, h, centres = 0.0462, 0.0725, (0.0580, 0.1545, 0.2510)
    bay = rounded(0.0085, 0.3005, 0.0225, 0.1225, 0.0499, 12)
    down(geo, rounded(0.0045, length, 0.0150, edge, 0.0240, 9), 0.0331, 0.0358, "ShellWhite", [bay], 0.0010, 32)
    down(geo, grow(bay, 0.0002), 0.0322, 0.0336, "GlowTeal", [grow(bay, -0.0012)], 0, 32)
    down(geo, grow(bay, 0.0004), 0.0300, 0.0326, "PlasticBlack", [circle(r + 0.0012, 48, (z, h)) for z in centres], 0.0004, 32)
    for z in centres:
        funnel(geo, z, h, r, "PlasticBlack", "PlasticWhite", 0.0326, 0.0080)
    side(geo, [(0.0280, LOW), (length - 0.0245, LOW), (length - 0.0245, -0.0010), (length - 0.0262, 0.0020), (length - 0.0290, TOP), (0.1625, TOP), (0.1625, -0.0110), (0.1605, -0.0130), (0.1395, -0.0130), (0.1375, -0.0110), (0.1375, TOP), (0.0330, TOP), (0.0300, 0.0020), (0.0280, -0.0010)], edge - 0.0024, edge, "ShellWhite", bevel=0.0009, smooth=32)
    round_corners(geo, length, edge, "ShellWhite", TOP, 0.0245)
    end(geo, rounded(0.0420, edge - 0.0245, LOW, TOP, 0.0030, 4), length + 0.0001, 0.0024, "ShellWhite", smooth=32)
    side(geo, rounded(0.0330, length - 0.0300, -0.0306, -0.0286, 0.0009, 3), edge - 0.0004, edge + 0.0006, "GlowTeal", bevel=0.0003, smooth=32)
    for k in range(13):                        # small openings above the name
        z = 0.1760 + k * 0.0085
        side(geo, rounded(z - 0.0016, z + 0.0016, -0.0100, 0.0000, 0.0015, 4), edge - 0.0001, edge + 0.00006, "SlotDark", bevel=0, smooth=32)
    geo.decal("boreon_dark", (-edge, -0.0140, 0.0790), Z, Y, height=0.0170)
    h_box(geo, 0.028, 0.2840, LOW, -0.0200, 0.0152, 0.0168, "ShellWhite", 0.0004)
    pills = [rounded(0.2400 + i * 0.0072, 0.2400 + i * 0.0072 + 0.0038, 0.0300, edge - 0.0170, 0.0018, 4) for i in range(8)]
    up(geo, rounded(0.0040, length - 0.0040, 0.0150, edge - 0.0030, 0.0210, 8), 0.0021, 0.0035, "ShellWhite", pills, smooth=32)
    chip_spring(geo, "ShellSilver")
    geo.decal("boreon_dark", (-0.0720, 0.0035, 0.1760), Z, X, height=0.0170)
    up(geo, rounded(0.0240, length - 0.0280, edge - 0.0092, edge - 0.0080, 0.0005, 3), 0.0034, 0.0037, "AccentTeal", bevel=0.0001, smooth=32)
    return (-edge - 0.0001, -0.0205, 0.2220), 1.0, [turning(wheel(r, 7, 0.4, True, "hub_boreon", "PlasticWhite", direction=-1 if i == 1 else 1), z, h, 0.0326) for i, z in enumerate(centres)]


def obsidra_3(geo):
    """Cut stone with gold settings: two large fans, a six cornered jewel in the middle."""
    length, edge = LENGTH[3], EDGE_3
    h, fans = 0.0725, ((0.0600, 0.0500), (0.1540, 0.0320), (0.2480, 0.0500))
    outline = [(0.0045, 0.0150), (0.1100, 0.0150), (0.1250, 0.0230), (0.1830, 0.0230), (0.1980, 0.0150), (0.2700, 0.0150), (0.3080, 0.0480), (0.3040, 0.0980), (0.2760, 0.1300), (0.1960, 0.1300), (0.1830, 0.1220), (0.1250, 0.1220), (0.1120, 0.1300), (0.0280, 0.1300), (0.0045, 0.1160)]
    modern_inside(geo, length, edge, BLOCKS_3, 0.226, 6, "AluminiumBlack", "Copper", outline=outline)
    rims = [polygon(z, h, r + 0.0046 if r > 0.04 else 0.0420, 12 if r > 0.04 else 6, math.pi / 6) for z, r in fans]
    down(geo, outline, 0.0310, 0.0328, "ShellObsidianMatt", [circle(r + 0.0012, 40, (z, h)) for z, r in fans], 0.0005)
    facets(geo, DOWN, outline, 0.0325, (0.0332, 0.0358), ("ShellObsidian", "ShellObsidianLight", "ShellObsidianMatt"), 17, 46, rims, 0.0350, 0.010, 0.035)
    for (z, r), rim in zip(fans, rims):
        funnel(geo, z, h, r, "PlasticBlack", None, 0.0344)
        down(geo, rim, 0.0325, 0.0357, "GoldTrim", [circle(r + 0.0012, 40, (z, h))], 0.0005)
    line = [(0.0070, LOW), (0.2760, LOW), (0.2920, -0.0180), (0.2800, 0.0010), (0.2480, TOP), (0.1625, TOP), (0.1625, -0.0130), (0.1375, -0.0130), (0.1375, TOP), (0.0070, TOP)]
    left = [(0.0300, -0.0255), (0.1290, -0.0255), (0.1240, -0.0040), (0.0360, -0.0040)]
    right = [(0.1660, -0.0275), (0.2620, -0.0275), (0.2580, -0.0125), (0.1700, -0.0125)]
    side(geo, line, edge - 0.0050, edge - 0.0020, "ShellObsidianMatt", bevel=0.0004)
    facets(geo, SIDE, line, edge - 0.0021, (edge - 0.0014, edge + 0.0018), ("ShellObsidian", "ShellObsidianLight", "ShellObsidianMatt"), 5, 30, [left, right], edge - 0.0002, 0.006, 0.025)
    for field in (left, right):
        side(geo, field, edge - 0.0030, edge + 0.0004, "GoldTrim", [grow(field, -0.0009)], 0.0002)
        side(geo, grow(field, -0.0008), edge - 0.0030, edge - 0.0001, "ShellObsidianMatt", bevel=0.0002)
    geo.decal("obsidra", (-edge + 0.0001, -0.0147, 0.0800), Z, Y, height=0.0096)
    side(geo, [(0.0120, -0.0322), (0.2740, -0.0322), (0.2750, -0.0306), (0.0120, -0.0306)], edge - 0.0010, edge + 0.0006, "GlowVioletSoft", bevel=0.0002)
    end(geo, [(0.0500, LOW), (0.0960, LOW), (0.0900, -0.0060), (0.0580, -0.0060)], 0.3040, 0.0022, "ShellObsidianMatt")
    h_box(geo, 0.008, 0.2700, LOW, -0.0200, 0.0152, 0.0168, "ShellObsidianMatt", 0.0004)
    plate = [(0.0040, 0.0150), (0.2680, 0.0150), (0.3050, 0.0480), (0.3010, 0.0970), (0.2740, 0.1270), (0.0040, 0.1270)]
    vents = []
    for row in range(5):
        for i in range(4 if row % 2 == 0 else 3):
            q, b = 0.2380 + i * 0.0150 + (0.0075 if row % 2 else 0), 0.0320 + row * 0.0165
            vents.append(polygon(q + 0.0050, b + 0.0050, 0.0062, 6, math.pi / 6))
    up(geo, plate, 0.0021, 0.0035, "ShellObsidianMatt", vents, 0.0003)
    chip_spring(geo, "ShellObsidianLight")
    up(geo, band([(0.1300, 0.1200), (0.2100, 0.1200), (0.2280, 0.0980), (0.2280, 0.0440), (0.2100, 0.0220), (0.1300, 0.0220)], 0.0016), 0.0034, 0.0038, "GoldTrim", bevel=0.0001)
    geo.decal("obsidra", (-0.0720, 0.0035, 0.1720), Z, X, height=0.0095)
    return (-edge, -0.0202, 0.2140), 0.96, [turning(wheel(r, 11 if r > 0.04 else 9, 0.6, r > 0.04, "hub_obsidra", direction=-1 if i == 1 else 1), z, h, 0.0344) for i, (z, r) in enumerate(fans)]


# ---------------------------------------------------------------- generation 4: flagships

EDGE_4 = 0.1320


def voltara_4(geo):
    """One body of silver aluminium, a lit lightning bolt bridges the open middle."""
    length, edge = LENGTH[4], EDGE_4
    fins(geo, 0.0970, 0.2230, 0.0200, 0.1240, "AluminiumBlack", -0.0305, -0.0058)
    r, h, centres = 0.0525, 0.0735, (0.0620, 0.2580)
    outline = [(0.0045, 0.0190), (0.0085, 0.0152), (0.3060, 0.0152), (0.3200, 0.0290), (0.3200, 0.1040), (0.2920, 0.1320), (0.0085, 0.1320), (0.0045, 0.1280)]
    modern_inside(geo, length, edge, [(0.010, 0.0960), (0.2240, 0.3060)], 0.226, 6, "AluminiumBlack", "Nickel", outline=outline)
    around = [(0.0620 + 0.0590 * math.cos(math.radians(a)), h + 0.0590 * math.sin(math.radians(a))) for a in (44, 28, 10, -10, -28, -46)]
    left = around + [(0.1060, 0.0215), (0.1630, 0.0215), (0.1325, 0.0660), (0.1550, 0.0820), (0.1270, 0.1255), (0.1070, 0.1255)]
    right = [(0.3200 - a, 2 * h - b) for a, b in left]
    bolt = [(0.1560, 0.1255), (0.1270, 0.1255), (0.1550, 0.0820), (0.1325, 0.0660), (0.1630, 0.0215), (0.1640, 0.0215), (0.1930, 0.0215), (0.1650, 0.0650), (0.1875, 0.0810), (0.1570, 0.1255)]
    down(geo, outline, 0.0290, 0.0350, "AluminiumSilver", [circle(r + 0.0012, 48, (z, h)) for z in centres] + [left, right], 0.0012)
    for z in centres:
        funnel(geo, z, h, r, "AluminiumBlack", None, 0.0350, light="GlowBlue")
        down(geo, circle(r + 0.0046, 48, (z, h)), 0.0348, 0.0357, "AluminiumBlack", [circle(r + 0.0012, 48, (z, h))], 0.0003, 32)
    down(geo, grow(bolt, -0.0012), 0.0348, 0.0354, "GlowBlue", bevel=0.0001)
    down(geo, grow(bolt, -0.0042), 0.0352, 0.0360, "AluminiumBlue", bevel=0.0004)
    for z, q in ((0.0120, 0.0210), (0.0120, 0.1260), (0.3080, 0.0260), (0.3080, 0.1080)):
        geo.screw((-q, -0.0350, z), -Y, 0.0024, "ScrewBlack", 0.0006)
    # Long side: silver frame, black glass with logo, name and a display
    line = full_side(0.0070, 0.3000, 0.0060, LOW + 0.0040)
    side(geo, line, edge - 0.0030, edge, "AluminiumSilver", bevel=0.0012)
    side(geo, [(0.0120, -0.0245), (0.1330, -0.0245), (0.1330, -0.0015), (0.0120, -0.0015)], edge - 0.0002, edge + 0.0005, "PlasticGloss", bevel=0.0003)
    side(geo, [(0.1390, -0.0245), (0.2340, -0.0245), (0.2340, -0.0015), (0.1660, -0.0015), (0.1660, -0.0155), (0.1390, -0.0155)], edge - 0.0002, edge + 0.0005, "PlasticGloss", bevel=0.0003)
    geo.decal("voltara", (-edge - 0.0005, -0.0130, 0.0455), Z, Y, height=0.0094)
    geo.decal("screen_voltara", (-edge - 0.0005, -0.0130, 0.1060), Z, Y, width=0.0480, lit=True)
    for k in range(5):                         # vents behind the display
        q = 0.2420 + k * 0.0110
        side(geo, [(q, -0.0240), (q + 0.0050, -0.0240), (q + 0.0095, -0.0020), (q + 0.0045, -0.0020)], edge - 0.0001, edge + 0.00006, "SlotDark", bevel=0)
    side(geo, [(0.0080, -0.0291), (0.2980, -0.0291), (0.2980, -0.0273), (0.0080, -0.0273)], edge - 0.0002, edge + 0.0006, "GlowBlue", bevel=0.0002)
    end(geo, [(0.0260, -0.0290), (0.1030, -0.0290), (0.1030, 0.0010), (0.1000, TOP), (0.0290, TOP), (0.0260, 0.0010)], length - 0.0004, 0.0030, "AluminiumSilver", 0.0009)
    for k in range(7):
        geo.quad((-(0.0400 + k * 0.0081), -0.0130, length - 0.0003), -X, Y, 0.0044, 0.0230, "SlotDark")
    h_box(geo, 0.008, 0.3060, -0.0300, -0.0040, 0.0154, 0.0174, "AluminiumSilver", 0.0004)
    grid = [[(0.2420 + i * 0.0068, 0.0260), (0.2420 + i * 0.0068 + 0.0038, 0.0260), (0.2420 + i * 0.0068 + 0.0038, 0.1200), (0.2420 + i * 0.0068, 0.1200)] for i in range(9)]
    up(geo, [(0.0040, 0.0150), (0.3040, 0.0150), (0.3170, 0.0280), (0.3170, 0.1025), (0.2905, 0.1290), (0.0040, 0.1290)], 0.0021, 0.0037, "AluminiumSilver", grid, 0.0005)
    small = [(0.1700 + (a - 0.1600) * 0.80, h + (b - h) * 0.80) for a, b in bolt]
    up(geo, small, 0.0036, 0.0041, "AluminiumBlue", bevel=0.0002)
    chip_spring(geo, "AluminiumGrey", 0.0037)
    geo.decal("print_vapor_dark", (-0.1230, 0.0037, 0.0750), Z, X, width=0.0900)
    return (-edge - 0.0006, -0.0140, 0.2000), 1.05, [turning(wheel(r, 13, 0.55, True, "hub_voltara", direction=-1 if i else 1), z, h) for i, z in enumerate(centres)]


def lava(geo, matrix, outline, discs, z0, z1, cell, gap, seed, mats, bevel=0.0006):
    """Broken plates over something that glows: Voronoi cells inside a convex outline, cut back around round openings."""
    rnd = random.Random(seed)
    xs, ys = [p[0] for p in outline], [p[1] for p in outline]
    seeds = []
    for i in range(int((max(xs) - min(xs)) / cell) + 1):
        for j in range(int((max(ys) - min(ys)) / cell) + 1):
            seeds.append((min(xs) + (i + 0.5 + rnd.uniform(-0.34, 0.34)) * cell, min(ys) + (j + 0.5 * (i % 2) + 0.25 + rnd.uniform(-0.30, 0.30)) * cell))

    def clip(ring, point, normal):
        """Keeps the part of the polygon in the direction of the normal."""
        result = []
        for a, b in zip(ring, ring[1:] + ring[:1]):
            da, db = np.dot(np.array(a) - point, normal), np.dot(np.array(b) - point, normal)
            if da >= 0:
                result.append(a)
            if (da >= 0) != (db >= 0):
                result.append(tuple(np.array(a) + (np.array(b) - np.array(a)) * da / (da - db)))
        return result

    area = sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(outline, outline[1:] + outline[:1]))
    around = outline if area > 0 else outline[::-1]
    for s in seeds:
        ring = [(s[0] - 2 * cell, s[1] - 2 * cell), (s[0] + 2 * cell, s[1] - 2 * cell), (s[0] + 2 * cell, s[1] + 2 * cell), (s[0] - 2 * cell, s[1] + 2 * cell)]
        for other in seeds:
            if other != s and math.dist(s, other) < 3 * cell:
                n = np.array(s) - np.array(other)
                n = n / np.linalg.norm(n)
                ring = clip(ring, (np.array(s) + np.array(other)) / 2 + n * gap / 2, n)
        for a, b in zip(around, around[1:] + around[:1]):
            d = np.array(b) - np.array(a)
            ring = clip(ring, np.array(a), np.array([-d[1], d[0]]) / np.linalg.norm(d))
        for x, y, r in discs:
            if len(ring) < 3:
                break
            middle = np.mean(np.array(ring), axis=0) - (x, y)
            middle = middle / np.linalg.norm(middle)
            ring = clip(ring, np.array([x, y]) + middle * r, middle)
        clean = []
        for p in ring:
            if not clean or math.dist(p, clean[-1]) > 0.0008:
                clean.append(p)
        if len(clean) > 2 and math.dist(clean[0], clean[-1]) < 0.0008:
            clean.pop()
        size = abs(sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(clean, clean[1:] + clean[:1]))) / 2 if len(clean) > 2 else 0
        if size > 0.00002:
            geo.prism(matrix, clean, z0, z1 - rnd.uniform(0, 0.0006), rnd.choice(mats), bevel=bevel, smooth=0, both=False)


def pyrrhon_4(geo):
    """Cooled lava: broken black plates, below them everything glows."""
    length, edge = LENGTH[4], EDGE_4
    r, h, centres = 0.0472, 0.0735, (0.0570, 0.1590, 0.2610)
    outline = [(0.0045, 0.0154), (0.2960, 0.0154), (0.3200, 0.0380), (0.3200, 0.1080), (0.2960, 0.1320), (0.0045, 0.1320)]
    modern_inside(geo, length, edge, [(0.010, 0.1130), (0.1190, 0.2160), (0.2220, 0.3020)], 0.226, 7, "AluminiumBlack", "Copper", outline=outline)
    holes = [circle(r + 0.0012, 48, (z, h)) for z in centres]
    down(geo, outline, 0.0300, 0.0326, "ShellGraphite", holes, 0.0007)
    down(geo, grow(outline, -0.0024), 0.0324, 0.0332, "GlowEmber", holes, 0)
    lava(geo, DOWN, outline, [(z, h, r + 0.0062) for z in centres], 0.0324, 0.0360, 0.0245, 0.0021, 12, ("ShellGraphite", "AluminiumBlack", "ShellGraphite"))
    for z in centres:
        funnel(geo, z, h, r, "PlasticBlack", None, 0.0345, light="GlowOrange")
        down(geo, circle(r + 0.0048, 48, (z, h)), 0.0326, 0.0352, "AluminiumBlack", [circle(r + 0.0012, 48, (z, h))], 0.0005, 32)
    # Long side
    line = full_side(0.0070, 0.3000, 0.0060)
    side(geo, line, edge - 0.0050, edge - 0.0026, "ShellGraphite", bevel=0.0006)
    glow = [(0.0090, LOW + 0.0012), (0.2950, LOW + 0.0012), (0.2985, LOW + 0.0050), (0.2985, -0.0020), (0.2950, 0.0018), (0.1640, 0.0018), (0.1640, -0.0145), (0.1360, -0.0145), (0.1360, 0.0018), (0.0090, 0.0018)]
    side(geo, glow, edge - 0.0027, edge - 0.0020, "GlowEmber", bevel=0)
    lava(geo, SIDE, [(0.0080, LOW), (0.0300, LOW), (0.0370, TOP), (0.0080, TOP)], (), edge - 0.0028, edge + 0.0004, 0.0125, 0.0017, 3, ("ShellGraphite", "AluminiumBlack"), 0.0005)
    side(geo, [(0.0318, LOW), (0.1375, LOW), (0.1375, TOP), (0.0388, TOP)], edge - 0.0028, edge, "ShellGraphite", bevel=0.0009)
    side(geo, [(0.1394, LOW), (0.2440, LOW), (0.2370, TOP), (0.1625, TOP), (0.1625, -0.0130), (0.1394, -0.0130)], edge - 0.0028, edge, "ShellGraphite", bevel=0.0009)
    lava(geo, SIDE, [(0.2458, LOW), (0.2950, LOW), (0.3000, LOW + 0.0060), (0.3000, -0.0030), (0.2950, TOP), (0.2388, TOP)], (), edge - 0.0028, edge + 0.0004, 0.0130, 0.0017, 5, ("ShellGraphite", "AluminiumBlack"), 0.0005)
    geo.decal("pyrrhon", (-edge, -0.0130, 0.0850), Z, Y, height=0.0140)
    geo.decal("print_ember", (-edge, -0.0275, 0.0850), Z, Y, width=0.0560)
    side(geo, [(0.1440, -0.0305), (0.2380, -0.0305), (0.2376, -0.0290), (0.1440, -0.0290)], edge - 0.0002, edge + 0.0005, "GlowOrange", bevel=0.0002)
    # Copper pipes run around the end of the card
    for k in range(3):
        y = -0.0240 + k * 0.0090
        out = 0.3080 + 0.0030 * (k % 2)
        geo.tube([(-0.1240, y, 0.2900), (-0.1240, y, 0.3000), (-0.1180, y, out), (-0.0735, y, out + 0.0030), (-0.0290, y, out), (-0.0230, y, 0.3000), (-0.0230, y, 0.2900)], 0.0034, "Copper", 10, False, 4)
    part_box(geo, 0.3020, 0.3030, 0.0200, 0.1270, LOW, 0.0010, "GlowEmber", 0)
    h_box(geo, 0.008, 0.2960, LOW, -0.0040, 0.0158, 0.0178, "ShellGraphite", 0.0004)
    plate = [(0.0040, 0.0150), (0.2940, 0.0150), (0.3160, 0.0390), (0.3160, 0.1070), (0.2940, 0.1290), (0.0040, 0.1290)]
    up(geo, plate, 0.0021, 0.0033, "ShellGraphite", bevel=0.0004)
    up(geo, [(0.1400, 0.0170), (0.2930, 0.0170), (0.3140, 0.0400), (0.3140, 0.1060), (0.2930, 0.1270), (0.1400, 0.1270)], 0.0032, 0.0034, "GlowEmber", bevel=0)
    lava(geo, UP, [(0.1400, -0.0170), (0.1400, -0.1270), (0.2930, -0.1270), (0.3140, -0.1060), (0.3140, -0.0400), (0.2930, -0.0170)], (), 0.0033, 0.0043, 0.0320, 0.0018, 8, ("ShellGraphite", "AluminiumBlack"), 0.0003)
    chip_spring(geo, "AluminiumGrey", 0.0033)
    geo.decal("pyrrhon", (-0.1180, 0.0033, 0.0700), Z, X, height=0.0090)
    return (-edge - 0.0001, -0.0212, 0.1920), 1.0, [turning(wheel(r, 9, 0.85, True, "hub_pyrrhon", direction=-1 if i == 1 else 1), z, h, 0.0345) for i, z in enumerate(centres)]


def boreon_4(geo):
    """Water runs through a window in the middle, two calm fans cool it at both ends."""
    length, edge = LENGTH[4], EDGE_4
    modern_inside(geo, length, edge, [(0.010, 0.1050), (0.2140, 0.3060)], 0.226, 6)
    r, h, centres = 0.0485, 0.0735, (0.0580, 0.2620)
    z0, z1, h0, h1 = 0.1140, 0.2060, 0.0240, 0.1230
    window = rounded(z0, z1, h0, h1, 0.0080, 6)
    down(geo, rounded(0.0045, length, 0.0154, edge, 0.0220, 9), 0.0325, 0.0356, "ShellWhite", [circle(r + 0.0012, 48, (z, h)) for z in centres] + [window], 0.0011, 32)
    for z in centres:
        funnel(geo, z, h, r, "PlasticWhite", "GlowTeal")
    # Window: nickel block with its lit channel, glass above
    part_box(geo, z0 - 0.0030, z1 + 0.0030, h0 - 0.0030, h1 + 0.0030, -0.0265, -0.0138, "Nickel", 0.0010)
    down(geo, grow(window, 0.0008), 0.0260, 0.0335, "Nickel", [grow(window, -0.0022)], 0.0005, 32)
    geo.decal("channels", (-(h0 + h1) / 2, -0.0266, (z0 + z1) / 2), Z, -X, width=0.0780, lit=True)
    for i in range(10):                        # walls between the channels
        q = h0 + 0.0060 + i * (h1 - h0 - 0.0120) / 9
        part_box(geo, z0 + 0.0120, z1 - 0.0120, q - 0.0007, q + 0.0007, -0.0290, -0.0262, "Nickel", 0.0003)
    down(geo, grow(window, -0.0004), 0.0336, 0.0350, "GlassClear", bevel=0.0004, smooth=32)
    for sz in (z0 + 0.0065, z1 - 0.0065):
        for sh in (h0 + 0.0065, h1 - 0.0065):
            geo.cylinder((-sh, -0.0325, sz), -Y, 0.0036, 0.0032, "GoldTrim", 18, 0.0006)
            geo.lathe(frame_axis((-sh, -0.0358, sz), -Y), [(0.0016, 0), (0, 0)], "SlotDark", 6)
    # Long side: white, with a glass tube full of light
    line = full_side(0.0265, length - 0.0225, 0.0030)
    side(geo, line, edge - 0.0026, edge, "ShellWhite", bevel=0.0010, smooth=32)
    round_corners(geo, length, edge, "ShellWhite", TOP, 0.0220)
    end(geo, rounded(0.0380, edge - 0.0220, LOW, TOP, 0.0030, 4), length + 0.0001, 0.0024, "ShellWhite", smooth=32)
    side(geo, rounded(0.0320, length - 0.0290, -0.0316, -0.0262, 0.0026, 6), edge - 0.0004, edge + 0.0004, "ShellSilver", bevel=0.0002, smooth=32)
    geo.tube([(-edge - 0.0004, -0.0289, 0.0350), (-edge - 0.0004, -0.0289, 0.1700), (-edge - 0.0004, -0.0289, length - 0.0320)], 0.0016, "GlowTeal", 10, True)
    for a in (0.0350, length - 0.0320):
        geo.cylinder((-edge - 0.0004, -0.0289, a - 0.0030), Z, 0.0024, 0.0060, "Nickel", 14, 0.0005)
    side(geo, rounded(0.0320, 0.1060, -0.0225, -0.0015, 0.0045, 6), edge - 0.0002, edge + 0.0004, "PlasticGloss", bevel=0.0002, smooth=32)
    geo.decal("boreon", (-edge - 0.0004, -0.0118, 0.0690), Z, Y, height=0.0130)
    for k in range(6):
        z = 0.2560 + k * 0.0066
        side(geo, rounded(z - 0.0014, z + 0.0014, -0.0215, -0.0025, 0.0013, 4), edge - 0.0001, edge + 0.00006, "SlotDark", bevel=0, smooth=32)
    h_box(geo, 0.026, 0.2980, LOW, -0.0040, 0.0158, 0.0178, "ShellWhite", 0.0004)
    pills = [rounded(0.2420 + i * 0.0072, 0.2420 + i * 0.0072 + 0.0038, 0.0300, edge - 0.0170, 0.0018, 4) for i in range(8)]
    up(geo, rounded(0.0040, length - 0.0040, 0.0150, edge - 0.0030, 0.0200, 8), 0.0021, 0.0036, "ShellWhite", pills, smooth=32)
    chip_spring(geo, "ShellSilver", 0.0036)
    up(geo, rounded(0.1300, 0.2260, 0.0480, 0.0980, 0.0060, 5), 0.0035, 0.0040, "PlasticGloss", bevel=0.0002, smooth=32)
    geo.decal("boreon", (-0.0680, 0.0040, 0.1780), Z, X, height=0.0170)
    geo.decal("print_waterblock", (-0.0890, 0.0040, 0.1780), Z, X, width=0.0640)
    return (-edge - 0.0001, -0.0196, 0.2050), 1.0, [turning(wheel(r, 7, 0.4, True, "hub_boreon", "PlasticWhite", direction=-1 if i else 1), z, h) for i, z in enumerate(centres)]


def obsidra_4(geo):
    """Monolith: gold set black glass, light breaks through its cracks, blades of stone in front of the fans."""
    length, edge = LENGTH[4], EDGE_4
    r, h, centres = 0.0488, 0.0735, (0.0655, 0.2545)
    outline = [(0.0045, 0.0154), (0.2880, 0.0154), (0.3200, 0.0540), (0.3140, 0.1020), (0.2840, 0.1320), (0.0240, 0.1320), (0.0045, 0.1160)]
    modern_inside(geo, length, edge, [(0.010, 0.1130), (0.1190, 0.2160), (0.2220, 0.3020)], 0.226, 6, "AluminiumBlack", "Copper", outline=outline)
    rims = [polygon(z, h, 0.0600, 6, 0) for z in centres]
    down(geo, outline, 0.0290, 0.0326, "ShellObsidianMatt", [circle(r + 0.0012, 48, (z, h)) for z in centres], 0.0004)
    down(geo, grow(outline, 0.0008), 0.0305, 0.0317, "GoldTrim", [grow(outline, -0.0030)], 0.0002)
    field = [(0.1310, 0.0580), (0.1440, 0.0480), (0.1770, 0.0480), (0.1890, 0.0590), (0.1890, 0.0890), (0.1750, 0.0990), (0.1430, 0.0990), (0.1310, 0.0890)]
    facets(geo, DOWN, outline, 0.0322, (0.0330, 0.0360), ("ShellObsidian", "ShellObsidian", "ShellObsidianLight"), 31, 40, rims + [field], 0.0352, 0.011, 0.05)
    down(geo, field, 0.0322, 0.0352, "PlasticGloss", bevel=0.0001)
    geo.decal("cracks", (-0.0735, -0.0352, 0.1600), Z, -X, width=0.0560, lit=True)
    for z, rim in zip(centres, rims):
        funnel(geo, z, h, r, "PlasticBlack", None, 0.0340, light="GlowVioletSoft")
        down(geo, rim, 0.0322, 0.0356, "GoldTrim", [circle(r + 0.0012, 48, (z, h))], 0.0005)
        for k in range(6):                     # stone blades like an aperture
            a = k * math.tau / 6
            p = lambda angle, radius: (z + radius * math.cos(a + angle), h + radius * math.sin(a + angle))
            down(geo, [p(0.00, r + 0.0030), p(0.16, r + 0.0030), p(0.95, 0.0225), p(0.78, 0.0205)], 0.0346, 0.0360, "ShellObsidian", bevel=0.0004)
        down(geo, circle(0.0232, 6, (z, h), 0.86), 0.0347, 0.0359, "GoldTrim", [circle(0.0206, 6, (z, h), 0.86)], 0.0003)
    # Long side
    line = [(0.0070, LOW), (0.2860, LOW), (0.3080, -0.0150), (0.2980, TOP), (0.1625, TOP), (0.1625, -0.0130), (0.1375, -0.0130), (0.1375, TOP), (0.0070, TOP)]
    left = [(0.0140, -0.0260), (0.1320, -0.0260), (0.1320, -0.0010), (0.0140, -0.0010)]
    right = [(0.1660, -0.0275), (0.2640, -0.0275), (0.2640, -0.0125), (0.1660, -0.0125)]
    side(geo, line, edge - 0.0050, edge - 0.0016, "ShellObsidianMatt", bevel=0.0004)
    facets(geo, SIDE, line, edge - 0.0017, (edge - 0.0010, edge + 0.0020), ("ShellObsidian", "ShellObsidian", "ShellObsidianLight"), 14, 26, [left, right], edge + 0.0004, 0.006, 0.03)
    for f in (left, right):
        side(geo, f, edge - 0.0030, edge + 0.0008, "GoldTrim", [grow(f, -0.0008)], 0.0002)
        side(geo, grow(f, -0.0007), edge - 0.0030, edge + 0.0002, "PlasticGloss", bevel=0.0001)
    geo.decal("obsidra", (-edge - 0.0002, -0.0080, 0.0480), Z, Y, height=0.0078)
    geo.decal("screen_obsidra", (-edge - 0.0002, -0.0135, 0.1050), Z, Y, width=0.0480, lit=True)
    geo.decal("print_facets", (-edge - 0.0002, -0.0195, 0.0480), Z, Y, width=0.0420)
    side(geo, [(0.0100, -0.0322), (0.2840, -0.0322), (0.2860, -0.0304), (0.0100, -0.0304)], edge - 0.0010, edge + 0.0010, "GlowVioletSoft", bevel=0.0002)
    end(geo, [(0.0480, LOW), (0.1000, LOW), (0.0960, 0.0000), (0.0540, 0.0000)], 0.3150, 0.0024, "ShellObsidianMatt")
    h_box(geo, 0.008, 0.2860, LOW, -0.0040, 0.0158, 0.0178, "ShellObsidianMatt", 0.0004)
    plate = [(0.0040, 0.0150), (0.2860, 0.0150), (0.3170, 0.0540), (0.3110, 0.1010), (0.2820, 0.1290), (0.0040, 0.1290)]
    up(geo, plate, 0.0021, 0.0030, "GoldTrim", bevel=0.0002)
    up(geo, grow(plate, -0.0012), 0.0028, 0.0033, "ShellObsidian", bevel=0.0002)
    facets(geo, UP, [(a, -b) for a, b in grow(plate, -0.0022)], 0.0033, (0.0034, 0.0044), ("ShellObsidian", "ShellObsidian", "ShellObsidianLight"), 3, 22, [[(0.0620, -0.0440), (0.0620, -0.1060), (0.1220, -0.1060), (0.1220, -0.0440)], [(0.1500, -0.0560), (0.1500, -0.0900), (0.2700, -0.0900), (0.2700, -0.0560)]], 0.0036, 0.014, 0.05)
    chip_spring(geo, "ShellObsidianMatt", 0.0034)
    geo.decal("obsidra", (-0.0730, 0.0034, 0.2100), Z, X, height=0.0120)
    return (-edge - 0.0003, -0.0202, 0.2150), 0.98, [turning(wheel(r, 11, 0.6, True, "hub_obsidra", direction=-1 if i else 1), z, h, 0.0340) for i, z in enumerate(centres)]


BUILD = {f"gpu_{brand}_{number}": globals()[f"{brand}_{number}"] for brand in ("voltara", "pyrrhon", "boreon", "obsidra") for number in (1, 2, 3, 4)}


def run(folder, wanted):
    for name, build in BUILD.items():
        if wanted(name):
            geo = Geo()
            label, scale, wheels = build(geo)
            part = Part(name)
            part.node("Body", geo)
            for i, (turner, matrix) in enumerate(wheels):
                part.node(f"Fan_{i + 1}", turner, matrix)
            part.empty("Label", label, Z, Y, scale=scale)
            part.export(folder)
