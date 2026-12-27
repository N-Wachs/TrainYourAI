"""Cables of a finished PC, made of single wires.

cable_board, cable_gpu: for all modern cases, child of Slot_Board. cable_board_old, cable_gpu_old: for case_old, child of Slot_Board.
cable_psu: from the power supply to the opening in the wall, child of Slot_Psu, modern cases only.
Nodes of the graphics card cables: Cable_<slot>_<fans>. Nodes of the front panel wires: Header_Small (board with 1 or 2 slots), Header_Large.
"""
import psus
from common import *

ATX = ["WireOrange", "WireOrange", "WireOrange", "WireBlue", "WireBlack", "WireBlack", "WireRed", "WireBlue", "WireBlack", "WireBlack", "WireRed", "WireBlack",
       "WireBlack", "WireBlack", "WireGrey", "WireGrey", "WireBlue", "WireRed", "WireYellow", "WireRed", "WireYellow", "WireRed", "WireOrange", "WireBlack"]
EPS = ["WireBlack", "WireYellow"]
PCIE = ["WireYellow", "WireBlack", "WireYellow", "WireBlack", "WireYellow", "WireBlack", "WireBlack", "WireBlack"]
R = 0.0015
P = L.PCB


def at(h, y, z):
    """Point above the board surface, relative to Slot_Board."""
    return np.array([-P - h, y, z])


def comb(geo, bundle, position, columns, rows, pitch=0.0042):
    centre, a, b, pinch = bundle
    i = int(len(centre) * position)
    k = pinch[i]
    geo.push(frame(centre[i], a[i], b[i]))
    geo.prism(np.eye(4), rounded(-columns * pitch * k / 2 - 0.0008, columns * pitch * k / 2 + 0.0008, -rows * pitch * k / 2 - 0.0008, rows * pitch * k / 2 + 0.0008, 0.0014, 3), -0.0013, 0.0013, "PlasticBlack", bevel=0.0004)
    geo.pop()


def sata(geo, path, across, width, count, mat, radius=0.0011):
    wires(geo, path, [((i - (count - 1) / 2) * width, 0) for i in range(count)], across, radius, [mat], 6, 7, 1.0, 0.0)


def sata_plug(geo, matrix, width, height, length):
    """Flat plug, local z = direction of the cable."""
    geo.push(matrix)
    geo.box((-width / 2, -height / 2, 0), (width / 2, height / 2, length), "PlasticBlack", 0.0008)
    geo.box((-width / 2 + 0.001, height / 2 - 0.0002, length * 0.2), (width / 2 - 0.001, height / 2 + 0.0007, length * 0.7), "PlasticBlack", 0.0003)
    geo.pop()


def drive_cables(geo, ssd, data_path, power_path, data_mat):
    """Two plugs at the lower edge of the SSD. ssd: position of its origin relative to Slot_Board."""
    x, y, z = ssd
    down = frame((x - 0.0030, y - 0.0500, z + 0.0060), Z, X)          # normal = Y
    flip = np.diag([1, 1, -1, 1.0])
    sata_plug(geo, down @ flip, 0.0095, 0.0048, 0.0130)
    sata_plug(geo, frame((x - 0.0030, y - 0.0500, z - 0.0110), Z, X) @ flip, 0.0225, 0.0052, 0.0120)
    first = np.array([x - 0.0030, y - 0.0625, z + 0.0060])
    sata(geo, [first, first + [0, -0.008, 0], *data_path], Z, 0.0019, 3, data_mat)
    first = np.array([x - 0.0030, y - 0.0615, z - 0.0110])
    wires(geo, [first, first + [0, -0.008, 0], *power_path], [((i - 2) * 0.0036, 0) for i in range(5)], Z, 0.0012, ["WireOrange", "WireBlack", "WireRed", "WireBlack", "WireYellow"], 6, 7, 0.8, 0.0008, 5)


def port_plug(geo, h, y):
    """Plug in one of the SATA ports of the board, returns the start of its cable."""
    sata_plug(geo, frame(at(h, y, 0.2436), Y, -X), 0.0105, 0.0052, 0.0125)
    return at(h, y, 0.2558)


def board_modern():
    geo = Geo()
    offsets = power_plug(geo, frame(at(0.0125, L.ATX_Y, L.ATX_Z), -Y, Z), 12, 2)
    bundle = wires(geo, [at(0.0185, L.ATX_Y, L.ATX_Z), at(0.0270, L.ATX_Y, L.ATX_Z + 0.0005), at(0.0385, L.ATX_Y, 0.2420), at(0.0360, L.ATX_Y, 0.2555), at(0.0180, L.ATX_Y, 0.2625), at(-0.0040, L.ATX_Y, 0.2630), at(-0.0200, L.ATX_Y, 0.2630)],
                   offsets, -Y, R, ATX, 6, 6, 0.92, 0.0003, 2)
    comb(geo, bundle, 0.42, 12, 2)
    offsets = power_plug(geo, frame(at(0.0125, L.EPS_Y, L.EPS_Z), Z, Y), 4, 2)
    wires(geo, [at(0.0185, L.EPS_Y, L.EPS_Z), at(0.0250, L.EPS_Y + 0.0005, L.EPS_Z), at(0.0300, L.EPS_Y + 0.0065, L.EPS_Z), at(0.0240, 0.0042, L.EPS_Z), at(0.0080, 0.0048, L.EPS_Z), at(-0.0100, 0.0048, L.EPS_Z), at(-0.0180, 0.0048, L.EPS_Z)],
          offsets, Z, R, EPS, 6, 6, 0.70, 0.0002, 3)
    start = port_plug(geo, 0.0110, L.SATA_Y + 0.0080)
    sata(geo, [start, start + [0, 0, 0.004], at(0.0070, L.SATA_Y + 0.0070, 0.2670), at(-0.0060, L.SATA_Y + 0.0060, 0.2660), at(-0.0200, L.SATA_Y + 0.0060, 0.2640)], Y, 0.0019, 3, "WireGrey")
    ssd = (0.0061 - P + 0.0000, -0.075, 0.317)
    drive_cables(geo, ssd, [at(-0.0020, -0.1500, 0.3270), at(-0.0050, -0.1620, 0.3310), at(-0.0200, -0.1680, 0.3330)],
                 [at(-0.0005, -0.1500, 0.3150), at(-0.0010, -0.1680, 0.3290), at(-0.0060, -0.1790, 0.3360), at(-0.0200, -0.1830, 0.3370)], "WireGrey")
    part = Part("cable_board")
    part.node("Body", geo)
    for name, low in (("Header_Small", -0.244), ("Header_Large", -0.305)):
        thin = Geo()
        y = low + 0.0055
        hole = -0.2200 if low > -0.3 else -0.2700
        z_hole = 0.2640 if low > -0.3 else 0.3350
        h_box(thin, 0.2180 - 0.0110, 0.2180 + 0.0110, y - 0.0024, y + 0.0024, 0.0030, 0.0125, "PlasticBlack", 0.0005)
        thin.push(frame((-P, 0, 0)))
        thin.pop()
        wires(thin, [at(0.0110, y, 0.2180), at(0.0200, y, 0.2190), at(0.0230, y + 0.002, 0.2300), at(0.0200, (y + hole) / 2, 0.2480), at(0.0080, hole, z_hole - 0.003), at(-0.0200, hole, z_hole)],
              [((i - 3.5) * 0.0024, (j - 0.5) * 0.0022) for i in range(8) for j in range(2)], Z, 0.0006, ["WireBlack", "WireBlack", "WireBlue", "WireBlack", "WireGrey"], 5, 6, 0.55, 0.0008, 8)
        part.node(name, thin)
    part.export(OUT, distance=0.03)


def gpu_modern():
    part = Part("cable_gpu")
    for slot in range(4):
        for fans in (1, 2, 3):
            geo = Geo()
            y = L.SLOT_Y[slot] - 0.0062
            z = L.GPU_POWER_Z
            offsets = power_plug(geo, frame(at(L.GPU_POWER_H, y, z), Z, Y), 4, 2)
            if fans < 3 and slot < 2:
                goal, hole = -0.1870 - 0.0270 * slot, 0.2640
            else:
                goal, hole = (-0.1590 - 0.0300 * slot, 0.3390) if slot < 2 else (-0.2450 - 0.0290 * (slot - 2), 0.3390)
            sag = y + 0.0005
            path = [at(0.1183, y, z), at(0.1260, y, z + 0.0005), at(0.1400, y - 0.0010, z + 0.0085), at(0.1440, sag, z + 0.0260)]
            if fans == 1:
                path += [at(0.1290, sag, 0.2050)] + ([at(0.0850, sag, hole - 0.0290), at(0.0400, sag, hole - 0.0060), at(0.0160, goal - 0.0040, hole)] if slot > 1 else [at(0.0850, (sag + goal) / 2, hole - 0.0290), at(0.0350, goal, hole - 0.0060)])
            elif fans == 2:
                path += [at(0.1400, sag, 0.2200), at(0.1240, sag, 0.2520)]
                # Below a longer card the cable only rises behind its end
                path += [at(0.0800, sag, hole - 0.0300), at(0.0400, sag, hole - 0.0060), at(0.0160, goal - 0.0040, hole)] if slot > 1 else [at(0.0800, (sag + goal) / 2, hole + 0.0040), at(0.0350, goal, hole + 0.0030)]
            else:
                path += [at(0.1450, sag, 0.2300), at(0.1430, sag, 0.2950), at(0.1290, sag, 0.3270), at(0.1100, sag, 0.3380), at(0.0750, (sag + goal) / 2, hole + 0.0020), at(0.0350, goal, hole + 0.0010)]
            path += [at(-0.0040, goal, hole), at(-0.0200, goal, hole)]
            bundle = wires(geo, path, offsets, Z, R, PCIE, 6, 5, 0.80, 0.0005, slot * 3 + fans)
            comb(geo, bundle, 0.42, 4, 2)
            if fans > 1:
                comb(geo, bundle, 0.62, 4, 2)
            part.node(f"Cable_{slot + 1}_{fans}", geo)
    part.export(OUT, False)


def psu_modern():
    geo = Geo()
    for key, (x, y, columns, rows) in psus.PSU_SOCKETS.items():
        if key == "gpu4":
            continue
        z = psus.PSU_DEPTH + 0.0058
        offsets = power_plug(geo, frame((x, y, z), X, Y), columns, rows, 0.0125)
        out = z + 0.0040
        goal_y = 0.0630 if y > 0.05 else 0.0420
        bend = 0.1870 + (0.0750 - x) * 0.10
        path = [(x, y, out), (x + 0.0005, y, out + 0.0060), (x + 0.0100, (y * 2 + goal_y) / 3, bend - 0.0060), ((x + 0.075) / 2 + 0.008, goal_y, bend + 0.0030), (0.0760, goal_y, bend + 0.0050 if bend < 0.2 else 0.2030), (0.0950, goal_y, 0.2030)]
        wires(geo, path, offsets, X, R, ATX if columns == 12 else PCIE, 6, 5, 0.72, 0.0005, columns)
    part = Part("cable_psu")
    part.node("Body", geo)
    part.export(OUT, distance=0.03)


def old():
    c = L.CASES["old"]
    base = np.array([c.board_x, c.board_y, c.board_z])
    psu = np.array([c.psu_x, c.psu_y, c.rear_z + 0.0013])

    def w(x, y, z):
        """Position in the case, relative to Slot_Board."""
        return np.array([x, y, z]) - base

    def plug(geo, key):
        x, y, columns, rows = psus.PSU_SOCKETS[key]
        point = psu + [x, y, psus.PSU_DEPTH + 0.0058] - base
        offsets = power_plug(geo, frame(point, X, Y), columns, rows, 0.0125)
        return point + [0, 0, 0.0040], offsets

    geo = Geo()
    start, offsets = plug(geo, "board")
    power_plug(geo, frame(at(0.0125, L.ATX_Y, L.ATX_Z), -Y, Z), 12, 2)
    end = at(0.0185, L.ATX_Y, L.ATX_Z)
    # The bundle is flat at both ends and turns by a quarter on its way, therefore written from the board to the power supply
    path = [end, end + [-0.009, 0, 0.001], w(0.0230, 0.2050, 0.0370), w(0.0140, 0.2450, 0.0400), w(0.0160, 0.3000, 0.0340), w(0.0270, 0.3560, 0.0120), w(0.0370, 0.3830, -0.0180), start + [0, 0, 0.010], start]
    twist_bundle(geo, path, offsets, -Y, X, ATX, 6, 4)
    start, offsets = plug(geo, "cpu")
    power_plug(geo, frame(at(0.0125, L.EPS_Y, L.EPS_Z), Z, Y), 4, 2)
    end = at(0.0185, L.EPS_Y, L.EPS_Z)
    path = [end, end + [-0.007, 0, 0.001], w(0.0290, 0.3110, -0.1500), w(0.0230, 0.3125, -0.1150), w(0.0180, 0.3110, -0.0600), w(0.0120, 0.3180, -0.0230), w(-0.0040, 0.3480, -0.0120), w(-0.0110, 0.3780, -0.0250), start + [0, 0, 0.008], start]
    twist_bundle(geo, path, offsets, Z, X, EPS, 6, 4)
    ssd = np.array(L.SSD_POSITION["old"]) - base
    point = port_plug(geo, 0.0110, L.SATA_Y + 0.0080)
    x, y, columns, rows = psus.PSU_SOCKETS["drive"]
    first, _ = plug(geo, "drive")
    drive_cables(geo, ssd, [w(-0.0550, 0.1610, 0.1240), w(-0.0300, 0.1450, 0.1310), w(0.0200, 0.1330, 0.1330), w(0.0580, 0.1240, 0.1280), w(0.0730, 0.1210, 0.1000), w(0.0745, 0.1210, 0.0720), point + [0, 0, 0.004], point],
                 [w(-0.0635, 0.1690, 0.0830), w(-0.0700, 0.1880, 0.0520), w(-0.0640, 0.2500, 0.0280), w(-0.0350, 0.3250, 0.0150), w(0.0200, 0.3560, -0.0050), first + [0, 0, 0.010], first], "WireRed")
    part = Part("cable_board_old")
    part.node("Body", geo)
    for name, low in (("Header_Small", -0.244), ("Header_Large", -0.305)):
        thin = Geo()
        y = low + 0.0055
        h_box(thin, 0.2180 - 0.0110, 0.2180 + 0.0110, y - 0.0024, y + 0.0024, 0.0030, 0.0125, "PlasticBlack", 0.0005)
        # Below the lowest card, along the bottom and behind the end of the longest card up to the front
        floor = y + c.board_y - 0.0090
        wires(thin, [at(0.0110, y, 0.2180), at(0.0140, y - 0.0015, 0.2182), at(0.0130, y - 0.0085, 0.2210), w(0.0700, floor, 0.0450), w(0.0690, floor + 0.0020, 0.1000), w(0.0680, floor + 0.0200, 0.1310), w(0.0640, 0.1600, 0.1480), w(0.0600, 0.2000, 0.1720)],
              [((i - 3.5) * 0.0024, (j - 0.5) * 0.0022) for i in range(8) for j in range(2)], Z, 0.0007, ["WireRed", "WireBlack", "WireBlue", "WireYellow", "WireGrey", "WireOrange"], 5, 6, 0.75, 0.0022, 8)
        part.node(name, thin)
    part.export(OUT, distance=0.03)

    part = Part("cable_gpu_old")
    for slot in range(2):
        for fans in (1, 2, 3):
            geo = Geo()
            start, offsets = plug(geo, f"gpu{slot + 1}")
            y = L.SLOT_Y[slot] - 0.0062
            power_plug(geo, frame(at(L.GPU_POWER_H, y, L.GPU_POWER_Z), Z, Y), 4, 2)
            end = at(0.1183, y, L.GPU_POWER_Z)
            yc = y + c.board_y
            k = slot * 0.006
            path = [end, end + [-0.0080, 0, 0.0005], w(-0.0660 - k, yc + 0.0060, -0.0420), w(-0.0740 - k, yc + 0.0320, -0.0250), w(-0.0720 - k, 0.2300, -0.0080 + k), w(-0.0620 - k, 0.3000, -0.0010 + k), w(-0.0500, 0.3550, -0.0100), start + [0, 0, 0.014], start]
            twist_bundle(geo, path, offsets, Z, X, PCIE, 6, 5, 0.0012)
            part.node(f"Cable_{slot + 1}_{fans}", geo)
    part.export(OUT, False)


def twist_bundle(geo, path, offsets, first, last, mats, sides, steps, noise=0.0006):
    """Bundle whose wires fit to the plugs at both ends (the cross-section turns on its way)."""
    centre = curve(path, steps)
    tangents = np.gradient(centre, axis=0)
    tangents /= np.linalg.norm(tangents, axis=1, keepdims=True)
    a = np.asarray(first, float)
    frames = []
    for t in tangents:
        a = unit(a - t * np.dot(a, t))
        frames.append((a, np.cross(t, a)))
    # Rest of the angle to the direction at the end
    goal = unit(np.asarray(last, float) - tangents[-1] * np.dot(last, tangents[-1]))
    rest = math.atan2(np.dot(goal, frames[-1][1]), np.dot(goal, frames[-1][0]))
    if rest > math.pi / 2:
        rest -= math.pi
    if rest < -math.pi / 2:
        rest += math.pi
    s = np.linspace(0, 1, len(centre))
    turn = rest * (s * s * (3 - 2 * s))
    pinch = 1 - 0.22 * np.sin(s * math.pi) ** 0.6
    rnd = random.Random(len(offsets))
    fa, fb = np.array([f[0] for f in frames]), np.array([f[1] for f in frames])
    ca, sa = np.cos(turn)[:, None], np.sin(turn)[:, None]
    ea, eb = fa * ca + fb * sa, fb * ca - fa * sa
    for number, (oa, ob) in enumerate(offsets):
        wobble = np.sin(s * rnd.uniform(5, 11) + rnd.uniform(0, 6)) * np.sin(s * math.pi) * rnd.uniform(0.3, 1) * noise * 2
        geo.tube(centre + ea * (oa * pinch + wobble)[:, None] + eb * (ob * pinch - wobble)[:, None], R, mats[number % len(mats)], sides)


OUT = None


def run(folder, wanted):
    global OUT
    OUT = folder
    if wanted("cable_board"):
        board_modern()
    if wanted("cable_gpu"):
        gpu_modern()
    if wanted("cable_psu"):
        psu_modern()
    if wanted("cable_board_old") or wanted("cable_gpu_old"):
        old()
