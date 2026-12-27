"""CPU coolers: Brrr (metal, air) and Zephyrine (water). All of them are written in the position in which they sit in the PC.

Generation 1: small and simple, 2: tower or closed water cooling, 3: double tower or thick radiator with a display.
"""
from common import *

# Origin: middle of the contact plate, lies on the CPU. The cooler reaches to -X, the fan blows to the back (-Z).

def mounting(geo, height=0.004):
    """Steel bracket with four spring screws around the socket."""
    f = face_frame()
    for side in (-1, 1):
        for z in (-0.0150, 0.0150):          # arms to the block in the middle
            geo.prism(f, [(z - 0.0040, side * 0.0200), (z + 0.0040, side * 0.0200), (z + 0.0055, side * 0.0360), (z - 0.0055, side * 0.0360)], height + 0.0001, height + 0.0016, "Steel", bevel=0.0002, smooth=0)
        geo.prism(f, rounded(-0.0420, 0.0420, side * 0.0375 - 0.0045, side * 0.0375 + 0.0045, 0.0044, 5), height, height + 0.0018, "Steel", bevel=0.0003)
        for z in (-0.0375, 0.0375):
            geo.cylinder((0.0090, side * 0.0375, z), -X, 0.0024, 0.0130, "Screw", 12)
            coil = [(-(height + 0.0018) - 0.0062 * t, side * 0.0375 + 0.0033 * math.cos(t * 5 * math.tau), z + 0.0033 * math.sin(t * 5 * math.tau)) for t in np.linspace(0, 1, 41)]
            geo.tube(coil, 0.00035, "Chrome", 4)
            geo.screw((-(height + 0.0080), side * 0.0375, z), -X, 0.0040, "Screw", 0.0030)


def brrr_2():
    """One tower of thin fins with five heat pipes."""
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
    part = Part("cooler_brrr_2")
    # Fan in front of the fins
    middle = (-0.0850, 0, depth + 0.0135)
    wheel, matrix = case_fan(geo, frame(middle, -X, Y), 0.120, 0.025, "PlasticBlack")
    for side in (-1, 1):                       # wire clips
        for end in (-1, 1):
            y, x = side * 0.0520, middle[0]
            geo.tube([(x - end * 0.0525, y, depth + 0.0262), (x - end * 0.0500, side * 0.0598, depth + 0.0262), (x - end * 0.0400, side * 0.0612, depth + 0.012), (x - end * 0.0300, side * 0.0610, 0.004), (x, side * 0.0606, 0.0010)], 0.0007, "Chrome", 6, True, 4)
    part.node("Body", geo)
    part.node("Fan_1", wheel, matrix)
    part.empty("Label", (-(last + 0.0038), -0.0100, 0), Z, Y, scale=0.72)
    part.export(OUT)


def zephyrine_2():
    """Closed water cooling. The radiator hangs at the place of the rear fan (hide the rear fan of the case, see PartMaterials.FitCase)."""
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
    part = Part("cooler_zephyrine_2")
    wheel, matrix = case_fan(geo, frame((middle_x, middle_y, z1 + 0.0131), -X, Y), 0.120, 0.025, "PlasticBlack", light="GlowTeal", wheel_mat="PlasticFanGrey")
    part.node("Body", geo)
    part.node("Fan_1", wheel, matrix)
    part.empty("Label", (-0.0396, -0.0060, 0), Z, Y, scale=0.66)
    part.export(OUT)


def brrr_1():
    """Small aluminium block, a fan blows from above."""
    geo = Geo()
    f = face_frame()
    h_box(geo, -0.0330, 0.0330, -0.0330, 0.0330, 0, 0.0070, "Aluminium", 0.0006)
    count = 17
    for i in range(count):
        z = -0.0330 + i * (0.0660 - 0.0014) / (count - 1)
        cut = abs(z) < 0.0300                 # gap across the fins for the steel clip
        for a, b in (((-0.0330, -0.0048), (0.0048, 0.0330)) if cut else ((-0.0330, 0.0330),)):
            h_box(geo, z, z + 0.0014, a, b, 0.0066, 0.0330, "Aluminium", 0.0002, 0.012)
    # Steel clip over the block, plastic legs with push pins to the four holes of the board
    h_box(geo, -0.0400, 0.0400, -0.0036, 0.0036, 0.0074, 0.0088, "Steel", 0.0004)
    for sz in (-1, 1):
        h_box(geo, sz * 0.0345, sz * 0.0372, -0.0400, 0.0400, 0.0016, 0.0068, "PlasticBlack", 0.0006)
        h_box(geo, sz * 0.0340, sz * 0.0395, -0.0060, 0.0060, 0.0040, 0.0120, "PlasticBlack", 0.0008)
        for sy in (-1, 1):
            geo.cylinder((0.0060, sy * 0.0375, sz * 0.0375), -X, 0.0062, 0.0130, "PlasticBlack", 18, 0.0008)
            geo.cylinder((0.0000, sy * 0.0375, sz * 0.0375), -X, 0.0036, 0.0160, "PlasticWhite", 14, 0.0006)
            geo.box((-0.0166, sy * 0.0375 - 0.0028, sz * 0.0375 - 0.0004), (-0.0158, sy * 0.0375 + 0.0028, sz * 0.0375 + 0.0004), "SlotDark", 0)
    middle = (-0.0415, 0, 0)
    wheel, matrix = case_fan(geo, frame(middle, Y, Z), 0.070, 0.015, "PlasticBlack", blades=7, wheel_mat="PlasticFanGrey", pads=False)
    for sy in (-1, 1):
        for sz in (-1, 1):
            geo.screw((-0.0490, sy * 0.0306, sz * 0.0306), -X, 0.0030, "Screw")
    # Chin with the name
    geo.prism(f, [(-0.0310, -0.0505), (0.0310, -0.0505), (0.0350, -0.0465), (0.0350, -0.0340), (-0.0350, -0.0340), (-0.0350, -0.0465)], 0.0340, 0.0490, "PlasticBlack", bevel=0.0008, smooth=0)
    geo.decal("brrr", (-0.0490, -0.0427, -0.0210), Z, Y, height=0.0072)
    part = Part("cooler_brrr_1")
    part.node("Body", geo)
    part.node("Fan_1", wheel, matrix)
    part.empty("Label", (-0.0491, -0.0427, 0.0115), Z, Y, scale=0.68)
    part.export(OUT)


def brrr_3():
    """Two black towers with six thick heat pipes, two fans with a ring of light, a display on top."""
    geo = Geo()
    f = face_frame()
    h_box(geo, -0.0220, 0.0220, -0.0210, 0.0210, 0, 0.0034, "Copper", 0.0004)
    h_box(geo, -0.0215, 0.0215, -0.0235, 0.0235, 0.0030, 0.0140, "NickelBlack", 0.0010)
    for i in range(7):
        h_box(geo, -0.0205 + i * 0.0060, -0.0165 + i * 0.0060, -0.0220, 0.0220, 0.0135, 0.0190, "NickelBlack", 0.0005)
    mounting(geo, 0.0060)
    first, last = 0.0400, 0.1370
    half = 0.0600
    towers = ((-0.0640, -0.0245), (0.0045, 0.0440))
    pipes = []
    for t, (z0, z1) in enumerate(towers):
        middle = (z0 + z1) / 2
        for i in range(3):
            start = -0.0165 + i * 0.0060 if t == 0 else 0.0045 + i * 0.0060
            pull = middle + (i - 1) * 0.0115
            wide = 0.0480 if i % 2 == 0 else 0.0330
            pipes.append((pull, wide))
            path = [(-0.0460, -wide, pull), (-0.0400, -wide, pull), (-0.0300, -wide, pull), (-0.0150, -wide * 0.84, start + (pull - start) * 0.62), (-0.0088, -0.0260, start), (-0.0075, 0, start),
                    (-0.0088, 0.0260, start), (-0.0150, wide * 0.84, start + (pull - start) * 0.62), (-0.0300, wide, pull), (-0.0400, wide, pull), (-0.0460, wide, pull)]
            geo.tube(path, 0.0033, "Nickel", 10, False, 3)             # the rest is hidden between the fins
        # Fins with teeth on the side of the air
        d = (z1 - z0) / 2
        outline = [(z0, -half + 0.006), (z0 + 0.005, -half), (z1 - 0.005, -half), (z1, -half + 0.006)]
        for k in range(5):
            y = -half + 0.0110 + k * 0.0216
            outline += [(z1, y), (z1 - 0.0050, y + 0.0060), (z1, y + 0.0120)]
        outline += [(z1, half - 0.006), (z1 - 0.005, half), (z0 + 0.005, half), (z0, half - 0.006)]
        count = 29
        for i in range(count):
            h = first + (last - first) * i / (count - 1)
            geo.prism(f, outline, h, h + 0.0005, "AluminiumBlack", bevel=0, smooth=0)
        for side in (-1, 1):                 # closed sides
            geo.box((-(last - 0.0010), side * half - side * 0.0006, middle - 0.0090), (-(first + 0.0010), side * half + side * 0.0004, middle + 0.0090), "AluminiumBlack", 0.0002)
        # Cover with a chamfered plate
        c = 0.0060
        lo, hi = z0 - 0.0008, z1 + 0.0008
        cover = [(lo + c, -half - 0.0012), (hi - c, -half - 0.0012), (hi, -half - 0.0012 + c), (hi, half + 0.0012 - c), (hi - c, half + 0.0012), (lo + c, half + 0.0012), (lo, half + 0.0012 - c), (lo, -half - 0.0012 + c)]
        geo.prism(f, cover, last + 0.0010, last + 0.0060, "ShellGraphite", bevel=0.0012, smooth=0)
        geo.prism(f, [(middle + (a - middle) * 0.86, b * 0.955) for a, b in cover], last + 0.0058, last + 0.0066, "AluminiumBlack", bevel=0.0003, smooth=0)
        for pull, wide in pipes[-3:]:
            for side in (-1, 1):
                geo.lathe(frame_axis((-(last + 0.0060), side * wide, pull), -X), [(0.0052, 0), (0.0052, 0.0010), (0.0036, 0.0014), (0.0033, 0.0044), (0.0018, 0.0062), (0, 0.0066)], "Nickel", 12, 50)
        geo.prism(f, rounded(middle - 0.0150, middle + 0.0150, 0.0230, 0.0242, 0.0005, 2), last + 0.0064, last + 0.0070, "GlowIce", bevel=0.0001)
        geo.prism(f, rounded(middle - 0.0150, middle + 0.0150, -0.0242, -0.0230, 0.0005, 2), last + 0.0064, last + 0.0070, "GlowIce", bevel=0.0001)
    top = last + 0.0066
    a, b = ((z0 + z1) / 2 for z0, z1 in towers)
    geo.decal("screen_brrr", (-top, 0.0060, a), Z, Y, width=0.0310, lit=True)
    geo.decal("print_vapor", (-top, -0.0070, a), Z, Y, width=0.0300)
    geo.decal("brrr", (-top, 0.0070, b), Z, Y, height=0.0096)
    part = Part("cooler_brrr_3")
    part.node("Body", geo)
    for i, z in enumerate((towers[1][1] + 0.0140, (towers[0][1] + towers[1][0]) / 2)):
        shell = Geo()
        wheel, matrix = case_fan(shell, frame((-0.0850, 0, z), -X, Y), 0.120, 0.025, "PlasticBlack", light="GlowIce", wheel_mat="PlasticWhite", blades=9, pads=False)
        geo.merge(shell)
        part.node(f"Fan_{i + 1}", wheel, matrix)
    for side in (-1, 1):                       # clips of the front fan
        for end in (-1, 1):
            z = towers[1][1]
            geo.tube([(-0.0850 - end * 0.0525, side * 0.0520, z + 0.0268), (-0.0850 - end * 0.0500, side * 0.0605, z + 0.0262), (-0.0850 - end * 0.0400, side * 0.0615, z + 0.0120), (-0.0850 - end * 0.0300, side * 0.0612, z - 0.0100), (-0.0850, side * 0.0610, z - 0.0190)], 0.0007, "ScrewBlack", 6, True, 3)
    part.empty("Label", (-(top + 0.0001), -0.0080, b), Z, Y, scale=0.56)
    part.export(OUT)


def hoses(geo, middle_x, low, z1, rear, pump, radius, mat, gap=0.0):
    """Two hoses from the lower tank of the radiator to the pump. pump: half width of the pump, z1: front side of the radiator."""
    for i, x in enumerate((middle_x + 0.018, middle_x - 0.012)):
        geo.cylinder((x, low + 0.0110, z1 - 0.0005), Z, radius + 0.0022, 0.0060, "Nickel", 20, 0.0006)
        geo.cylinder((x, low + 0.0110, z1 + 0.0050), Z, radius + 0.0014, 0.0060, "Nickel", 20, 0.0006)
        end_y = -0.0095 - 0.0165 * (1 - i)
        start = np.array([x, low + 0.0110, z1 + 0.007])
        goal = np.array([-0.0250, end_y - 0.004, pump])
        path = [start, start + [-0.002, 0.001, 0.020], (x * 0.86 - 0.004, low + 0.012 + 0.006 * i, rear + 0.088 + 0.004 * i), (-0.0560 - 0.012 * i, low + 0.022 + 0.008 * i, 0.030 + 0.012 * i), (-0.0420 - 0.012 * i, end_y - 0.022, pump + 0.0260 + 0.010 * i), (-0.0275 - 0.001 * i, end_y - 0.005, pump + 0.0225 + 0.005 * i), goal + [0, 0, 0.0130], goal]
        geo.tube(path, radius, mat, 14, False, 8)
        for k in range(2):
            geo.cylinder(goal + [0, 0, 0.0125 - k * 0.0070], -Z, radius + 0.0012 + 0.0006 * k, 0.0066, "Nickel", 18, 0.0008)


def zephyrine_1():
    """First water cooling: bare aluminium radiator, clear blue tubes, small black pump."""
    geo = Geo()
    board_x, rear = L.SOCKET_H + L.CPU_H, -L.CPU_Z
    h_box(geo, -0.0220, 0.0220, -0.0220, 0.0220, 0, 0.0030, "Copper", 0.0004)
    mounting(geo, 0.0045)
    geo.prism(face_frame(), circle(0.0265, 8, (0, 0), math.pi / 8), 0.0028, 0.0130, "PlasticGrey", bevel=0.0010, smooth=0)
    geo.lathe(face_frame(), [(0.0250, 0.0128), (0.0250, 0.0300), (0.0240, 0.0312), (0, 0.0312)], "PlasticBlack", 36, 40)
    for k in range(4):
        a = math.radians(45 + 90 * k)
        geo.screw((-0.0312, 0.0190 * math.sin(a), 0.0190 * math.cos(a)), -X, 0.0020, "Screw")
    geo.decal("zephyrine", (-0.0312, 0.0066, 0), Z, Y, width=0.0300)
    middle_x = board_x - L.REAR_FAN_H
    size = 0.0500
    z0, z1 = rear + 0.0010, rear + 0.0200
    for face, side in ((z1 - 0.0030, 1), (z0 + 0.0030, -1)):
        geo.push(frame((middle_x, 0, face), X * side, Y))
        geo.quad((0, 0, 0), X, Y, 0.0920, 0.0960, "RadiatorCore")
        geo.pop()
    for s in (-1, 1):
        geo.box((middle_x + s * 0.0455, -0.0500, z0), (middle_x + s * size, 0.0500, z1), "Aluminium", 0.0008)
    low, top = -0.0680, 0.0620
    geo.box((middle_x - size, 0.0480, z0), (middle_x + size, top, z1), "Aluminium", 0.0030)
    geo.box((middle_x - size, low, z0), (middle_x + size, -0.0480, z1), "Aluminium", 0.0030)
    geo.cylinder((middle_x + 0.0300, top - 0.0010, (z0 + z1) / 2), Y, 0.0070, 0.0050, "PlasticBlack", 18)
    # Plate that closes the round opening of the rear fan
    geo.prism(frame((middle_x, 0, rear - 0.0002), X, Y), rounded(-0.0600, 0.0600, -0.0600, 0.0600, 0.0050, 4), 0, 0.0012, "SteelDark", [rounded(-0.0470, 0.0470, -0.0470, 0.0470, 0.0030, 3)], bevel=0.0003)
    hoses(geo, middle_x, low, z1, rear, 0.0250, 0.0046, "TubeClear")
    part = Part("cooler_zephyrine_1")
    wheel, matrix = case_fan(geo, frame((middle_x, 0, z1 + 0.0126), -X, Y), 0.100, 0.025, "PlasticGrey", wheel_mat="PlasticFanGrey", blades=7)
    part.node("Body", geo)
    part.node("Fan_1", wheel, matrix)
    part.empty("Label", (-0.0313, -0.0050, 0), Z, Y, scale=0.50)
    part.export(OUT)


def zephyrine_3():
    """Thick radiator with a light frame, square pump whose whole face is a display."""
    geo = Geo()
    f = face_frame()
    board_x, rear = L.SOCKET_H + L.CPU_H, -L.CPU_Z
    h_box(geo, -0.0240, 0.0240, -0.0240, 0.0240, 0, 0.0028, "Copper", 0.0004)
    mounting(geo, 0.0045)
    a = 0.0335
    geo.prism(f, rounded(-0.0290, 0.0290, -0.0290, 0.0290, 0.0080, 6), 0.0028, 0.0100, "NickelBlack", bevel=0.0008)
    geo.prism(f, rounded(-a, a, -a, a, 0.0080, 8), 0.0096, 0.0420, "ShellGraphite", bevel=0.0012)
    geo.prism(f, rounded(-a - 0.0005, a + 0.0005, -a - 0.0005, a + 0.0005, 0.0084, 8), 0.0150, 0.0162, "GlowTeal", bevel=0.0002)
    geo.prism(f, rounded(-a - 0.0005, a + 0.0005, -a - 0.0005, a + 0.0005, 0.0084, 8), 0.0372, 0.0384, "GoldTrim", bevel=0.0002)
    geo.prism(f, rounded(-a + 0.0014, a - 0.0014, -a + 0.0014, a - 0.0014, 0.0068, 8), 0.0418, 0.0428, "PlasticGloss", bevel=0.0003)
    geo.decal("screen_cooler", (-0.0428, 0, 0), Z, Y, width=0.0620, lit=True)
    middle_x = board_x - L.REAR_FAN_H
    z0, z1 = rear + 0.0010, rear + 0.0390
    x0, x1 = middle_x - 0.0600, middle_x + 0.0600
    hi, top, low = 0.0580, 0.0755, -0.0815
    for side, face in ((1, z1 - 0.0045), (-1, z0 + 0.0045)):
        geo.push(frame((middle_x, 0, face), X * side, Y))
        geo.quad((0, 0, 0), X, Y, 0.1080, 2 * hi, "RadiatorCore")
        geo.pop()
    for p, q in ((x0, x0 + 0.0060), (x1 - 0.0060, x1)):
        geo.box((p, -hi - 0.002, z0), (q, hi + 0.002, z1), "ShellGraphite", 0.0014)
    for p, q in ((z0, z0 + 0.0012), (z1 - 0.0012, z1)):
        for u, w in ((-hi - 0.001, -hi + 0.0050), (hi - 0.0050, hi + 0.001)):
            geo.box((x0 + 0.003, u, p), (x1 - 0.003, w, q), "ShellGraphite", 0.0004)
    for y0, y1 in ((hi, top), (low, -hi)):
        geo.prism(frame((x0, 0, 0), Z, Y) @ np.diag([1, 1, -1, 1.0]), [(z0, y0), (z1, y0), (z1, y1 - 0.0050 if y1 > 0 else y1), (z1 - 0.0050, y1), (z0 + 0.0050, y1), (z0, y1 - 0.0050 if y1 > 0 else y1)], 0, 0.1200, "ShellGraphite", bevel=0.0012, smooth=0)
    # Long side towards the player: plate with the name of the brand and a line of light
    side = face_frame(-x0)
    geo.prism(side, rounded(z0 + 0.0040, z1 - 0.0040, -0.0620, 0.0620, 0.0040, 4), -0.0002, 0.0014, "AluminiumBlack", bevel=0.0004)
    geo.prism(side, rounded(z0 + 0.0060, z0 + 0.0074, -0.0580, 0.0580, 0.0006, 2), 0.0012, 0.0019, "GlowTeal", bevel=0.0002)
    geo.decal("zephyrine", (x0 - 0.0014, 0, (z0 + z1) / 2 + 0.0020), Y, -Z, width=0.0800)
    hoses(geo, middle_x, low, z1, rear, 0.0340, 0.0058, "SleeveBlack")
    part = Part("cooler_zephyrine_3")
    wheel, matrix = case_fan(geo, frame((middle_x, 0, z1 + 0.0131), -X, Y), 0.120, 0.025, "PlasticBlack", light="GlowTeal", wheel_mat="PlasticWhite", blades=11)
    geo.prism(frame((middle_x, 0, z1 + 0.0262), X, Y), rounded(-0.0600, 0.0600, -0.0600, 0.0600, 0.0060, 4), -0.0006, 0.0008, "GlowTeal", [rounded(-0.0586, 0.0586, -0.0586, 0.0586, 0.0050, 4)], bevel=0.0002)
    part.node("Body", geo)
    part.node("Fan_1", wheel, matrix)
    part.empty("Label", (-0.0431, -0.0010, 0), Z, Y, scale=0.56)
    part.export(OUT)


OUT = None
BUILD = {f"cooler_{brand}_{number}": globals()[f"{brand}_{number}"] for brand in ("brrr", "zephyrine") for number in (1, 2, 3)}


def run(folder, wanted):
    global OUT
    OUT = folder
    for name, build in BUILD.items():
        if wanted(name):
            build()
