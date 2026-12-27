"""Pieces that several parts share: connectors, chips, capacitors, circuit boards."""
import random

import layout as L
from partslib import *


def h_box(geo, z0, z1, y0, y1, h0, h1, mat, bevel=0.0004, cell=0):
    """Box on a board: z to the front, y up, height h above the board (towards -X)."""
    geo.box((-h1, y0, z0), (-h0, y1, z1), mat, bevel, cell, (0, 1) if bevel == 0 else None)


def face_frame(h=0.0):
    """Local x = +Z, y = +Y, z = -X: the view of the player into the open case."""
    return frame((-h, 0, 0), Z, Y)


def board_uv(geo, start, z0=0.0, y0=0.0):
    """Changes the UVs of all geometry added since 'start' (number of arrays) to the picture of the circuit board."""
    for i in range(start, len(geo.p)):
        p = geo.p[i]
        geo.uv[i] = np.stack([(p[:, 2] - z0) / 0.305, 1 + (p[:, 1] - y0) / 0.305], 1)


def chip(geo, z, y, w, h, height, decal=None, legs=True, base=0.0):
    h_box(geo, z - w / 2, z + w / 2, y - h / 2, y + h / 2, base + 0.0002, base + height, "Chip", 0.0002)
    if decal:
        geo.decal(decal, (-base - height, y, z), Z, Y, width=min(w, h * 1.7) * 0.86, lift=0.00006)
    if legs:
        count = max(3, int(w / 0.0013))
        for i in range(count):
            q = z - w / 2 + (i + 0.5) * w / count
            for side in (-1, 1):
                geo.box((-base - 0.0004, y + side * h / 2, q - 0.00022), (-base, y + side * (h / 2 + 0.0009), q + 0.00022), "Nickel", 0)


def capacitor(geo, z, y, radius=0.0031, height=0.0085, colour="Aluminium", segments=12):
    m = frame((0, y, z), Z, Y)
    geo.lathe(m, [(radius * 1.02, 0), (radius * 1.02, 0.0008), (radius * 0.93, 0.0011), (radius * 0.93, 0.0015), (radius, 0.0019), (radius, height - 0.0005), (radius - 0.0005, height), (0, height)], colour, segments, 40)
    geo.push(m)
    start = random.uniform(0, 1)
    arc = [(radius * 0.86 * math.cos(a), radius * 0.86 * math.sin(a), height + 0.00005) for a in np.linspace(start, start + 2.0, 8)]
    geo.add(arc, [(0, 0, 1)] * 8, [[0, i, i + 1] for i in range(1, 7)], "CapMark")
    geo.pop()


def choke(geo, z, y, size=0.0072, height=0.0052, mat="Ferrite"):
    h_box(geo, z - size / 2, z + size / 2, y - size / 2, y + size / 2, 0.0004, height, mat, 0.0007)
    h_box(geo, z - size * 0.42, z + size * 0.42, y - size * 0.18, y + size * 0.18, 0, height * 0.35, "Nickel", 0)
    geo.quad((-height - 0.00004, y, z), Z, Y, size * 0.42, size * 0.11, "CapMark")
    geo.quad((-height - 0.00004, y - size * 0.2, z), Z, Y, size * 0.42, size * 0.07, "CapMark")


def tiny_parts(geo, area, count, seed, blocked=(), base=0.0, height=0.0006, apart=False):
    """Small resistors and ceramic capacitors in the area (z0, z1, y0, y1). apart: they never touch each other."""
    rnd = random.Random(seed)
    blocked = list(blocked)
    placed = 0
    for _ in range(count * 6):
        if placed >= count:
            break
        z, y = rnd.uniform(area[0], area[1]), rnd.uniform(area[2], area[3])
        if any(b[0] - 0.001 < z < b[1] + 0.001 and b[2] - 0.001 < y < b[3] + 0.001 for b in blocked):
            continue
        w, d, tall, mat = rnd.choice([(0.0017, 0.0009, 0.0006, "Chip"), (0.0017, 0.0009, 0.0009, "Ceramic"), (0.0022, 0.0013, 0.0013, "Ceramic"), (0.0028, 0.0018, 0.0014, "Chip")])
        tall = tall * 0.65 if apart else tall
        turned = rnd.random() < 0.4
        end = w * 0.2
        for a, b, m in ((-w / 2, -w / 2 + end, "Nickel"), (-w / 2 + end, w / 2 - end, mat), (w / 2 - end, w / 2, "Nickel")):
            grow = 0.00004 if m == "Nickel" else 0
            if turned:
                h_box(geo, z - d / 2 - grow, z + d / 2 + grow, y + a, y + b, base, base + tall + grow, m, 0)
            else:
                h_box(geo, z + a, z + b, y - d / 2 - grow, y + d / 2 + grow, base, base + tall + grow, m, 0)
        placed += 1
        if apart:
            half = max(w, d) / 2
            blocked.append((z - half + 0.0002, z + half - 0.0002, y - half + 0.0002, y + half - 0.0002))


def power_socket(geo, matrix, columns, rows, depth=0.010, mat="PlasticBlack", latch=True, pitch=0.0042):
    """Socket for power plugs. Opening faces local +z, columns along local x."""
    geo.push(matrix)
    w, h = columns * pitch + 0.0016, rows * pitch + 0.0016
    outline = rounded(-w / 2, w / 2, -h / 2, h / 2, 0.0004, 1)
    holes = []
    for i in range(columns):
        for j in range(rows):
            cx, cy = (i - (columns - 1) / 2) * pitch, (j - (rows - 1) / 2) * pitch
            a = 0.00172
            cut = a * 0.45 if (i + j) % 3 else 0.0001
            holes.append([(cx - a, cy - a + cut), (cx - a + cut, cy - a), (cx + a - cut, cy - a), (cx + a, cy - a + cut), (cx + a, cy + a), (cx - a, cy + a)])
    geo.prism(np.eye(4), outline, 0, depth, mat, holes, bevel=0.0002, smooth=0, both=False)
    geo.quad((0, 0, 0.0008), X, Y, w * 0.98, h * 0.98, "SlotDark")
    for i in range(columns):
        for j in range(rows):
            cx, cy = (i - (columns - 1) / 2) * pitch, (j - (rows - 1) / 2) * pitch
            geo.box((cx - 0.0006, cy - 0.0006, 0.0008), (cx + 0.0006, cy + 0.0006, depth * 0.72), "Gold", 0.0001)
    if latch:
        geo.box((-0.0024, h / 2, depth * 0.35), (0.0024, h / 2 + 0.0014, depth * 0.95), mat, 0.0003)
        geo.prism(frame((-0.0024, 0, 0), Y, Z), [(h / 2 + 0.0012, depth * 0.55), (h / 2 + 0.0026, depth * 0.6), (h / 2 + 0.0012, depth * 0.9)], 0, 0.0048, mat, bevel=0.0001)
    geo.pop()


def power_plug(geo, matrix, columns, rows, length=0.015, inserted=0.0085, mat="PlasticBlack", pitch=0.0042):
    """Plug that sits in a socket whose opening is at local z = 0. The wires leave at local +z."""
    geo.push(matrix)
    w, h = columns * pitch + 0.0008, rows * pitch + 0.0008
    outer = length - inserted
    # Plug looks slightly larger outside, with one rounded block per wire
    geo.box((-w / 2, -h / 2, -0.0002), (w / 2, h / 2, outer * 0.45), mat, 0.0004)
    for i in range(columns):
        for j in range(rows):
            cx, cy = (i - (columns - 1) / 2) * pitch, (j - (rows - 1) / 2) * pitch
            geo.box((cx - pitch * 0.485, cy - pitch * 0.485, outer * 0.3), (cx + pitch * 0.485, cy + pitch * 0.485, outer), mat, 0.0005)
            geo.quad((cx, cy, outer + 0.00003), X, Y, pitch * 0.62, pitch * 0.62, "SlotDark")
    # Clip
    geo.box((-0.0022, h / 2 + 0.0006, -0.0052), (0.0022, h / 2 + 0.0017, outer * 0.75), mat, 0.0003)
    geo.box((-0.0022, h / 2 - 0.0002, outer * 0.2), (0.0022, h / 2 + 0.0012, outer * 0.42), mat, 0.0002)
    geo.pop()
    return [((i - (columns - 1) / 2) * pitch, (j - (rows - 1) / 2) * pitch) for i in range(columns) for j in range(rows)]


def fins_z(geo, z0, z1, pitch, lo, hi, mat="Aluminium", thickness=0.0004, skip=None):
    """Thin plates perpendicular to Z between the corners lo/hi (x, y). skip(z) may return another (lo, hi) or None."""
    count = int((z1 - z0) / pitch)
    for i in range(count + 1):
        z = z0 + i * pitch
        a, b = (lo, hi) if skip is None else skip(z)
        geo.box((a[0], a[1], z), (b[0], b[1], z + thickness), mat, 0)
