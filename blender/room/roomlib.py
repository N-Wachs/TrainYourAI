"""Small modelling kit for the garage. Everything is given in the axes of Godot (x right, y up, z to the viewer), in metres.

A Model collects faces, finish() makes a Blender object out of them. Every face gets texture coordinates in metres.
The vertex colour marks edges (red = 1), the game shows worn paint there.
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from label_table import LABELS, LABEL_SIZE  # noqa: E402

# True builds small things with fewer faces (used for garage_1 to garage_3): nobody sees the difference from eye height, the files get much smaller.
ECONOMY = False

PROJECT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
MODELS = os.path.join(PROJECT, "game", "models", "room")
TO_BLENDER = Matrix(((1, 0, 0, 0), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))

# name: (colour in sRGB, metallic, roughness). Fallback colours and base for the light baking, the game uses RoomMaterials.cs.
MATERIALS = {
    "Wall_Back": ("b3afa3", 0, 0.8), "Wall_Left": ("b3afa3", 0, 0.8), "Wall_Right": ("b3afa3", 0, 0.8), "Wall_Door": ("b3afa3", 0, 0.8),
    "Floor": ("75726b", 0, 0.7), "Ceiling": ("a5a196", 0, 0.9), "Concrete": ("85827b", 0, 0.85),
    "WoodDesk": ("76502f", 0, 0.45), "WoodRough": ("94714a", 0, 0.75), "WoodPly": ("b7976a", 0, 0.75), "WoodHandle": ("c49a62", 0, 0.55),
    "PaintBlack": ("1d1e20", 0, 0.5), "PaintGrey": ("74787a", 0, 0.5), "PaintGreen": ("3f5a4a", 0, 0.5), "PaintRed": ("8d1f1a", 0, 0.45),
    "PaintBlue": ("24466e", 0, 0.5), "PaintOrange": ("bb5a1e", 0, 0.5), "PaintYellow": ("c99a1c", 0, 0.5), "PaintWhite": ("cfccc2", 0, 0.5),
    "PaintDoor": ("a9aaa4", 0, 0.5), "PaintCream": ("cdc3a5", 0, 0.45), "PaintBike": ("1f6b66", 0, 0.3), "PaintBeam": ("6d4238", 0, 0.6),
    "Steel": ("9a9b9d", 1, 0.4), "SteelDark": ("4a4b4e", 1, 0.45), "Galvanised": ("8f9396", 1, 0.5), "Copper": ("a5623f", 1, 0.4),
    "Brass": ("a98a45", 1, 0.35), "Chrome": ("c9cacc", 1, 0.12), "RustySteel": ("6b4a35", 0.4, 0.8), "Foil": ("b9bcc0", 1, 0.3),
    "PlasticBlack": ("1b1c1e", 0, 0.5), "PlasticGrey": ("85878a", 0, 0.5), "PlasticWhite": ("d6d3ca", 0, 0.45), "PlasticRed": ("a3241c", 0, 0.4),
    "PlasticYellow": ("d0a41c", 0, 0.4), "PlasticBlue": ("1f4f8a", 0, 0.4), "PlasticGreen": ("2f6b3a", 0, 0.4), "PlasticSmooth": ("141517", 0, 0.25),
    "Pegboard": ("b9b3a0", 0, 0.6), "PvcGrey": ("8b8d8c", 0, 0.45), "Rubber": ("222224", 0, 0.85), "Cardboard": ("a98055", 0, 0.87), "CardboardDark": ("8d6843", 0, 0.87),
    "Tape": ("a5793f", 0, 0.3), "FabricDark": ("2a2c31", 0, 0.95), "Paper": ("dedacf", 0, 0.85), "Labels": ("b5b0a5", 0, 0.6),
    "LabelsBox": ("a98055", 0, 0.87), "Keycaps": ("202124", 0, 0.5), "Glass": ("a8bab5", 0, 0.05), "Bristle": ("a8874f", 0, 0.9),
    "LedField": ("070809", 0, 0.7), "Screen": ("050506", 0, 0.2), "Void": ("020202", 0, 1.0), "Oil": ("0e0c0a", 0, 0.08), "Foam": ("3a3b3f", 0, 0.95), "Ceramic": ("c8c4b8", 0, 0.25),
    "FluidRed": ("b01d14", 0, 0.2), "GlowLamp": ("fff0d8", 0, 0.4), "GlowDesk": ("ffd9a0", 0, 0.4), "GlowEmergency": ("ff8646", 0, 0.4),
    "GlowWindow": ("27364f", 0, 0.35), "GlowGreen": ("35e070", 0, 0.4), "GlowRed": ("ff3322", 0, 0.4), "GlowCyan": ("3fd8e6", 0, 0.4),
}


def linear(value):
    return value / 12.92 if value <= 0.04045 else ((value + 0.055) / 1.055) ** 2.4


def material(name):
    found = bpy.data.materials.get(name)
    if found:
        return found
    text, metallic, roughness = MATERIALS[name]
    result = bpy.data.materials.new(name)
    result.use_nodes = True
    shader = next(node for node in result.node_tree.nodes if node.type == "BSDF_PRINCIPLED")
    rgb = [linear(int(text[i:i + 2], 16) / 255) for i in (0, 2, 4)]
    shader.inputs["Base Color"].default_value = (*rgb, 1)
    shader.inputs["Metallic"].default_value = metallic
    shader.inputs["Roughness"].default_value = roughness
    if name.startswith("Glow"):
        shader.inputs["Emission Color"].default_value = (*rgb, 1)
        shader.inputs["Emission Strength"].default_value = 1
    return result


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def turn(rotation):
    return Euler([math.radians(a) for a in rotation], "XYZ").to_matrix().to_4x4() if rotation else Matrix.Identity(4)


def curve(points, steps=8, closed=False):
    """Smooth line through all points (Catmull-Rom)."""
    points = [Vector(p) for p in points]
    result = []
    count = len(points)
    for index in range(count if closed else count - 1):
        p1, p2 = points[index % count], points[(index + 1) % count]
        p0 = points[(index - 1) % count] if closed or index > 0 else p1 * 2 - p2
        p3 = points[(index + 2) % count] if closed or index + 2 < count else p2 * 2 - p1
        for step in range(steps):
            t = step / steps
            result.append(0.5 * (2 * p1 + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (3 * p1 - p0 - 3 * p2 + p3) * t ** 3))
    if not closed:
        result.append(points[-1])
    return result


def rounded(points, radius, steps=5):
    """Line with rounded corners, for pipes."""
    points = [Vector(p) for p in points]
    result = [points[0]]
    for before, corner, after in zip(points, points[1:], points[2:]):
        a = corner + (before - corner).normalized() * min(radius, (before - corner).length * 0.49)
        b = corner + (after - corner).normalized() * min(radius, (after - corner).length * 0.49)
        for step in range(steps + 1):
            t = step / steps
            result.append(a * (1 - t) ** 2 + corner * 2 * t * (1 - t) + b * t * t)
    result.append(points[-1])
    return result


class Model:
    def __init__(self):
        self.vertices, self.faces, self.uvs, self.mats, self.wear, self.sharp = [], [], [], [], [], []
        self.stack = [Matrix.Identity(4)]
        self.counter = 0

    # ----- placing groups -----

    def at(self, position=(0, 0, 0), rotation=None, scale=1):
        """with model.at(...): everything inside is relative to this place."""
        return _Placed(self, Matrix.Translation(position) @ turn(rotation) @ Matrix.Scale(scale, 4))

    # ----- basis -----

    def raw(self, vertices, faces, mat, uvs=None, wear=None, matrix=None, uv_offset=None, grain=None, flat=False):
        """faces as lists of indexes, uvs per face corner (None = projected in metres)."""
        matrix = self.stack[-1] @ (matrix or Matrix.Identity(4))
        flip = matrix.determinant() < 0
        base = len(self.vertices)
        vertices = [Vector(v) for v in vertices]
        self.vertices.extend(matrix @ v for v in vertices)
        self.counter += 1
        offset = uv_offset if uv_offset is not None else ((self.counter * 0.3719) % 1, (self.counter * 0.6173) % 1)
        for number, face in enumerate(faces):
            if uvs is not None and uvs[number] is not None:
                corner_uvs = uvs[number]
            else:
                corner_uvs = self._project([vertices[i] for i in face], offset, grain)
            face = list(face)
            corner_uvs = list(corner_uvs)
            if flip:
                face.reverse()
                corner_uvs.reverse()
            self.faces.append([base + i for i in face])
            self.uvs.append(corner_uvs)
            self.mats.append(mat)
            self.wear.append(wear[number] if wear else 0)
            self.sharp.append(flat)

    @staticmethod
    def _project(corners, offset, grain):
        normal = (corners[1] - corners[0]).cross(corners[2] - corners[0])
        if len(corners) > 3:
            normal = normal + (corners[2] - corners[0]).cross(corners[3] - corners[0])
        ax, ay, az = abs(normal.x), abs(normal.y), abs(normal.z)
        if ay >= ax and ay >= az:
            first, second, names = 0, 2, "xz"
            pairs = [(c.x, -c.z) for c in corners]
        elif ax >= az:
            names = "zy"
            pairs = [((-c.z if normal.x > 0 else c.z), c.y) for c in corners]
        else:
            names = "xy"
            pairs = [((c.x if normal.z > 0 else -c.x), c.y) for c in corners]
        if grain and names[0] != grain and names[1] == grain:
            pairs = [(v, -u) for u, v in pairs]
        return [(u + offset[0], v + offset[1]) for u, v in pairs]

    def _from_bmesh(self, bm, mat, matrix, wear_faces=(), grain=None, uv_offset=None):
        bm.verts.index_update()
        wear_faces = set(wear_faces)
        vertices = [v.co.copy() for v in bm.verts]
        faces = [[v.index for v in f.verts] for f in bm.faces]
        wear = [1.0 if f in wear_faces else 0.0 for f in bm.faces]
        bm.free()
        self.raw(vertices, faces, mat, None, wear, matrix, uv_offset, grain)

    # ----- shapes -----

    def box(self, size, center, mat, bevel=0.003, rotation=None, segments=2, grain=None, base=False, taper=None):
        """base=True: center is the middle of the bottom. grain: axis of the wood fibres, default the longest edge."""
        size = Vector(size)
        center = Vector(center)
        if base:
            center = center + Vector((0, size.y / 2, 0))
        if ECONOMY:
            segments = 1 if bevel < 0.006 else min(segments, 2)
            if max(size) < 0.03 or bevel < 0.0012 or sorted(size)[1] < 0.012:
                bevel = 0
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1)
        for v in bm.verts:
            if taper and v.co.y < 0:
                v.co.x *= taper
                v.co.z *= taper
            v.co = Vector((v.co.x * size.x, v.co.y * size.y, v.co.z * size.z))
        new_faces = []
        bevel = min(bevel, min(size) * 0.45)
        if bevel > 0:
            new_faces = bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=segments, profile=0.5, affect="EDGES")["faces"]
        if grain is None:
            grain = "xyz"[max(range(3), key=lambda i: size[i])]
        self._from_bmesh(bm, mat, Matrix.Translation(center) @ turn(rotation), new_faces, grain)

    def lathe(self, profile, center, mat, axis="y", segments=24, rotation=None, closed=False, wear=(), uv_label=None, mats=None):
        """profile: list of (radius, height along the axis). uv_label: index of the profile segment that gets a label from the atlas."""
        vertices, faces, uvs, marks, face_mats = [], [], [], [], []
        if ECONOMY:
            largest = max(radius for radius, _ in profile)
            segments = min(segments, 8 if largest < 0.012 else 12 if largest < 0.03 else 20 if largest < 0.09 else 32)
        for radius, height in profile:
            for step in range(segments):
                angle = 2 * math.pi * step / segments
                vertices.append((radius * math.sin(angle), height, radius * math.cos(angle)))
        along = 0
        lines = len(profile) if closed else len(profile) - 1
        matrix = Matrix.Translation(center) @ turn(rotation)
        if axis == "x":
            matrix = matrix @ turn((0, 0, -90))
        elif axis == "z":
            matrix = matrix @ turn((90, 0, 0))
        for line in range(lines):
            following = (line + 1) % len(profile)
            (r1, h1), (r2, h2) = profile[line], profile[following]
            length = math.hypot(r2 - r1, h2 - h1)
            around = 2 * math.pi * max(r1, r2)
            for step in range(segments):
                other = (step + 1) % segments
                u1, u2 = step / segments, (step + 1) / segments
                a, b = line * segments + step, line * segments + other
                c, d = following * segments + other, following * segments + step
                if uv_label and uv_label[0] == line:
                    x, y, w, h = _label_uv(uv_label[1])
                    corner = [(x + u1 * w, y), (x + u2 * w, y), (x + u2 * w, y + h), (x + u1 * w, y + h)]
                    current = uv_label[2] if len(uv_label) > 2 else "Labels"
                else:
                    corner = [(u1 * around, along), (u2 * around, along), (u2 * around, along + length), (u1 * around, along + length)]
                    current = mats.get(line, mat) if mats else mat
                if r1 < 1e-6:
                    faces.append([a, c, d]); uvs.append([corner[0], corner[2], corner[3]])
                elif r2 < 1e-6:
                    faces.append([a, b, d]); uvs.append([corner[0], corner[1], corner[3]])
                else:
                    faces.append([a, b, c, d]); uvs.append(corner)
                marks.append(1.0 if line in wear else 0.0)
                face_mats.append(current)
            along += length
        first = len(self.mats)
        self.raw(vertices, faces, mat, uvs, marks, matrix)
        self.mats[first:] = face_mats

    def cylinder(self, radius, length, center, mat, axis="y", segments=24, bevel=0.002, rotation=None, base=False):
        bevel = min(bevel, radius * 0.45, length * 0.45)
        low = 0 if base else -length / 2
        high = low + length
        if ECONOMY and (radius < 0.012 or bevel == 0):
            self.lathe([(0, low), (radius, low), (radius, high), (0, high)], center, mat, axis, segments, rotation)
            return
        profile = [(0, low), (radius - bevel, low), (radius, low + bevel), (radius, high - bevel), (radius - bevel, high), (0, high)]
        self.lathe(profile, center, mat, axis, segments, rotation, wear=(1, 3))

    def ring(self, radius, thickness, center, mat, axis="y", segments=32, sides=8, rotation=None):
        """Torus."""
        if ECONOMY:
            sides = 5 if thickness < 0.004 else 6 if thickness < 0.02 else 8
        profile = [(radius + thickness * math.cos(-2 * math.pi * i / sides), -thickness * math.sin(-2 * math.pi * i / sides)) for i in range(sides)]
        self.lathe(profile, center, mat, axis, segments, rotation, closed=True)

    def tube(self, points, radius, mat, sides=8, closed=False, caps=True):
        points = [Vector(p) for p in points]
        count = len(points)
        if ECONOMY:
            largest = max(radius) if isinstance(radius, (list, tuple)) else radius
            sides = min(sides, 3 if largest < 0.002 else 5 if largest < 0.006 else 6 if largest < 0.012 else 10)
        vertices, faces, uvs = [], [], []
        up = Vector((0, 1, 0))
        previous = None
        along = 0
        distances = []
        for index, point in enumerate(points):
            before = points[index - 1] if index > 0 or closed else point
            after = points[(index + 1) % count] if index < count - 1 or closed else point
            direction = (after - before).normalized()
            if previous is None:
                side = direction.cross(up if abs(direction.y) < 0.9 else Vector((1, 0, 0))).normalized()
            else:
                side = (previous - direction * previous.dot(direction)).normalized()
            previous = side
            other = direction.cross(side)
            if index:
                along += (point - points[index - 1]).length
            distances.append(along)
            size = radius[index] if isinstance(radius, (list, tuple)) else radius
            for step in range(sides):
                angle = 2 * math.pi * step / sides
                vertices.append(point + (side * math.cos(angle) + other * math.sin(angle)) * size)
        around = 2 * math.pi * (radius[0] if isinstance(radius, (list, tuple)) else radius)
        for index in range(count if closed else count - 1):
            following = (index + 1) % count
            v1, v2 = distances[index], distances[following] if following else along + (points[0] - points[-1]).length
            for step in range(sides):
                other = (step + 1) % sides
                u1, u2 = step / sides * around, (step + 1) / sides * around
                faces.append([index * sides + step, index * sides + other, following * sides + other, following * sides + step])
                uvs.append([(v1, u1), (v1, u2), (v2, u2), (v2, u1)])
        if caps and not closed:
            faces.append(list(reversed(range(sides)))); uvs.append(None)
            faces.append([(count - 1) * sides + i for i in range(sides)]); uvs.append(None)
        self.raw(vertices, faces, mat, uvs)

    def extrude(self, outline, length, center, mat, axis="x", rotation=None, wear=False, grain=None):
        """Closed outline of (a, b) moved along the axis. axis x: a = z, b = y. axis y: a = x, b = z. axis z: a = x, b = y."""
        area = sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(outline, outline[1:] + outline[:1]))
        if area < 0:
            outline = list(reversed(outline))
        place = {"x": lambda a, b, t: (t, b, -a), "y": lambda a, b, t: (a, t, -b), "z": lambda a, b, t: (a, b, t)}[axis]
        if axis in "xy":
            outline = [(-a, b) if axis == "x" else (a, -b) for a, b in reversed(outline)]
        count = len(outline)
        vertices = [place(a, b, -length / 2) for a, b in outline] + [place(a, b, length / 2) for a, b in outline]
        faces = [[i, (i + 1) % count, count + (i + 1) % count, count + i] for i in range(count)]
        caps = [list(reversed(range(count))), [count + i for i in range(count)]]
        if axis == "x" or axis == "y":
            pass
        self.raw(vertices, faces + caps, mat, None, None, Matrix.Translation(center) @ turn(rotation), None, grain or axis)

    def quad(self, corners, mat, uvs=None):
        """Corners counter-clockwise seen from the visible side."""
        self.raw(corners, [[0, 1, 2, 3]], mat, [uvs] if uvs else None, None, None, (0, 0))

    def label(self, name, size, center, rotation=None, mat="Labels", part=None):
        """Printed picture, faces +z before turning."""
        x, y, w, h = _label_uv(name)
        if part:
            x, y, w, h = x + part[0] * w, y + part[1] * h, part[2] * w, part[3] * h
        a, b = size[0] / 2, size[1] / 2
        self.raw([(-a, -b, 0), (a, -b, 0), (a, b, 0), (-a, b, 0)], [[0, 1, 2, 3]], mat,
                 [[(x, y), (x + w, y), (x + w, y + h), (x, y + h)]], None, Matrix.Translation(center) @ turn(rotation))

    def screw(self, center, rotation=None, radius=0.004, mat="Steel", hexagon=False):
        """Head looks to +z before turning."""
        with self.at(center, rotation):
            if ECONOMY:
                self.lathe([(radius, 0), (radius * 0.85, radius * 0.45), (0, radius * 0.5)], (0, 0, 0), mat, "z", 6 if hexagon else 8)
            elif hexagon:
                self.cylinder(radius * 1.25, 0.001, (0, 0, 0.0005), mat, "z", 16, 0.0003)
                self.cylinder(radius, radius * 0.8, (0, 0, radius * 0.4), mat, "z", 6, radius * 0.12)
            else:
                self.lathe([(0, radius * 0.45), (radius * 0.55, radius * 0.40), (radius * 0.95, radius * 0.12), (radius, 0)][::-1], (0, 0, 0), mat, "z", 12)
                self.box((radius * 1.3, radius * 0.22, radius * 0.1), (0, 0, radius * 0.44), "Void", 0)
                self.box((radius * 0.22, radius * 1.3, radius * 0.1), (0, 0, radius * 0.44), "Void", 0)

    # ----- result -----

    def finish(self, name, origin=(0, 0, 0), angle=38, weighted=True):
        origin = Vector(origin)
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata([TO_BLENDER @ (v - origin) for v in self.vertices], [], self.faces)
        names = []
        for mat in self.mats:
            if mat not in names:
                names.append(mat)
                mesh.materials.append(material(mat))
        lookup = {mat: index for index, mat in enumerate(names)}
        mesh.polygons.foreach_set("material_index", [lookup[mat] for mat in self.mats])
        uv = mesh.uv_layers.new(name="UVMap")
        uv.data.foreach_set("uv", [value for face in self.uvs for pair in face for value in pair])
        colors = mesh.color_attributes.new("Wear", "FLOAT_COLOR", "CORNER")
        colors.data.foreach_set("color", [value for face, wear in zip(self.faces, self.wear) for _ in face for value in (wear, 0, 0, 1)])
        mesh.color_attributes.active_color = colors
        if mesh.validate(verbose=False):
            print("WARNING repaired mesh", name)
        mesh.polygons.foreach_set("use_smooth", [True] * len(mesh.polygons))
        mesh.set_sharp_from_angle(angle=math.radians(angle))
        mesh.update()
        result = bpy.data.objects.new(name, mesh)
        result.location = TO_BLENDER @ origin
        bpy.context.scene.collection.objects.link(result)
        if weighted:
            modifier = result.modifiers.new("Weighted", "WEIGHTED_NORMAL")
            modifier.keep_sharp = True
            modifier.weight = 80
            bpy.context.view_layer.objects.active = result
            bpy.ops.object.select_all(action="DESELECT")
            result.select_set(True)
            bpy.ops.object.modifier_apply(modifier="Weighted")
        triangles = sum(len(face) - 2 for face in self.faces)
        print(f"{name}: {triangles} triangles, {len(names)} materials")
        return result


def moved(model, offset=(0, 0, 0), yaw=0, center=(0, 0, 0)):
    """Moves a finished model, before that it is turned by yaw degrees around center."""
    center = Vector(center)
    matrix = Matrix.Translation(Vector(offset) + center) @ turn((0, yaw, 0)) @ Matrix.Translation(-center)
    model.vertices = [matrix @ v for v in model.vertices]
    return model


class _Placed:
    def __init__(self, model, matrix):
        self.model, self.matrix = model, matrix

    def __enter__(self):
        self.model.stack.append(self.model.stack[-1] @ self.matrix)
        return self.model

    def __exit__(self, *_):
        self.model.stack.pop()


def _label_uv(name):
    x, y, w, h = LABELS[name]
    return x / LABEL_SIZE, 1 - (y + h) / LABEL_SIZE, w / LABEL_SIZE, h / LABEL_SIZE


def empty(name, position, yaw=0):
    """Named place without a mesh. yaw = degrees around the vertical axis, like a rotation around Y in Godot."""
    result = bpy.data.objects.new(name, None)
    result.location = TO_BLENDER @ Vector(position)
    result.rotation_euler = (0, 0, math.radians(yaw))
    bpy.context.scene.collection.objects.link(result)
    return result


def export(file_name):
    os.makedirs(MODELS, exist_ok=True)
    path = os.path.join(MODELS, file_name + ".glb")
    bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", export_yup=True, export_apply=True, export_image_format="NONE",
                              export_tangents=False, export_animations=False, export_vertex_color="ACTIVE", export_all_vertex_colors=False)
    print("EXPORTED", path, os.path.getsize(path) // 1024, "KB")
