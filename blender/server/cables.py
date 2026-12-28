"""Cables of a rack, one file for every connection. Same origin as rack.glb.

srv_cable_power_1 to _5 and _network: from the back of the power unit to a module. srv_cable_power_mains: from the power unit out of the rack.
srv_cable_network_1 to _5: from the front of a module down to the network unit.
"""
from serverlib import *

SIDE_FRONT, SIDE_BACK = 0.2660, -0.2620         # x of the bundles
MAINS_SIZE, OUTLET_SIZE = (0.0400, 0.0300), (0.0250, 0.0190)


def cable(shape, points, radius, mat, bend, sides=10):
    """Cable with round corners through the given points."""
    points = [np.asarray(p, float) for p in points]
    path = [points[0]]
    for before, corner, after in zip(points, points[1:], points[2:]):
        a, b = before - corner, after - corner
        r = min(bend, np.linalg.norm(a) * 0.48, np.linalg.norm(b) * 0.48)
        start, end = corner + unit(a) * r, corner + unit(b) * r
        path += [(1 - t) ** 2 * start + 2 * t * (1 - t) * corner + t * t * end for t in np.linspace(0, 1, 7)]
    path.append(points[-1])
    shape.tube(path, radius, mat, sides)


def network(number):
    """Lane 1 lies in front, lane 5 at the back, so the cables never cross."""
    shape = geo()
    colour = ("StratoPaint", "WireBlue", "WireYellow", "WireGrey", "ColossumPaint")[number - 1]
    lane = 0.0465 - 0.0050 * (number - 1)
    (px, py), (ux, uy) = NETWORK_PORTS[number - 1], UPLINK
    top, bottom = BAY_Y[number - 1] + uy, NETWORK_Y + py
    rj_plug(shape, ux, top, FRONT_Z + 0.0004, colour)
    rj_plug(shape, px, bottom, FRONT_Z - 0.0012, colour)
    z = FRONT_Z + lane
    sag = 0.0040
    cable(shape, [(ux, top - 0.0004, FRONT_Z + 0.0170), (ux, top - 0.0004, z - 0.0004), (ux + 0.030, top - sag, z), (SIDE_FRONT, top - sag * 1.5, z), (SIDE_FRONT, bottom + 0.0030, z), (px + 0.030, bottom - 0.0010, z), (px, bottom - 0.0004, z - 0.0004), (px, bottom - 0.0004, FRONT_Z + 0.0150)], 0.0021, colour, 0.0160, 8)
    # White marker near both ends
    for y in (top - 0.050, bottom + 0.050):
        shape.cylinder((SIDE_FRONT, y, z), Y, 0.0025, 0.0120, "PlasticWhite", 10, 0.0003)
    return shape


def power(index, target):
    """index: outlet of the power unit, target: (x, y) of the power socket in the rack."""
    shape = geo()
    ox, oy = OUTLETS[index]
    oy += PSU_Y
    back = FRONT_Z - DEPTH
    lane = back - 0.0380 - 0.0102 * index
    mains_plug(shape, BACK @ place(-ox, oy, -back), OUTLET_SIZE)
    mains_plug(shape, BACK @ place(-target[0], target[1], -back))
    shape_lane = [(ox, oy, back - 0.0320), (ox, oy, lane), (SIDE_BACK, oy, lane), (SIDE_BACK, target[1], lane), (target[0], target[1], lane), (target[0], target[1], back - 0.0320)]
    cable(shape, shape_lane, 0.0045, "WireBlack", 0.0220, 9)
    colour = ("StratoPaint", "WireBlue", "WireYellow", "WireGrey", "ColossumPaint", "PlasticWhite")[index]
    side = 1 if target[1] > oy else -1
    for y in (oy + side * 0.040, target[1] - side * 0.040):
        shape.cylinder((SIDE_BACK, y - 0.007, lane), Y, 0.0050, 0.0140, colour, 12, 0.0004)
    return shape


def mains():
    """Two thick cables leave the power unit and go through the floor of the rack."""
    shape = geo()
    back = FRONT_Z - DEPTH
    for mx, my in MAINS:
        y = PSU_Y + my
        mains_plug(shape, BACK @ place(-mx, y, -back), MAINS_SIZE)
        cable(shape, [(mx, y, back - 0.0300), (mx, y, -0.3850), (mx, 0.0300, -0.3850), (mx * 1.0, 0.0085, -0.4000), (mx, 0.0085, -0.4900)], 0.0078, "WireBlack", 0.0300, 12)
        shape.cylinder((mx, 0.1500, -0.3850), Y, 0.0084, 0.0240, "WireYellow", 14, 0.0004)
    return shape


OUT = None


def run(folder, wanted):
    global OUT
    OUT = folder
    entries = [(f"srv_cable_network_{i}", lambda i=i: network(i)) for i in range(1, 6)]
    entries += [(f"srv_cable_power_{i}", lambda i=i: power(i - 1, (INLET[0], BAY_Y[i - 1] + INLET[1]))) for i in range(1, 6)]
    entries += [("srv_cable_power_network", lambda: power(5, (NETWORK_INLET[0], NETWORK_Y + NETWORK_INLET[1]))), ("srv_cable_power_mains", mains)]
    for name, make in entries:
        if wanted(name):
            part = ServerPart(name)
            part.node("Cable", make())
            part.export(OUT, distance=0.02)
