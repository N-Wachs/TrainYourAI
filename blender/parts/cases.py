"""PC cases: the old office tower, Boxwood (plain, dark) and Monolit (white, window), each brand in three sizes.

Origin: middle of the bottom. Nodes: Panel_Side (left panel, own origin in its middle), RearFan with Fan_Rear (hide it with the
water cooling), Fan_Front_N, SlotCover_N (cover of the slots of graphics card N, hide it when the card is plugged in),
Slot_Board, Slot_Psu, Slot_Ssd, Label (small display at the front).
"""
from common import *

T = 0.0010      # sheet metal


class Look:
    def __init__(self, inside, outside, plastic, holes, screw):
        self.inside, self.outside, self.plastic, self.holes, self.screw = inside, outside, plastic, holes, screw


LOOKS = {
    "old": Look("Steel", "PaintOld", "PlasticOld", "HolesSteel", "Screw"),
    "boxwood": Look("PaintBlack", "PaintBlack", "PlasticBlack", "HolesBlackFine", "ScrewBlack"),
    "monolit": Look("PaintWhite", "PaintWhite", "PlasticWhite", "HolesWhite", "ScrewBlack"),
}


def rear_wall(geo, c, look, brand, slots):
    """Rear wall with openings for connectors, slots, power supply and fan."""
    back = frame((0, 0, c.rear_z + T), -X, Y)          # local x = -x, normal = -Z
    s = c.surface_x
    fan_x, fan_y = s - L.REAR_FAN_H, c.board_y + L.REAR_FAN_Y
    fan = 0.092 if brand == "old" else 0.120
    window = fan / 2 * 0.95
    top_slot = c.board_y + L.SLOT_Y[0] + 0.0075
    pitch = 0.02032
    holes = [
        (-(s + 0.0010), -(s - 0.0420), c.board_y - 0.1620, c.board_y - 0.0034),
        (-c.psu_x - 0.0715, -c.psu_x + 0.0715, c.psu_y + 0.0030, c.psu_y + 0.0830),
        (-fan_x - window, -fan_x + window, fan_y - window, fan_y + window),
    ]
    for i in range(slots * 2):
        y1 = top_slot - i * pitch - 0.0008
        holes.append((-(s + 0.0004), -(s - 0.1165), y1 - pitch + 0.0022, y1))
    geo.sheet(back, -c.w / 2 + 0.0020, c.w / 2 - 0.0020, 0.0080, c.h - 0.0030, T, look.inside, holes, 0.025)
    m = back @ frame((-fan_x, fan_y, 0))
    ring = circle(fan / 2 * 0.945, 56)
    geo.prism(m, [(-window - 0.0002, -window - 0.0002), (window + 0.0002, -window - 0.0002), (window + 0.0002, window + 0.0002), (-window - 0.0002, window + 0.0002)], 0, T, look.inside, [ring], bevel=0)
    geo.mesh_patch(m @ frame((0, 0, 0.0005)), circle(fan / 2 * 0.955, 40), look.holes)
    for sx in (-1, 1):
        for sy in (-1, 1):
            geo.screw((fan_x + sx * fan * 0.4375, fan_y + sy * fan * 0.4375, c.rear_z), -Z, 0.0036, "ScrewBlack")
    # Ledge for the screws of the slots
    low = top_slot - slots * 2 * pitch - 0.004
    geo.box((s - 0.1138, low, c.rear_z - 0.0125), (s - 0.1127, top_slot + 0.006, c.rear_z + 0.0003), look.inside, 0.0002)
    # Folded edges
    geo.box((-c.w / 2 + 0.0020, 0.0080, c.rear_z), (-c.w / 2 + 0.0030, c.h - 0.0030, c.rear_z + 0.0140), look.inside, 0.0003, 0.03)
    covers = []
    for n in range(slots):
        cover = Geo()
        for k in range(2):
            y1 = top_slot - (n * 2 + k) * pitch - 0.0002
            y0 = y1 - pitch + 0.0010
            slits = [(-s + 0.0160 + j * 0.0058, -s + 0.0160 + j * 0.0058 + 0.0036, y0 + 0.0040, y1 - 0.0040) for j in range(15)]
            cover.sheet(frame((0, 0, c.rear_z + T + 0.0008), -X, Y), -s + 0.0010, -s + 0.1150, y0, y1, 0.0007, look.inside, slits, 0.05)
            cover.sheet(frame((s - 0.1150, 0, 0), Z, Y), c.rear_z - 0.0110, c.rear_z + T + 0.0008, y0, y1, 0.0009, look.inside, (), 0.05)
            cover.thumb_screw((s - 0.1159, (y0 + y1) / 2, c.rear_z - 0.0055), -X, look.screw)
        covers.append(cover)
    return covers, (fan_x, fan_y, fan)


def tray(geo, c, look, brand):
    """Wall behind the board with cable openings and brass spacers."""
    side = frame((c.tray_x + T, 0, 0), Z, Y)           # local x = z, y = y, normal = -X
    z0, z1 = c.rear_z + T, c.front_z - T
    holes = [(c.board_z + 0.0620, c.board_z + 0.1380, c.board_y - 0.1200, c.board_y - 0.0300)]
    grommets = []
    if brand == "old":
        holes.append((c.board_z + 0.2650, c.board_z + 0.2800, 0.0300, 0.0700))
    else:
        for z, y0, y1 in ((0.2620, -0.1560, -0.0860), (0.2620, -0.2400, -0.1700), (0.3380, -0.2100, -0.1400), (0.3380, -0.2950, -0.2250)):
            y0, y1 = c.board_y + y0, c.board_y + y1
            if y0 < c.psu_y + 0.0920:
                y0 = c.psu_y + 0.0940
            if y1 - y0 < 0.03:
                continue
            z += c.board_z
            holes.append((z - 0.0120, z + 0.0120, y0, y1))
            grommets.append((z, y0, y1))
        holes.append((c.board_z + 0.0180, c.board_z + 0.0540, c.board_y + 0.0012, c.board_y + 0.0085))
        holes.append((c.rear_z + 0.1750, c.rear_z + 0.2200, c.psu_y + 0.0250, c.psu_y + 0.0750))
    geo.sheet(side, z0, z1, 0.0080, c.h - 0.0030, T, look.inside, holes, 0.020)
    f = frame((c.tray_x, 0, 0), Z, Y)
    for z, y0, y1 in grommets:
        outer, inner = rounded(z - 0.0145, z + 0.0145, y0 - 0.0025, y1 + 0.0025, 0.0060, 5), rounded(z - 0.0100, z + 0.0100, y0 + 0.0020, y1 - 0.0020, 0.0040, 5)
        geo.prism(f, outer, -0.0002, 0.0022, "Rubber", [inner], bevel=0.0008)
        count = 9
        for side_z in (-1, 1):                          # flaps of the rubber
            for i in range(count):
                a = y0 + 0.0020 + (y1 - y0 - 0.0040) * i / count
                b = a + (y1 - y0 - 0.0040) / count - 0.0005
                geo.push(f)
                geo.box((z + side_z * 0.0103, a, 0.0002), (z + side_z * 0.0006, b, 0.0012), "Rubber", 0.0002)
                geo.pop()
    # Stamped ridges
    if brand != "old":
        m = frame((c.tray_x, 0, 0), Z, Y)
        a, b = c.board_z + 0.3680, c.front_z - 0.0330
        low, high = c.psu_y + 0.1050, c.h - 0.0350
        if b - a > 0.012:                               # mounting rail with holes
            geo.prism(m, rounded(a, b, low, high, 0.0040, 4), -0.0004, 0.0014, look.inside, bevel=0.0008)
            for i in range(int((high - low - 0.02) / 0.0200)):
                hole = rounded((a + b) / 2 - 0.0022, (a + b) / 2 + 0.0022, low + 0.0120 + i * 0.0200, low + 0.0220 + i * 0.0200, 0.0021, 4)
                geo.prism(m, hole, 0.0013, 0.00145, "SlotDark", bevel=0)
        for z in (0.2990, 0.0300, 0.1500, 0.2200):      # loops for cable ties
            y = c.board_y - 0.3260
            if y > c.psu_y + 0.1000:
                geo.box((c.tray_x - 0.0022, y, c.board_z + z), (c.tray_x + 0.0002, y + 0.0035, c.board_z + z + 0.0140), look.inside, 0.0007)
                geo.quad((c.tray_x - 0.0002, y + 0.0060, c.board_z + z + 0.0070), Z, Y, 0.0120, 0.0040, "SlotDark")
    for z, y in ((0.00635, -0.0102), (0.00635, -0.1651), (0.00635, -0.2870), (0.1638, -0.0102), (0.1638, -0.1651), (0.1638, -0.2870), (0.2375, -0.1600)):
        at = (c.tray_x, c.board_y + y, c.board_z + z)
        geo.prism(frame(at, Z, Y), circle(0.0031, 6), 0, L.STANDOFF - 0.0001, "Gold", bevel=0.0002, smooth=0)
        geo.quad((c.board_x - 0.00002, c.board_y + y, c.board_z + z), Z, Y, 0.0028, 0.0028, "SlotDark")


def chassis(geo, c, look, brand):
    """Floor, top, front sheet and the frame around the open side."""
    w = c.w / 2 - 0.0020
    up = frame((0, 0.0080, 0), Z, X)                   # local x = z, y = x, normal = Y
    depth0, depth1 = c.rear_z, c.front_z
    fz = c.rear_z + 0.0700
    floor_holes = [] if brand == "old" else [(fz - 0.0580, fz + 0.0580, c.psu_x - 0.0580, c.psu_x + 0.0580)]
    geo.sheet(up, depth0, depth1, -w, w, T, look.inside, floor_holes, 0.025)
    if floor_holes:
        geo.push(up)
        geo.quad((fz, c.psu_x, 0.0004), X, Y, 0.1160, 0.1160, look.holes)
        geo.pop()
        geo.box((c.psu_x - 0.0650, 0.0045, fz - 0.0650), (c.psu_x + 0.0650, 0.0075, fz - 0.0600), "PlasticBlack", 0.0006)
        geo.box((c.psu_x - 0.0650, 0.0045, fz + 0.0600), (c.psu_x + 0.0650, 0.0075, fz + 0.0650), "PlasticBlack", 0.0006)
        for z in (c.rear_z + 0.0180, c.rear_z + 0.1280):   # pads below the power supply
            geo.box((c.psu_x - 0.0650, 0.0088, z - 0.0040), (c.psu_x + 0.0650, c.psu_y - 0.0004, z + 0.0040), "Rubber", 0.0008)
    top_y = c.h - 0.0030
    top_holes = []
    if brand != "old" and c.h > 0.45:
        top_holes = [(c.rear_z + 0.0500, c.front_z - 0.0700, -0.0680, 0.0680)]
    geo.sheet(frame((0, top_y - T, 0), Z, X), depth0, depth1, -w, w, T, look.inside, top_holes, 0.025)
    if top_holes:
        a, b, p, q = top_holes[0]
        geo.push(frame((0, top_y - 0.0006, 0), Z, X))
        geo.quad(((a + b) / 2, 0, 0), X, Y, b - a, q - p, look.holes)
        for k in (0.33, 0.66):
            z = a + (b - a) * k
            geo.box((z - 0.0040, p, -0.0006), (z + 0.0040, q, 0.0003), look.inside, 0.0002)
        geo.pop()
    # Frame around the opening
    x0, x1 = -c.w / 2 + 0.0020, -c.w / 2 + 0.0030
    for y0, y1 in ((0.0080, 0.0200 if brand != "old" else 0.0130), (c.h - 0.0100, c.h - 0.0030)):
        geo.box((x0, y0, depth0), (x1, y1, depth1), look.inside, 0.0003, 0.03)
    geo.box((x0, 0.0080, c.front_z - 0.0160), (x1, c.h - 0.0030, c.front_z), look.inside, 0.0003, 0.03)
    for y in np.linspace(0.05, c.h - 0.05, 4):          # slots for the hooks of the panel
        geo.quad((x0 - 0.00003, y, c.front_z - 0.0080), Z, Y, 0.0040, 0.0140, "SlotDark")
    geo.box((-x0 - 0.0002, 0.0080, depth0), (-x1 - 0.0002, c.h - 0.0030, depth0 + 0.012), look.inside, 0.0003)


def front_fans(geo, c, look, brand, part):
    """Front sheet with round openings, returns the wheels."""
    count, size = c.front_fans, c.fan_size
    x = -0.0080 if brand != "old" else -0.0050
    step = size + 0.0025
    middle = c.h * 0.5 if brand != "old" else 0.0790
    centres = [middle + (i - (count - 1) / 2) * step for i in range(count)]
    window = size / 2 * 0.95
    m = frame((0, 0, c.front_z - T), X, Y)
    geo.sheet(m, -c.w / 2 + 0.0020, c.w / 2 - 0.0020, 0.0080, c.h - 0.0030, T, look.inside, [(x - window, x + window, y - window, y + window) for y in centres], 0.025)
    wheels = []
    for i, y in enumerate(centres):
        q = m @ frame((x, y, 0))
        geo.prism(q, [(-window - 0.0002, -window - 0.0002), (window + 0.0002, -window - 0.0002), (window + 0.0002, window + 0.0002), (-window - 0.0002, window + 0.0002)], 0, T, look.inside, [circle(size / 2 * 0.95, 48)], bevel=0)
        wheel, matrix = case_fan(geo, frame((x, y, c.front_z - T - 0.0127), -X, Y), size, 0.025, "PlasticBlack" if brand != "old" else "PlasticGrey",
                                 light="GlowWhite" if brand == "monolit" and c.h > 0.45 else None, wheel_mat="PlasticFan" if brand != "monolit" else "PlasticFanGrey")
        wheels.append((wheel, matrix))
    return wheels


def right_panel(geo, c, look):
    geo.box((c.w / 2 - 0.0012, 0.0085, c.rear_z + 0.0010), (c.w / 2, c.h - 0.0040, c.front_z - 0.0005), look.outside, 0.0005, 0.03)
    for y in (0.0600, c.h - 0.0600):
        geo.box((c.w / 2 - 0.0120, y - 0.0100, c.rear_z - 0.0010), (c.w / 2, y + 0.0100, c.rear_z + 0.0004), look.outside, 0.0004)
        geo.thumb_screw((c.w / 2 - 0.0070, y, c.rear_z - 0.0010), -Z, look.screw)


def side_panel(c, look, brand):
    """Removable panel at -X, own origin in its middle."""
    geo = Geo()
    x = -c.w / 2
    y0, y1, z0, z1 = 0.0085, c.h - 0.0040, c.rear_z + 0.0010, c.front_z - 0.0005
    middle = np.array([x + 0.0010, (y0 + y1) / 2, (z0 + z1) / 2])
    f = face_frame(-x - 0.0012)                        # local z = towards -X, 0 = inner side
    if brand == "monolit":
        a, b, p, q = z0 + 0.0220, z1 - 0.0100, y0 + (0.0950 if c.h > 0.45 else 0.0220), y1 - 0.0160
        geo.sheet(f, z0, z1, y0, y1, 0.0012, look.outside, [(a, b, p, q)], 0.03)
        pane = rounded(a - 0.0060, b + 0.0060, p - 0.0060, q + 0.0060, 0.0040, 4)
        geo.prism(f, pane, 0.0013, 0.0043, "Glass", bevel=0.0006)
        inner = rounded(a + 0.0040, b - 0.0040, p + 0.0040, q - 0.0040, 0.0030, 4)
        geo.prism(f, pane, 0.0011, 0.0013, "PlasticGloss", [inner], bevel=0)
        for z in (a + 0.0010, b - 0.0010):
            for y in (p + 0.0010, q - 0.0010):
                geo.cylinder(np.array([x - 0.0031, y, z]), -X, 0.0050, 0.0030, "Chrome", 24, 0.0006)
    elif brand == "boxwood":
        holes = [(z0 + 0.0700, z0 + 0.0700 + c.d * 0.5, y0 + 0.1200, y0 + 0.1200 + c.h * 0.30)] if c.h > 0.45 else []
        geo.sheet(f, z0, z1, y0, y1, 0.0012, look.outside, holes, 0.025)
        for a, b, p, q in holes:
            geo.push(f)
            geo.quad(((a + b) / 2, (p + q) / 2, 0.0006), X, Y, b - a, q - p, look.holes)
            geo.prism(np.eye(4), rounded(a - 0.0040, b + 0.0040, p - 0.0040, q + 0.0040, 0.0040, 4), 0.0010, 0.0018, look.outside, [rounded(a, b, p, q, 0.0020, 3)], bevel=0.0004)
            geo.pop()
        geo.decal("boxwood", (x - 0.00005, y1 - 0.0300, z1 - 0.0500), Z, Y, height=0.0070)
    else:
        slits = [(z0 + 0.0500 + i * 0.0090, z0 + 0.0500 + i * 0.0090 + 0.0040, p, p + 0.0420) for i in range(14) for p in (0.0900, 0.1400)]
        geo.sheet(f, z0, z1, y0, y1, 0.0012, look.outside, slits, 0.022)
        # Stamped frame
        geo.prism(f, rounded(z0 + 0.0250, z1 - 0.0250, y0 + 0.0250, y1 - 0.0250, 0.0120, 6), 0.0010, 0.0017, look.outside, [rounded(z0 + 0.0290, z1 - 0.0290, y0 + 0.0290, y1 - 0.0290, 0.0090, 6)], bevel=0.0005)
        geo.decal("badge_y2k", (x - 0.0001, y1 - 0.0750, z1 - 0.0700), Z, unit((0, 1, 0.06)), height=0.0300)
    # Folded edges and tabs with thumb screws at the rear
    for y in (y0, y1 - 0.0010):
        geo.box((x + 0.0011, y, z0 + 0.0200), (x + 0.0021 + 0.0060 * 0, y + 0.0010, z1 - 0.0200), look.outside, 0.0002)
    geo.box((x, y0 + 0.004, z0 - 0.0016), (x + 0.0130, y1 - 0.004, z0 - 0.0004 + 0.0004), look.outside, 0.0005, 0.04)
    for y in (0.0600, c.h - 0.0600):
        geo.thumb_screw((x + 0.0070, y, z0 - 0.0016), -Z, look.screw)
    shifted = Geo()
    shifted.merge(geo, frame(-middle))
    return shifted, frame(middle)


def power_button(geo, at, axis, radius, mat, light):
    m = frame_axis(at, axis)
    geo.lathe(m, [(radius + 0.0022, 0), (radius + 0.0022, 0.0006), (radius + 0.0016, 0.0012), (radius + 0.0003, 0.0012), (radius + 0.0003, 0.0002)], "Chrome", 28, 40)
    geo.lathe(m, [(radius, 0.0002), (radius, 0.0012), (radius - 0.0005, 0.0017), (0, 0.0015)], mat, 28, 40)
    return m


def usb(geo, at, right, normal, blue=True, small=False):
    up = np.cross(normal, right)
    m = frame(at, right, up)
    geo.push(m)
    if small:
        geo.prism(np.eye(4), rounded(-0.0047, 0.0047, -0.0018, 0.0018, 0.0017, 5), -0.0002, 0.0005, "Chrome", bevel=0.0002)
        geo.prism(np.eye(4), rounded(-0.0042, 0.0042, -0.0013, 0.0013, 0.0012, 5), 0.0003, 0.00055, "SlotDark", bevel=0)
        geo.box((-0.0032, -0.0004, 0.0003), (0.0032, 0.0004, 0.0007), "PlasticBlack", 0)
    else:
        geo.prism(np.eye(4), rounded(-0.0070, 0.0070, -0.0034, 0.0034, 0.0005, 2), -0.0002, 0.0005, "Chrome", bevel=0.0002)
        geo.quad((0, 0, 0.00053), X, Y, 0.0126, 0.0054, "SlotDark")
        geo.box((-0.0056, 0.0002, 0.0003), (0.0056, 0.0020, 0.0007), "PlasticBlue" if blue else "PlasticBlack", 0.0001)
    geo.pop()


def front_old(geo, c, look):
    """Bezel of the old office PC with drives, large button and vents."""
    w, z0, z1 = c.w / 2, c.front_z, c.d / 2 - 0.0040
    m = frame((0, 0, 0), X, Y)
    slits = [rounded(-0.0600, 0.0600, y - 0.0014, y + 0.0014, 0.0013, 3) for y in np.arange(0.0300, 0.1300, 0.0072)]
    bays = [(-0.0740, 0.0740, 0.3540, 0.3965), (-0.0740, 0.0740, 0.3055, 0.3465), (-0.0520, 0.0520, 0.2715, 0.2975)]
    openings = [[(a, p), (b, p), (b, q), (a, q)] for a, b, p, q in bays]
    # Front plate and the ring behind it
    geo.prism(m, rounded(-w, w, 0.0060, c.h, 0.0090, 6), z1 - 0.0060, z1, look.plastic, slits + openings, bevel=0.0024)
    geo.prism(m, rounded(-w, w, 0.0060, c.h, 0.0090, 6), z0, z1 - 0.0055, look.plastic, [rounded(-w + 0.0040, w - 0.0040, 0.0100, c.h - 0.0040, 0.0070, 6)], bevel=0.0006)
    geo.quad((0, 0.0790, z1 - 0.0062), X, Y, 0.1300, 0.1080, "SlotDark")
    # CD drive
    a, b, p, q = bays[0]
    geo.box((a + 0.0006, p + 0.0006, z1 - 0.0300), (b - 0.0006, q - 0.0006, z1 + 0.0008), "PlasticOld", 0.0010)
    geo.box((a + 0.0060, p + 0.0205, z1 + 0.0002), (b - 0.0060, q - 0.0060, z1 + 0.0024), "PlasticOldDark", 0.0010)
    geo.box((a + 0.0052, p + 0.0196, z1 + 0.0006), (b - 0.0052, p + 0.0202, z1 + 0.0010), "SlotDark", 0)
    geo.box((b - 0.0210, p + 0.0070, z1 + 0.0004), (b - 0.0090, p + 0.0120, z1 + 0.0028), "PlasticOld", 0.0008)
    geo.box((b - 0.0290, p + 0.0085, z1 + 0.0004), (b - 0.0262, p + 0.0100, z1 + 0.0012), "GlowOrange", 0.0002)
    geo.ring((a + 0.0120, p + 0.0095, z1 + 0.0004), Z, 0.0018, 0.0034, 0.0008, "PlasticOldDark", 16)
    geo.cylinder((a + 0.0120, p + 0.0095, z1 + 0.0004), Z, 0.0018, 0.0003, "SlotDark", 12, 0)
    geo.cylinder((a + 0.0270, p + 0.0095, z1 + 0.0004), Z, 0.0050, 0.0022, "PlasticOldDark", 24, 0.0006)
    geo.decal("dvd", (0.0050, p + 0.0098, z1 + 0.0008), X, Y, height=0.0042)
    # Empty bay with cover
    a, b, p, q = bays[1]
    geo.box((a + 0.0006, p + 0.0006, z1 - 0.0100), (b - 0.0006, q - 0.0006, z1 - 0.0006), "PlasticOld", 0.0012, 0.012)
    for k in range(3):
        geo.box((a + 0.0080, p + 0.0110 + k * 0.0095, z1 - 0.0010), (b - 0.0080, p + 0.0122 + k * 0.0095, z1 + 0.0003), "PlasticOld", 0.0005)
    # Floppy drive
    a, b, p, q = bays[2]
    geo.box((a + 0.0006, p + 0.0006, z1 - 0.0300), (b - 0.0006, q - 0.0006, z1 + 0.0004), "PlasticOld", 0.0008)
    geo.box((a + 0.0050, p + 0.0148, z1 + 0.0002), (b - 0.0050, p + 0.0190, z1 + 0.0006), "SlotDark", 0)
    geo.box((-0.0120, p + 0.0100, z1 + 0.0002), (0.0120, p + 0.0152, z1 + 0.0007), "SlotDark", 0)
    geo.box((b - 0.0180, p + 0.0050, z1 + 0.0002), (b - 0.0080, p + 0.0095, z1 + 0.0030), "PlasticOldDark", 0.0008)
    geo.box((a + 0.0090, p + 0.0060, z1 + 0.0002), (a + 0.0130, p + 0.0076, z1 + 0.0010), "GlowGreen", 0.0002)
    # Buttons and lights
    face = z1
    geo.lathe(frame_axis((0.0640, 0.2390, face), Z), [(0.0165, 0), (0.0165, 0.0010), (0.0150, 0.0020), (0.0140, 0.0004)], look.plastic, 36, 40)
    geo.lathe(frame_axis((0.0640, 0.2390, face), Z), [(0.0136, 0), (0.0136, 0.0030), (0.0120, 0.0042), (0, 0.0036)], "PlasticOldDark", 36, 40)
    geo.lathe(frame_axis((0.0640, 0.2060, face), Z), [(0.0052, 0), (0.0052, 0.0014), (0.0044, 0.0020), (0, 0.0018)], "PlasticOldDark", 20, 40)
    for i, glow in enumerate(("GlowGreen", "GlowOrange")):
        geo.ring((0.0585 + i * 0.0110, 0.1870, face - 0.0002), Z, 0.0021, 0.0034, 0.0009, "PlasticOldDark", 18)
        geo.lathe(frame_axis((0.0585 + i * 0.0110, 0.1870, face), Z), [(0.0021, 0), (0.0019, 0.0008), (0.0010, 0.0014), (0, 0.0016)], glow, 14, 60)
    geo.decal("badge_old", (-0.0670, 0.2460, face), X, Y, height=0.0260)
    # Dark display strip for the running model
    geo.prism(m, rounded(-0.0380, 0.0380, 0.1880, 0.2110, 0.0020, 4), face - 0.0004, face + 0.0010, "PlasticOldDark", bevel=0.0005)
    geo.box((-0.0355, 0.1900, face + 0.0006), (0.0355, 0.2090, face + 0.0014), "PlasticGloss", 0.0003)
    for x in (-0.0450, -0.0600):
        usb(geo, (x, 0.1560, face), X, Z, False)
    return (0, 0.1995, face + 0.0016)


def front_new(geo, c, look, brand):
    w, z0, z1 = c.w / 2, c.front_z, c.d / 2 - 0.0020
    m = frame((0, 0, 0), X, Y)
    head = c.h - 0.0520                                 # closed area above the intake
    outer = rounded(-w, w, 0.0060, c.h, 0.0060 if brand == "boxwood" else 0.0140, 7)
    if brand == "boxwood":
        hole = rounded(-w + 0.0100, w - 0.0100, 0.0200, head, 0.0030, 3)
        geo.prism(m, outer, z0, z1, look.plastic, [hole], bevel=0.0018)
        geo.mesh_patch(m @ frame((0, 0, z0 + 0.0040)), hole, look.holes)
        count = int((c.w - 0.0220) / 0.0088)
        for i in range(count):
            x = (i - (count - 1) / 2) * 0.0088
            geo.box((x - 0.0016, 0.0195, z0 + 0.0060), (x + 0.0016, head + 0.0005, z1 - 0.0010), "AluminiumBlack", 0.0006, 0.08)
        geo.box((-w + 0.0095, 0.1450, z0 + 0.0050), (w - 0.0095, 0.1490, z0 + 0.0110), "PlasticBlack", 0.0005)
        geo.box((-w + 0.0095, c.h * 0.62, z0 + 0.0050), (w - 0.0095, c.h * 0.62 + 0.0040, z0 + 0.0110), "PlasticBlack", 0.0005)
        geo.decal("boxwood", (-w + 0.0420, c.h - 0.0260, z1), X, Y, height=0.0066)
        place = (0.0400, c.h - 0.0260)
    else:
        hole = rounded(-w + 0.0550, w - 0.0120, 0.0200, head, 0.0060, 5)
        geo.prism(m, outer, z0, z1, look.plastic, [hole], bevel=0.0030)
        geo.mesh_patch(m @ frame((0, 0, z1 - 0.0050)), hole, look.holes)
        geo.box((-w + 0.0475, 0.0300, z1 - 0.0006), (-w + 0.0490, head - 0.0100, z1 + 0.0004), "GlowWhite", 0.0002)
        geo.push(frame((-w + 0.0260, 0.0800, z1), Y, -X))
        geo.decal("monolit", (0, 0, 0), X, Y, height=0.0130)
        geo.pop()
        place = (0.0400 - 0.004, c.h - 0.0280)
    geo.prism(m, rounded(place[0] - 0.0380, place[0] + 0.0380, place[1] - 0.0110, place[1] + 0.0110, 0.0030, 5), z1 - 0.0010, z1 + 0.0010, "PlasticGloss", bevel=0.0005)
    # Top: cover, buttons and connectors at the front edge
    top = c.h
    geo.box((-w, c.h - 0.0030, c.rear_z + 0.0010), (w, top, z0 + 0.0002), look.outside, 0.0010, 0.03) if c.h < 0.45 else top_cover(geo, c, look)
    z = (z0 + z1) / 2
    power_button(geo, (0.0600, top, z), Y, 0.0070, "PlasticGloss" if brand == "boxwood" else "AluminiumGrey", None)
    geo.decal("power", (0.0600, top + 0.0017, z), X, -Z, height=0.0055)
    geo.cylinder((0.0430, top - 0.0004, z), Y, 0.0028, 0.0012, "PlasticGrey", 18)
    usb(geo, (0.0220, top, z), X, Y)
    usb(geo, (0.0030, top, z), X, Y)
    usb(geo, (-0.0130, top, z), X, Y, small=True)
    for x in (-0.0270, -0.0370):
        geo.ring((x, top - 0.0002, z), Y, 0.0018, 0.0032, 0.0008, "Chrome", 18)
        geo.cylinder((x, top - 0.0002, z), Y, 0.0018, 0.0003, "SlotDark", 12, 0)
    geo.box((-0.0520, top - 0.0004, z - 0.0008), (-0.0470, top + 0.0004, z + 0.0008), "GlowWhite", 0.0002)
    return (place[0], place[1], z1 + 0.0012)


def top_cover(geo, c, look):
    w = c.w / 2
    a, b = c.rear_z + 0.0500, c.front_z - 0.0700
    m = frame((0, c.h - 0.0030, 0), Z, X)
    geo.sheet(m, c.rear_z + 0.0010, c.front_z + 0.0002, -w, w, 0.0030, look.outside, [(a, b, -0.0700, 0.0700)], 0.03)
    geo.push(m)
    geo.quad(((a + b) / 2, 0, 0.0018), X, Y, b - a, 0.1400, "HolesBlack")
    geo.prism(np.eye(4), rounded(a - 0.0040, b + 0.0040, -0.0740, 0.0740, 0.0050, 5), 0.0026, 0.0042, "PlasticBlack", [rounded(a + 0.0010, b - 0.0010, -0.0690, 0.0690, 0.0030, 4)], bevel=0.0006)
    geo.pop()


def feet(geo, c, brand):
    for x in (-c.w / 2 + 0.0280, c.w / 2 - 0.0280):
        for z in (c.rear_z + 0.0350, c.front_z - 0.0350):
            geo.lathe(frame_axis((x, 0.0082, z), -Y), [(0.0140, 0), (0.0140, 0.0030), (0.0125, 0.0050)], "PlasticGrey" if brand == "old" else "PlasticBlack", 24, 40)
            geo.lathe(frame_axis((x, 0.0082, z), -Y), [(0.0118, 0.0040), (0.0118, 0.0076), (0.0110, 0.0082), (0, 0.0082)], "Rubber", 24, 40)


def shroud(geo, c, look, brand):
    """Cover above the power supply with a large opening at the side."""
    y = c.psu_y + 0.0890
    x0, x1 = -c.w / 2 + 0.0040, c.tray_x
    z0, z1 = c.rear_z + T, c.front_z - 0.0275
    m = frame((0, y, 0), Z, X)
    vents = [(c.board_z + 0.0200 + i * 0.0100, c.board_z + 0.0200 + i * 0.0100 + 0.0050, x0 + 0.0350, x1 - 0.0450) for i in range(18)]
    geo.sheet(m, z0, z1, x0, x1, T, look.inside, vents, 0.025)
    geo.push(m)
    geo.quad((c.board_z + 0.1080, (x0 + 0.0350 + x1 - 0.0450) / 2, 0.0003), X, Y, 0.1800, x1 - x0 - 0.0800, "HolesBlack" if brand == "boxwood" else "HolesWhite")
    geo.pop()
    f = frame((x0 + T, 0, 0), Z, Y)
    geo.sheet(f, z0 + 0.0130, z1, 0.0200, y + T, T, look.inside, [(c.rear_z + 0.0160, c.rear_z + 0.1460, 0.0200, y - 0.0050)], 0.025)
    geo.prism(f, rounded(c.rear_z + 0.1580, z1 - 0.0120, 0.0320, y - 0.0140, 0.0040, 4), T - 0.0002, T + 0.0007, look.inside, bevel=0.0005)
    geo.decal(brand, (x0 - 0.0007, (0.0320 + y - 0.0140) / 2, (c.rear_z + 0.1580 + z1 - 0.0120) / 2), Z, Y, height=0.0130)


def drive_cage(geo, c):
    """Cage of the old case with CD drive, floppy and hard disk."""
    z0, z1 = 0.0550, c.front_z - T
    right = c.tray_x - 0.0002
    # Upper cage for two large drives
    left = right - 0.1530
    for x in (left, right - T):
        holes = [(z0 + 0.0200 + i * 0.0300, z0 + 0.0320 + i * 0.0300, y, y + 0.0040) for i in range(3) for y in (0.3220, 0.3380, 0.3660, 0.3820)]
        geo.sheet(frame((x + T, 0, 0), Z, Y), z0, z1, 0.3060, 0.4150, T, "Steel", holes, 0.022)
    geo.sheet(frame((0, 0.3050, 0), Z, X), z0, z1, left, right, T, "Steel", (), 0.025)
    geo.box((left + 0.0030, 0.3560, 0.0600), (right - 0.0040, 0.3955, c.d / 2 - 0.0300), "Steel", 0.0006, 0.02)
    geo.decal("serial", (left + 0.0400, 0.3955, 0.1000), Z, X, width=0.0400)
    # Lower cage: hard disk, the SSD is screwed to its open side
    left = L.SSD_POSITION["old"][0]
    right2 = left + 0.1040
    y0, y1 = 0.1880, 0.3050
    for x in (left, right2 - T):
        holes = [(z0 + 0.0060 + i * 0.0960, z0 + 0.0140 + i * 0.0960, y, y + 0.0040) for i in range(2) for y in (0.2050, 0.2280, 0.2510, 0.2740)]
        geo.sheet(frame((x + T, 0, 0), Z, Y), z0, z1, y0, y1, T, "Steel", holes, 0.022)
    geo.sheet(frame((0, y0, 0), Z, X), z0, z1, left, right2, T, "Steel", (), 0.025)
    geo.box((left + 0.0012, 0.2000, 0.0480), (right2 - 0.0012, 0.2255, 0.1600), "SteelDark", 0.0010, 0.015)
    geo.box((left + 0.0080, 0.2255, 0.0620), (right2 - 0.0080, 0.2262, 0.1500), "Steel", 0.0008)
    geo.box((left + 0.0200, 0.2020, 0.0470), (left + 0.0760, 0.2110, 0.0485), "PlasticBlack", 0.0004)
    start = 0.2820
    geo.box((left + 0.0012, start, 0.0600), (right2 - 0.0012, 0.3040, c.d / 2 - 0.0300), "Steel", 0.0006)
    for y in (0.2080, 0.2310, 0.2540):
        geo.screw((left, y, z0 + 0.0050), -X, 0.0030, "Screw")


def build(name, kind, brand):
    c, look = L.CASES[kind], LOOKS[brand]
    slots = 2 if c.h < 0.45 else 4
    geo, part = Geo(), Part(name)
    covers, (fan_x, fan_y, fan) = rear_wall(geo, c, look, brand, slots)
    tray(geo, c, look, brand)
    chassis(geo, c, look, brand)
    wheels = front_fans(geo, c, look, brand, part)
    right_panel(geo, c, look)
    feet(geo, c, brand)
    ssd = L.SSD_POSITION[kind]
    if brand == "old":
        drive_cage(geo, c)
        geo.box((-c.w / 2, c.h - 0.0030, c.rear_z + 0.0010), (c.w / 2, c.h, c.front_z + 0.0002), look.outside, 0.0010, 0.03)
        # Rails for the power supply
        for x in (c.psu_x - 0.0760, c.psu_x + 0.0640):
            geo.box((x, c.psu_y - 0.0014, c.rear_z + T), (x + 0.0120, c.psu_y - 0.0003, c.rear_z + 0.1430), "Steel", 0.0003, 0.02)
            geo.box((x, c.psu_y - 0.0014, c.rear_z + 0.1418), (x + 0.0120, c.psu_y + 0.0120, c.rear_z + 0.1430), "Steel", 0.0003)
        geo.decal("serial", (c.tray_x, 0.0360, c.board_z + 0.3100), Z, Y, width=0.0420)
        label = front_old(geo, c, look)
    else:
        if c.h > 0.45:
            shroud(geo, c, look, brand)
        # Plate for the SSD
        f = face_frame(-ssd[0])
        geo.prism(f, rounded(ssd[2] - 0.0370, ssd[2] + 0.0370, ssd[1] - 0.0520, ssd[1] + 0.0520, 0.0040, 4), -0.0021, 0, look.inside, bevel=0.0006)
        for z in (-0.0340, 0.0340):
            for y in (-0.0350, 0.0350):
                geo.ring((ssd[0], ssd[1] + y, ssd[2] + z * 0.9), -X, 0.0016, 0.0036, 0.0002, "Rubber", 14, 0.0001)
        label = front_new(geo, c, look, brand)
    part.node("Body", geo)
    for i, (wheel, matrix) in enumerate(wheels):
        part.node(f"Fan_Front_{i + 1}", wheel, matrix)
    # Fan at the rear wall, blows out
    rear = Geo()
    middle = np.array([fan_x, fan_y, c.rear_z + T + 0.0127])
    wheel, matrix = case_fan(rear, frame((0, 0, 0), -X, Y), fan, 0.025, "PlasticBlack" if brand != "old" else "PlasticGrey", wheel_mat="PlasticFan" if brand != "monolit" else "PlasticFanGrey")
    part.node("RearFan", rear, frame(middle))
    part.node("Fan_Rear", wheel, frame(middle) @ matrix, "RearFan")
    for i, cover in enumerate(covers):
        part.node(f"SlotCover_{i + 1}", cover)
    panel, at = side_panel(c, look, brand)
    part.node("Panel_Side", panel, at)
    part.empty("Slot_Board", (c.board_x, c.board_y, c.board_z))
    part.empty("Slot_Psu", (c.psu_x, c.psu_y, c.rear_z + T + 0.0003))
    part.empty("Slot_Ssd", ssd)
    part.empty("Label", label, X, Y)
    part.export(OUT, distance=0.09, strength=0.78)


OUT = None
NAMES = {"case_old": ("old", "old")}
for _brand in ("boxwood", "monolit"):
    for _i, _kind in enumerate(("mini", "tower", "big")):
        NAMES[f"case_{_brand}_{_i + 1}"] = (_kind, _brand)


def run(folder, wanted):
    global OUT
    OUT = folder
    for name, (kind, brand) in NAMES.items():
        if wanted(name):
            build(name, kind, brand)
