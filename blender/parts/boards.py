"""Mainboards: Motherlode (green, solid aluminium) and Baseline (black, lights). Number = slots for graphics cards.

Origin: upper rear corner on the back side of the board. Slot_* nodes sit where the parts are plugged in.
"""
from common import *

STYLE = {
    "motherlode": dict(pcb="PcbGreen", sink="Aluminium", ram=("PlasticBlue", "PlasticBlack"), slot="PlasticBlack", cap="Aluminium", choke="Ferrite", logo="motherlode"),
    "baseline": dict(pcb="PcbBlack", sink="AluminiumBlack", ram=("PlasticBlack", "PlasticGrey"), slot="PlasticBlack", cap="AluminiumBlack", choke="Ferrite", logo="baseline"),
}


def ribbed_sink(geo, z0, z1, y0, y1, height, mat, ribs, along, base=0.0045, foot=0.0024):
    """Heat sink block with grooves. along: 'y' ribs run along y."""
    h_box(geo, z0, z1, y0, y1, foot, foot + base, mat, 0.0006, 0.012)
    lo, hi = (z0, z1) if along == "y" else (y0, y1)
    pitch = (hi - lo) / ribs
    for i in range(ribs):
        a = lo + pitch * (i + 0.22)
        b = lo + pitch * (i + 0.78)
        if along == "y":
            h_box(geo, a, b, y0 + 0.0004, y1 - 0.0004, foot + base - 0.0004, height, mat, 0.0004, 0.012)
        else:
            h_box(geo, z0 + 0.0004, z1 - 0.0004, a, b, foot + base - 0.0004, height, mat, 0.0004, 0.012)
    h_box(geo, z0 + 0.001, z1 - 0.001, y0 + 0.001, y1 - 0.001, 0.0014, foot, "ThermalPad", 0)
    h_box(geo, z0 + 0.002, z1 - 0.002, y0 + 0.002, y1 - 0.002, 0.0, 0.0014, "Chip", 0.0002)


def socket(geo):
    z, y = L.CPU_Z, L.CPU_Y
    h_box(geo, z - 0.0265, z + 0.0265, y - 0.0275, y + 0.0275, 0, 0.0040, "PlasticBlack", 0.0005)
    h_box(geo, z - 0.0225, z + 0.0225, y - 0.0225, y + 0.0225, 0.0040, 0.0052, "PlasticBlack", 0.0002)
    n = 22
    for i in range(n):
        for j in range(n):
            if 8 <= i <= 13 and 8 <= j <= 13:
                continue
            geo.quad((-0.0053, y + (j - (n - 1) / 2) * 0.0017, z + (i - (n - 1) / 2) * 0.0017), Z, Y, 0.0010, 0.0008, "Gold")
    # Steel frame that holds the CPU
    f = face_frame()
    outer = [(z - 0.0285, y - 0.0240), (z - 0.0240, y - 0.0290), (z + 0.0240, y - 0.0290), (z + 0.0285, y - 0.0240), (z + 0.0285, y + 0.0240), (z + 0.0240, y + 0.0290), (z - 0.0240, y + 0.0290), (z - 0.0285, y + 0.0240)]
    inner = rounded(z - 0.0186, z + 0.0186, y - 0.0186, y + 0.0186, 0.002, 3)
    geo.prism(f, outer, 0.0075, 0.0085, "Steel", [inner], bevel=0.0003)
    for sz in (-1, 1):
        h_box(geo, z + sz * 0.0272 - 0.0010, z + sz * 0.0272 + 0.0010, y - 0.0235, y + 0.0235, 0.0005, 0.0080, "Steel", 0.0003)
        for sy in (-1, 1):
            geo.screw((-0.0085, y + sy * 0.0255, z + sz * 0.0165), -X, 0.0022, "Screw")
            # Holes for the cooler
            geo.ring((0.0, y + sy * 0.0375, z + sz * 0.0375), -X, 0.0021, 0.0040, 0.0004, "Nickel", 16, 0.0001)
            geo.quad((-0.0003, y + sy * 0.0375, z + sz * 0.0375), Z, Y, 0.0029, 0.0029, "SlotDark")
    geo.tube([(-0.0060, y + 0.0265, z + 0.0312), (-0.0060, y - 0.0230, z + 0.0312), (-0.0068, y - 0.0290, z + 0.0314), (-0.0088, y - 0.0325, z + 0.0320)], 0.0009, "Chrome", 8, True, 4)
    geo.tube([(-0.0060, y + 0.0265, z + 0.0312), (-0.0060, y + 0.0285, z + 0.0300), (-0.0060, y + 0.0290, z + 0.0200)], 0.0009, "Chrome", 8, True, 4)


def ram_slot(geo, z, mat):
    y0, y1 = L.RAM_Y - 0.0675, L.RAM_Y + 0.0675
    for side in (-1, 1):
        h_box(geo, z + side * 0.0021 - 0.0012, z + side * 0.0021 + 0.0012, y0, y1, 0, 0.0074, mat, 0.0003, 0.02)
    h_box(geo, z - 0.0012, z + 0.0012, y0, y1, 0, 0.0030, "SlotDark", 0)
    h_box(geo, z - 0.0012, z + 0.0012, L.RAM_Y - 0.0062, L.RAM_Y - 0.0046, 0.0025, 0.0066, mat, 0.0001)
    for i in range(54):
        y = y0 + 0.005 + i * 0.0023
        for side in (-1, 1):
            geo.quad((-0.0052, y, z + side * 0.00089), Y, -X * side, 0.0009, 0.0040, "Gold")
    for end, sign in ((y1, 1), (y0, -1)):
        h_box(geo, z - 0.0033, z + 0.0033, *sorted((end - sign * 0.0002, end + sign * 0.0052)), 0, 0.0092, mat, 0.0005)
        geo.prism(frame((0, 0, z - 0.0022), -X, Y * 1.0) @ np.diag([1, 1, -1, 1.0]), [(0.0060, end + sign * 0.0008), (0.0060, end + sign * 0.0050), (0.0150, end + sign * 0.0072), (0.0185, end + sign * 0.0068), (0.0190, end + sign * 0.0040), (0.0165, end + sign * 0.0006)],
                  0, 0.0044, "PlasticWhite" if mat == "PlasticBlue" else mat, bevel=0.0004)


def pcie_slot(geo, y, armour, mat):
    z0, z1 = 0.0465, 0.1390
    for side in (-1, 1):
        h_box(geo, z0, z1, y + side * 0.0025 - 0.0013, y + side * 0.0025 + 0.0013, 0, 0.0110, mat, 0.0003, 0.02)
        if armour:
            h_box(geo, z0 - 0.0003, z1 + 0.0002, *sorted((y + side * 0.0036, y + side * 0.0042)), 0, 0.0113, "Chrome", 0.0001, 0.02)
            for i in range(9):
                h_box(geo, z0 + 0.0045 + i * 0.0100, z0 + 0.0080 + i * 0.0100, *sorted((y + side * 0.0042, y + side * 0.00425)), 0.0030, 0.0085, mat, 0)
    h_box(geo, z0, z1, y - 0.0013, y + 0.0013, 0, 0.0022, "SlotDark", 0)
    for a, b in ((z0, z0 + 0.0022), (0.06045, 0.06175), (z1 - 0.0022, z1)):
        h_box(geo, a, b, y - 0.0014, y + 0.0014, 0.001, 0.0110, mat, 0.0002)
    for i in range(82):
        z = 0.0495 + i * 0.00106
        if abs(z - 0.0611) > 0.0013:
            for side in (-1, 1):
                geo.quad((-0.0070, y + side * 0.00118, z), Z, -X * -side, 0.0005, 0.0060, "Gold")
    # Latch at the front end
    h_box(geo, z1, z1 + 0.0050, y - 0.0030, y + 0.0030, 0, 0.0070, mat, 0.0005)
    geo.prism(frame((0, y - 0.0022, 0), Z, -X) @ np.diag([1, 1, -1, 1.0]) @ frame((0, 0, 0)), [(z1 + 0.0010, 0.0060), (z1 + 0.0062, 0.0060), (z1 + 0.0082, 0.0120), (z1 + 0.0072, 0.0150), (z1 + 0.0030, 0.0145), (z1 + 0.0008, 0.0105)], 0, 0.0044, mat, bevel=0.0004)


def rear_port(geo, y, h, width, height, kind):
    """Opening of a connector at the rear. width along y, height along h."""
    m = frame((-h, y, -0.0042), Y, X)          # normal = -Z
    a, b = width / 2, height / 2
    colour = {"usb2": "SlotDark", "usb3": "PlasticBlue", "usbr": "AccentOrange", "lan": "SlotDark", "hdmi": "PlasticBlack", "dp": "PlasticBlack"}[kind]
    outer = rounded(-a, a, -b, b, 0.0004, 2)
    if kind == "dp":
        outer = [(-a, -b), (a - 0.002, -b), (a, -b + 0.002), (a, b), (-a, b)]
    inner = [(u * (1 - 0.0009 / a), v * (1 - 0.0009 / b)) for u, v in outer]
    geo.prism(m, outer, -0.0060, 0, "Chrome", [inner], bevel=0.0001)
    geo.push(m)
    geo.quad((0, 0, -0.0045), X, Y, width * 0.96, height * 0.94, "SlotDark")
    if kind == "lan":
        geo.box((-a * 0.45, b * 0.55, -0.0044), (a * 0.45, b * 0.95, -0.0004), "SlotDark", 0)
        for i in range(8):
            geo.box((-a * 0.6 + i * a * 0.17, -b * 0.8, -0.004), (-a * 0.6 + i * a * 0.17 + 0.0005, -b * 0.3, -0.0012), "Gold", 0)
        geo.box((-a * 0.92, b * 0.72, -0.002), (-a * 0.55, b * 0.92, -0.0003), "GlowGreen", 0.0001)
    else:
        geo.box((-a * 0.78, -b * 0.10, -0.0045), (a * 0.78, b * 0.34, -0.0006), colour if colour != "SlotDark" else "PlasticBlack", 0.0002)
    geo.pop()


def rear_connectors(geo, name, slots):
    """Block of connectors that reaches through the rear wall, and the thin steel shield."""
    # Shield with one opening per connector
    m = frame((0, 0, -0.0006), -X, Y)
    blocks = [(-0.0190, -0.0050), (-0.0400, -0.0220), (-0.0570, -0.0430), (-0.0775, -0.0600), (-0.0945, -0.0805)]
    holes = [(0.0010, 0.0335 if i != 1 else 0.0200, a - 0.0003, b + 0.0003) for i, (a, b) in enumerate(blocks)]
    geo.sheet(m, -0.0015, 0.0425, -0.1625, -0.0030, 0.0007, "Steel" if name == "motherlode" else "AluminiumBlack", holes, 0.03)
    metal = "Chrome"
    for i, (a, b) in enumerate(blocks):
        top = 0.0330 if i != 1 else 0.0195
        h_box(geo, -0.0036, 0.0215 if i != 1 else 0.0160, a, b, 0.0, top, metal, 0.0004, 0.012)
        mid, width = (a + b) / 2, b - a
        if i == 1:
            rear_port(geo, mid, 0.0060, 0.0155, 0.0056, "hdmi")
            rear_port(geo, mid, 0.0145, 0.0160, 0.0056, "dp")
        elif i == 3:
            rear_port(geo, mid, 0.0245, 0.0150, 0.0135, "lan")
            for h in (0.0045, 0.0125):
                rear_port(geo, mid, h, 0.0138, 0.0062, "usb3")
        else:
            for k, h in enumerate((0.0045, 0.0125, 0.0215, 0.0290)):
                rear_port(geo, mid, h, 0.0134, 0.0062, "usb2" if i == 0 else "usbr" if i == 4 and k == 3 else "usb3")
    for y in (-0.1010, -0.1085):               # antennas
        geo.cylinder((-0.0120, y, 0.004), -Z, 0.0031, 0.0145, "Gold", 14)
        geo.cylinder((-0.0120, y, -0.0101), -Z, 0.0008, 0.0008, "SlotDark", 8, 0)
    h_box(geo, 0.0010, 0.0150, -0.1130, -0.0970, 0, 0.0170, metal, 0.0004)
    h_box(geo, -0.0004, 0.0120, -0.1590, -0.1170, 0, 0.0280, "PlasticBlack", 0.0006, 0.012)
    colours = ("AccentTeal", "AccentBlue", "AccentOrange", "PlasticBlack", "PlasticGrey", "PlasticBlack")
    for i in range(6):
        h, y = 0.0070 + (i % 2) * 0.0135, -0.1245 - (i // 2) * 0.0135
        geo.ring((-h, y, -0.0008), -Z, 0.0019, 0.0041, 0.0028, colours[i], 18, 0.0004)
        geo.cylinder((-h, y, -0.0010), -Z, 0.0019, 0.0003, "SlotDark", 12, 0)
    if name == "baseline":
        # Cover above the connectors with a light line
        side = frame((0, 0, 0), Z, -X)          # local x = z, y = h, z = -y
        profile = [(0.0010, 0.0340), (0.0010, 0.0385), (0.0210, 0.0385), (0.0300, 0.0320), (0.0300, 0.0020), (0.0285, 0.0020), (0.0285, 0.0310), (0.0200, 0.0370), (0.0025, 0.0370), (0.0025, 0.0340)]
        geo.prism(side, profile, 0.0040, 0.1600, "AluminiumBlack", bevel=0.0004, smooth=0)
        for y in (-0.0045, -0.1600):
            h_box(geo, 0.0012, 0.0298, y, y + 0.0012, 0.002, 0.0318, "AluminiumBlack", 0.0003)
            h_box(geo, 0.0012, 0.0210, y, y + 0.0012, 0.030, 0.0380, "AluminiumBlack", 0.0003)
        f = face_frame()
        geo.prism(f, [(0.0050, -0.1540), (0.0068, -0.1540), (0.0068, -0.0300), (0.0050, -0.0282)], 0.0380, 0.0389, "GlowViolet", bevel=0.0002)
        for i in range(7):
            geo.prism(f, [(0.0098, -0.148 + i * 0.006), (0.0190, -0.142 + i * 0.006), (0.0190, -0.140 + i * 0.006), (0.0098, -0.146 + i * 0.006)], 0.0383, 0.0388, "AluminiumGrey", bevel=0.0002, smooth=0)
        geo.push(frame((0, 0, 0)))
        geo.decal("baseline", (-0.0385, -0.0680, 0.0145), -Y, Z, height=0.0078)
        geo.pop()


def sata_ports(geo):
    y = L.SATA_Y
    for i in range(3):
        c = y - 0.0075 + i * 0.0155
        h_box(geo, 0.2285, 0.2438, c - 0.0072, c + 0.0072, 0.0004, 0.0150, "PlasticBlack", 0.0005)
        for h in (0.0042, 0.0110):
            for lo, hi, a, b in ((-0.0055, 0.0055, h - 0.0008, h + 0.0008), (0.0040, 0.0055, h - 0.0008, h + 0.0024)):
                geo.quad((-(a + b) / 2, c + (lo + hi) / 2, 0.24385), Y, -X, hi - lo, b - a, "SlotDark")
            geo.quad((-h + 0.0003, c - 0.0005, 0.24388), Y, -X, 0.0085, 0.0003, "Gold")


def pin_header(geo, z, y, columns, rows=2, pitch=0.00254, along="z", shell=None):
    for i in range(columns):
        for j in range(rows):
            a, b = (i - (columns - 1) / 2) * pitch, (j - (rows - 1) / 2) * pitch
            pz, py = (z + a, y + b) if along == "z" else (z + b, y + a)
            h_box(geo, pz - 0.00115, pz + 0.00115, py - 0.00115, py + 0.00115, 0, 0.0025, "PlasticBlack", 0)
            h_box(geo, pz - 0.00032, pz + 0.00032, py - 0.00032, py + 0.00032, 0.0025, 0.0085, "Gold", 0)
    if shell:
        w, d = (columns * pitch / 2 + 0.001, rows * pitch / 2 + 0.001)
        w, d = (w, d) if along == "z" else (d, w)
        geo.prism(face_frame(), rounded(z - w - 0.0008, z + w + 0.0008, y - d - 0.0008, y + d + 0.0008, 0.0004, 1), 0, 0.0088, shell, [rounded(z - w, z + w, y - d, y + d, 0.0002, 1)], bevel=0.0002)


def build(name, slots):
    style = STYLE[name]
    random.seed(slots * 7 + len(name))
    height = L.BOARD_HEIGHT[slots]
    big = height > 0.25
    better = slots in (2, 4)
    geo = Geo()
    start = len(geo.p)
    geo.box((0, 0, 0), (-L.PCB + 0.0001, -height, L.BOARD_DEPTH), style["pcb"], 0.0001)
    geo.grid((-L.PCB, -height + 0.0001, 0.0001), Z * (L.BOARD_DEPTH - 0.0002), Y * (height - 0.0002), 42, int(height / 0.0058), style["pcb"])
    board_uv(geo, start)
    geo.push(frame((-L.PCB, 0, 0)))

    socket(geo)
    for i, z in enumerate(L.RAM_Z):
        ram_slot(geo, z, style["ram"][(i + 1) % 2])
    for i in range(slots):
        pcie_slot(geo, L.SLOT_Y[i], name == "baseline" or slots >= 3, style["slot"])
    rear_connectors(geo, name, slots)

    # Voltage supply around the socket
    sink = style["sink"]
    if name == "motherlode":
        ribbed_sink(geo, 0.0440, 0.0610, -0.1160, -0.0340, 0.0270 if better else 0.0200, sink, 6, "y")
        ribbed_sink(geo, 0.0660, 0.1340, -0.0245, -0.0070, 0.0240 if better else 0.0180, sink, 6, "z")
    else:
        for z0, z1, y0, y1, cut in ((0.0440, 0.0610, -0.1160, -0.0340, "y"), (0.0660, 0.1340, -0.0245, -0.0070, "z")):
            ribbed_sink(geo, z0, z1, y0, y1, 0.0200, sink, 4 if cut == "y" else 4, cut)
            f = face_frame()
            c = 0.0035
            geo.prism(f, [(z0 + c, y0), (z1, y0), (z1, y1 - c), (z1 - c, y1), (z0, y1), (z0, y0 + c)], 0.0200, 0.0245, sink, bevel=0.0009, smooth=0)
            if cut == "y":
                geo.prism(f, [(z0 + 0.0050, y0 + 0.010), (z0 + 0.0064, y0 + 0.0114), (z0 + 0.0064, y1 - 0.006), (z0 + 0.0050, y1 - 0.006)], 0.0242, 0.0249, "GlowViolet" if better or big else "AluminiumGrey", bevel=0.0002)
            for k in range(3):
                if cut == "y":
                    geo.prism(f, [(z0 + 0.0092, y0 + 0.012 + k * 0.007), (z1 - 0.0022, y0 + 0.018 + k * 0.007), (z1 - 0.0022, y0 + 0.021 + k * 0.007), (z0 + 0.0092, y0 + 0.015 + k * 0.007)], 0.0243, 0.0248, "AluminiumGrey", bevel=0.0002, smooth=0)
    if big:
        geo.tube([(-0.0065, -0.0300, 0.0525), (-0.0065, -0.0220, 0.0535), (-0.0065, -0.0165, 0.0590), (-0.0065, -0.0158, 0.0680)], 0.0030, "Copper" if name == "motherlode" else "Nickel", 10, True, 5)
    if name == "motherlode":
        geo.push(frame((-0.0202 if not better else -0.0272, 0, 0)))
        geo.pop()
    else:
        geo.decal("baseline", (-0.0245, -0.0158, 0.1000), Z, Y, height=0.0072)
    phases = 8 if better or big else 6
    for i in range(phases):
        y = -0.0400 - i * 0.0700 / (phases - 1)
        choke(geo, 0.0668, y, 0.0072, 0.0060, style["choke"])
    for i in range(6 if better or big else 4):
        z = 0.0740 + i * 0.0520 / ((6 if better or big else 4) - 1)
        choke(geo, z, -0.0300, 0.0072, 0.0060, style["choke"])
        capacitor(geo, z + 0.0043, -0.0385, 0.0028, 0.0082, style["cap"])
    for i in range(5):
        capacitor(geo, 0.1360 + (i % 2) * 0.0068, -0.0440 - i * 0.0070, 0.0030, 0.0088, style["cap"])
    for i in range(6):
        capacitor(geo, 0.0790 + i * 0.0078, -0.1128 - (i % 2) * 0.0008, 0.0028, 0.0082, style["cap"])
    for i in range(4):
        capacitor(geo, 0.0545 - i * 0.0072, -0.0230 + (i % 2) * 0.0010, 0.0032, 0.0098, style["cap"])
    for i in range(3):
        capacitor(geo, 0.1700, -0.0200 - i * 0.045, 0.0028, 0.0080, style["cap"])

    # Chipset, extra drives
    cz, cy = L.CHIPSET_Z, L.CHIPSET_Y
    if name == "motherlode":
        ribbed_sink(geo, cz - 0.0200, cz + 0.0200, cy - 0.0200, cy + 0.0200, 0.0108, sink, 11, "y", 0.0030)
        h_box(geo, cz - 0.0200, cz + 0.0200, cy - 0.0055, cy + 0.0055, 0.0040, 0.0112, sink, 0.0005)
        geo.decal("motherlode", (-0.0112, cy, cz), Z, Y, width=0.036)
    else:
        h_box(geo, cz - 0.0190, cz + 0.0190, cy - 0.0190, cy + 0.0190, 0.0010, 0.0045, sink, 0.0004)
        f = face_frame()
        geo.prism(f, [(cz - 0.0140, cy - 0.0205), (cz + 0.0205, cy - 0.0205), (cz + 0.0205, cy + 0.0140), (cz + 0.0140, cy + 0.0205), (cz - 0.0205, cy + 0.0205), (cz - 0.0205, cy - 0.0140)], 0.0042, 0.0105, sink, bevel=0.0010, smooth=0)
        geo.prism(f, [(cz - 0.0150, cy - 0.0120), (cz - 0.0130, cy - 0.0120), (cz + 0.0140, cy + 0.0150), (cz + 0.0120, cy + 0.0150)], 0.0102, 0.0109, "GlowViolet", bevel=0.0002, smooth=0)
        geo.decal("baseline", (-0.0105, cy - 0.0145, cz + 0.004), Z, Y, height=0.0042)
    for i in range(slots if big else 1):
        y = L.SLOT_Y[i] - 0.0203
        if y - 0.011 < -height or (i == 1 and False):
            continue
        h_box(geo, 0.0500, 0.0520, y - 0.0110, y + 0.0110, 0, 0.0040, "PlasticBlack", 0.0003)
        start = len(geo.p)
        h_box(geo, 0.0515, 0.1480, y - 0.0109, y + 0.0109, 0.0022, 0.0030, style["pcb"], 0.0001)
        board_uv(geo, start)
        if better or name == "baseline":
            h_box(geo, 0.0530, 0.1475, y - 0.0112, y + 0.0112, 0.0030, 0.0062, sink, 0.0006, 0.012)
            for k in range(7):
                h_box(geo, 0.0540, 0.1390, y - 0.0106 + k * 0.0031, y - 0.0088 + k * 0.0031, 0.0058, 0.0082, sink, 0.0003)
            geo.screw((-0.0062, y, 0.1438), -X, 0.0022, "ScrewBlack")
        else:
            for k in range(3):
                chip(geo, 0.0660 + k * 0.026, y, 0.0190, 0.0150, 0.0014, f"chip{k}", False, 0.0030)
            geo.screw((-0.0030, y, 0.1478), -X, 0.0026, "Screw")

    # Connectors
    power_socket(geo, frame((0, L.ATX_Y, L.ATX_Z), -Y, Z), 12, 2, 0.0125)
    power_socket(geo, frame((0, L.EPS_Y, L.EPS_Z), Z, Y), 4, 2, 0.0125)
    sata_ports(geo)
    pin_header(geo, 0.2360, -0.1680, 10, 2, 0.0020, "y", "PlasticBlack" if name == "baseline" else "PlasticBlue")
    low = -height + 0.0055
    for i, (z, count) in enumerate(((0.0400, 5), (0.0620, 5), (0.0880, 5), (0.1500, 5), (0.2180, 10))):
        pin_header(geo, z, low, count, 2, 0.00254, "z", "PlasticBlack" if i % 2 else None)
    for z, y in ((0.1480, -0.0085), (0.2340, -0.0600), (0.1520, -0.1480), (0.0400, -0.1490 if big else -0.1490)):
        h_box(geo, z - 0.0052, z + 0.0052, y - 0.0022, y + 0.0022, 0, 0.0032, "PlasticWhite" if name == "motherlode" else "PlasticBlack", 0.0003)
        h_box(geo, z - 0.0034, z + 0.0034, y + 0.0014, y + 0.0022, 0.003, 0.0098, "PlasticWhite" if name == "motherlode" else "PlasticBlack", 0.0002)
        for k in range(4):
            h_box(geo, z - 0.0042 + k * 0.00254, z - 0.0036 + k * 0.00254, y - 0.0006, y, 0.003, 0.0105, "Gold", 0.0001)

    # Battery, chips, sound
    f = face_frame()
    bz, by = 0.1620, -0.2235
    geo.ring((0, by, bz), -X, 0.0098, 0.0112, 0.0042, "PlasticBlack", 28, 0.0004)
    geo.cylinder((-0.0008, by, bz), -X, 0.0098, 0.0038, "Chrome", 32, 0.0005)
    h_box(geo, bz - 0.0020, bz + 0.0020, by + 0.0050, by + 0.0125, 0.0040, 0.0050, "Chrome", 0.0002)
    chip(geo, 0.1660, -0.1950, 0.0130, 0.0080, 0.0016, "chip3")
    chip(geo, 0.0370, -0.1300, 0.0100, 0.0100, 0.0012, "chip1")
    chip(geo, 0.0130, -0.1850, 0.0095, 0.0095, 0.0014, "chip2")
    chip(geo, 0.2060, -0.1920 if not big else -0.2620, 0.0140, 0.0100, 0.0014, "chip0")
    chip(geo, 0.1480, -0.1120, 0.0070, 0.0070, 0.0010)
    chip(geo, 0.1610, -0.0900, 0.0050, 0.0040, 0.0010)
    for i in range(5):
        capacitor(geo, 0.0270 + (i % 2) * 0.0075, -0.1760 - i * 0.0078, 0.0030, 0.0068, "CapGold")
    for z, y in ((0.1760, -0.1700), (0.0420, -0.1610)):
        geo.prism(f, rounded(z - 0.0055, z + 0.0055, y - 0.0021, y + 0.0021, 0.0020, 4), 0.0004, 0.0036, "Chrome", bevel=0.0005)
    if big:
        for i in range(6):
            capacitor(geo, 0.1640 + i * 0.0120, -0.2850 + (i % 2) * 0.004, 0.0030, 0.0080, style["cap"])
        chip(geo, 0.1700, -0.2620, 0.0120, 0.0120, 0.0014, "chip1")
    if better:
        for i in range(2):                      # power and reset button
            c = 0.2000 + i * 0.0110
            h_box(geo, c - 0.0040, c + 0.0040, low - 0.0030 + 0.0120, low + 0.0050 + 0.0120, 0, 0.0040, "PlasticBlack", 0.0005)
            geo.cylinder((-0.0040, low + 0.0130, c), -X, 0.0024, 0.0016, "AccentOrange" if i == 0 else "PlasticGrey", 14)
    if name == "baseline":
        for i in range(int(height / 0.0095) - 1):      # small lights along the front edge
            y = -0.006 - i * 0.0095
            if better or i % 2 == 0:
                h_box(geo, 0.2422, 0.2436, y - 0.0016, y + 0.0016, 0, 0.0009, "GlowViolet", 0.0001)

    # Screws
    for z, y in ((0.00635, -0.0102), (0.00635, -0.1651), (0.1638, -0.0102), (0.1638, -0.1651), (0.2375, -0.1600), *(((0.00635, -0.2870), (0.1638, -0.2870)) if big else ((0.2375, -0.2380),))):
        geo.screw((0, y, z), -X, 0.0032, "Screw")

    # Tiny parts
    blocked = [(z - 0.004, z + 0.004, -0.150, 0) for z in L.RAM_Z]
    blocked += [(0.040, 0.146, y - 0.005, y + 0.005) for y in L.SLOT_Y[:slots]]
    blocked += [(0.050, 0.150, y - 0.0315, y - 0.0090) for y in L.SLOT_Y[:slots if big else 1]]
    blocked += [(-0.01, 0.031, -0.164, 0), (0.043, 0.071, -0.118, -0.026), (0.065, 0.135, -0.0425, -0.005), (0.070, 0.1335, -0.1165, -0.040), (0.133, 0.147, -0.078, -0.040),
                (cz - 0.022, cz + 0.022, cy - 0.022, cy + 0.022), (0.2260, 0.245, -0.152, -0.090), (0.024, 0.060, -0.030, 0), (0.2270, 0.245, -0.236, -0.155),
                (0.150, 0.174, -0.236, -0.188), (0.150, 0.232, -0.1605, -0.1465), (0.0, 0.244, -height, low + 0.005), (0.022, 0.040, -0.215, -0.170), (0.0315, 0.0425, -0.136, -0.124)]
    tiny_parts(geo, (0.004, 0.240, -height + 0.012, -0.004), 170 if big else 130, slots + 11, blocked)
    tiny_parts(geo, (L.CPU_Z - 0.006, L.CPU_Z + 0.006, L.CPU_Y - 0.006, L.CPU_Y + 0.006), 14, 5, (), 0.0040)
    geo.pop()

    part = Part(f"board_{name}_{slots}")
    part.node("Body", geo)
    s = -L.PCB
    part.empty("Slot_Cpu", (s - L.SOCKET_H, L.CPU_Y, L.CPU_Z))
    part.empty("Slot_Cooler", (s - L.SOCKET_H - L.CPU_H, L.CPU_Y, L.CPU_Z))
    part.empty("Slot_Ram", (s, L.RAM_Y, L.RAM_Z[1]))
    for i in range(slots):
        part.empty(f"Slot_Gpu{i + 1}", (s, L.SLOT_Y[i], 0))
    part.empty("Label", (s - 0.0003, -0.1535, 0.1930), Z, Y)
    part.export(OUT, distance=0.035)


OUT = None


def run(folder, wanted):
    global OUT
    OUT = folder
    for name in STYLE:
        for slots in (1, 2, 3, 4):
            if wanted(f"board_{name}_{slots}"):
                build(name, slots)
