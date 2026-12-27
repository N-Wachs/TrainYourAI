"""CPUs, coolers, memory, SSDs and power supplies. All of them are written in the position in which they sit in the PC."""
from common import *


# ---------------------------------------------------------------- CPU
# Origin: middle of the lower side, lies on the socket. The upper side faces -X.

def cpu(name):
    geo = Geo()
    h_box(geo, -0.0225, 0.0225, -0.0225, 0.0225, 0, 0.0012, "Substrate", 0.0002)
    f = face_frame()
    a, b = 0.0180, 0.0158
    if name == "corvex":
        lower = [(-a, -b), (-b, -b), (-b, -a), (b, -a), (b, -b), (a, -b), (a, b), (b, b), (b, a), (-b, a), (-b, b), (-a, b)]
        geo.prism(f, lower, 0.0012, 0.0024, "Nickel", bevel=0.0003, smooth=0)
        geo.prism(f, rounded(-b, b, -b, b, 0.0010, 3), 0.0022, 0.0034, "Nickel", bevel=0.0005)
    else:
        geo.prism(f, rounded(-a, a, -a, a, 0.0030, 5), 0.0012, 0.0022, "Nickel", bevel=0.0003)
        geo.prism(f, [(-0.0165, -0.0120), (-0.0120, -0.0165), (0.0165, -0.0165), (0.0165, 0.0120), (0.0120, 0.0165), (-0.0165, 0.0165)], 0.0020, 0.0034, "Nickel", bevel=0.0005, smooth=0)
    geo.decal(name, (-0.0034, 0.0085, -0.0010), Z, Y, height=0.0042)
    geo.push(f)
    geo.quad((-0.0100, -0.0110, 0.00345), X, Y, 0.0034, 0.0034, "CapMark")
    geo.add([(-0.0218, -0.0218, 0.00125), (-0.0190, -0.0218, 0.00125), (-0.0218, -0.0190, 0.00125)], [(0, 0, 1)] * 3, [[0, 1, 2]], "Gold")
    geo.pop()
    tiny_parts(geo, (-0.0215, 0.0215, 0.0192, 0.0212), 14, 3, (), 0.0012)
    tiny_parts(geo, (-0.0215, 0.0215, -0.0212, -0.0192), 14, 4, (), 0.0012)
    for i in range(21):                       # contacts on the lower side
        for j in range(21):
            geo.quad((0.00005, (j - 10) * 0.0019, (i - 10) * 0.0019), Y, Z, 0.0011, 0.0011, "Gold")
    part = Part(f"cpu_{name}")
    part.node("Body", geo)
    part.empty("Label", (-0.00345, -0.0010, 0), Z, Y)
    part.export(OUT, distance=0.01)


# ---------------------------------------------------------------- coolers
# Origin: middle of the contact plate, lies on the CPU. The cooler reaches to -X, the fan blows to the back (-Z).

def mounting(geo, height=0.004):
    """Steel bracket with four spring screws around the socket."""
    f = face_frame()
    for side in (-1, 1):
        geo.prism(f, rounded(-0.0420, 0.0420, side * 0.0375 - 0.0045, side * 0.0375 + 0.0045, 0.0044, 5), height, height + 0.0018, "Steel", bevel=0.0003)
        for z in (-0.0375, 0.0375):
            geo.cylinder((0.0090, side * 0.0375, z), -X, 0.0024, 0.0130, "Screw", 12)
            coil = [(-(height + 0.0018) - 0.0062 * t, side * 0.0375 + 0.0033 * math.cos(t * 5 * math.tau), z + 0.0033 * math.sin(t * 5 * math.tau)) for t in np.linspace(0, 1, 46)]
            geo.tube(coil, 0.00035, "Chrome", 5)
            geo.screw((-(height + 0.0080), side * 0.0375, z), -X, 0.0040, "Screw", 0.0030)


def cooler_brrr():
    geo = Geo()
    # Contact plate and lower block
    h_box(geo, -0.0200, 0.0200, -0.0200, 0.0200, 0, 0.0030, "Copper", 0.0004)
    h_box(geo, -0.0195, 0.0195, -0.0225, 0.0225, 0.0028, 0.0150, "Aluminium", 0.0008)
    for i in range(6):
        h_box(geo, -0.0195, 0.0195, -0.0205 + i * 0.0075, -0.0170 + i * 0.0075, 0.0145, 0.0215, "Aluminium", 0.0004)
    mounting(geo, 0.0065)
    # Heat pipes: through the base, bent outwards, up through the fins
    first, last = 0.0360, 0.1385
    spread = (0.0460, 0.0300, 0.0520, 0.0350)
    for i in range(5):
        z = -0.0150 + i * 0.0075
        wide = 0.0500 if i % 2 == 0 else 0.0340
        pull = z * 1.15
        path = [(-(last + 0.0035), -wide, pull), (-0.0900, -wide, pull), (-0.0400, -wide, pull), (-0.0260, -wide * 0.93, pull), (-0.0110, -wide * 0.62, z), (-0.0072, -0.0200, z), (-0.0072, 0, z),
                (-0.0072, 0.0200, z), (-0.0110, wide * 0.62, z), (-0.0260, wide * 0.93, pull), (-0.0400, wide, pull), (-0.0900, wide, pull), (-(last + 0.0035), wide, pull)]
        geo.tube(path, 0.0030, "Nickel", 10, True, 4)
        for side in (-1, 1):
            geo.lathe(frame_axis((-(last + 0.0030), side * wide, pull), -X), [(0.0030, 0), (0.0030, 0.0008), (0.0014, 0.0030), (0, 0.0034)], "Nickel", 10, 60)
    # Fins with cut corners and a wavy front
    f = face_frame()
    half, depth = 0.0600, 0.0255
    outline = [(-depth, -half + 0.008), (-depth + 0.006, -half), (depth - 0.006, -half), (depth, -half + 0.006)]
    for k in range(4):
        y = -half + 0.012 + k * 0.0266
        outline += [(depth, y), (depth - 0.0045, y + 0.0070), (depth - 0.0045, y + 0.0090), (depth, y + 0.0160)]
    outline += [(depth, half - 0.006), (depth - 0.006, half), (-depth + 0.006, half), (-depth, half - 0.008)]
    for k in range(3):
        y = half - 0.022 - k * 0.0310
        outline += [(-depth, y), (-depth + 0.0060, y - 0.0080), (-depth, y - 0.0160)]
    count = 44
    for i in range(count):
        h = first + (last - first) * i / (count - 1)
        geo.prism(f, outline, h, h + 0.0004, "Aluminium", bevel=0, smooth=0)
        for side in (-1, 1):                 # folded edges at both ends
            geo.box((-(h + 0.0022), side * half - side * 0.0004, -0.0120), (-h, side * half, 0.0120), "Aluminium", 0)
    cover = rounded(-depth - 0.0010, depth + 0.0010, -half - 0.0010, half + 0.0010, 0.0050, 5)
    cut = [circle(0.0036, 14, (z, y)) for i in range(5) for z, y in [((-0.0150 + i * 0.0075) * 1.15, s * (0.0500 if i % 2 == 0 else 0.0340)) for s in (-1, 1)]]
    geo.prism(f, cover, last + 0.0012, last + 0.0030, "AluminiumBlack", cut, bevel=0.0006)
    geo.prism(f, rounded(-0.0190, 0.0190, -0.0270, 0.0270, 0.0025, 4), last + 0.0029, last + 0.0036, "AluminiumGrey", bevel=0.0003)
    geo.decal("brrr", (-(last + 0.0036), 0.0125, 0), Z, Y, height=0.0100)
    part = Part("cooler_brrr")
    # Fan in front of the fins
    middle = (-0.0850, 0, depth + 0.0135)
    wheel, matrix = case_fan(geo, frame(middle, -X, Y), 0.120, 0.025, "PlasticBlack")
    for side in (-1, 1):                       # wire clips
        for end in (-1, 1):
            y, x = side * 0.0520, middle[0]
            geo.tube([(x - end * 0.0525, y, depth + 0.0262), (x - end * 0.0500, side * 0.0598, depth + 0.0262), (x - end * 0.0400, side * 0.0612, depth + 0.012), (x - end * 0.0300, side * 0.0610, 0.004), (x, side * 0.0606, 0.0010)], 0.0007, "Chrome", 6, True, 4)
    part.node("Body", geo)
    part.node("Fan_1", wheel, matrix)
    part.empty("Label", (-(last + 0.0038), -0.0100, 0), Z, Y)
    part.export(OUT)


def cooler_zephyrine():
    """Water cooling. The radiator hangs at the place of the rear fan (hide the rear fan of the case, see PartMaterials.FitCase)."""
    geo = Geo()
    # Zero of the board in the coordinates of this part
    board_x = L.SOCKET_H + L.CPU_H
    rear = -L.CPU_Z
    # Pump
    h_box(geo, -0.0230, 0.0230, -0.0230, 0.0230, 0, 0.0028, "Copper", 0.0004)
    mounting(geo, 0.0045)
    geo.lathe(face_frame(), [(0.0300, 0.0028), (0.0320, 0.0040), (0.0320, 0.0120), (0.0310, 0.0126), (0.0310, 0.0142), (0.0325, 0.0150), (0.0325, 0.0365), (0.0310, 0.0385), (0.0285, 0.0390)], "PlasticBlack", 48, 40)
    geo.lathe(face_frame(), [(0.0285, 0.0390), (0.0285, 0.0384), (0.0262, 0.0384), (0.0262, 0.0390)], "GlowTeal", 48, 40)
    geo.lathe(face_frame(), [(0.0262, 0.0390), (0.0255, 0.0395), (0, 0.0395)], "PlasticGloss", 48, 40)
    geo.decal("zephyrine", (-0.0396, 0.0085, 0), Z, Y, width=0.0360)
    for k in range(24):
        a = k * math.tau / 24
        d = np.array([0, math.sin(a), math.cos(a)])
        geo.push(frame(d * 0.0322, -X, np.cross(d, -X)))
        geo.box((0.0170, -0.0012, 0), (0.0340, 0.0012, 0.0008), "PlasticBlack", 0.0002)
        geo.pop()
    # Radiator at the rear wall, fan in front of it
    middle_y = L.REAR_FAN_Y - L.CPU_Y
    middle_x = board_x - L.REAR_FAN_H
    z0, z1 = rear + 0.0010, rear + 0.0280
    mid = (z0 + z1) / 2
    x0, x1 = middle_x - 0.0600, middle_x + 0.0600
    lo, hi = middle_y - 0.0580, middle_y + 0.0580
    for side, face in ((1, z1 - 0.0045), (-1, z0 + 0.0045)):
        geo.push(frame((middle_x, middle_y, face), X * side, Y))
        geo.quad((0, 0, 0), X, Y, 0.1080, hi - lo, "RadiatorCore")
        geo.pop()
    for a, b in ((x0, x0 + 0.0060), (x1 - 0.0060, x1)):
        geo.box((a, lo - 0.002, z0), (b, hi + 0.002, z1), "PaintBlack", 0.0010)
    for a, b in ((z0, z0 + 0.0012), (z1 - 0.0012, z1)):   # frame of the core
        for q, w in ((lo - 0.001, lo + 0.0050), (hi - 0.0050, hi + 0.001)):
            geo.box((x0 + 0.003, q, a), (x1 - 0.003, w, b), "PaintBlack", 0.0004)
    top, low = middle_y + 0.0755, middle_y - 0.0815
    geo.box((x0, hi, z0), (x1, top, z1), "PaintBlack", 0.0030)
    geo.box((x0, low, z0), (x1, lo, z1), "PaintBlack", 0.0030)
    # Hoses from the lower tank to the pump
    for i, x in enumerate((middle_x + 0.018, middle_x - 0.012)):
        geo.cylinder((x, low + 0.0110, z1 - 0.0005), Z, 0.0078, 0.0090, "Nickel", 20, 0.0006)
        geo.cylinder((x, low + 0.0110, z1 + 0.0080), Z, 0.0070, 0.0060, "PlasticBlack", 20, 0.0006)
        end_y = -0.0095 - 0.0165 * (1 - i)
        out = 0.030 + 0.018 * i
        start = np.array([x, low + 0.0110, z1 + 0.010])
        goal = np.array([-0.0250, end_y - 0.004, 0.0300])
        path = [start, start + [-0.002, 0.001, 0.024], (x * 0.86 - 0.004, low + 0.012 + 0.006 * i, rear + 0.082 + 0.004 * i), (-0.0560 - 0.012 * i, low + 0.022 + 0.008 * i, 0.028 + 0.012 * i), (-0.0420 - 0.012 * i, end_y - 0.022, 0.0560 + 0.010 * i), (-0.0290 - 0.002 * i, end_y - 0.004, 0.0480 + 0.008 * i), goal]
        geo.tube(path, 0.0056, "SleeveBlack", 14, False, 9)
        geo.cylinder(goal + [0, 0, 0.0105], -Z, 0.0068, 0.0130, "PlasticBlack", 18, 0.0008)
    part = Part("cooler_zephyrine")
    wheel, matrix = case_fan(geo, frame((middle_x, middle_y, z1 + 0.0131), -X, Y), 0.120, 0.025, "PlasticBlack", light="GlowTeal", wheel_mat="PlasticFanGrey")
    part.node("Body", geo)
    part.node("Fan_1", wheel, matrix)
    part.empty("Label", (-0.0396, -0.0060, 0), Z, Y)
    part.export(OUT)


# ---------------------------------------------------------------- memory
# Origin: board surface between the two slots, middle of the length. Two sticks in slot 2 and 4.

def ram(name):
    geo = Geo()
    f = face_frame()
    gap = L.RAM_Z[3] - L.RAM_Z[1]
    for number, z in enumerate((0.0, gap)):
        start = len(geo.p)
        half = 0.06665
        top = 0.0345
        h_box(geo, z - 0.0006, z + 0.0006, -half, half, 0.0080, top, "PcbGreen" if name == "memento" else "PcbBlack", 0.0002)
        h_box(geo, z - 0.0006, z + 0.0006, -half + 0.0025, -0.0068, 0.0036, 0.0081, "PcbGreen" if name == "memento" else "PcbBlack", 0.0002)
        h_box(geo, z - 0.0006, z + 0.0006, -0.0040, half - 0.0025, 0.0036, 0.0081, "PcbGreen" if name == "memento" else "PcbBlack", 0.0002)
        for i in range(start, len(geo.p)):
            p = geo.p[i]
            geo.uv[i] = np.stack([(0.2480 - p[:, 0]) / 0.305, 0.5 + p[:, 1] / 0.305], 1)
        for i in range(62):
            y = -half + 0.0040 + i * (2 * half - 0.008) / 61
            if not -0.0075 < y < -0.0033:
                for side in (-1, 1):
                    geo.quad((-0.0060, y, z + side * 0.00064), Y, -X * side, 0.0013, 0.0046, "Gold")
        if name == "memento":
            for side in (-1, 1):
                for i in range(8):
                    y = -half + 0.0125 + i * 0.0145 + (0.0065 if i > 3 else 0)
                    geo.box((-0.0290, y - 0.0052, z + side * 0.0006), (-0.0165, y + 0.0052, z + side * 0.0016), "Chip", 0.0002)
                for i in range(26):
                    y = -half + 0.008 + i * 0.0048
                    geo.box((-0.0125, y - 0.0005, z + side * 0.0006), (-0.0113, y + 0.0005, z + side * 0.0011), "Ceramic", 0)
            geo.decal("ram_memento", (-0.0230, 0.0180, z + 0.0016), Y, X * -1, width=0.0520)
        else:
            for side in (-1, 1):
                plate = [(-half - 0.0005, 0.0100), (-half + 0.020, 0.0100), (-half + 0.024, 0.0125), (half - 0.024, 0.0125), (half - 0.020, 0.0100), (half + 0.0005, 0.0100), (half + 0.0005, 0.0370), (half - 0.0060, 0.0405),
                         (0.0250, 0.0405), (0.0190, 0.0370), (-0.0190, 0.0370), (-0.0250, 0.0405), (-half + 0.0060, 0.0405), (-half - 0.0005, 0.0370)]
                m = frame((0, 0, z + side * 0.0007), Y, -X) if side > 0 else frame((0, 0, z - 0.0007), Y, -X) @ np.diag([1, 1, -1, 1.0])
                geo.prism(m, plate, 0, 0.0022, "AluminiumBlack", bevel=0.0006, smooth=0)
                for k in range(5):
                    a = 0.030 + k * 0.0055
                    for s in (-1, 1):
                        geo.prism(m, [(s * a, 0.0150), (s * (a + 0.0022), 0.0150), (s * (a + 0.0102), 0.0350), (s * (a + 0.0080), 0.0350)], 0.0020, 0.0027, "AluminiumGrey", bevel=0.0002, smooth=0)
                if side > 0:
                    geo.push(m)
                    geo.decal("hippocamp", (0, 0.0250, 0.0022), X, Y, width=0.044)
                    geo.pop()
            bar = [(-half + 0.0040, 0.0330), (half - 0.0040, 0.0330), (half - 0.0040, 0.0412), (half - 0.0080, 0.0432), (0.0250, 0.0432), (0.0185, 0.0395), (-0.0185, 0.0395), (-0.0250, 0.0432), (-half + 0.0080, 0.0432), (-half + 0.0040, 0.0412)]
            geo.prism(frame((0, 0, z - 0.0017), Y, -X), bar, 0, 0.0034, "GlowViolet", bevel=0.0006, smooth=0)
    part = Part(f"ram_{name}")
    part.node("Body", geo)
    if name == "memento":
        part.empty("Label", (-0.0230, -0.0350, gap + 0.0018), Y, -X)
    else:
        part.empty("Label", (-0.0180, 0, gap + 0.0031), Y, -X)
    part.export(OUT, distance=0.02)


# ---------------------------------------------------------------- SSD
# Origin: middle of the back side, the label faces -X, the connector is at the lower end (-Y).

def ssd(name):
    geo = Geo()
    f = face_frame()
    w, h = 0.0350, 0.0500
    connector = []
    if name == "attik":
        geo.prism(f, rounded(-w, w, -h, h, 0.0030, 5), 0, 0.0042, "AluminiumGrey", bevel=0.0005)
        geo.prism(f, rounded(-w, w, -h, h, 0.0030, 5), 0.0044, 0.0070, "AluminiumBlack", bevel=0.0007)
        geo.decal("ssd_attik", (-0.0070, 0.0050, 0), Z, Y, height=0.0800)
        for sz in (-1, 1):
            for sy in (-1, 1):
                geo.screw((-0.0070, sy * 0.0465, sz * 0.0315), -X, 0.0014, "ScrewBlack")
        label = (-0.0073, 0.0015, 0)
        depth = 0.0070
    else:
        geo.prism(f, rounded(-w, w, -h, h, 0.0020, 4), 0, 0.0036, "AluminiumBlack", bevel=0.0005)
        for i in range(13):
            z = -w + 0.0016 + i * (2 * w - 0.0032 - 0.0018) / 12
            top = 0.0105
            y1 = 0.0480
            segments = ((-0.0480, -0.0300), (0.0085, y1)) if 1 <= i <= 11 else ((-0.0480, y1),)
            for a, b in segments:
                h_box(geo, z, z + 0.0018, a, b, 0.0030, top, "AluminiumBlack", 0.0004)
        h_box(geo, -0.0290, 0.0290, -0.0285, 0.0070, 0.0030, 0.0095, "AluminiumGrey", 0.0008)
        geo.decal("hoardr", (-0.0095, -0.0020, 0), Z, Y, height=0.0110)
        label = (-0.0097, -0.0190, 0)
        depth = 0.0105
    # Connector: opening at the lower edge
    h_box(geo, -0.0230, 0.0110, -h - 0.0001, -h + 0.0040, 0.0008, 0.0050, "PlasticBlack", 0.0002)
    geo.quad((-0.0029, -h - 0.0002, -0.0060), Z, -X * -1, 0.0325, 0.0036, "SlotDark")
    for a, b in ((-0.0215, -0.0005), (0.0025, 0.0095)):
        h_box(geo, a, b, -h - 0.0004, -h + 0.001, 0.0024, 0.0034, "PlasticBlack", 0.0001)
        for i in range(int((b - a) / 0.00127)):
            z = a + 0.0006 + i * 0.00127
            geo.quad((-0.00342, -h - 0.0001, z), Z, Y, 0.0008, 0.0008, "Gold")
    part = Part(f"ssd_{name}")
    part.node("Body", geo)
    part.empty("Label", label, Z, Y)
    part.export(OUT, distance=0.02)


# ---------------------------------------------------------------- power supply
# Origin: middle of the lower rear edge. 150 x 86 x 140 mm, the fan faces down, the sticker to the open side (-X), sockets to the front.

PSU_SOCKETS = {                     # (x, y of the middle, columns, rows), columns along X
    "board": (0.0330, 0.0640, 12, 2),
    "cpu": (-0.0180, 0.0640, 4, 2),
    "gpu1": (-0.0470, 0.0640, 4, 2),
    "gpu2": (-0.0470, 0.0440, 4, 2),
    "gpu3": (-0.0180, 0.0440, 4, 2),
    "gpu4": (0.0110, 0.0440, 4, 2),
    "drive": (0.0420, 0.0440, 6, 1),
}
PSU_DEPTH = 0.140


def psu(name):
    geo = Geo()
    w, h, d = 0.0750, 0.0860, PSU_DEPTH
    fancy = name == "steadfast"
    paint = "PaintBlack" if fancy else "Steel"
    t = 0.0010
    # Shell from two bent sheets
    hole = 0.0620
    fan_z = 0.0700
    down = frame((0, 0, 0), Z, X)            # normal = Y
    ring = circle(hole, 56, (fan_z, 0))
    geo.prism(frame((0, 0, 0), Z, X), rounded(0.0003, d - 0.0003, -w, w, 0.0008, 2), 0, t, paint, [ring], bevel=0.0003)
    geo.prism(frame((0, h - t, 0), Z, X), rounded(0.0003, d - 0.0003, -w, w, 0.0008, 2), 0, t, paint, bevel=0.0003)
    for side in (-1, 1):
        x = side * w
        geo.sheet(frame((x if side < 0 else x - t, 0, 0), Y, Z), 0.0004, h - 0.0004, 0.0004, d - 0.0004, t, paint, (), 0.012)
        # Fold of the second sheet
        geo.box((x + side * 0.0004 - side * 0.0010, 0.0560, 0.0006), (x + side * 0.0006, 0.0564, d - 0.0006), "SlotDark", 0)
        for z in (0.0120, d - 0.0120):
            geo.screw((x, 0.0760, z), X * side, 0.0028, "ScrewBlack" if fancy else "Screw")
    # Fan with wire grille below
    geo.box((-w + 0.002, 0.030, 0.002), (w - 0.002, 0.0305, d - 0.002), "SlotDark", 0)
    geo.lathe(frame((0, 0, fan_z), Z, X), [(hole + 0.0005, 0.0010), (hole + 0.0005, 0.0260)], "PlasticBlack", 48)
    wire = "ScrewBlack" if fancy else "Chrome"
    for k in range(7):
        r = 0.0130 + k * 0.0080
        geo.tube([(r * math.sin(a), -0.0003, fan_z + r * math.cos(a)) for a in np.linspace(0, math.tau, 41)], 0.0008, wire, 6)
    for k in range(4):
        a = math.radians(45 + 90 * k)
        c = np.array([math.sin(a), 0, math.cos(a)])
        geo.tube([(0, 0.0006, fan_z) + c * 0.0110, (0, 0.0006, fan_z) + c * 0.0610, (0, 0.0006, fan_z) + c * 0.0740], 0.0009, wire, 6, True)
        geo.screw((0, 0.0, fan_z) + c * 0.0740, -Y, 0.0030, "ScrewBlack" if fancy else "Screw")
    geo.cylinder((0, -0.0002, fan_z), Y, 0.0120, 0.0010, paint, 28)
    # Rear side with holes, power inlet and switch
    back = frame((0, 0, t), -X, Y)            # normal = -Z
    openings = [(-0.0700, 0.0250, 0.0070, 0.0790), (0.0310, 0.0690, 0.0080, 0.0400), (0.0400, 0.0610, 0.0500, 0.0680)]
    geo.sheet(back, -w, w, 0, h, t, paint, openings, 0.03)
    geo.push(back)
    geo.quad((-0.0225, 0.0430, 0.0006), X, Y, 0.0950, 0.0720, "HolesBlack" if fancy else "HolesSteel")
    geo.quad((-0.0225, 0.0430, -0.0100), X, Y, 0.0950, 0.0720, "SlotDark")
    inlet = [(0.0320, 0.0090), (0.0680, 0.0090), (0.0680, 0.0330), (0.0630, 0.0390), (0.0370, 0.0390), (0.0320, 0.0330)]
    inner = [(0.0365, 0.0130), (0.0635, 0.0130), (0.0635, 0.0310), (0.0600, 0.0350), (0.0400, 0.0350), (0.0365, 0.0310)]
    geo.prism(np.eye(4), inlet, -0.0160, 0.0022, "PlasticBlack", [inner], bevel=0.0006, smooth=0)
    geo.quad((0.0500, 0.0240, -0.0140), X, Y, 0.0300, 0.0240, "SlotDark")
    for px, py in ((0.0430, 0.0210), (0.0570, 0.0210), (0.0500, 0.0275)):
        geo.box((px - 0.0008, py - 0.0025, -0.0140), (px + 0.0008, py + 0.0025, 0.0004), "Chrome", 0.0002)
    geo.prism(np.eye(4), rounded(0.0400, 0.0610, 0.0500, 0.0680, 0.0010, 2), -0.0050, 0.0016, "PlasticBlack", [rounded(0.0420, 0.0590, 0.0520, 0.0660, 0.0006, 2)], bevel=0.0004)
    geo.push(frame((0.0505, 0.0590, 0.0004)) @ frame((0, 0, 0), X, (0, 0.99, 0.12)))
    geo.box((-0.0083, -0.0068, -0.0040), (0.0083, 0.0068, 0.0014), "PlasticBlack", 0.0008)
    geo.box((-0.0006, 0.0018, 0.0013), (0.0006, 0.0050, 0.00150), "CapMark" if False else "Frosted", 0)
    geo.ring((0, -0.0032, 0.0012), Z, 0.0012, 0.0018, 0.0003, "Frosted", 14, 0)
    geo.pop()
    for px, py in ((-0.0690, 0.0800), (0.0690, 0.0800), (0.0690, 0.0160 - 0.0100), (-0.0690, 0.0060)):
        geo.screw((px, py, t), Z, 0.0034, "ScrewBlack")
    geo.pop()
    # Front side with sockets for the cables
    geo.sheet(frame((0, 0, d - t), X, Y), -w, w, 0, h, t, paint, (), 0.012)
    for key, (x, y, columns, rows) in PSU_SOCKETS.items():
        power_socket(geo, frame((x, y, d - 0.0004), X, Y), columns, rows, 0.0062)
    for k in range(9):                         # slits below the sockets
        geo.prism(frame((-0.0560 + k * 0.0140, 0.0200, d - 0.00005), X, Y), rounded(-0.0050, 0.0050, -0.0012, 0.0012, 0.0011, 4), 0, 0.0001, "SlotDark", bevel=0)
    side = -w
    if fancy:
        geo.prism(face_frame(w), rounded(0.0080, d - 0.0080, 0.0090, 0.0780, 0.0030, 4), 0, 0.0008, "AluminiumBlack", bevel=0.0003)
        geo.prism(face_frame(w), [(0.0980, 0.0095), (0.1040, 0.0095), (0.1240, 0.0775), (0.1180, 0.0775)], 0.0006, 0.0012, "AccentBlue", bevel=0.0002, smooth=0)
        geo.decal("steadfast", (side - 0.0008, 0.0570, 0.0560), Z, Y, height=0.0105)
        geo.decal("tier", (side - 0.0008, 0.0180, 0.0480), Z, Y, height=0.0042)
        label = (side - 0.0009, 0.0370, 0.0540)
        geo.decal("psu_steadfast", (0, h, 0.0700), -X, Z, width=0.1050)
    else:
        geo.decal("psu_ohmage", (side, 0.0470, 0.0560), Z, Y, width=0.0980)
        geo.decal("qc", (side, 0.0200, 0.1230), Z, Y, width=0.0130)
        geo.decal("warning", (side, 0.0640, 0.1220), Z, Y, width=0.0260)
        label = (side - 0.0003, 0.0130, 0.0560)
    part = Part(f"psu_{name}")
    wheel = Geo()
    fan_wheel(wheel, 0.0600, 0.0190, 0.0150, 9, "PlasticFan", 44, 24, 0.5)
    part.node("Body", geo)
    part.node("Fan_1", wheel, frame((0, 0.0140, fan_z), X, -Y))
    part.empty("Label", label, Z, Y)
    part.export(OUT, distance=0.03)


OUT = None


def run(folder, wanted):
    global OUT
    OUT = folder
    for kind, names, build in (("cpu", ("corvex", "quillon"), cpu), ("ram", ("memento", "hippocamp"), ram), ("ssd", ("attik", "hoardr"), ssd), ("psu", ("ohmage", "steadfast"), psu)):
        for name in names:
            if wanted(f"{kind}_{name}"):
                build(name)
    if wanted("cooler_brrr"):
        cooler_brrr()
    if wanted("cooler_zephyrine"):
        cooler_zephyrine()
