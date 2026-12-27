"""SSDs: Attik (grey and orange, tidy) and Hoardr (black and gold, more of everything).

Origin: middle of the back side, the label faces -X, the connector is at the lower end (-Y). All of them use the place of a 2.5 inch drive.
Generation 1: 2.5 inch drive, 2: sticks on a carrier, 3: high-end with fins.
"""
from common import *

W, H = 0.0350, 0.0500


def connector(geo):
    """Opening at the lower edge, the place is fixed by the cables."""
    h_box(geo, -0.0230, 0.0110, -H - 0.0001, -H + 0.0040, 0.0008, 0.0050, "PlasticBlack", 0.0002)
    geo.quad((-0.0029, -H - 0.0002, -0.0060), Z, -X * -1, 0.0325, 0.0036, "SlotDark")
    for a, b in ((-0.0215, -0.0005), (0.0025, 0.0095)):
        h_box(geo, a, b, -H - 0.0004, -H + 0.001, 0.0024, 0.0034, "PlasticBlack", 0.0001)
        for i in range(int((b - a) / 0.00127)):
            z = a + 0.0006 + i * 0.00127
            geo.quad((-0.00342, -H - 0.0001, z), Z, Y, 0.0008, 0.0008, "Gold")


def carrier(geo, pcb, sockets):
    """Circuit board of the size of a 2.5 inch drive on a flat steel tray. sockets: z of every M.2 socket."""
    f = face_frame()
    geo.prism(f, rounded(-W, W, -H, H, 0.0020, 4), 0, 0.0010, "SteelDark", bevel=0.0003)
    for side in (-1, 1):
        geo.box((-0.0052, -H + 0.004, side * W), (0, H - 0.004, side * (W - 0.0010)), "SteelDark", 0.0003)
    start = len(geo.p)
    geo.prism(f, rounded(-W + 0.0022, W - 0.0022, -H + 0.0012, H - 0.0012, 0.0015, 3), 0.0022, 0.0036, pcb, bevel=0.0002)
    board_uv(geo, start, 0.0360, 0.0500)
    top = 0.0036
    for z in sockets:
        h_box(geo, z - 0.0115, z + 0.0115, -0.0385, -0.0330, top, top + 0.0040, "PlasticBlack", 0.0003)
        h_box(geo, z - 0.0100, z + 0.0100, -0.0331, -0.0326, top + 0.0012, top + 0.0024, "SlotDark", 0)
        geo.cylinder((-top, 0.0465, z), -X, 0.0026, 0.0018, "Gold", 14)
    for sz in (-1, 1):
        for sy in (-1, 1):
            geo.screw((-top, sy * 0.0462, sz * 0.0300), -X, 0.0017, "Screw")
    chip(geo, 0.0185, -0.0435, 0.0090, 0.0070, 0.0014, "chip3", base=top)
    for k in range(3):
        capacitor_z = -0.0255 + k * 0.0050
        h_box(geo, capacitor_z - 0.0016, capacitor_z + 0.0016, -0.0455, -0.0425, top, top + 0.0018, "Ceramic", 0.0002)
    return top


def m2_stick(geo, z, base, pcb="PcbBlack"):
    """22 x 80 mm, lies on its socket."""
    start = len(geo.p)
    h = base + 0.0018
    h_box(geo, z - 0.0110, z + 0.0110, -0.0330, 0.0470, h, h + 0.0008, pcb, 0.0002)
    board_uv(geo, start, 0.0100, 0.0300)
    geo.screw((-(h + 0.0008), 0.0465, z), -X, 0.0026, "Screw")
    h_box(geo, z - 0.0095, z + 0.0095, -0.0328, -0.0302, h + 0.0008, h + 0.00085, "Gold", 0)
    return h + 0.0008


def attik_1(geo):
    f = face_frame()
    geo.prism(f, rounded(-W, W, -H, H, 0.0030, 5), 0, 0.0042, "AluminiumGrey", bevel=0.0005)
    geo.prism(f, rounded(-W, W, -H, H, 0.0030, 5), 0.0044, 0.0070, "AluminiumBlack", bevel=0.0007)
    geo.prism(f, rounded(-W + 0.0002, W - 0.0002, -H + 0.0002, H - 0.0002, 0.0030, 5), 0.0040, 0.0046, "SlotDark", bevel=0)
    geo.decal("ssd_attik", (-0.0070, 0.0050, 0), Z, Y, height=0.0800)
    for sz in (-1, 1):
        for sy in (-1, 1):
            geo.screw((-0.0070, sy * 0.0465, sz * 0.0315), -X, 0.0014, "ScrewBlack")
    geo.prism(f, rounded(-0.0235, 0.0235, -0.0028, 0.0070, 0.0008, 2), 0.0071, 0.00725, "PaperLight", bevel=0)
    connector(geo)
    return (-0.0073, 0.0021, 0), 0.92


def attik_2(geo):
    """One stick with a plain aluminium cooler on a green carrier."""
    top = carrier(geo, "PcbGreen", [0.0060])
    h = m2_stick(geo, 0.0060, top, "PcbBlack")
    f = face_frame()
    z = 0.0060
    h_box(geo, z - 0.0112, z + 0.0112, -0.0290, 0.0420, h, h + 0.0022, "Aluminium", 0.0003)
    for k in range(9):
        q = z - 0.0112 + 0.0004 + k * 0.0027
        h_box(geo, q, q + 0.0010, 0.0130, 0.0420, h + 0.0020, h + 0.0062, "Aluminium", 0.0002)
        h_box(geo, q, q + 0.0010, -0.0290, -0.0195, h + 0.0020, h + 0.0062, "Aluminium", 0.0002)
    # Flat field with the sticker
    h_box(geo, z - 0.0112, z + 0.0112, -0.0185, 0.0120, h + 0.0020, h + 0.0060, "AluminiumSilver", 0.0004)
    geo.decal("attik_dark", (-(h + 0.0060), 0.0066, z), Z, Y, height=0.0066)
    geo.prism(f, rounded(z - 0.0098, z + 0.0098, -0.0002, 0.0014, 0.0004, 2), h + 0.0059, h + 0.0062, "AccentOrange", bevel=0.0001)
    for y in (-0.0240, 0.0275):                # rubber rings hold the cooler
        geo.tube([(-(top + 0.0004), y, z - 0.0118), (-(h + 0.0045), y, z - 0.0119), (-(h + 0.0068), y, z - 0.0100), (-(h + 0.0068), y, z + 0.0100), (-(h + 0.0045), y, z + 0.0119), (-(top + 0.0004), y, z + 0.0118)], 0.0009, "Rubber", 6, False, 3)
    capacitors = [(-0.0270, -0.0180), (-0.0270, -0.0060), (-0.0270, 0.0060)]
    for q, y in capacitors:                    # hold the power for the last write
        geo.lathe(frame_axis((-(top + 0.0030), y - 0.0050, q), Y), [(0, 0), (0.0030, 0.0002), (0.0030, 0.0096), (0, 0.0100)], "AluminiumBlack", 12, 40)
    tiny_parts(geo, (-0.0190, -0.0080, -0.0280, 0.0420), 14, 5, (), top, apart=True)
    tiny_parts(geo, (0.0200, 0.0310, -0.0340, 0.0400), 14, 6, (), top, apart=True)
    connector(geo)
    return (-(h + 0.0061), -0.0100, z), 0.40


def attik_3(geo):
    """Milled block of silver aluminium with tall fins and lights for every memory chip."""
    f = face_frame()
    geo.prism(f, rounded(-W, W, -H, H, 0.0040, 5), 0, 0.0050, "AluminiumGrey", bevel=0.0006)
    for i in range(17):
        z = -W + 0.0018 + i * (2 * W - 0.0036 - 0.0011) / 16
        tall = 0.0170 - 0.0040 * abs(i - 8) / 8 * (abs(i - 8) / 8)
        h_box(geo, z, z + 0.0011, 0.0050, 0.0480, 0.0045, tall, "AluminiumSilver", 0.0003, 0.02)
    for y in (0.0180, 0.0350):                 # copper pipes through the fins
        geo.cylinder((-0.0112, y, -W + 0.0004), Z, 0.0024, 2 * W - 0.0008, "Copper", 12)
    geo.prism(f, [(-W, -H), (W, -H), (W, 0.0010), (W - 0.0030, 0.0040), (-W + 0.0030, 0.0040), (-W, 0.0010)], 0.0045, 0.0120, "AluminiumSilver", bevel=0.0009, smooth=0)
    geo.decal("attik_dark", (-0.0120, -0.0090, -0.0110), Z, Y, height=0.0120)
    geo.prism(f, rounded(-0.0305, 0.0305, -0.0192, -0.0180, 0.0005, 2), 0.0118, 0.0123, "AccentOrange", bevel=0.0001)
    for k in range(8):
        geo.prism(f, rounded(-0.0300 + k * 0.0078, -0.0300 + k * 0.0078 + 0.0054, -0.0398, -0.0380, 0.0006, 2), 0.0118, 0.0123, "GlowAmber", bevel=0.0001)
    for sz in (-1, 1):
        geo.screw((-0.0120, -0.0455, sz * 0.0305), -X, 0.0018, "ScrewBlack")
        geo.screw((-0.0120, -0.0018, sz * 0.0305), -X, 0.0018, "ScrewBlack")
    connector(geo)
    return (-0.0121, -0.0282, 0), 0.92


def hoardr_1(geo):
    """Thick black plastic box with a gold sticker."""
    f = face_frame()
    geo.prism(f, rounded(-W, W, -H, H, 0.0015, 2), 0, 0.0095, "PlasticBlack", bevel=0.0006)
    for k in range(5):
        for side in (-1, 1):
            h_box(geo, side * 0.0327 - 0.0010, side * 0.0327 + 0.0010, -0.0420 + k * 0.0180, -0.0290 + k * 0.0180, 0.0090, 0.0099, "PlasticBlack", 0.0002)
    geo.decal("ssd_hoardr", (-0.0095, 0.0040, 0), Z, Y, width=0.0600)
    connector(geo)
    return (-0.0098, -0.0130, 0), 0.80


def hoardr_2(geo):
    """Two sticks next to each other, black coolers with gold clamps."""
    top = carrier(geo, "PcbBlack", [-0.0150, 0.0150])
    f = face_frame()
    for z in (-0.0150, 0.0150):
        h = m2_stick(geo, z, top)
        h_box(geo, z - 0.0114, z + 0.0114, -0.0290, 0.0420, h, h + 0.0030, "AluminiumBlack", 0.0004)
        for k in range(12):
            y = -0.0282 + k * 0.0059
            h_box(geo, z - 0.0114, z + 0.0114, y, y + 0.0030, h + 0.0028, h + 0.0068, "AluminiumBlack", 0.0004)
        for y in (-0.0218, 0.0372):
            h_box(geo, z - 0.0124, z + 0.0124, y - 0.0016, y + 0.0016, h + 0.0066, h + 0.0076, "GoldTrim", 0.0003)
            for side in (-1, 1):
                h_box(geo, z + side * 0.0121 - 0.0004, z + side * 0.0121 + 0.0004, y - 0.0016, y + 0.0016, top, h + 0.0072, "GoldTrim", 0.0002)
    geo.prism(f, rounded(-0.0290, 0.0290, -0.0025, 0.0195, 0.0020, 3), h + 0.0066, h + 0.0082, "NickelBlack", bevel=0.0005)
    geo.decal("hoardr", (-(h + 0.0082), 0.0130, 0), Z, Y, height=0.0088)
    connector(geo)
    return (-(h + 0.0083), 0.0030, 0), 0.80


def hoardr_3(geo):
    """Black armour with a gold pipe loop and glowing gaps, like a small vault."""
    f = face_frame()
    c = 0.0075
    outline = [(-W, -H), (W, -H), (W, H - c), (W - c, H), (-W + c, H), (-W, H - c)]
    geo.prism(f, outline, 0, 0.0060, "AluminiumBlack", bevel=0.0008, smooth=0)
    geo.prism(f, [(-0.0300, -0.0430), (0.0300, -0.0430), (0.0300, 0.0420), (0.0245, 0.0470), (-0.0245, 0.0470), (-0.0300, 0.0420)], 0.0058, 0.0066, "GlowAmber", bevel=0.0002, smooth=0)
    for i in range(12):
        y = -0.0420 + i * 0.0073
        side = 0.0290 if i < 11 else 0.0262
        h_box(geo, -side, side, y, y + 0.0044, 0.0060, 0.0140, "AluminiumBlack", 0.0007)
    # Pipe loop on the fins
    q = 0.0222
    geo.tube([(-0.0148, -0.0400, -q), (-0.0148, 0.0000, -q), (-0.0148, 0.0300, -q), (-0.0148, 0.0405, -q + 0.0075), (-0.0148, 0.0412, 0), (-0.0148, 0.0405, q - 0.0075), (-0.0148, 0.0300, q), (-0.0148, 0.0000, q), (-0.0148, -0.0400, q)], 0.0026, "GoldTrim", 12, True, 6)
    plate = [(-0.0290, -0.0120), (-0.0250, -0.0160), (0.0250, -0.0160), (0.0290, -0.0120), (0.0290, 0.0140), (0.0250, 0.0180), (-0.0250, 0.0180), (-0.0290, 0.0140)]
    geo.prism(f, plate, 0.0138, 0.0180, "NickelBlack", bevel=0.0009, smooth=0)
    geo.prism(f, [(a * 0.95, 0.0010 + (b - 0.0010) * 0.90) for a, b in plate], 0.0178, 0.0184, "GoldTrim", [[(a * 0.925, 0.0010 + (b - 0.0010) * 0.85) for a, b in plate]], bevel=0.0001, smooth=0)
    geo.decal("hoardr", (-0.0180, 0.0080, 0), Z, Y, height=0.0098)
    for sz in (-1, 1):
        for y in (-0.0465, 0.0385):
            geo.screw((-0.0060, y, sz * 0.0325), -X, 0.0016, "GoldTrim")
    connector(geo)
    return (-0.0181, -0.0060, 0), 0.80


BUILD = {f"ssd_{brand}_{number}": globals()[f"{brand}_{number}"] for brand in ("attik", "hoardr") for number in (1, 2, 3)}


def run(folder, wanted):
    for name, build in BUILD.items():
        if wanted(name):
            geo = Geo()
            label, scale = build(geo)
            part = Part(name)
            part.node("Body", geo)
            part.empty("Label", label, Z, Y, scale=scale)
            part.export(folder, distance=0.02)
