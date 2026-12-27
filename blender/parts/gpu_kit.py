"""Pieces that the graphics cards share.

Origin: surface of the mainboard (x = 0), middle of the PCIe slot (y = 0), inner side of the bracket (z = 0).
The card reaches to -X and +Z, its fans face -Y. Written as (z, h) on the fan side, (z, y) on the long side, h = -x.
Between two cards there are 40.64 mm: a card uses y from -36.0 to +4.4 mm. The power connector is the same on all cards, the plug and
its cable need z 138 to 162 mm above y = -12.5 mm at the outer edge.
"""
from mathutils.geometry import delaunay_2d_cdt

from common import *

FACE = 0.0355                                 # -y of the fan side
DOWN = frame((0, 0, 0), Z, -X)                # local x = z, y = h, z = -y
SIDE = face_frame()                           # local x = z, y = y, z = h
UP = frame((0, 0, 0), Z, X)                   # local x = z, y = -h, z = y


def down(geo, outline, y0, y1, mat, holes=(), bevel=0.0006, smooth=0, both=True):
    """Plate on the fan side, y0 and y1 are distances below the board."""
    geo.prism(DOWN, outline, y0, y1, mat, holes, bevel=bevel, smooth=smooth, both=both)


def side(geo, outline, h0, h1, mat, holes=(), bevel=0.0006, smooth=0):
    """Plate on the long side."""
    geo.prism(SIDE, outline, h0, h1, mat, holes, bevel=bevel, smooth=smooth)


def up(geo, outline, y0, y1, mat, holes=(), bevel=0.0004, smooth=0):
    """Plate on the back side of the card, outline in (z, h)."""
    geo.prism(UP, [(a, -b) for a, b in outline], y0, y1, mat, [[(a, -b) for a, b in hole] for hole in holes], bevel=bevel, smooth=smooth)


def end(geo, outline, z, thickness, mat, bevel=0.0006, smooth=0):
    """Plate at the end of the card, outline in (h, y), z: outer side."""
    geo.prism(frame((0, 0, z), -X, Y), outline, 0, thickness, mat, bevel=bevel, smooth=smooth)


def part_box(geo, z0, z1, h0, h1, y0, y1, mat, bevel=0.0003, cell=0):
    geo.box((-h1, y0, z0), (-h0, y1, z1), mat, bevel, cell)


def ports(geo, steel="Steel"):
    """Slot bracket with display connectors and vents."""
    back = frame((0, 0, 0), -X, Y)      # local x = h, y = y, z = -Z (outside)
    y0, y1 = -0.0340, 0.0064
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


def circuit(geo, last, pcb="PcbBlack", low=0.1080):
    """Circuit board with gold contacts."""
    start = len(geo.p)
    h_box(geo, 0.0015, last, -0.0008, 0.0008, 0.0135, low, pcb, 0.0002)
    h_box(geo, 0.0498, 0.0600, -0.0008, 0.0008, 0.0030, 0.0137, pcb, 0.0002)
    h_box(geo, 0.0622, 0.1352, -0.0008, 0.0008, 0.0030, 0.0137, pcb, 0.0002)
    h_box(geo, 0.1385, 0.1420, -0.0008, 0.0008, 0.0060, 0.0137, pcb, 0.0002)
    for i in range(start, len(geo.p)):
        p = geo.p[i]
        geo.uv[i] = np.stack([p[:, 2] / 0.305, 0.5 - p[:, 0] / 0.305], 1)
    for a, b in ((0.0502, 0.0597), (0.0626, 0.1349)):
        count = int((b - a) / 0.0010)
        for i in range(count):
            z = a + (i + 0.5) * (b - a) / count
            for sign in (-1, 1):
                geo.quad((-0.0070, sign * 0.00085, z), Z, X * sign, 0.0007, 0.0068, "Gold")


def edge_parts(geo, last, seed=3):
    """Memory, chokes and capacitors at the outer edge, seen from the side."""
    rnd = random.Random(seed)
    z = 0.030
    while z < last - 0.014:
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


def limits(outline, z, inset=0.005):
    """Lowest and highest h of the card at this z, so that nothing inside looks out at cut corners."""
    found = []
    for (z0, h0), (z1, h1) in zip(outline, outline[1:] + outline[:1]):
        if min(z0, z1) <= z <= max(z0, z1) and z0 != z1:
            found.append(h0 + (h1 - h0) * (z - z0) / (z1 - z0))
    return (min(found) + inset, max(found) - inset) if found else (0.050, 0.060)


def fins(geo, z0, z1, h0, h1, mat="Aluminium", y0=-0.0245, y1=-0.0058, pitch=0.0023, board_end=0.236, thickness=0.0004, outline=None):
    """Thin plates across the card. Beyond the circuit board they are higher, there the air flows through."""
    def size(z):
        near = abs(z - L.GPU_POWER_Z) < 0.0145
        lo, hi = limits(outline, z) if outline else (h0, h1)
        return (-min(h1, hi, 0.0900 if near else 1), y0), (-max(h0, lo), 0.0012 if z > board_end else y1)
    fins_z(geo, z0, z1, pitch, None, None, mat, thickness, skip=size)


def chip_block(geo):
    """Dark pocket behind the power connector, chip and its nickel plate."""
    geo.box((-0.0900, -0.0245, L.GPU_POWER_Z - 0.0150), (-0.0912, -0.0012, L.GPU_POWER_Z + 0.0150), "PlasticBlack", 0.0002)
    geo.box((-0.0560, -0.0058, 0.068), (-0.0980, -0.0012, 0.120), "Nickel", 0.0005)
    geo.box((-0.0600, -0.0022, 0.076), (-0.0900, -0.0008, 0.108), "Chip", 0.0002)


def pipes(geo, count, h0, h1, last, mat="Nickel", radius=0.0030, start=0.016, outline=None):
    """Heat pipes that turn around at the end of the fins."""
    if outline:
        lo, hi = limits(outline, last + 0.004, 0.006)
        h0, h1 = max(h0, lo), min(h1, hi)
    for i in range(count):
        h = h0 + i * (h1 - h0) / (count - 1)
        y = -0.0105
        out = last + 0.0055 + 0.0012 * (i % 2)
        path = [(-h, y, start), (-h, y, last * 0.5), (-h, y, last - 0.001), (-h, y - 0.0022, out - 0.001), (-h, y - 0.0052, out + 0.0008), (-h, y - 0.0082, out - 0.001), (-h, y - 0.0104, last - 0.001), (-h, y - 0.0104, last - 0.05)]
        geo.tube(path, radius, mat, 10, True, 4)


def funnel(geo, z, h, radius, mat, trim=None, face=FACE, depth=0.0100, light=None, segments=48):
    """Opening for a fan with a raised rim, motor plate and struts."""
    m = DOWN @ frame((z, h, 0))
    low = face - depth
    geo.lathe(m, [(radius + 0.0012, face - 0.0005), (radius + 0.0012, low)], mat, segments)
    geo.lathe(m, [(radius + 0.0030, low), (radius + 0.0030, face - 0.0021)], mat, segments)
    geo.lathe(m, [(radius + 0.0012, low), (radius + 0.0030, low)], mat, segments)
    if trim:
        geo.lathe(m, [(radius + 0.0014, face - 0.0001), (radius + 0.0018, face + 0.0004), (radius + 0.0030, face + 0.0004), (radius + 0.0036, face - 0.0001)], trim, segments)
    if light:
        geo.lathe(m, [(radius + 0.0011, face - 0.0012), (radius + 0.0011, face - 0.0034)], light, segments)
    geo.cylinder((-h, -0.0246, z), -Y, radius * 0.36, 0.0012, "PlasticBlack", 24)
    for k in range(3):
        a = k * math.tau / 3 + 0.5
        direction = np.array([math.cos(a), 0, math.sin(a)])
        geo.push(frame((-h, -0.0252, z), direction, np.cross(Y, direction)))
        geo.box((radius * 0.3, -0.0022, -0.0008), (radius + 0.002, 0.0022, 0.0006), "PlasticBlack", 0.0003)
        geo.pop()


def wheel(radius, blades, sweep, ring, hub, mat="PlasticFan", direction=1, hub_share=0.36, stations=6, chord=4, height=0.0088):
    result = Geo()
    fan_wheel(result, radius, radius * hub_share, height, blades, mat, 42, 25, sweep, ring, hub, direction=direction, stations=stations, chord_steps=chord, thickness=0.0009)
    return result


def blower(radius, inner, height, blades, hub, mat="PlasticFan"):
    """Radial wheel with many short vanes."""
    geo = Geo()
    m = frame_axis((0, 0, 0), Y)
    half = height / 2
    geo.lathe(m, [(0, -half), (radius, -half), (radius, -half + 0.0010), (inner * 0.99, -half + 0.0012)], mat, 40, 40)
    geo.lathe(m, [(radius, half - 0.0016), (radius, half), (inner, half), (inner, half - 0.0016), (radius, half - 0.0016)], mat, 40, 40)
    geo.lathe(m, [(inner * 0.62, -half), (inner * 0.62, half * 0.7), (inner * 0.56, half * 0.9), (0, half * 0.9)], mat, 28, 40)
    for b in range(blades):
        a = b * math.tau / blades
        points = [((inner + (radius - inner) * t) * math.cos(a + 0.30 * t * t), (inner + (radius - inner) * t) * math.sin(a + 0.30 * t * t)) for t in (0, 0.5, 1)]
        for (x0, z0), (x1, z1) in zip(points, points[1:]):
            out = unit(np.array([-(z1 - z0), 0, x1 - x0]))
            for sign in (-1, 1):
                shift = out * 0.0003 * sign
                geo.add([np.array(q) + shift for q in ((x0, -half, z0), (x1, -half, z1), (x1, half - 0.0008, z1), (x0, half - 0.0008, z0))], [out * sign] * 4, [[0, 1, 2, 3]], mat)
    geo.decal(hub, (0, half * 0.9, 0), X, -Z, height=inner * 1.04)
    return geo


def inside(point, ring):
    x, y = point
    result = False
    for (x0, y0), (x1, y1) in zip(ring, ring[1:] + ring[:1]):
        if (y0 > y) != (y1 > y) and x < (x1 - x0) * (y - y0) / (y1 - y0) + x0:
            result = not result
    return result


def facets(geo, matrix, outline, base, peak, mats, seed, count, holes=(), hole_base=None, gap=0.010, divide=0.03):
    """Cut stone: random points of different height between outline and holes, every triangle is flat.
    base: height at the outline, peak: (lowest, highest) of the points in between."""
    rnd = random.Random(seed)
    rings = [split(list(map(tuple, ring)), divide if n == 0 else 1.0) for n, ring in enumerate([outline, *holes])]
    points, edges, heights = [], [], []
    for number, ring in enumerate(rings):
        first = len(points)
        points += [Vector(p) for p in ring]
        heights += [base if number == 0 else hole_base if hole_base is not None else base] * len(ring)
        edges += [(first + i, first + (i + 1) % len(ring)) for i in range(len(ring))]
    border = [np.array(p) for p in points]
    xs, ys = [p[0] for p in rings[0]], [p[1] for p in rings[0]]
    placed = []
    for _ in range(count * 40):
        if len(placed) >= count:
            break
        p = (rnd.uniform(min(xs), max(xs)), rnd.uniform(min(ys), max(ys)))
        if not inside(p, rings[0]) or any(inside(p, ring) for ring in rings[1:]):
            continue
        if min(np.linalg.norm(np.array(p) - q) for q in border) < gap * 0.6 or any(math.dist(p, q) < gap for q in placed):
            continue
        placed.append(p)
        points.append(Vector(p))
        heights.append(rnd.uniform(*peak))
    vertices, _, faces, origin, _, _ = delaunay_2d_cdt(points, edges, [], 0, 1e-7)
    geo.push(matrix)
    for face in faces:
        corners = [np.array([vertices[i][0], vertices[i][1], heights[origin[i][0]]]) for i in face]
        middle = tuple(sum(corners)[:2] / len(corners))
        if not inside(middle, rings[0]) or any(inside(middle, ring) for ring in rings[1:]):
            continue
        normal = np.cross(corners[1] - corners[0], corners[2] - corners[0])
        if np.linalg.norm(normal) < 1e-10:
            continue
        geo.add(corners, [normal * np.sign(normal[2])] * len(corners), [list(range(len(corners)))], rnd.choice(mats))
    geo.pop()


def split(ring, longest):
    result = []
    for a, b in zip(ring, ring[1:] + ring[:1]):
        parts = max(1, math.ceil(math.dist(a, b) / longest))
        result += [(a[0] + (b[0] - a[0]) * i / parts, a[1] + (b[1] - a[1]) * i / parts) for i in range(parts)]
    return result


def polygon(z, h, radius, corners, start=0.0):
    return circle(radius, corners, (z, h), start)


def band(points, width):
    """Closed outline around a line of points, for stripes with bends."""
    points = [np.array(p, float) for p in points]
    left, right = [], []
    for i, p in enumerate(points):
        directions = [unit([*(b - a), 0])[:2] for a, b in zip(points[max(0, i - 1):i + 1], points[max(0, i - 1) + 1:i + 2])]
        normals = [np.array([-d[1], d[0]]) for d in directions]
        n = sum(normals)
        n = n / np.linalg.norm(n)
        n = n / max(0.4, float(np.dot(n, normals[0])))
        left.append(tuple(p + n * width / 2))
        right.append(tuple(p - n * width / 2))
    return left + right[::-1]


def socket(geo, mat="PlasticBlack"):
    power_socket(geo, frame((-(L.GPU_POWER_H - 0.012), -0.0062, L.GPU_POWER_Z), Z, Y), 4, 2, 0.012, mat)


def back_screws(geo, places, mat="ScrewBlack", radius=0.0021, y=0.0035):
    for z, h in places:
        geo.screw((-h, y, z), Y, radius, mat, 0.0009)


def chip_spring(geo, mat="AluminiumGrey", y=0.0035):
    """Plate and screws behind the chip."""
    cz, ch = 0.092, 0.075
    for sz in (-1, 1):
        for sh in (-1, 1):
            geo.screw((-(ch + sh * 0.0255), y, cz + sz * 0.0255), Y, 0.0026, "Screw", 0.0009)
    up(geo, [(cz - 0.019, ch - 0.019), (cz + 0.019, ch - 0.019), (cz + 0.019, ch + 0.019), (cz - 0.019, ch + 0.019)], y - 0.0001, y + 0.0005, mat, bevel=0.0002)
    geo.decal("serial", (-ch, y + 0.0005, cz), Z, X, width=0.030)
