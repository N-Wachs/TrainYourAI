"""Graphics cards: Voltara (blue, classic), Pyrrhon (orange, angular), Boreon (teal, calm and silver). Number = fans.

Origin: surface of the mainboard (x = 0), middle of the PCIe slot (y = 0), inner side of the bracket (z = 0).
The card reaches to -X and +Z, its fans face -Y.
"""
from common import *

BOTTOM = -0.0355
EDGE = {1: 0.1150, 2: 0.1220, 3: 0.1300}
STYLE = {
    "voltara": dict(shell="PlasticBlack", accent="AccentBlue", glow="GlowBlue", plate="AluminiumBlack", trim="AluminiumGrey", blades=11, sweep=0.55, ring=True, wheel="PlasticFan"),
    "pyrrhon": dict(shell="PlasticBlack", accent="AccentOrange", glow="GlowOrange", plate="AluminiumBlack", trim="AccentOrange", blades=9, sweep=0.85, ring=False, wheel="PlasticFan"),
    "boreon": dict(shell="ShellSilver", accent="AccentTeal", glow="GlowTeal", plate="ShellSilver", trim="PlasticBlack", blades=7, sweep=0.4, ring=True, wheel="PlasticFan"),
}


def contour(brand, length, edge):
    """Outline of the fan side in (z, h)."""
    a, b, lo = 0.0045, length, 0.0150
    if brand == "voltara":
        c = 0.010
        return [(a, lo + 0.004), (a + 0.004, lo), (b - 0.022, lo), (b, lo + 0.022), (b, edge - c), (b - c, edge), (a + 0.024, edge), (a + 0.018, edge - 0.0035), (a, edge - 0.0035)]
    if brand == "pyrrhon":
        m = (lo + edge) / 2
        return [(a, lo), (b - 0.030, lo), (b - 0.012, lo + 0.018), (b - 0.012, m - 0.016), (b, m - 0.004), (b, edge - 0.026), (b - 0.026, edge), (length * 0.62, edge), (length * 0.62 - 0.006, edge - 0.005),
                (length * 0.30, edge - 0.005), (length * 0.30 - 0.006, edge), (a, edge)]
    return rounded(a, b, lo, edge, 0.020, 8)


def fascia(brand, fans, length):
    """Outline of the visible long side in (z, y). The gap above it shows the fins."""
    lo, top, mid = -0.0331, 0.0034, -0.0132
    end = length - (0.012 if brand == "voltara" else 0.027 if brand == "pyrrhon" else 0.021)
    if brand == "voltara":
        points = [(0.0290, lo), (end, lo)]
        points += [(end, mid)] if fans == 1 else [(end, top - 0.004), (end - 0.004, top), (end - 0.026, top), (end - 0.038, mid)]
        return points + [(0.056, mid), (0.044, top), (0.0290, top)]
    if brand == "pyrrhon":
        points = [(length * 0.62 + 0.002, lo), (end, lo)]
        points += [(end - 0.006, mid - 0.004), (end - 0.016, mid)] if fans == 1 else [(end - 0.010, top - 0.006), (end - 0.022, top - 0.006), (end - 0.034, mid - 0.004)]
        if fans == 1:
            return [(0.007, lo), (end, lo), (end - 0.008, mid), (0.052, mid), (0.034, top), (0.007, top)]
        return points + [(length * 0.62 + 0.018, mid - 0.004), (length * 0.62 + 0.010, mid + 0.004), (length * 0.62 + 0.002, mid + 0.004)]
    top_edge = mid + 0.001
    return [(0.0260, lo), (end, lo), (end, top_edge - 0.006), (end - 0.002, top_edge - 0.002), (end - 0.006, top_edge), (0.032, top_edge), (0.028, top_edge - 0.002), (0.0260, top_edge - 0.006)]


def ports(geo, style):
    """Slot bracket with display connectors and vents."""
    steel = "Steel"
    back = frame((0, 0, 0), -X, Y)      # local x = h, y = y, z = -Z (outside)
    y0, y1 = -0.0343, 0.0064
    holes = []
    sockets = [("dp", 0.022), ("dp", 0.043), ("dp", 0.064), ("hdmi", 0.0850)]
    for kind, h in sockets:
        w = 0.0166 if kind == "dp" else 0.0152
        holes.append((h - w / 2, h + w / 2, -0.0108, -0.0046))
    for i in range(16):
        h = 0.0165 + i * 0.0052
        holes.append((h, h + 0.0034, -0.0318, -0.0160))
    geo.sheet(back, 0.0008, 0.1140, y0, y1, 0.0010, steel, holes, 0.05)
    geo.sheet(back, -0.0085, 0.0008, y0 + 0.003, y0 + 0.0135, 0.0010, steel, (), 0.05)
    geo.sheet(back, -0.0085, 0.0008, y1 - 0.0135, y1 - 0.003, 0.0010, steel, (), 0.05)
    # Bent tab for the screws
    geo.sheet(frame((-0.1140, 0, 0.0), Z, Y), -0.0118, 0.0, y0, y1, 0.0010, steel, [(-0.0120, -0.0050, -0.0075, -0.0040), (-0.0120, -0.0050, -0.0278, -0.0243)], 0.05)
    geo.push(back)
    for kind, h in sockets:
        w, t = (0.0166, 0.0062) if kind == "dp" else (0.0152, 0.0058)
        y = -0.0077
        a, b = w / 2 - 0.0002, t / 2 - 0.0002
        cut = 0.0022
        shell = [(h - a, y + b), (h - a, y - b), (h + a - cut, y - b), (h + a, y - b + cut), (h + a, y + b)] if kind == "dp" else \
            [(h - a, y + b), (h - a, y - b + cut), (h - a + cut * 0.8, y - b), (h + a - cut * 0.8, y - b), (h + a, y - b + cut), (h + a, y + b)]
        middle = np.array([h, y])
        inner = [tuple(middle + (np.array(q) - middle) * [0.90, 0.80]) for q in shell]
        geo.prism(np.eye(4), shell, -0.0105, 0.0014, "Chrome", [inner], bevel=0.0001, smooth=0)
        geo.quad((h, y, -0.0070), X, Y, w * 0.9, t * 0.8, "SlotDark")
        geo.box((h - w * 0.34, y - 0.0007, -0.0070), (h + w * 0.34, y + 0.0007, 0.0004), "PlasticBlack", 0.0002)
        geo.quad((h, y + 0.00075, -0.003), X, -Z, w * 0.6, 0.006, "Gold")
    geo.pop()


def circuit(geo, length):
    """Circuit board with gold contacts and the parts that are visible in the gap at the side."""
    end = min(length - 0.012, 0.232)
    start = len(geo.p)
    h_box(geo, 0.0015, end, -0.0008, 0.0008, 0.0135, 0.1080, "PcbBlack", 0.0002)
    h_box(geo, 0.0498, 0.0600, -0.0008, 0.0008, 0.0030, 0.0137, "PcbBlack", 0.0002)
    h_box(geo, 0.0622, 0.1352, -0.0008, 0.0008, 0.0030, 0.0137, "PcbBlack", 0.0002)
    h_box(geo, 0.1385, 0.1420, -0.0008, 0.0008, 0.0060, 0.0137, "PcbBlack", 0.0002)
    for i in range(start, len(geo.p)):
        p = geo.p[i]
        geo.uv[i] = np.stack([p[:, 2] / 0.305, 0.5 - p[:, 0] / 0.305], 1)
    for a, b in ((0.0502, 0.0597), (0.0626, 0.1349)):
        count = int((b - a) / 0.0010)
        for i in range(count):
            z = a + (i + 0.5) * (b - a) / count
            for side in (-1, 1):
                geo.quad((-0.0070, side * 0.00085, z), Z, X * side, 0.0007, 0.0068, "Gold")
    # Memory, chokes and capacitors at the outer edge, seen from the side
    rnd = random.Random(3)
    z = 0.030
    while z < end - 0.014:
        if abs(z - L.GPU_POWER_Z) > 0.018:
            kind = rnd.choice("cckm")
            if kind == "c":
                geo.box((-0.1030, -0.0050, z - 0.0034), (-0.0962, -0.0008, z + 0.0034), "Ferrite", 0.0006)
            elif kind == "k":
                for k in (-0.003, 0.003):
                    geo.cylinder((-0.1015, -0.0008, z + k), -Y, 0.0026, 0.0045, "Aluminium", 12)
            else:
                geo.box((-0.1040, -0.0021, z - 0.0045), (-0.0920, -0.0008, z + 0.0045), "Chip", 0.0002)
        z += 0.0105


def cooler(geo, length, edge):
    """Fins, heat pipes and the plate above the chip."""
    lo_h, hi_h, end = 0.0175, edge - 0.0055, length - 0.0140
    blocks = [(0.010, end)] if length < 0.2 else [(0.010, 0.1130), (0.1190, end)] if length < 0.3 else [(0.010, 0.1130), (0.1190, 0.2160), (0.2220, end)]

    def size(z):
        near = abs(z - L.GPU_POWER_Z) < 0.0145
        over = z > 0.236                                  # beyond the circuit board: higher fins, air flows through
        return (-(0.0900 if near else hi_h), -0.0245), (-lo_h, 0.0012 if over else -0.0058)

    for a, b in blocks:
        fins_z(geo, a, b, 0.0023, None, None, skip=size)
    # Dark pocket behind the power connector
    geo.box((-0.0900, -0.0245, L.GPU_POWER_Z - 0.0150), (-0.0912, -0.0012, L.GPU_POWER_Z + 0.0150), "PlasticBlack", 0.0002)
    geo.box((-0.0560, -0.0058, 0.068), (-0.0980, -0.0012, 0.120), "Nickel", 0.0005)
    geo.box((-0.0600, -0.0022, 0.076), (-0.0900, -0.0008, 0.108), "Chip", 0.0002)
    pipes = 4 if length < 0.2 else 5 if length < 0.3 else 6
    for i in range(pipes):
        h = 0.0300 + i * (hi_h - 0.042) / (pipes - 1)
        y = -0.0105
        out = end + 0.0055 + 0.0012 * (i % 2)
        path = [(-h, y, 0.016), (-h, y, end * 0.5), (-h, y, end - 0.001), (-h, y - 0.0022, out - 0.001), (-h, y - 0.0052, out + 0.0008), (-h, y - 0.0082, out - 0.001), (-h, y - 0.0104, end - 0.001), (-h, y - 0.0104, end - 0.05)]
        geo.tube(path, 0.0030, "Nickel", 10, True, 4)


def shroud(geo, brand, fans, length, edge, style, centres, radius):
    down = frame((0, 0, 0), Z, -X)       # local x = z, y = h, z = -y
    outline = contour(brand, length, edge)
    holes = [circle(radius + 0.0012, 56, (z, h)) for z, h in centres]
    geo.prism(down, outline, 0.0331, 0.0355, style["shell"], holes, bevel=0.0009)
    for z, h in centres:                 # funnel around every fan
        m = down @ frame((z, h, 0))
        geo.lathe(m, [(radius + 0.0012, 0.0350), (radius + 0.0012, 0.0255)], style["shell"], 56)
        geo.lathe(m, [(radius + 0.0030, 0.0255), (radius + 0.0030, 0.0334)], style["shell"], 56)
        geo.lathe(m, [(radius + 0.0012, 0.0255), (radius + 0.0030, 0.0255)], style["shell"], 56)
        geo.lathe(m, [(radius + 0.0014, 0.0354), (radius + 0.0018, 0.0359), (radius + 0.0030, 0.0359), (radius + 0.0036, 0.0354)], style["trim"] if brand != "pyrrhon" else style["shell"], 56)
        # Motor plate below the wheel
        geo.cylinder((-h, -0.0246, z), -Y, radius * 0.36, 0.0012, "PlasticBlack", 24)
        for k in range(3):
            a = k * math.tau / 3 + 0.5
            direction = np.array([math.cos(a), 0, math.sin(a)])
            geo.push(frame((-h, -0.0252, z), direction, np.cross(Y, direction)))
            geo.box((radius * 0.3, -0.0022, -0.0008), (radius + 0.002, 0.0022, 0.0006), "PlasticBlack", 0.0003)
            geo.pop()

    side = face_frame()
    lines = fascia(brand, fans, length)
    front = edge - (0.0 if brand != "voltara" else 0.0)
    geo.prism(side, lines, front - 0.0022, front, style["shell"], bevel=0.0008)
    # Wall at the slot side and at the end
    h_box(geo, 0.008, length - 0.026, -0.0331, -0.0200, 0.0152, 0.0168, style["shell"], 0.0004)
    if brand == "boreon":
        geo.prism(frame((0, 0, length - 0.0022), -X, Y), [(0.036, -0.0331), (edge - 0.021, -0.0331), (edge - 0.021, -0.0180), (edge - 0.026, -0.0130), (0.041, -0.0130), (0.036, -0.0180)], -0.0001, 0.0021, style["shell"], bevel=0.0006)
        for z, turn in ((length - 0.0205, 0), (0.0250, 1)):    # round corners next to the long side
            arc = [math.radians(a) for a in ((90, 60, 30, 0) if not turn else (90, 120, 150, 170))]
            p, n = [], []
            for a in arc:
                for y in (-0.0331, -0.0185):
                    p.append((-(edge - 0.0205 + 0.0205 * math.sin(a)), y, z + 0.0205 * math.cos(a)))
                    n.append((-math.sin(a), 0, math.cos(a)))
            geo.add(p, n, [[i, i + 1, i + 3, i + 2] for i in range(0, 6, 2)], style["shell"])
    else:
        geo.prism(frame((0, 0, length - 0.0022), -X, Y), [(0.040, -0.0331), (edge - 0.030, -0.0331), (edge - 0.030, -0.0200), (edge - 0.038, -0.0140), (0.048, -0.0140), (0.040, -0.0200)], 0, 0.0021, style["shell"], bevel=0.0006)

    # Character of the brand on the fan side
    gaps = [((a[0] + b[0]) / 2) for a, b in zip(centres, centres[1:])]
    middle = centres[0][1]
    if brand == "voltara":
        for z in gaps + [centres[-1][0] + radius + 0.010] * (length - centres[-1][0] > radius + 0.014):
            for sign in (-1, 1):
                y1, y2 = middle + sign * 0.030, middle + sign * (min(edge - middle, middle - 0.015) - 0.004)
                w = 0.0045
                geo.prism(down, [(z - w, y1 + sign * 0.006), (z, y1), (z + w, y1 + sign * 0.006), (z + w * 1.6, y2), (z - w * 1.6, y2)], 0.0350, 0.0362, "AluminiumGrey", bevel=0.0005)
                geo.prism(down, [(z - 0.0009, y1 + sign * 0.009), (z + 0.0009, y1 + sign * 0.009), (z + 0.0009, y2 - sign * 0.003), (z - 0.0009, y2 - sign * 0.003)], 0.0360, 0.0366, style["accent"], bevel=0.0002)
    elif brand == "pyrrhon":
        for i, z in enumerate(gaps + [0.011]):
            for sign in (-1, 1):
                limit = edge - 0.007 if sign > 0 else 0.0185
                y1 = middle + sign * 0.022
                geo.prism(down, [(z, y1), (z + 0.006, y1 + sign * 0.012), (z + 0.015, limit), (z + 0.004, limit), (z - 0.003, y1 + sign * 0.014)], 0.0350, 0.0366, "AluminiumGrey" if i % 2 == 0 else style["shell"], bevel=0.0006, smooth=0)
                geo.prism(down, [(z - 0.0045, y1 + sign * 0.015), (z + 0.0025, limit), (z - 0.0010, limit), (z - 0.0070, y1 + sign * 0.017)], 0.0350, 0.0364, style["accent"], bevel=0.0004, smooth=0)
        e = length
        geo.prism(down, [(e - 0.003, (0.015 + edge) / 2), (e - 0.003, edge - 0.030), (e - 0.029, edge - 0.004), (e - 0.034, edge - 0.004), (e - 0.007, edge - 0.032)], 0.0350, 0.0364, style["accent"], bevel=0.0004, smooth=0)
    else:
        for z in gaps:
            for sign in (-1, 1):
                y2 = edge - 0.006 if sign > 0 else 0.0205
                geo.prism(down, rounded(z - 0.0011, z + 0.0011, *sorted((middle + sign * 0.036, y2)), 0.0010, 3), 0.0350, 0.0358, style["accent"], bevel=0.0002)

    # Long side: logo, light, label
    logo_z = {"voltara": 0.072, "pyrrhon": 0.060, "boreon": 0.066}[brand]
    level = -0.0232
    if brand == "voltara":
        strip = (0.060, length - 0.055) if fans > 1 else (0.060, length - 0.020)
        geo.prism(side, [(strip[0], -0.0318), (strip[1], -0.0318), (strip[1] - 0.003, -0.0302), (strip[0] + 0.003, -0.0302)], edge - 0.0003, edge + 0.0005, style["glow"] if fans > 1 else style["accent"], bevel=0.0002)
        geo.prism(side, [(0.0315, -0.0305), (0.043, -0.0305), (0.043, -0.0060), (0.0365, 0.0012), (0.0315, 0.0012)], edge - 0.0002, edge + 0.0007, "AluminiumGrey", bevel=0.0004)
        geo.decal("voltara", (-edge, level + 0.001, logo_z + (0.004 if fans == 1 else 0.012)), Z, Y, height=0.0070 if fans == 1 else 0.0086)
        label = (-edge - 0.0004, level - 0.001, 0.122 if fans == 1 else 0.158 + (fans - 2) * 0.02)
    elif brand == "pyrrhon":
        if fans == 1:
            geo.prism(side, [(0.010, -0.0305), (0.026, -0.0305), (0.034, -0.0150), (0.034, -0.0030), (0.030, 0.0010), (0.010, 0.0010)], edge - 0.0002, edge + 0.0008, style["accent"], bevel=0.0004, smooth=0)
            geo.decal("pyrrhon", (-edge, level, 0.072), Z, Y, height=0.0092)
            label = (-edge - 0.0004, level, 0.124)
        else:
            # Second, set back panel in front of the logo
            inner = edge - 0.0050
            z1 = length * 0.62 - 0.001
            geo.prism(side, [(0.007, -0.0331), (z1, -0.0331), (z1, -0.0135), (0.056, -0.0135), (0.038, 0.0034), (0.007, 0.0034)], inner - 0.0020, inner, style["shell"], bevel=0.0006, smooth=0)
            z0 = length * 0.30 - 0.008
            geo.prism(side, [(0.007, -0.0331), (z0, -0.0331), (z0 - 0.012, -0.0130), (0.050, -0.0130), (0.036, 0.0030), (0.007, 0.0030)], inner - 0.0005, edge, style["shell"], bevel=0.0008, smooth=0)
            geo.prism(side, [(z0 + 0.003, -0.0320), (z0 + 0.007, -0.0320), (z0 - 0.0045, -0.0150), (z0 - 0.0085, -0.0150)], inner, inner + 0.0009, style["glow"], bevel=0.0002, smooth=0)
            geo.prism(side, [(0.010, -0.0305), (0.022, -0.0305), (0.0385, -0.0040), (0.033, 0.0008), (0.010, 0.0008)], edge - 0.0002, edge + 0.0008, style["accent"], bevel=0.0004, smooth=0)
            geo.decal("pyrrhon", (-inner, level - 0.0006, z0 + 0.043), Z, Y, height=0.0092)
            label = (-edge - 0.0004, level - 0.002, length * 0.62 + (0.032 if fans == 2 else 0.050))
            if fans == 2:
                label = (-edge - 0.0004, level - 0.002, length * 0.62 + 0.030)
            geo.prism(side, [(length * 0.62 + 0.004, -0.0318), (length - 0.030, -0.0318), (length - 0.0305, -0.0302), (length * 0.62 + 0.004, -0.0302)], edge - 0.0003, edge + 0.0005, style["glow"], bevel=0.0002)
    else:
        z0, z1 = 0.034, length - 0.029
        geo.prism(side, rounded(z0, z1, -0.0306, -0.0292, 0.0006, 3), edge - 0.0003, edge + 0.0004, style["glow"] if fans > 1 else style["accent"], bevel=0.0002)
        geo.prism(side, rounded(z0, z0 + 0.052, -0.0268, -0.0148, 0.0030, 4), edge - 0.0003, edge + 0.0005, "PlasticGloss", bevel=0.0003)
        geo.decal("boreon", (-edge - 0.0005, -0.0208, z0 + 0.026), Z, Y, height=0.0092)
        label = (-edge - 0.0004, -0.0208, z0 + 0.052 + (0.031 if fans == 1 else 0.045))
    return label


def backplate(geo, brand, fans, length, edge, style):
    up = frame((0, 0, 0), Z, X)          # local x = z, y = x = -h, z = +Y
    z0, z1 = 0.0040, length - 0.0040
    top = -(edge - 0.0030)
    if brand == "voltara":
        outline = [(z0, -0.0150), (z1 - 0.016, -0.0150), (z1, -0.0310), (z1, top + 0.008), (z1 - 0.008, top), (z0, top)]
    elif brand == "pyrrhon":
        outline = [(z0, -0.0150), (z1 - 0.030, -0.0150), (z1 - 0.012, -0.0330), (z1 - 0.012, -0.055), (z1, -0.067), (z1, top + 0.024), (z1 - 0.024, top), (z0, top)]
    else:
        outline = rounded(z0, z1, top, -0.0150, 0.0170, 8)
    holes = []
    # Cut-out around the chip screws and slits for air
    if fans == 3:
        if brand == "boreon":
            for i in range(9):
                z = 0.2440 + i * 0.0066
                holes.append(rounded(z, z + 0.0036, top + 0.014, -0.0280, 0.0017, 4))
        elif brand == "pyrrhon":
            for i in range(7):
                z = 0.2380 + i * 0.0085
                holes.append([(z, -0.0300), (z + 0.0048, -0.0300), (z + 0.0088, -0.0620), (z + 0.0048, top + 0.028), (z, top + 0.028), (z + 0.0040, -0.0620)])
        else:
            for row in range(2):
                for i in range(8):
                    z = 0.2400 + i * 0.0080
                    a, b = ((-0.0620, -0.0290) if row == 0 else (top + 0.013, -0.0690))
                    holes.append([(z, a + 0.002), (z + 0.002, a), (z + 0.0050, a), (z + 0.0050, b - 0.002), (z + 0.0030, b), (z, b)])
    elif fans == 2:
        for i in range(10):
            z = 0.1790 + i * 0.0050
            holes.append([(z, -0.0380), (z + 0.0026, -0.0380), (z + 0.0026, -0.0850), (z, -0.0850)] if brand != "pyrrhon" else [(z, -0.0380), (z + 0.0026, -0.0380), (z + 0.0106, -0.0850), (z + 0.0080, -0.0850)])
    geo.prism(up, outline, 0.0021, 0.0035, style["plate"], holes, bevel=0.0004)
    # Edge that is bent down at the long side
    # Cross shaped spring behind the chip
    cz, ch = 0.092, 0.075
    for sz in (-1, 1):
        for sh in (-1, 1):
            geo.screw((-(ch + sh * 0.0255), 0.0035, cz + sz * 0.0255), Y, 0.0026, "Screw")
    for h, z in ((0.0210, 0.0110), (edge - 0.0095, 0.0110), (0.0210, length * 0.60), (edge - 0.0095, length * 0.52)):
        geo.screw((-h, 0.0035, z), Y, 0.0021, "ScrewBlack")
    geo.prism(up, [(cz - 0.019, -(ch - 0.019)), (cz + 0.019, -(ch - 0.019)), (cz + 0.019, -(ch + 0.019)), (cz - 0.019, -(ch + 0.019))], 0.0034, 0.0040, style["plate"] if brand == "boreon" else "AluminiumGrey", bevel=0.0003)
    geo.decal("serial", (-ch, 0.0040, cz), Z, X, width=0.030)
    name = {"voltara": "voltara", "pyrrhon": "pyrrhon", "boreon": "monolit"}[brand]
    if brand != "boreon":
        geo.decal(name, (-(edge - 0.021), 0.0035, 0.040 if fans == 1 else 0.160), Z, X, height=0.0100)
    if brand == "voltara":
        geo.prism(up, [(0.012, top + 0.0035), (length * 0.45, top + 0.0035), (length * 0.45 - 0.003, top + 0.0062), (0.012, top + 0.0062)], 0.0034, 0.0038, style["accent"], bevel=0.0001)
    if brand == "pyrrhon":
        for k in range(3):
            z = length * 0.22 + k * 0.008
            geo.prism(up, [(z, top + 0.003), (z + 0.004, top + 0.003), (z + 0.018, top + 0.018), (z + 0.014, top + 0.018)], 0.0034, 0.0037, style["accent"], bevel=0.0001, smooth=0)
    if brand == "boreon":
        geo.prism(up, rounded(0.014, length - 0.020, top + 0.0050, top + 0.0062, 0.0005, 3), 0.0034, 0.0037, style["accent"], bevel=0.0001)


def build(brand, fans):
    style, length, edge = STYLE[brand], L.GPU_LENGTH[fans], EDGE[fans]
    geo = Geo()
    ports(geo, style)
    circuit(geo, length)
    cooler(geo, length, edge)
    radius = {1: 0.0445, 2: 0.0490, 3: 0.0468}[fans]
    middle = (0.0150 + edge) / 2
    if fans == 1:
        centres = [(0.0900, middle)]
    else:
        first, last = 0.0085 + radius + 0.0020, length - radius - (0.0125 if brand == "pyrrhon" else 0.0075)
        centres = [(first + (last - first) * i / (fans - 1), middle) for i in range(fans)]
    label = shroud(geo, brand, fans, length, edge, style, centres, radius)
    backplate(geo, brand, fans, length, edge, style)
    power_socket(geo, frame((-(L.GPU_POWER_H - 0.012), -0.0062, L.GPU_POWER_Z), Z, Y), 4, 2, 0.012)
    part = Part(f"gpu_{brand}_{fans}")
    body = part.node("Body", geo)
    for i, (z, h) in enumerate(centres):
        wheel = Geo()
        fan_wheel(wheel, radius, radius * 0.36, 0.0088, style["blades"], style["wheel"], 42, 25, style["sweep"], style["ring"], "hub_" + brand,
                  direction=-1 if i == 1 else 1, stations=6, chord_steps=4, thickness=0.0009)
        part.node(f"Fan_{i + 1}", wheel, frame((-h, -0.0300, z), X, -Y))
    part.empty("Label", label, Z, Y)
    part.export(OUT)


OUT = None


def run(folder, wanted):
    global OUT
    OUT = folder
    for brand in STYLE:
        for fans in (1, 2, 3):
            if wanted(f"gpu_{brand}_{fans}"):
                build(brand, fans)
