"""The three garages of update 1: what stands where, how the player collides with it, which lamps there are. Used by make_garages.py.

garage_1: the first small garage (6 x 7 m), garage_2: bigger and tidier (8 x 8 m), garage_3: workshop with server corner (10 x 9 m).
The parts of furniture.py and clutter.py are built for the first garage (back wall at z = -3.5, door wall at z = 3.5) and moved to their new place.
Axes of Godot: back wall at -z, garage door at +z, middle of the floor at the origin.
"""
import math
import random

import clutter
import furniture
import garage_things as things
from roomlib import Model, curve, moved, rounded

OLD_D = 3.5  # half depth of the first garage, all old parts are built for it


class Garage:
    """Collects the models of one room together with everything that goes into its json file."""

    def __init__(self, number, width, depth, height):
        self.number, self.width, self.depth, self.height = number, width, depth, height
        self.w, self.d, self.h = width / 2, depth / 2, height
        self.groups = {"Shell": [], "Fixtures": [], "Furniture": [], "Clutter": []}
        self.moving, self.places, self.solids, self.lamps = [], {}, [], []
        self.desk_lamp, self.emergency_lamp, self.wall_materials = None, None, {}
        self.player, self.hatch, self.pc_yaw = None, None, {}
        self.door_x = 0
        self.bake_colors = {}  # brighter surfaces than in the first garage, only for the bounce light
        wall = 0.2
        self.solid("Floor", (0, -wall / 2, 0), (width + 2 * wall, wall, depth + 2 * wall))
        self.solid("Ceiling", (0, height + wall / 2, 0), (width + 2 * wall, wall, depth + 2 * wall))
        self.solid("Wall_Left", (-(width + wall) / 2, height / 2, 0), (wall, height, depth))
        self.solid("Wall_Right", ((width + wall) / 2, height / 2, 0), (wall, height, depth))
        self.solid("Wall_Back", (0, height / 2, -(depth + wall) / 2), (width, height, wall))
        self.solid("Wall_Door", (0, height / 2, (depth + wall) / 2 - 0.04), (width, height, wall))

    def add(self, group, *models):
        self.groups[group].extend(models)

    def solid(self, name, center, size, cooling=None):
        """Box for walking. cooling = level (1 to 5) from which on it is in the way."""
        self.solids.append({"name": name, "center": center, "size": size, "cooling": cooling})

    def place(self, name, position, yaw=0):
        self.places[name] = (position, yaw)

    def pc(self, number, position, yaw, open_yaw):
        """yaw = how the PC stands, open_yaw = how far it turns until its open side (-x) faces the room."""
        self.place(f"Place_Pc{number}", position, yaw)
        self.pc_yaw[number] = open_yaw

    def lamp(self, position, size, energy, color, up=0):
        """up = share of the light that also shines to the ceiling, it is only in the bounce light."""
        self.lamps.append({"position": position, "size": size, "energy": energy, "color": color, "up": up})

    def coolings(self, vent, fan, air_conditioner, pipe_x, unit_x):
        """Places of the five coolings. vent and unit stand at the back wall, the pipe starts there below the ceiling."""
        self.place("Place_Cooling1", (vent[0], vent[1], -self.d))
        self.place("Place_Cooling2", fan[0], fan[1])
        self.place("Place_Cooling3", air_conditioner[0], air_conditioner[1])
        self.place("Place_Cooling4", (pipe_x, self.h - 0.34, -self.d))
        self.place("Place_Cooling5", (unit_x, 0, -self.d + 0.26))
        x, _, z = fan[0]
        self.solid("Cooling2", (x, 0.65, z), (0.34, 1.3, 0.34), 2)
        self.solid("Cooling5", (unit_x, 0.63, -self.d + 0.26), (0.64, 1.26, 0.50), 5)

    def desk_places(self, x):
        """Monitor, keyboard, mouse and board above a desk whose middle is at x. The same distances as in the first garage."""
        z = OLD_D - self.d
        self.place("Place_Monitor", (x, 0.75, -3.23 + z))
        self.place("Place_Keyboard", (x - 0.03, 0.75, -2.92 + z))
        self.place("Place_MousePad", (x + 0.335, 0.75, -2.91 + z))
        self.place("Place_Mouse", (x + 0.335, 0.7528, -2.92 + z), math.degrees(0.12))
        self.place("Place_LedBoard", (x, 1.93, -self.d + 0.0595))
        self.desk_lamp = {"position": (x - 0.60, 1.195, -3.20 + z), "direction": (0.445, -0.84, 0.31), "energy": 0.22, "color": (1.0, 0.72, 0.42)}

    def door_wall(self, door_x, fuse_shift):
        """Garage door, hatch and fuse box with everything the game needs to know about them."""
        back = self.d - OLD_D
        self.door_x = door_x
        furniture.H = self.h
        self.add("Fixtures", moved(furniture.door(), (door_x, 0, back)), moved(furniture.fuse_box(), (fuse_shift, 0, back)))
        for name, build, x in (("Hatch_Flap", furniture.hatch_flap, door_x), ("Fuse_Switch", furniture.fuse_switch, fuse_shift)):
            model, origin = build()
            self.moving.append((name, moved(model, (x, 0, back)), (origin[0] + x, origin[1], origin[2] + back)))
        hx, bottom, width, height = furniture.HATCH
        self.place("Place_Hatch", (hx + door_x, 0, self.d - 0.38), 180)
        self.place("Place_FuseBox", (2.30 + fuse_shift, 1.50, self.d - 0.12), 180)
        self.hatch = {"center": (hx + door_x, bottom + height / 2, self.d - 0.035), "size": (width, height),
                      "package_start": (hx + door_x, bottom + 0.01, self.d - 0.05)}
        self.emergency_lamp = {"position": (2.62 + fuse_shift, 2.10, self.d - 0.45), "energy": 0.16, "color": (1.0, 0.525, 0.275), "range": 5}

    def thermometer(self, x):
        offset = (x + 1.62, 0, OLD_D - self.d)
        self.add("Fixtures", moved(furniture.thermometer(), offset))
        fluid, origin = furniture.thermometer_fluid()
        self.moving.append(("Fluid", moved(fluid, offset), tuple(a + b for a, b in zip(origin, offset))))
        self.place("Place_Thermometer", (x, 1.62, -self.d + 0.03))

    def walls(self, prefix, **options):
        """Values for the material of the walls, the floor and the ceiling (room_wall.gdshader).
        mask and texture are names of pictures: mask.png, texture_a.png (base_color), texture_n.png (base_normal), texture_r.png (base_rough).
        tint as three numbers is a linear colour that may be brighter than 1."""
        for name, mask, size in (("Wall_Back", "back", (self.width, self.h)), ("Wall_Door", "door", (self.width, self.h)),
                                 ("Wall_Left", "left", (self.depth, self.h)), ("Wall_Right", "right", (self.depth, self.h)),
                                 ("Floor", "floor", (self.width, self.depth)), ("Ceiling", "ceiling", (self.width, self.depth))):
            values = {"mask": f"{prefix}mask_{mask}", "surface_size": size}
            kind = "wall" if name.startswith("Wall") else name.lower()
            values.update(options.get(kind, {}))
            self.wall_materials[name] = values


# ---------- shell ----------

def shell(garage, beams, beam_material="PaintBeam"):
    """Walls, floor and ceiling with texture coordinates in metres, steel beams, skirting."""
    m = Model()
    w, d, h = garage.w, garage.d, garage.h

    def grid(mat, corner, along, up, length, height, parts, rows):
        for i in range(parts):
            for j in range(rows):
                u1, u2, v1, v2 = length * i / parts, length * (i + 1) / parts, height * j / rows, height * (j + 1) / rows
                points = [tuple(corner[k] + along[k] * u + up[k] * v for k in range(3)) for u, v in ((u1, v1), (u2, v1), (u2, v2), (u1, v2))]
                m.quad(points, mat, [(u1, v1), (u2, v1), (u2, v2), (u1, v2)])

    up = (0, 1, 0)
    grid("Wall_Back", (-w, 0, -d), (1, 0, 0), up, 2 * w, h, 8, 3)
    grid("Wall_Left", (-w, 0, d), (0, 0, -1), up, 2 * d, h, 8, 3)
    grid("Wall_Right", (w, 0, -d), (0, 0, 1), up, 2 * d, h, 8, 3)
    grid("Wall_Door", (w, 0, d), (-1, 0, 0), up, 2 * w, h, 8, 3)
    # floor: u = x from the left, v = 0 at the door. Ceiling: v = 0 at the back wall.
    grid("Floor", (-w, 0, d), (1, 0, 0), (0, 0, -1), 2 * w, 2 * d, 8, 8)
    grid("Ceiling", (-w, h, -d), (1, 0, 0), (0, 0, 1), 2 * w, 2 * d, 8, 8)

    for z in beams:
        t, b, high, web = 0.012, 0.075, 0.15, 0.007
        top = h + 0.002
        outline = [(-b, top), (-b, top - t), (-web, top - t - 0.006), (-web, top - high + t + 0.006), (-b, top - high + t), (-b, top - high),
                   (b, top - high), (b, top - high + t), (web, top - high + t + 0.006), (web, top - t - 0.006), (b, top - t), (b, top)]
        m.extrude([(a - z, y) for a, y in outline], 2 * w, (0, 0, 0), beam_material, "x")
        for x in (-w + 0.006, w - 0.006):
            m.box((0.012, 0.24, 0.22), (x, h - 0.10, z), beam_material, 0.002)
            for dy in (-0.19, -0.01):
                for dz in (-0.085, 0.085):
                    m.screw((x - math.copysign(0.006, x), h + dy - 0.005, z + dz), (0, -90 if x > 0 else 90, 0), 0.009, "Steel", True)

    # skirting of cement along the walls, open at the garage door
    outline = [(0, 0), (0.014, 0), (0.012, 0.07), (0.004, 0.082), (0, 0.083)]
    m.extrude([(d - a, b) for a, b in outline], 2 * w, (0, 0, 0), "Concrete", "x", (0, 180, 0))
    m.extrude([(-w + a, b) for a, b in outline], 2 * d, (0, 0, 0), "Concrete", "z")
    m.extrude([(w - a, b) for a, b in outline], 2 * d, (0, 0, 0), "Concrete", "z")
    half = furniture.DOOR_HALF + 0.13
    for start, end in ((-w, garage.door_x - half), (garage.door_x + half, w)):
        m.extrude([(-d + a, b) for a, b in outline], end - start, (-(start + end) / 2, 0, 0), "Concrete", "x", (0, 180, 0))
    return m


# ---------- electric installation of the bigger rooms ----------

def ceiling_conduit(m, garage, x, z1, z2, beams):
    """Conduit below the ceiling along z, interrupted at the beams."""
    y = garage.h - 0.03
    stops = sorted([z1, z2])
    edges = [stops[0]] + [z + s * 0.11 for z in sorted(beams) if stops[0] < z < stops[1] for s in (-1, 1)] + [stops[1]]
    for start, end in zip(edges[::2], edges[1::2]):
        if end - start > 0.05:
            m.tube([(x, y, start), (x, y, end)], 0.010, "PvcGrey", 8)
            for z in (start + 0.12, (start + end) / 2, end - 0.12):
                m.box((0.018, 0.022, 0.02), (x, y + 0.01, z), "PvcGrey", 0)


def lamp_box(m, garage, x, z):
    """Junction box at the ceiling where the cable of a lamp ends."""
    m.box((0.075, 0.035, 0.075), (x, garage.h - 0.0175, z), "PvcGrey", 0.004)


def desk_power(m, garage, x, end):
    """Conduit along the back wall from the right (end) to the desk and its sockets, the same as at the first desk."""
    z = -garage.d
    furniture.conduit(m, [(end, 2.42, z + 0.018), (x - 1.22, 2.42, z + 0.018), (x - 1.22, 1.06, z + 0.018)])
    count = int((end - x + 1.0) / 0.9)
    for i in range(count):
        m.box((0.018, 0.026, 0.03), (x - 1.0 + i * 0.9, 2.42, z + 0.015), "PvcGrey", 0)
    for y in (2.0, 1.4):
        m.box((0.026, 0.018, 0.03), (x - 1.22, y, z + 0.015), "PvcGrey", 0)
    furniture.socket(m, (x - 1.22, 1.02, z), (0, 0, 0), 2, (0,))
    furniture.conduit(m, [(x - 1.22, 0.98, z + 0.018), (x - 1.22, 0.55, z + 0.018), (x - 0.72, 0.55, z + 0.018)])
    furniture.socket(m, (x - 0.64, 0.55, z), (0, 0, 0), 3, (0, 1))


def door_wall_power(m, garage, fuse_shift, beams, lamp_line):
    """Emergency lamp, light switch, conduits from the fuse box to the right wall and to the lamps."""
    d, h, w = garage.d, garage.h, garage.w
    fx = 2.30 + fuse_shift
    furniture.emergency_lamp(m, (fx + 0.42, 2.12, d))
    furniture.conduit(m, [(fx + 0.42, 2.19, d - 0.018), (fx + 0.42, 2.42, d - 0.018)])
    furniture.light_switch(m, (fx - 0.50, 1.12, d))
    furniture.conduit(m, [(fx - 0.50, 1.16, d - 0.018), (fx - 0.50, h - 0.12, d - 0.018), (fx - 0.50, h - 0.03, d - 0.08)])
    furniture.conduit(m, [(fx, 1.80, d - 0.02), (fx, 2.42, d - 0.02), (w - 0.02, 2.42, d - 0.02), (w - 0.02, 2.42, d - 0.25)])
    furniture.conduit(m, [(fx - 0.10, 1.80, d - 0.02), (fx - 0.10, h - 0.12, d - 0.02), (fx - 0.10, h - 0.03, d - 0.10), (lamp_line[0], h - 0.03, d - 0.10), (lamp_line[0], h - 0.03, d - 0.22)])
    ceiling_conduit(m, garage, lamp_line[0], d - 0.20, lamp_line[1], beams)


def wall_duct(m, garage, z1, z2, side=1, y=2.42):
    """White cable duct along the right (1) or left (-1) wall."""
    x = side * garage.w
    m.box((0.04, 0.06, z2 - z1), (x - side * 0.02, y, (z1 + z2) / 2), "PlasticWhite", 0.002, grain="z")
    m.box((0.003, 0.05, z2 - z1 - 0.01), (x - side * 0.0415, y, (z1 + z2) / 2), "PlasticWhite", 0, grain="z")
    for i in range(1, int((z2 - z1) / 1.9) + 1):
        m.box((0.0445, 0.064, 0.05), (x - side * 0.0222, y, z1 + i * 1.9 - 0.4), "PlasticWhite", 0)


def wall_socket(m, garage, z, side=1, y=1.10, count=2, duct=2.42, plugs=()):
    """Sockets at a side wall with their conduit from the duct above."""
    x = side * garage.w
    furniture.conduit(m, [(x - side * 0.02, duct - 0.02, z), (x - side * 0.02, y + 0.04, z)])
    furniture.socket(m, (x, y, z), (0, -90 * side, 0), count, plugs)


# ---------- garage 1 ----------

def garage_1():
    """The first garage without the steel rack. Two PCs, garden and household things at the right wall."""
    g = Garage(1, 6.0, 7.0, 2.7)
    furniture.H = 2.7
    beams = (-1.55, 1.25)
    g.door_wall(0, 0)
    g.thermometer(-1.62)
    g.add("Shell", shell(g, beams))
    g.add("Fixtures", furniture.pipes((-2.25,)), furniture.lamp(), furniture.led_board())
    shelf, place = furniture.left_shelf()
    g.add("Furniture", furniture.main_desk(), furniture.workbench(), shelf)
    g.desk_places(0)
    g.lamp((0, 2.435, 0.3), (1.2, 0.13), 17.0, (1.0, 0.875, 0.71))
    g.pc(1, (0.68, 0.75, -3.10), 0, 90)
    g.pc(2, (-2.68, 0.85, -1.38), 180, 0)
    g.coolings((2.35, 2.10), ((-1.62, 0, -2.86), 38), ((-3.0, 2.27, -0.80), 90), 1.60, 1.62)
    g.solid("Desk", (0, 0.375, -3.12), (2.0, 0.75, 0.75))
    g.solid("Workbench", (-2.65, 0.425, -0.80), (0.70, 0.85, 2.37))
    g.solid("Shelf", (-2.77, 1, 1.70), (0.46, 2, 1.54))
    g.solid("Broom", (-2.04, 0.7, 3.36), (0.16, 1.4, 0.36))
    g.solid("Crates", (-2.70, 0.3, 3.05), (0.50, 0.6, 0.60))
    g.solid("Tyres", (2.62, 0.4, 0.98), (0.64, 0.8, 0.64))
    g.solid("Cartons below the bicycle", (2.70, 0.35, 2.05), (0.56, 0.7, 1.40))
    g.solid("Bicycle", (2.87, 1.55, 2.25), (0.26, 0.9, 1.75))

    m = clutter.left_side(place)
    clutter.door_corner(m)
    clutter.below_workbench(m)
    clutter.wall_prints(m)
    clutter.coil_on_table(m, (-2.50, 0.85, -1.84))
    bench_electronics(m)

    # right wall, from the back to the door: cupboard, garden tools, lawn mower, cartons
    furniture_right = Model()
    things.cabinet(furniture_right, (2.77, 0, -2.20), -90, (1.0, 0.86, 0.42), "PaintCream", 2)
    g.add("Furniture", furniture_right)
    g.solid("Cupboard", (2.77, 0.43, -2.20), (0.45, 0.86, 1.02))
    clutter.old_screen(m, (2.76, 0.86, -2.46), -76)
    clutter.carton(m, (0.36, 0.22, 0.28), (2.79, 0.86, -1.95), -95, ("fragile", 0.18, 0.052, 0.03, 0.02), "CardboardDark")
    clutter.paint_can(m, (2.80, 1.084, -1.97), 0.055, 0.12, "paint_3", -70, False)
    g.solid("Things on the cupboard", (2.80, 1.05, -2.20), (0.36, 0.38, 0.92))
    things.ladder(m, (3.0, 2.16, -1.10), 2.30)
    things.garden_tools(m, (3.0, 1.52, -0.98), -90)
    g.solid("Garden tools", (2.93, 1.2, -0.98), (0.16, 1.6, 0.90))
    things.lawn_mower(m, (2.48, 0, -0.72), 4)
    g.solid("Lawn mower", (2.49, 0.27, -0.75), (0.54, 0.54, 1.10))
    g.solid("Handle of the lawn mower", (2.43, 0.62, -1.43), (0.46, 0.92, 0.44))
    clutter.carton(m, (0.52, 0.34, 0.40), (2.70, 0, 0.30), -92, ("box_moving", 0.34, 0.223, 0, 0))
    clutter.carton(m, (0.44, 0.28, 0.34), (2.73, 0.345, 0.28), -82, ("shipping", 0.16, 0.114, 0.06, 0.01))
    clutter.carton(m, (0.30, 0.16, 0.24), (2.76, 0.63, 0.33), -101, None, "CardboardDark")
    g.solid("Cartons", (2.72, 0.40, 0.30), (0.46, 0.8, 0.56))
    hose = Model()
    furniture.coil(hose, (0.045, 0, 0), "PlasticGreen", 0.17, 7, 0.009)
    hose = moved(hose, (3.0, 1.62, 0.32), 180)
    m.box((0.05, 0.07, 0.16), (2.975, 1.76, 0.32), "PaintBlack", 0.004)
    m.box((0.10, 0.012, 0.13), (2.93, 1.785, 0.32), "PaintBlack", 0.003)
    g.add("Clutter", m, hose)
    g.player = {"position": (0.35, 0.02, -0.6), "look_at": (0, 1.05, -3.28)}
    g.walls("")
    return g


def bench_electronics(m):
    """Small electronics workplace on the left workbench beside the place of PC 2."""
    top = 0.85
    things.drawer_organizer(m, (-2.885, top, -0.62), 90)
    things.mat(m, (-2.52, top, -0.56), (0.46, 0.32), "PlasticBlack", 88, 0.003)
    things.circuit_board(m, (-2.50, top + 0.003, -0.60), 70)
    things.soldering_station(m, (-2.80, top, -0.14), 84)
    things.multimeter(m, (-2.44, top, -0.24), 62)
    clutter.jar(m, (-2.90, top, -0.33), "Brass", 0.030, 0.08)
    with m.at((-2.45, top + 0.0125, -0.80), (0, 24, 0)):
        furniture.screwdriver(m, "PlasticYellow", 0.09)
    m.lathe([(0.010, -0.016), (0.026, -0.016), (0.026, 0.016), (0.010, 0.016)], (-2.72, top + 0.016, -0.40), "Steel", "y", 20, closed=True)


# ---------- garage 2 ----------

def garage_2():
    """Bigger and tidier: rack with PC 3 and 4, two shelves with boxes, tool trolley, two long lamps."""
    g = Garage(2, 8.0, 8.0, 2.9)
    beams = (-1.75, 1.75)
    back = OLD_D - g.d
    door_x, fuse_shift = -0.80, -0.55
    g.door_wall(door_x, fuse_shift)
    g.thermometer(-1.62)
    g.add("Shell", shell(g, beams))

    fixtures = Model()
    door_wall_power(fixtures, g, fuse_shift, beams, (0.55, -1.0))
    furniture.conduit(fixtures, [(0.55, g.h - 0.03, 2.45), (0.09, g.h - 0.03, 2.45)])
    for x, z in ((0.55, -1.0), (0.55, 2.45), (0.09, 2.45)):
        lamp_box(fixtures, g, x, z)
    desk_power(fixtures, g, 0, g.w - 0.02)
    wall_duct(fixtures, g, -2.7, g.d - 0.30)
    furniture.conduit(fixtures, [(g.w - 0.02, 2.42, -2.7), (g.w - 0.02, 2.42, -g.d + 0.02), (g.w - 0.30, 2.42, -g.d + 0.018)])
    furniture.waste_pipe(fixtures, g.w - 0.075, -g.d + 0.075)
    for z, height in ((-1.85, 1.48), (-0.75, 1.48), (1.12, 1.10)):
        wall_socket(fixtures, g, z, 1, height, 2, plugs=(0, 1) if z > 0 else ())
    # to the workbench at the left wall
    furniture.conduit(fixtures, [(-1.22, 2.42, -g.d + 0.018), (-g.w + 0.02, 2.42, -g.d + 0.018), (-g.w + 0.02, 2.42, -g.d + 0.3), (-g.w + 0.02, 2.42, -2.9), (-g.w + 0.02, 1.02, -2.9), (-g.w + 0.02, 1.02, -2.62)])
    for z in (-2.50, -0.55):
        furniture.socket(fixtures, (-g.w, 1.02, z), (0, 90, 0), 3, (1,) if z > -1 else ())
    furniture.conduit(fixtures, [(-g.w + 0.018, 1.02, -2.37), (-g.w + 0.018, 1.02, -0.68)])
    lamp_y = 2.62
    color = (1.0, 0.92, 0.80)
    for center, length, energy in (((0.0, lamp_y, -1.0), 1.80, 18.5), ((-0.45, lamp_y, 2.45), 1.80, 16.5)):
        things.batten_lamp(fixtures, center, length, g.h)
        g.lamp((center[0], center[1] - 0.02, center[2]), (length, 0.14), energy, color, 0.07)
    g.add("Fixtures", fixtures, moved(furniture.led_board(), (0, 0, back)))

    # back wall: desk, sideboard, steel cabinet in the corner
    g.add("Furniture", moved(furniture.main_desk(), (0, 0, back)))
    g.desk_places(0)
    g.solid("Desk", (0, 0.375, -3.12 + back), (2.0, 0.75, 0.75))
    g.pc(1, (0.68, 0.75, -3.10 + back), 0, 90)
    m = Model()
    things.cabinet(m, (-2.95, 0, -3.75), 0, (1.30, 0.76, 0.44), "PaintGrey", 3)
    g.solid("Sideboard", (-2.95, 0.38, -3.75), (1.32, 0.76, 0.48))
    things.cabinet(m, (3.30, 0, -3.74), 0, (0.92, 1.92, 0.46), "PaintGrey", 2)
    g.solid("Steel cabinet", (3.30, 0.96, -3.74), (0.94, 1.92, 0.50))

    # left wall: workbench with PC 2, trolley, two shelves
    bench_shift = -0.75
    g.add("Furniture", moved(furniture.workbench(), (-1.0, 0, bench_shift)))
    g.solid("Workbench", (-3.65, 0.425, -0.80 + bench_shift), (0.70, 0.85, 2.37))
    g.pc(2, (-3.68, 0.85, -2.05), 180, 0)
    things.tool_trolley(m, (-3.72, 0, 0.18), 90)
    g.solid("Tool trolley", (-3.72, 0.46, 0.18), (0.50, 0.92, 0.80))
    shelf_places = []
    for z in (1.62, 3.16):
        shelf, (cx, cz, levels, length, depth) = furniture.left_shelf()
        g.add("Furniture", moved(shelf, (-1.0, 0, z - cz)))
        shelf_places.append((cx - 1.0, z, levels))
        g.solid("Shelf", (-3.77, 1, z), (0.46, 2, 1.54))

    # right wall: steel rack with PC 3 and 4, fridge
    rack_shift = -0.32
    g.add("Furniture", moved(furniture.right_bench(), (1.0, 0, rack_shift)))
    g.solid("Rack", (3.63, 0.40, -0.98 + rack_shift), (0.70, 0.80, 2.70))
    g.solid("Rack upper board", (3.63, 1.90, -0.98 + rack_shift), (0.66, 0.60, 2.70))
    g.pc(3, (3.64, 0.80, -1.95), 0, 0)
    g.pc(4, (3.64, 0.80, -0.75), 0, 0)
    things.fridge(m, (3.70, 0, 0.62), -90)
    things.coffee_corner(m, (3.70, 0.857, 0.62), -90)
    g.solid("Fridge", (3.70, 0.6, 0.62), (0.58, 1.2, 0.58))
    g.add("Furniture", m)

    c = Model()
    things.binder_shelf(c, (-2.95, 1.52, -g.d), 0, 1.15)
    things.printer(c, (-3.20, 0.76, -3.76), 8)
    clutter.carton(c, (0.34, 0.18, 0.26), (-2.62, 0.76, -3.80), -6, ("shipping", 0.13, 0.093, 0.04, 0))
    g.solid("Shelf with binders", (-2.95, 1.58, -3.86), (1.17, 0.54, 0.30))
    g.solid("Things on the sideboard", (-2.95, 0.88, -3.78), (0.95, 0.26, 0.36))
    clutter.carton(c, (0.46, 0.28, 0.36), (3.12, 1.92, -3.76), 4, ("box_moving", 0.30, 0.197, 0, 0))
    clutter.carton(c, (0.34, 0.22, 0.30), (3.55, 1.92, -3.76), -7, None, "CardboardDark")
    things.waste_bin(c, (1.18, 0, -3.72))
    g.solid("Bin", (1.18, 0.17, -3.72), (0.30, 0.34, 0.30))
    things.mat(c, (0, 0, -2.72), (1.7, 1.0), "FabricDark", 0, 0.006)
    tidy_shelf(c, shelf_places[0], 1)
    tidy_shelf(c, shelf_places[1], 2)
    # workbench: small electronics place beside the PC, things below
    e = Model()
    bench_electronics(e)
    g.add("Clutter", moved(e, (-1.0, 0, bench_shift)))
    below = Model()
    lx, y = -3.64, 0.247
    for i, (size, box, lid) in enumerate((((0.44, 0.30, 0.36), "PlasticGrey", "PlasticBlue"), ((0.44, 0.30, 0.36), "PlasticGrey", "PlasticBlue"), ((0.44, 0.24, 0.36), "PlasticGrey", "PlasticRed"))):
        things.storage_box(below, (lx, y, -2.42 + i * 0.49), 90, size, box, lid)
    clutter.toolbox(below, (lx + 0.05, y, -0.62), 90)
    g.add("Clutter", below)
    clutter.radio(c, (-3.70, 0.89, 0.30), 80)
    things.mug(c, (-3.62, 0.888, 0.02), 40, "PaintBlue")

    # content of the rack
    rx, rz = 3.63, -0.98 + rack_shift
    for i, (lid, dz) in enumerate((("PlasticBlue", -1.02), ("PlasticBlue", -0.55), ("PlasticRed", -0.08))):
        things.storage_box(c, (rx, 1.739, rz + dz), -90, (0.44, 0.27, 0.38), "PlasticGrey", lid)
    clutter.carton(c, (0.44, 0.34, 0.38), (rx, 1.739, rz + 0.44), -91, ("box_fan", 0.22, 0.22, 0, 0))
    clutter.carton(c, (0.42, 0.26, 0.36), (rx, 1.739, rz + 0.95), -88, ("shipping", 0.16, 0.114, -0.05, 0))
    clutter.crate(c, (rx, 0.179, rz - 0.92), (0.50, 0.32, 0.42), -90)
    clutter.carton(c, (0.50, 0.36, 0.42), (rx, 0.179, rz - 0.33), -92, ("box_moving", 0.33, 0.216, 0, 0))
    clutter.battery(c, (rx - 0.03, 0.179, rz + 0.16), -84)
    clutter.old_screen(c, (rx - 0.02, 0.179, rz + 0.62), -90)
    clutter.jerrycan(c, (rx, 0.179, rz + 1.02), -90, "PaintRed")

    # right wall to the door: compressor below the bicycle, tyres in the corner
    things.compressor(c, (3.68, 0, 1.95), -90)
    g.solid("Compressor", (3.68, 0.38, 1.95), (0.46, 0.76, 1.02))
    bicycle = Model()
    clutter.bicycle(bicycle, (3.0 - 0.13, 1.33, 2.33))
    g.add("Clutter", moved(bicycle, (1.0, 0, -0.10)))
    g.solid("Bicycle", (3.87, 1.55, 2.15), (0.26, 0.9, 1.75))
    clutter.bucket(c, (3.72, 0, 2.80), angle=30)
    g.solid("Bucket", (3.72, 0.14, 2.80), (0.30, 0.28, 0.30))
    rnd = random.Random(21)
    for i in range(4):
        clutter.tire(c, (3.62 + rnd.uniform(-0.015, 0.015), 0.0985 + i * 0.196, 3.52 + rnd.uniform(-0.015, 0.015)), "y", (0, rnd.uniform(0, 360), 0), rim=i in (0, 3))
    g.solid("Tyres", (3.62, 0.4, 3.52), (0.64, 0.8, 0.64))

    # door wall
    prints = Model()
    prints.label("poster", (0.40, 0.567), (-2.98, 1.62, g.d - 0.004), (0, 180, 0))
    for sx in (-1, 1):
        for sy in (-1, 1):
            prints.box((0.05, 0.02, 0.0006), (-2.98 + sx * 0.195, 1.62 + sy * 0.28, g.d - 0.0045), "Tape", 0, (0, 0, sx * sy * 45))
    prints.box((0.52, 0.12, 0.002), (1.42, 1.62, -g.d + 0.003), "Steel", 0.0008)
    prints.label("licence", (0.516, 0.119), (1.42, 1.62, -g.d + 0.0048))
    g.add("Clutter", prints)
    broom = Model()
    clutter.broom(broom, (-2.02, 0, 3.26), (-2.06, 1.42, 3.485))
    g.add("Clutter", moved(broom, (-0.72, 0, 0.5)))
    g.solid("Broom", (-2.76, 0.7, 3.86), (0.16, 1.4, 0.36))
    things.floor_lines(c, (g.hatch["center"][0] - 0.50, g.d - 1.05, g.hatch["center"][0] + 0.50, g.d - 0.06), open_side="front")
    g.add("Clutter", c)

    g.coolings((2.42, 2.12), ((-1.62, 0, -2.86 + back), 38), ((-4.0, 2.42, -1.55), 90), 1.60, 1.62)
    g.player = {"position": (0.35, 0.02, -0.4), "look_at": (0, 1.05, -3.28 + back)}
    g.bake_colors = {"Ceiling": "bcb8ad", "Wall_Left": "bcb8ac", "Wall_Right": "bcb8ac", "Wall_Back": "bcb8ac", "Wall_Door": "bcb8ac"}
    # clean plaster with a light grey blue base, three rows of joints in the floor
    g.walls("garage_2/", wall={"band_color": "8d9a9c", "tint": "f0ede4"}, floor={"joint_x": 4.0, "joint_every": 2.66},
            ceiling={"tint": [1.75, 1.72, 1.64]})
    return g


def tidy_shelf(m, place, number):
    """Shelf with sorted plastic boxes."""
    cx, cz, levels = place
    rnd = random.Random(number)
    floor, low, middle, high = levels
    if number == 1:
        for i, lid in enumerate(("PlasticBlue", "PlasticBlue", "PlasticRed")):
            things.storage_box(m, (cx + 0.01, floor, cz - 0.47 + i * 0.47), 90, (0.43, 0.34, 0.38), "PlasticGrey", lid)
        for i, lid in enumerate(("PlasticGreen", "PlasticGreen", "PlasticBlue")):
            things.storage_box(m, (cx + 0.01, low, cz - 0.47 + i * 0.47), 90, (0.43, 0.30, 0.38), "PlasticGrey", lid)
        for i, content in enumerate(("Steel", "Brass", "SteelDark", "Copper", "Steel", "Brass")):
            clutter.jar(m, (cx + 0.11, middle, cz - 0.64 + i * 0.088), content)
        things.drawer_organizer(m, (cx + 0.06, middle, cz + 0.16), 90)
        for i, mat in enumerate(("PaintBlue", "PaintOrange", "Steel", "PaintGreen")):
            clutter.spray_can(m, (cx + 0.10, middle, cz + 0.44 + i * 0.072), mat)
        clutter.carton(m, (0.42, 0.28, 0.34), (cx, high, cz - 0.48), 90, ("box_fan", 0.19, 0.19, 0, 0))
        clutter.carton(m, (0.42, 0.28, 0.34), (cx, high, cz + 0.0), 92, ("shipping", 0.16, 0.114, 0.08, 0.02))
        clutter.carton(m, (0.40, 0.20, 0.32), (cx, high, cz + 0.48), 88, ("fragile", 0.20, 0.057, 0, 0), "CardboardDark")
    else:
        clutter.paint_can(m, (cx + 0.05, floor, cz - 0.58), 0.118, 0.25, "paint_1", 90)
        clutter.paint_can(m, (cx + 0.05, floor, cz - 0.31), 0.118, 0.25, "paint_1", 78)
        for i, label in enumerate(("paint_2", "paint_3", "paint_2")):
            clutter.paint_can(m, (cx + 0.06, floor, cz - 0.07 + i * 0.195), 0.086, 0.19, label, 90 + rnd.uniform(-12, 12), False)
        clutter.crate(m, (cx, floor, cz + 0.55), (0.30, 0.26, 0.34), 90, False)
        clutter.carton(m, (0.44, 0.30, 0.36), (cx, low, cz - 0.48), 90, ("box_moving", 0.30, 0.197, 0, 0))
        clutter.crate(m, (cx, low, cz + 0.02), (0.44, 0.26, 0.36), 90)
        things.storage_box(m, (cx + 0.01, low, cz + 0.49), 90, (0.40, 0.28, 0.36), "PlasticGrey", "PlasticBlue")
        for i, lid in enumerate(("PlasticBlue", "PlasticRed", "PlasticBlue", "PlasticGreen")):
            things.storage_box(m, (cx + 0.02, middle, cz - 0.54 + i * 0.36), 90, (0.32, 0.20, 0.34), "PlasticGrey", lid)
        for i in range(3):
            clutter.carton(m, (0.42, 0.24 + 0.03 * (i % 2), 0.36), (cx, high, cz - 0.48 + i * 0.48), 90, (("shipping", 0.16, 0.114, 0.06, 0), None, ("fragile", 0.2, 0.057, 0, 0.02))[i],
                           "Cardboard" if i != 1 else "CardboardDark")


# ---------- garage 3 ----------

def garage_3():
    """Workshop: one long clean bench for PC 2 to 4, a table in the middle, a corner with raised floor for two server racks."""
    g = Garage(3, 10.0, 9.0, 3.2)
    beams = (-1.25, 2.35)
    back = OLD_D - g.d
    door_x, fuse_shift = -0.90, -0.45
    desk_x = -1.2
    g.door_wall(door_x, fuse_shift)
    g.thermometer(-2.80)
    g.add("Shell", shell(g, beams, "PaintWhite"))
    f = Model()

    # lamps: two long rows over the workshop, one over the server corner
    lamp_y = 2.86
    color = (1.0, 0.95, 0.87)
    door_wall_power(f, g, fuse_shift, beams, (0.10, 0.4))
    for center, length, along, energy in (((-2.10, lamp_y, -0.05), 3.0, "z", 22.0), ((2.30, lamp_y, 0.35), 2.6, "z", 18.0), ((3.55, lamp_y, -2.35), 1.7, "x", 10.0)):
        things.batten_lamp(f, center, length, g.h, along)
        size = (length, 0.14) if along == "x" else (0.14, length)
        g.lamp((center[0], center[1] - 0.02, center[2]), size, energy, color, 0.08)
    y = g.h - 0.03
    furniture.conduit(f, [(-2.10, y, -0.95), (-2.10, y, 0.42), (2.30, y, 0.42), (2.30, y, -0.43)])
    furniture.conduit(f, [(4.06, y, -2.35), (4.06, y, -2.10), (g.w - 0.02, y, -2.10), (g.w - 0.02, 2.42, -2.10), (g.w - 0.02, 2.42, -1.95)])
    for x, z in ((0.10, 0.42), (-2.10, -0.95), (2.30, -0.43), (4.06, -2.35)):
        lamp_box(f, g, x, z)
    g.add("Fixtures", f, moved(furniture.led_board(), (desk_x, 0, back)))

    # desk
    m = Model()
    c = Model()
    things.long_desk(m, (desk_x, 0, -g.d + 0.40))
    g.desk_places(desk_x)
    g.solid("Desk", (desk_x, 0.375, -g.d + 0.40), (2.42, 0.75, 0.78))
    g.pc(1, (desk_x + 0.72, 0.75, -g.d + 0.40), 0, 90)
    with c.at((desk_x, 0, back)):
        furniture.desk_things(c, -OLD_D + 0.379, 0.75)
    wall = -g.d
    c.tube(curve([(desk_x - 0.02, 0.77, wall + 0.03), (desk_x - 0.05, 0.70, wall + 0.012), (desk_x - 0.12, 0.66, wall + 0.05), (desk_x - 0.15, 0.645, wall + 0.12)], 8), 0.0035, "Rubber", 8)
    c.tube(curve([(desk_x - 0.45, 0.64, wall + 0.12), (desk_x - 0.52, 0.60, wall + 0.06), (desk_x - 0.60, 0.42, wall + 0.05), (desk_x - 0.640, 0.45, wall + 0.09), (desk_x - 0.640, 0.55, wall + 0.073)], 8), 0.0042, "Rubber", 8)
    c.tube(curve([(desk_x + 0.72, 0.78, wall + 0.02), (desk_x + 0.66, 0.70, wall + 0.012), (desk_x + 0.45, 0.60, wall + 0.05), (desk_x + 0.05, 0.645, wall + 0.12)], 10), 0.0042, "Rubber", 8)
    desk_power(f, g, desk_x, 0.32)
    things.mat(c, (desk_x, 0, -3.15), (2.0, 1.05), "FabricDark", 0, 0.006)
    things.waste_bin(c, (0.20, 0, -4.22))
    g.solid("Bin", (0.20, 0.17, -4.22), (0.30, 0.34, 0.30))

    # back wall on the left: sideboard below the whiteboard
    things.cabinet(m, (-3.86, 0, -4.25), 0, (1.60, 0.76, 0.44), "PaintGrey", 4)
    g.solid("Sideboard", (-3.86, 0.38, -4.25), (1.62, 0.76, 0.48))
    things.whiteboard(c, (-3.86, 1.56, -g.d), 0)
    things.printer(c, (-4.30, 0.76, -4.26), 6)
    things.storage_box(c, (-3.72, 0.76, -4.28), 0, (0.34, 0.18, 0.26), "PlasticGrey", "PlasticBlue")
    clutter.carton(c, (0.30, 0.16, 0.24), (-3.32, 0.76, -4.28), -8, ("shipping", 0.12, 0.085, 0.03, 0))
    g.solid("Things on the sideboard", (-3.85, 0.88, -4.28), (1.40, 0.26, 0.34))

    # left wall: bench for three PCs
    bx, bz, length = -g.w + 0.40, -0.90, 4.80
    things.work_table(m, (bx, 0, bz), 90, length, 0.76, 0.85, 1.80, "PaintGrey", (-1.6, 0, 1.6))
    g.solid("Bench", (bx, 0.425, bz), (0.78, 0.85, length + 0.02))
    g.solid("Shelf above the bench", (-g.w + 0.20, 1.92, bz), (0.36, 0.44, length + 0.02))
    for number, z in ((2, -2.5), (3, -0.9), (4, 0.7)):
        g.pc(number, (bx - 0.02, 0.85, z), 180, 0)
        # sheet with the number of the place at the edge of the shelf
        c.box((0.002, 0.050, 0.11), (-g.w + 0.366, 1.765, z), "Paper", 0)
        for i in range(number):
            c.cylinder(0.008, 0.0012, (-g.w + 0.3675, 1.765, z + (i - (number - 1) / 2) * 0.024), "PlasticBlue", "x", 12, 0)
    things.oscilloscope(c, (bx - 0.12, 0.85, -1.72), 84)
    things.lab_supply(c, (bx - 0.12, 0.85, -0.10), 94)
    things.multimeter(c, (bx + 0.16, 0.85, -0.16), 80)
    things.soldering_station(c, (bx - 0.05, 0.85, 1.34), 90)
    things.circuit_board(c, (bx + 0.20, 0.85, -1.70), 100, seed=4)
    clutter.coil_on_table(c, (bx + 0.10, 0.85, -3.14))
    sx = -g.w + 0.19
    shelf_top = 1.802
    things.drawer_organizer(c, (sx, shelf_top, -2.95), 90)
    things.drawer_organizer(c, (sx, shelf_top, -2.52), 90, 5, 5)
    for i, lid in enumerate(("PlasticBlue", "PlasticBlue", "PlasticRed", "PlasticBlue", "PlasticGreen", "PlasticBlue")):
        things.storage_box(c, (sx + 0.01, shelf_top, -1.95 + i * 0.37), 90, (0.34, 0.20, 0.30), "PlasticGrey", lid)
    clutter.carton(c, (0.40, 0.24, 0.30), (sx + 0.01, shelf_top, 0.42), 90, ("shipping", 0.16, 0.114, 0.05, 0))
    clutter.carton(c, (0.40, 0.24, 0.30), (sx + 0.01, shelf_top, 0.88), 91, ("fragile", 0.18, 0.052, 0, 0))
    things.lab_supply(c, (sx, shelf_top, 1.28), 90)
    # drawers between the legs of the bench
    for z in (-1.38, 0.19):
        things.cabinet(m, (bx - 0.06, 0, z), 90, (0.44, 0.62, 0.56), "PlasticWhite", drawers=4)
    for z, lid in ((-2.85, "PlasticBlue"), (-2.35, "PlasticBlue"), (1.14, "PlasticRed")):
        things.storage_box(c, (bx - 0.04, 0.0, z), 90, (0.44, 0.32, 0.40), "PlasticGrey", lid)
    clutter.toolbox(c, (bx + 0.06, 0, 0.67), 90)
    # power for the bench
    wall_duct(f, g, -g.d + 0.02, 1.62, -1, 2.42)
    furniture.conduit(f, [(desk_x - 1.22, 2.42, -g.d + 0.018), (-g.w + 0.04, 2.42, -g.d + 0.018)])
    for z in (-3.18, 1.42):
        furniture.conduit(f, [(-g.w + 0.02, 2.40, z), (-g.w + 0.02, 0.96, z)])

    # left wall to the door: two steel cabinets, broom
    for z in (2.24, 3.18):
        things.cabinet(m, (-g.w + 0.27, 0, z), 90, (0.92, 1.95, 0.50), "PaintGrey", 2)
    g.solid("Steel cabinets", (-g.w + 0.27, 0.975, 2.71), (0.55, 1.95, 1.88))
    clutter.carton(c, (0.50, 0.28, 0.38), (-g.w + 0.27, 1.95, 2.12), 90, ("box_moving", 0.32, 0.21, 0, 0))
    clutter.carton(c, (0.40, 0.22, 0.34), (-g.w + 0.27, 1.95, 3.16), 86, None, "CardboardDark")
    broom = Model()
    clutter.broom(broom, (-2.02, 0, 3.26), (-2.06, 1.42, 3.485))
    g.add("Clutter", moved(broom, (-1.20, 0, 1.0)))
    g.solid("Broom", (-3.24, 0.7, 4.36), (0.16, 1.4, 0.36))
    clutter.bucket(c, (-4.70, 0, 4.15), angle=25)
    g.solid("Bucket", (-4.70, 0.14, 4.15), (0.30, 0.28, 0.30))
    c.label("poster", (0.40, 0.567), (-3.95, 1.65, g.d - 0.004), (0, 180, 0))
    for px in (-1, 1):
        for py in (-1, 1):
            c.box((0.05, 0.02, 0.0006), (-3.95 + px * 0.195, 1.65 + py * 0.28, g.d - 0.0045), "Tape", 0, (0, 0, px * py * 45))

    # table in the middle
    ix, iz = 0.55, 0.45
    things.work_table(m, (ix, 0, iz), 0, 1.60, 0.80, 0.90, None, "PaintGrey", (0,), False)
    g.solid("Table", (ix, 0.45, iz), (1.62, 0.90, 0.82))
    m.box((1.40, 0.022, 0.62), (ix, 0.19, iz - 0.02), "WoodPly", 0.003, grain="x")
    things.storage_box(c, (ix - 0.40, 0.201, iz), 0, (0.48, 0.30, 0.40), "PlasticGrey", "PlasticBlue")
    clutter.crate(c, (ix + 0.28, 0.201, iz), (0.50, 0.28, 0.38), 0)
    things.circuit_board(c, (ix + 0.02, 0.904, iz - 0.02), 12, (0.24, 0.24), 7)
    things.circuit_board(c, (ix - 0.28, 0.904, iz + 0.10), -20, (0.15, 0.10), 9)
    things.multimeter(c, (ix + 0.32, 0.904, iz + 0.08), -14)
    with c.at((ix + 0.10, 0.9165, iz + 0.24), (0, 12, 0)):
        furniture.screwdriver(c, "PlasticRed", 0.10)
    with c.at((ix - 0.10, 0.9165, iz + 0.28), (0, -8, 0)):
        furniture.screwdriver(c, "PlasticYellow", 0.08)
    things.mug(c, (ix + 0.66, 0.90, iz - 0.24), 60)
    clutter.toolbox(c, (ix - 0.58, 0.90, iz - 0.20), 80)
    things.office_chair(c, (ix + 0.10, 0, iz + 0.86), 168)
    g.solid("Chair", (ix + 0.10, 0.5, iz + 0.90), (0.60, 1.0, 0.60))

    # server corner in the back on the right
    x1, z2 = 2.0, -1.5
    racks = (3.05, 3.95)
    rack_z = -g.d + 0.40 + 0.45
    things.raised_floor(m, x1, -g.d, g.w, z2, vents={(1, 2), (3, 2), (1, 3), (3, 3)}, openings={(1, 0), (3, 0)})
    for number, x in enumerate(racks, 1):
        things.rack_place(c, x, rack_z)
        g.place(f"Place_Rack{number}", (x, things.TILE_TOP, rack_z))
    things.ups(m, (4.72, things.TILE_TOP, -g.d + 0.46), 0)
    g.solid("Battery cabinet", (4.72, 0.47, -g.d + 0.46), (0.40, 0.94, 0.74))
    tray_y, tray_z = 2.55, -g.d + 0.22
    things.cable_ladder(f, (0.32, tray_y, tray_z), (4.97, tray_y, tray_z), 0.30, g.h)
    colors = ("PlasticBlue", "PlasticBlue", "PlasticYellow", "PlasticBlack", "PlasticGrey", "PlasticBlack", "PlasticBlue")
    things.cable_bundle(f, [(0.40, tray_y + 0.004, tray_z), (2.2, tray_y + 0.004, tray_z), (4.70, tray_y + 0.004, tray_z)], colors, 0.20)
    # from the tray to the desk
    things.cable_bundle(f, [(0.42, tray_y + 0.004, tray_z), (0.30, tray_y - 0.06, tray_z - 0.10), (0.27, 2.2, wall + 0.02), (0.27, 0.62, wall + 0.02), (-0.10, 0.56, wall + 0.03)], ("PlasticBlue", "PlasticBlack"), 0.02, 0.0036)
    for y in (2.0, 1.4, 0.9):
        f.box((0.05, 0.016, 0.022), (0.27, y, wall + 0.012), "PlasticWhite", 0)
    # cables that go behind the racks into the floor and ready coils for the racks
    for x, seed in ((3.95 + 0.15, 3), (2.90, 4)):
        things.cable_bundle(f, [(x - 0.30, tray_y + 0.004, tray_z), (x - 0.03, tray_y, tray_z), (x, tray_y - 0.12, tray_z + 0.02), (x, 0.40, tray_z + 0.02), (x, 0.034, tray_z + 0.02)],
                            ("PlasticBlack", "PlasticBlue", "PlasticBlack", "PlasticYellow"), 0.09, 0.0045, seed)
        g.solid("Cables to the floor", (x, 1.25, tray_z - 0.04), (0.20, 2.5, 0.30))
        for y in (0.55, 1.05, 1.55, 2.05):
            f.box((0.12, 0.020, 0.018), (x, y, tray_z + 0.022), "PlasticBlack", 0.004)
    for x in racks:
        furniture.conduit(f, [(x - 0.20, 2.50, wall + 0.02), (x - 0.20, 1.40, wall + 0.02)])
        things.power_socket(f, (x - 0.20, 1.34, wall))
        for i, color2 in enumerate(("PlasticBlack", "PlasticBlue")):
            things.spare_cable(f, (x + 0.12 + i * 0.12, tray_y - 0.01, tray_z + 0.155), color2, 0.06 + 0.006 * i, "PlasticBlack" if i == 0 else "PlasticBlue", 10 - 24 * i)
    things.cable_bundle(f, [(4.62, tray_y + 0.004, tray_z), (4.80, tray_y - 0.05, tray_z), (4.82, 2.2, wall + 0.03), (4.82, 0.60, wall + 0.03), (4.78, 0.50, wall + 0.10)], ("PlasticBlack", "PlasticBlack"), 0.04, 0.006, 9)
    things.wall_cabinet(m, (g.w, 1.80, -1.95), -90)
    g.solid("Network cabinet", (g.w - 0.21, 1.80, -1.95), (0.44, 0.52, 0.62))
    furniture.conduit(f, [(g.w - 0.02, 2.05, -1.95), (g.w - 0.02, 2.42, -1.95), (g.w - 0.02, 2.42, -1.60)])
    c.label("sign_server", (0.44, 0.237), (g.w - 0.004, 1.66, -1.33), (0, -90, 0))
    things.extinguisher(c, (g.w, 0.75, -1.02), -90)
    g.solid("Fire extinguisher", (g.w - 0.10, 0.8, -1.02), (0.22, 0.7, 0.24))

    # right wall: small parts, fridge, hand truck, pallet
    wall_duct(f, g, -1.60, g.d - 0.30)
    things.bin_shelf(m, (g.w - 0.20, 0, 0.22), -90)
    g.solid("Shelf with small parts", (g.w - 0.20, 0.98, 0.22), (0.42, 1.96, 1.84))
    clutter.carton(c, (0.40, 0.26, 0.30), (g.w - 0.20, 1.932, -0.34), -90, ("shipping", 0.16, 0.114, 0, 0))
    things.storage_box(c, (g.w - 0.20, 1.932, 0.22), -90, (0.42, 0.24, 0.32), "PlasticGrey", "PlasticBlue")
    things.storage_box(c, (g.w - 0.20, 1.932, 0.72), -90, (0.42, 0.24, 0.32), "PlasticGrey", "PlasticBlue")
    things.fridge(m, (g.w - 0.30, 0, 1.52), -90)
    things.coffee_corner(c, (g.w - 0.30, 0.857, 1.52), -90)
    g.solid("Fridge", (g.w - 0.30, 0.6, 1.52), (0.58, 1.2, 0.58))
    wall_socket(f, g, 1.95, 1, 1.10, 2, plugs=(0, 1))
    things.hand_truck(c, (g.w - 0.37, 0, 2.45), -90)
    g.solid("Hand truck", (g.w - 0.30, 0.6, 2.45), (0.60, 1.2, 0.60))
    px, pz = 4.10, 3.80
    things.pallet(c, (px, 0, pz), 0)
    layer = ((-0.38, -0.19, 0.38, 0.36), (0.02, -0.19, 0.38, 0.36), (0.41, -0.19, 0.36, 0.36), (-0.30, 0.20, 0.54, 0.36), (0.29, 0.20, 0.58, 0.36))
    for i, (dx, dz, w, d) in enumerate(layer):
        label = (("crate", 0.30, 0.107, 0, 0), ("shipping", 0.17, 0.121, 0.07, 0.03), ("fragile", 0.21, 0.06, 0, 0.06))[i % 3]
        clutter.carton(c, (w, 0.32, d), (px + dx, 0.144, pz + dz), 180, label if i != 0 else None, "Cardboard" if i != 2 else "CardboardDark")
    for i, (dx, dz, w, d) in enumerate(layer[3:] + layer[:1]):
        clutter.carton(c, (w - 0.02, 0.30, d - 0.01), (px + dx, 0.470, pz + dz), 179 + i, ("shipping", 0.17, 0.121, -0.08, 0.02) if i != 2 else None)
    g.solid("Pallet", (px, 0.39, pz), (1.24, 0.78, 0.84))

    # lines on the floor
    hx = g.hatch["center"][0]
    things.floor_lines(c, (hx - 0.55, g.d - 1.15, hx + 0.55, g.d - 0.06), 0.06, open_side="front")
    things.floor_lines(c, (px - 0.72, pz - 0.52, g.w - 0.12, g.d - 0.06), 0.06)
    g.add("Fixtures", f)
    g.add("Furniture", m)
    g.add("Clutter", c)

    g.coolings((0.80, 2.18), ((-2.74, 0, -3.86), 30), ((5.0, 2.72, -2.75), -90), 1.05, 1.05)
    g.player = {"position": (-0.9, 0.02, -1.4), "look_at": (desk_x, 1.05, -3.28 + back)}
    g.bake_colors = {"Ceiling": "d2cfc6", "Floor": "7d8287", "Wall_Left": "c4c1b7", "Wall_Right": "c4c1b7", "Wall_Back": "c4c1b7", "Wall_Door": "c4c1b7"}
    # painted grey floor, light walls with a blue grey base
    g.walls("garage_3/", wall={"band_color": "7f8f9b", "tint": "f4f2ec"}, floor={"joint_x": 5.0, "joint_every": 3.0, "coat": 0.92, "coat_color": "7b8186"},
            ceiling={"texture": "plaster", "base_size": 2.4, "tint": [1.0, 0.985, 0.95]})
    return g


ALL = {1: garage_1, 2: garage_2, 3: garage_3}
