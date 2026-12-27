"""Power supplies: Ohmage (grey, honest) and Steadfast (black and blue, tidy).

Origin: middle of the lower rear edge. 150 x 86 x 140 mm, the fan faces down, the sticker to the open side (-X), sockets to the front.
Generation 1: plain box, 2: black with grille or plate, 3: high-end with display and light.
"""
from common import *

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


W, H, T = 0.0750, 0.0860, 0.0010
FAN_Z = 0.0700


def shell(geo, paint, screw, holes, wire=None, ring_light=None):
    """Everything that all power supplies share: sheets, fan opening, rear side, sockets.
    wire: material of a grille of wire rings, without it the fan has a stamped honeycomb."""
    w, h, d, t = W, H, PSU_DEPTH, T
    # Shell from two bent sheets
    hole = 0.0620
    fan_z = FAN_Z
    ring = circle(hole, 56, (fan_z, 0))
    geo.prism(frame((0, 0, 0), Z, X), rounded(0.0003, d - 0.0003, -w, w, 0.0008, 2), 0, t, paint, [ring], bevel=0.0003)
    geo.prism(frame((0, h - t, 0), Z, X), rounded(0.0003, d - 0.0003, -w, w, 0.0008, 2), 0, t, paint, bevel=0.0003)
    for side in (-1, 1):
        x = side * w
        geo.sheet(frame((x if side < 0 else x - t, 0, 0), Y, Z), 0.0004, h - 0.0004, 0.0004, d - 0.0004, t, paint, (), 0.012)
        # Fold of the second sheet
        geo.box((x + side * 0.0004 - side * 0.0010, 0.0560, 0.0006), (x + side * 0.0006, 0.0564, d - 0.0006), "SlotDark", 0)
        for z in (0.0120, d - 0.0120):
            geo.screw((x, 0.0760, z), X * side, 0.0028, screw)
    # Fan with its grille below
    geo.box((-w + 0.002, 0.030, 0.002), (w - 0.002, 0.0305, d - 0.002), "SlotDark", 0)
    geo.lathe(frame((0, 0, fan_z), Z, X), [(hole + 0.0005, 0.0010), (hole + 0.0005, 0.0260)], "PlasticBlack", 48)
    if ring_light:
        geo.lathe(frame((0, 0, fan_z), Z, X), [(hole + 0.0002, 0.0014), (hole + 0.0002, 0.0050)], ring_light, 48)
    if wire:
        for k in range(7):
            r = 0.0130 + k * 0.0080
            geo.tube([(r * math.sin(a), -0.0003, fan_z + r * math.cos(a)) for a in np.linspace(0, math.tau, 41)], 0.0008, wire, 6)
        for k in range(4):
            a = math.radians(45 + 90 * k)
            c = np.array([math.sin(a), 0, math.cos(a)])
            geo.tube([(0, 0.0006, fan_z) + c * 0.0110, (0, 0.0006, fan_z) + c * 0.0610, (0, 0.0006, fan_z) + c * 0.0740], 0.0009, wire, 6, True)
        geo.cylinder((0, -0.0002, fan_z), Y, 0.0120, 0.0010, paint, 28)
    else:
        geo.mesh_patch(frame((0, 0.0004, fan_z), X, Z), circle(hole + 0.0005, 48), holes)
    for k in range(4):
        a = math.radians(45 + 90 * k)
        geo.screw((0.0740 * math.sin(a), 0, fan_z + 0.0740 * math.cos(a)), -Y, 0.0030, screw)
    # Rear side with holes, power inlet and switch
    back = frame((0, 0, t), -X, Y)            # normal = -Z
    openings = [(-0.0700, 0.0250, 0.0070, 0.0790), (0.0310, 0.0690, 0.0080, 0.0400), (0.0400, 0.0610, 0.0500, 0.0680)]
    geo.sheet(back, -w, w, 0, h, t, paint, openings, 0.03)
    geo.push(back)
    geo.quad((-0.0225, 0.0430, 0.0006), X, Y, 0.0950, 0.0720, holes)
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
    geo.box((-0.0006, 0.0018, 0.0013), (0.0006, 0.0050, 0.00150), "Frosted", 0)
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


def ohmage_1(geo):
    """Plain box of galvanised steel with one sticker."""
    shell(geo, "Steel", "Screw", "HolesSteel", "Chrome")
    side = -W
    geo.decal("psu_ohmage", (side, 0.0470, 0.0560), Z, Y, width=0.0980)
    geo.decal("qc", (side, 0.0200, 0.1230), Z, Y, width=0.0130)
    geo.decal("warning", (side, 0.0640, 0.1220), Z, Y, width=0.0260)
    return (side - 0.0003, 0.0130, 0.0560), 1.0


def ohmage_2(geo):
    """Dark box with a window of honeycomb, fold lines and a large light sticker."""
    shell(geo, "PaintBlack", "ScrewBlack", "HolesBlack")
    f = face_frame(W)
    # Raised frame with a grille next to the sticker
    geo.prism(f, rounded(0.1060, 0.1330, 0.0080, 0.0700, 0.0030, 4), -0.0002, 0.0018, "PaintBlack", [rounded(0.1085, 0.1305, 0.0105, 0.0675, 0.0016, 3)], bevel=0.0006)
    geo.push(f)
    geo.quad((0.1195, 0.0390, 0.0002), X, Y, 0.0230, 0.0580, "SlotDark")
    geo.quad((0.1195, 0.0390, 0.0010), X, Y, 0.0230, 0.0580, "HolesBlack")
    geo.pop()
    geo.prism(f, rounded(0.0060, 0.1030, 0.0080, 0.0560, 0.0016, 3), -0.0002, 0.0006, "AluminiumGrey", bevel=0.0002)
    geo.decal("psu_ohmage_2", (-W - 0.0006, 0.0320, 0.0545), Z, Y, width=0.0950)
    for k in range(3):
        geo.prism(f, rounded(0.0060, 0.1030, 0.0610 + k * 0.0045, 0.0632 + k * 0.0045, 0.0010, 2), -0.0002, 0.0010, "PaintBlack", bevel=0.0004)
    # Upper side: grille in two fields between pressed bars
    up = frame((0, H, 0), Z, X)
    geo.push(up)
    for x in (-0.0340, 0.0340):
        geo.prism(np.eye(4), rounded(0.0140, 0.1260, x - 0.0290, x + 0.0290, 0.0040, 4), -0.0002, 0.0012, "PaintBlack", [rounded(0.0165, 0.1235, x - 0.0265, x + 0.0265, 0.0025, 3)], bevel=0.0005)
        geo.quad((0.0700, x, 0.0002), X, Y, 0.1080, 0.0540, "SlotDark")
        geo.quad((0.0700, x, 0.0007), X, Y, 0.1080, 0.0540, "HolesBlack")
    geo.pop()
    return (-W - 0.0008, 0.0335, 0.0545), 0.88


def ohmage_3(geo):
    """Silver profile of solid aluminium with cooling ribs, a display and a warm line of light."""
    shell(geo, "ShellGraphite", "ScrewBlack", "HolesBlack", None, "GlowAmber")
    f = face_frame(W)
    d = PSU_DEPTH
    geo.prism(f, rounded(0.0030, d - 0.0030, 0.0040, H - 0.0040, 0.0050, 5), -0.0002, 0.0026, "AluminiumSilver", bevel=0.0010)
    for low, count in ((0.0060, 3), (0.0640, 4)):   # ribs along the lower and upper edge
        for k in range(count):
            y = low + k * 0.0044
            h_box(geo, 0.0065, d - 0.0065, y, y + 0.0022, W + 0.0024, W + 0.0052, "AluminiumSilver", 0.0006, 0.03)
    geo.prism(f, rounded(0.0085, d - 0.0085, 0.0204, 0.0216, 0.0005, 2), 0.0024, 0.0031, "GlowAmber", bevel=0.0002)
    geo.prism(f, rounded(0.0830, 0.1320, 0.0245, 0.0610, 0.0025, 4), 0.0024, 0.0036, "PlasticGloss", bevel=0.0005)
    geo.decal("screen_ohmage", (-W - 0.0036, 0.04275, 0.1075), Z, Y, width=0.0470, lit=True)
    geo.decal("ohmage_dark", (-W - 0.0026, 0.0520, 0.0430), Z, Y, width=0.0600)
    # Upper side: long ribs
    for k in range(13):
        x = -0.0660 + k * 0.0110
        geo.box((x - 0.0030, H - 0.0002, 0.0060), (x + 0.0030, H + 0.0026, d - 0.0060), "AluminiumSilver", 0.0009, 0.03)
    # Black bumpers at the corners
    for y0, y1 in ((-0.0002, 0.0100), (H - 0.0100, H + 0.0004)):
        geo.box((-W - 0.0030, y0, d - 0.0120), (-W + 0.0060, y1, d + 0.0010), "PlasticBlack", 0.0016)
        geo.box((-W - 0.0030, y0, 0.0016), (-W + 0.0060, y1, 0.0120), "PlasticBlack", 0.0016)
    return (-W - 0.0027, 0.0320, 0.0430), 0.80


def steadfast_1(geo):
    """Blue-grey painted box, wire grille, printed sticker."""
    shell(geo, "PaintSteelBlue", "Screw", "HolesBlack", "Chrome")
    side = -W
    geo.decal("psu_steadfast_1", (side, 0.0500, 0.0580), Z, Y, width=0.0980)
    geo.prism(face_frame(W), rounded(0.0090, 0.1070, 0.0070, 0.0190, 0.0010, 2), 0, 0.0001, "InkBlack", bevel=0)
    geo.decal("warning", (side, 0.0650, 0.1240), Z, Y, width=0.0240)
    geo.decal("qc", (side, 0.0200, 0.1240), Z, Y, width=0.0130)
    return (side - 0.0002, 0.0130, 0.0580), 0.98


def steadfast_2(geo):
    """Black box with a brushed plate and a slanted blue stripe."""
    shell(geo, "PaintBlack", "ScrewBlack", "HolesBlack", "ScrewBlack")
    w, h, d, side = W, H, PSU_DEPTH, -W
    geo.prism(face_frame(w), rounded(0.0080, d - 0.0080, 0.0090, 0.0780, 0.0030, 4), 0, 0.0008, "AluminiumBlack", bevel=0.0003)
    geo.prism(face_frame(w), [(0.0980, 0.0095), (0.1040, 0.0095), (0.1240, 0.0775), (0.1180, 0.0775)], 0.0006, 0.0012, "AccentBlue", bevel=0.0002, smooth=0)
    geo.decal("steadfast", (side - 0.0008, 0.0570, 0.0560), Z, Y, height=0.0105)
    geo.decal("tier", (side - 0.0008, 0.0180, 0.0480), Z, Y, height=0.0042)
    geo.decal("psu_steadfast", (0, h, 0.0700), -X, Z, width=0.1050)
    return (side - 0.0009, 0.0370, 0.0540), 1.0


def steadfast_3(geo):
    """Armoured: thick chamfered plates with glowing gaps, a display and side vents."""
    shell(geo, "PaintBlack", "ScrewBlack", "HolesBlack", None, "GlowBlue")
    f = face_frame(W)
    d = PSU_DEPTH
    # Glowing layer below, plates with a gap in between above
    geo.prism(f, [(0.0060, 0.0100), (0.0100, 0.0060), (d - 0.0100, 0.0060), (d - 0.0060, 0.0100), (d - 0.0060, H - 0.0100), (d - 0.0100, H - 0.0060), (0.0100, H - 0.0060), (0.0060, H - 0.0100)], -0.0002, 0.0012, "GlowBlue", bevel=0.0002, smooth=0)
    left = [(0.0040, 0.0100), (0.0100, 0.0040), (0.0700, 0.0040), (0.0760, 0.0100), (0.0760, 0.0230), (0.0800, 0.0270), (0.0800, 0.0590), (0.0760, 0.0630), (0.0760, H - 0.0100), (0.0700, H - 0.0040), (0.0100, H - 0.0040), (0.0040, H - 0.0100)]
    right = [(0.0782, 0.0090), (0.0830, 0.0040), (d - 0.0100, 0.0040), (d - 0.0040, 0.0100), (d - 0.0040, 0.0210), (d - 0.0070, 0.0240), (0.0822, 0.0240), (0.0782, 0.0205)]
    upper = [(q, H - p) for q, p in right][::-1]
    for plate in (left, right, upper):
        geo.prism(f, plate, 0.0010, 0.0044, "AluminiumBlack", bevel=0.0011, smooth=0)
    geo.prism(f, rounded(0.0830, d - 0.0065, 0.0262, H - 0.0262, 0.0016, 3), 0.0010, 0.0036, "PlasticGloss", bevel=0.0005)
    geo.decal("screen_steadfast", (-W - 0.0036, H / 2, (0.0830 + d - 0.0065) / 2), Z, Y, width=0.0470, lit=True)
    for low in (0.0085, H - 0.0205):          # vents in the right plates
        for k in range(8):
            z = 0.0880 + k * 0.0055
            geo.prism(f, [(z, low), (z + 0.0028, low), (z + 0.0048, low + 0.0120), (z + 0.0020, low + 0.0120)], 0.0043, 0.00446, "SlotDark", bevel=0)
    geo.decal("steadfast", (-W - 0.0044, 0.0520, 0.0410), Z, Y, width=0.0620)
    geo.prism(f, [(0.0100, 0.0200), (0.0540, 0.0200), (0.0560, 0.0220), (0.0100, 0.0220)], 0.0042, 0.0048, "AccentBlue", bevel=0.0001, smooth=0)
    # Upper side: armour with a ridge and the mark of the brand
    up = frame((0, H, 0), Z, X)
    for sign in (-1, 1):
        plate = [(0.0060, sign * 0.0040), (d - 0.0060, sign * 0.0040), (d - 0.0060, sign * 0.0600), (d - 0.0140, sign * 0.0700), (0.0140, sign * 0.0700), (0.0060, sign * 0.0600)]
        geo.prism(up, plate, 0.0004, 0.0032, "AluminiumBlack", bevel=0.0010, smooth=0)
        for k in range(6):
            z = 0.0350 + k * 0.0120
            geo.prism(up, [(z, sign * 0.0180), (z + 0.0040, sign * 0.0180), (z + 0.0100, sign * 0.0560), (z + 0.0060, sign * 0.0560)], 0.0031, 0.00328, "SlotDark", bevel=0)
    geo.box((-0.0036, H - 0.0002, 0.0100), (0.0036, H + 0.0014, d - 0.0100), "GlowBlue", 0.0003)
    return (-W - 0.0045, 0.0350, 0.0410), 0.78


OUT = None
BUILD = {f"psu_{brand}_{number}": globals()[f"{brand}_{number}"] for brand in ("ohmage", "steadfast") for number in (1, 2, 3)}


def run(folder, wanted):
    for name, build in BUILD.items():
        if wanted(name):
            geo = Geo()
            label, scale = build(geo)
            part = Part(name)
            wheel = Geo()
            fan_wheel(wheel, 0.0600, 0.0190, 0.0150, 9, "PlasticFan", 44, 24, 0.5)
            part.node("Body", geo)
            part.node("Fan_1", wheel, frame((0, 0.0140, FAN_Z), X, -Y))
            part.empty("Label", label, Z, Y, scale=scale)
            part.export(folder, distance=0.03)
