"""Geometry kit for the PC parts. Everything is written in Godot axes (Y up, +Z front, metres) and turned for Blender at the export.

Every vertex carries its own position, normal and UV, so bevels get rounded normals without extra triangles.
UVs are in metres (materials set the scale), except for stickers (region of the sticker sheet) and circuit boards.
"""
import json
import math
import os
import random

import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.geometry import tessellate_polygon

HERE = os.path.dirname(os.path.abspath(__file__))
DECALS = json.load(open(os.path.join(HERE, "decals.json")))

X, Y, Z = np.eye(3)

# name: (colour, metallic, roughness), only a fallback. PartMaterials.cs sets the real materials.
FALLBACK = {
    "Steel": ("b4b6b8", 0.8, 0.45), "SteelDark": ("4a4c50", 0.8, 0.45), "Chrome": ("d0d2d6", 1, 0.2),
    "Aluminium": ("c4c6ca", 0.85, 0.4), "AluminiumBlack": ("1c1d20", 0.7, 0.45), "AluminiumGrey": ("6c7076", 0.8, 0.45),
    "Nickel": ("c0bbb2", 1, 0.25), "Copper": ("b87048", 1, 0.3), "Gold": ("d8a848", 1, 0.3),
    "Screw": ("9a9c9e", 0.9, 0.35), "ScrewBlack": ("1c1c1e", 0.7, 0.4), "SlotDark": ("050505", 0, 0.9),
    "PaintBlack": ("1b1c1f", 0.1, 0.5), "PaintWhite": ("d4d5d4", 0, 0.45), "PlasticOld": ("c0ad82", 0, 0.55),
    "PlasticBlack": ("17181a", 0, 0.5), "PlasticGrey": ("55585e", 0, 0.5), "PlasticWhite": ("d6d7d6", 0, 0.4),
    "PlasticGloss": ("08090a", 0, 0.12), "PlasticFan": ("1e2024", 0, 0.45), "PlasticFrost": ("c8ccd0", 0, 0.4),
    "Rubber": ("141414", 0, 0.8), "PcbGreen": ("0f4426", 0.1, 0.4), "PcbBlack": ("141619", 0.1, 0.4),
    "Chip": ("151617", 0, 0.5), "Ceramic": ("b49a78", 0, 0.5), "Ferrite": ("3c3e42", 0.3, 0.6),
    "WireBlack": ("141416", 0, 0.5), "DecalSheet": ("ffffff", 0, 0.5), "Glass": ("202428", 0, 0.05),
}


def material(name):
    found = bpy.data.materials.get(name)
    if found:
        return found
    result = bpy.data.materials.new(name)
    text, metal, rough = FALLBACK.get(name, ("7a7c80", 0, 0.5))
    linear = [((int(text[i:i + 2], 16) / 255 + 0.055) / 1.055) ** 2.4 for i in (0, 2, 4)]
    result.use_nodes = True
    shader = next(n for n in result.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    shader.inputs["Base Color"].default_value = (*linear, 1)
    shader.inputs["Metallic"].default_value = metal
    shader.inputs["Roughness"].default_value = rough
    return result


def unit(v):
    v = np.asarray(v, float)
    return v / max(np.linalg.norm(v), 1e-12)


def frame(origin=(0, 0, 0), ax=X, ay=Y):
    """Matrix: local x runs along ax, local y along ay, local z along ax x ay."""
    ax, ay = unit(ax), unit(ay)
    m = np.eye(4)
    m[:3, 0], m[:3, 1], m[:3, 2], m[:3, 3] = ax, ay, np.cross(ax, ay), origin
    return m


def frame_axis(origin, axis):
    """Matrix whose local z points along axis."""
    axis = unit(axis)
    side = unit(np.cross(Y if abs(axis[1]) < 0.9 else Z, axis))
    return frame(origin, side, np.cross(axis, side))


class Geo:
    """Triangles and quads of one node."""

    def __init__(self):
        self.p, self.n, self.uv, self.faces, self.mats, self.count = [], [], [], [], [], 0
        self.stack = [np.eye(4)]

    # ---- basics
    def push(self, matrix):
        self.stack.append(self.stack[-1] @ matrix)

    def pop(self):
        self.stack.pop()

    def add(self, p, n, faces, mat, uv=None):
        p, n = np.asarray(p, float).reshape(-1, 3), np.asarray(n, float).reshape(-1, 3)
        m = self.stack[-1]
        p = p @ m[:3, :3].T + m[:3, 3]
        n = n @ m[:3, :3].T
        n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)
        if uv is None:
            axis = np.argmax(np.abs(n), axis=1)
            uv = np.where((axis == 0)[:, None], p[:, [2, 1]], np.where((axis == 1)[:, None], p[:, [2, 0]], p[:, [0, 1]]))
        flip = np.linalg.det(m[:3, :3]) < 0
        for face in faces:
            face = [int(i) for i in face]
            a, b, c = p[face[0]], p[face[1]], p[face[2]]
            g = np.cross(b - a, c - a)
            if len(face) == 4:
                g = g + np.cross(c - a, p[face[3]] - a)
            if np.dot(g, n[face].sum(0)) < 0:
                face.reverse()
            self.faces.append([i + self.count for i in face])
            self.mats.append(mat)
        self.p.append(p)
        self.n.append(n)
        self.uv.append(np.asarray(uv, float))
        self.count += len(p)

    def merge(self, other, matrix=None):
        if not other.count:
            return
        m = self.stack[-1] @ (np.eye(4) if matrix is None else matrix)
        p, n = np.concatenate(other.p), np.concatenate(other.n)
        self.p.append(p @ m[:3, :3].T + m[:3, 3])
        self.n.append(n @ m[:3, :3].T)
        self.uv.append(np.concatenate(other.uv))
        self.faces += [[i + self.count for i in f] for f in other.faces]
        self.mats += other.mats
        self.count += len(p)

    # ---- shapes
    def box(self, lo, hi, mat, bevel=0.0004, cell=0, skip=None):
        """Box between two corners with rounded edges. cell: largest distance of grid points on the faces (for soft shadows).
        skip: (axis, side) of a face that nobody sees, only without bevel."""
        lo, hi = np.minimum(lo, hi).astype(float), np.maximum(lo, hi).astype(float)
        size = hi - lo
        bevel = min(bevel, size.min() * 0.45)
        div = [max(1, int(math.ceil(s / cell))) if cell else 1 for s in size]
        p, n, faces, index = [], [], [], {}
        for axis in range(3):
            u, v = (axis + 1) % 3, (axis + 2) % 3
            for side in (0, 1):
                if skip == (axis, side):
                    continue
                normal = np.zeros(3)
                normal[axis] = 1 if side else -1
                for i in range(div[u] + 1):
                    for j in range(div[v] + 1):
                        q = np.zeros(3)
                        q[axis] = hi[axis] if side else lo[axis]
                        q[u] = lo[u] + bevel + (size[u] - 2 * bevel) * i / div[u]
                        q[v] = lo[v] + bevel + (size[v] - 2 * bevel) * j / div[v]
                        index[axis, side, i, j] = len(p)
                        p.append(q)
                        n.append(normal)
                for i in range(div[u]):
                    for j in range(div[v]):
                        faces.append([index[axis, side, i, j], index[axis, side, i + 1, j], index[axis, side, i + 1, j + 1], index[axis, side, i, j + 1]])
        if bevel > 0:
            def vid(axis, side, at):
                u, v = (axis + 1) % 3, (axis + 2) % 3
                return index[axis, side, at[u], at[v]]

            for axis in range(3):          # edges parallel to axis
                u, v = (axis + 1) % 3, (axis + 2) % 3
                for su in (0, 1):
                    for sv in (0, 1):
                        for i in range(div[axis]):
                            at0, at1 = [0, 0, 0], [0, 0, 0]
                            at0[axis], at1[axis] = i, i + 1
                            at0[u] = at1[u] = div[u] * su
                            at0[v] = at1[v] = div[v] * sv
                            faces.append([vid(u, su, at0), vid(u, su, at1), vid(v, sv, at1), vid(v, sv, at0)])
            for sx in (0, 1):
                for sy in (0, 1):
                    for sz in (0, 1):
                        at = [div[0] * sx, div[1] * sy, div[2] * sz]
                        faces.append([vid(0, sx, at), vid(1, sy, at), vid(2, sz, at)])
        self.add(p, n, faces, mat)

    def cbox(self, centre, size, mat, bevel=0.0004, cell=0):
        centre, size = np.asarray(centre, float), np.asarray(size, float)
        self.box(centre - size / 2, centre + size / 2, mat, bevel, cell)

    def quad(self, centre, right, up, width, height, mat, uv=None):
        """Flat rectangle, normal = right x up."""
        centre, right, up = np.asarray(centre, float), unit(right), unit(up)
        r, u = right * width / 2, up * height / 2
        p = [centre - r - u, centre + r - u, centre + r + u, centre - r + u]
        if uv is not None:
            uv = [(uv[0], uv[1]), (uv[2], uv[1]), (uv[2], uv[3]), (uv[0], uv[3])]
        self.add(p, [np.cross(right, up)] * 4, [[0, 1, 2, 3]], mat, uv)

    def decal(self, name, centre, right, up, height=None, width=None, lift=0.00015, lit=False):
        """Sticker or logo from the sticker sheet, lies slightly above the surface. lit: a display that glows (only second sheet)."""
        u0, v0, u1, v1, ratio = DECALS[name][:5]
        sheet = "GlowSheet" if lit else "DecalSheet2" if len(DECALS[name]) > 5 else "DecalSheet"
        if height is None:
            height = width / ratio
        width = height * ratio
        normal = np.cross(unit(right), unit(up))
        self.quad(np.asarray(centre, float) + normal * lift, right, up, width, height, sheet, (u0, v0, u1, v1))

    def lathe(self, matrix, profile, mat, segments=24, sharp=35, caps=True, arc=None):
        """Turns a profile [(radius, z), ...] around local z. Bends sharper than 'sharp' degrees stay hard."""
        profile = [np.asarray(q, float) for q in profile]
        full = arc is None
        a0, a1 = (0, math.tau) if full else arc
        angles = np.linspace(a0, a1, segments + 1)
        cos, sin = np.cos(angles), np.sin(angles)
        directions = [unit(profile[i + 1] - profile[i]) for i in range(len(profile) - 1)]
        normals = [np.array([d[1], -d[0]]) for d in directions]
        self.push(matrix)
        p, n, uv, faces, base, length = [], [], [], [], 0, 0
        limit = math.cos(math.radians(sharp))
        for i in range(len(profile) - 1):
            pair = []
            for end, k in ((0, i), (1, i + 1)):
                normal = normals[i]
                other = i - 1 if end == 0 else i + 1
                if 0 <= other < len(normals) and np.dot(normals[other], normal) > limit:
                    normal = unit(normal + normals[other])
                pair.append((profile[k], normal))
            step = np.linalg.norm(profile[i + 1] - profile[i])
            for (r, h), (nr, nh) in pair:
                p.append(np.stack([r * cos, r * sin, np.full_like(cos, h)], 1))
                n.append(np.stack([nr * cos, nr * sin, np.full_like(cos, nh)], 1))
            widest = max(profile[i][0], profile[i + 1][0])
            for along in (length, length + step):
                uv.append(np.stack([angles * widest, np.full_like(angles, along)], 1))
            length += step
            for s in range(segments):
                a, b = base + s, base + segments + 1 + s
                if profile[i][0] < 1e-7:
                    faces.append([a, b, b + 1])
                elif profile[i + 1][0] < 1e-7:
                    faces.append([a, a + 1, b])
                else:
                    faces.append([a, a + 1, b + 1, b])
            base += 2 * (segments + 1)
        self.add(np.concatenate(p), np.concatenate(n), faces, mat, np.concatenate(uv))
        self.pop()

    def cylinder(self, base, axis, radius, height, mat, segments=20, bevel=0.0003):
        bevel = min(bevel, radius * 0.4, height * 0.4)
        profile = [(0, 0), (radius - bevel, 0), (radius, bevel), (radius, height - bevel), (radius - bevel, height), (0, height)]
        self.lathe(frame_axis(base, axis), profile, mat, segments, 50 if bevel > 0 else 35)

    def ring(self, base, axis, inner, outer, height, mat, segments=24, bevel=0.0003):
        b = min(bevel, (outer - inner) * 0.4, height * 0.4)
        profile = [(inner, b), (inner + b, 0), (outer - b, 0), (outer, b), (outer, height - b), (outer - b, height), (inner + b, height), (inner, height - b), (inner, b)]
        self.lathe(frame_axis(base, axis), profile, mat, segments, 50)

    def prism(self, matrix, outline, z0, z1, mat, holes=(), bevel=0.0004, smooth=32, side=None, both=True):
        """Extrudes a polygon (with holes) along local z. smooth: edges with smaller bends get round normals."""
        self.push(matrix)
        rings = []
        for number, ring in enumerate([outline, *holes]):
            ring = np.asarray(ring, float)
            area = np.sum(ring[:, 0] * np.roll(ring[:, 1], -1) - np.roll(ring[:, 0], -1) * ring[:, 1])
            if (area > 0) != (number == 0):
                ring = ring[::-1]
            rings.append(ring)
        limit = math.cos(math.radians(smooth))
        insets, p, n, faces = [], [], [], []
        for ring in rings:
            count = len(ring)
            along = np.roll(ring, -1, 0) - ring
            along /= np.maximum(np.linalg.norm(along, axis=1, keepdims=True), 1e-12)
            out = np.stack([along[:, 1], -along[:, 0]], 1)       # normal of the edge i -> i+1
            before = np.roll(out, 1, 0)
            middle = out + before
            middle /= np.maximum(np.linalg.norm(middle, axis=1, keepdims=True), 1e-12)
            reach = 1 / np.maximum(np.sum(middle * out, axis=1), 0.35)
            inset = ring - middle * (reach * bevel)[:, None]
            insets.append(inset)
            soft = np.sum(out * before, axis=1) > limit
            for i in range(count):
                j = (i + 1) % count
                ni = middle[i] if soft[i] else out[i]
                nj = middle[j] if soft[j] else out[i]
                k = len(p)
                for z, zc, nz in ((z0 + bevel, z0, -1), (z1 - bevel, z1, 1)):
                    p += [(*ring[i], z), (*ring[j], z), (*inset[i], zc), (*inset[j], zc)]
                    n += [(*ni, 0), (*nj, 0), (0, 0, nz), (0, 0, nz)]
                faces.append([k, k + 1, k + 5, k + 4])
                if bevel > 0:
                    faces.append([k, k + 1, k + 3, k + 2])
                    faces.append([k + 4, k + 5, k + 7, k + 6])
        self.add(p, n, faces, side or mat)
        loops = [[Vector((a, b, 0)) for a, b in ring] for ring in insets]
        flat = np.concatenate(insets)
        triangles = tessellate_polygon(loops)
        for z, nz in ((z0, -1), (z1, 1)):
            if nz < 0 and not both:
                continue
            self.add([(a, b, z) for a, b in flat], [(0, 0, nz)] * len(flat), triangles, mat)
        self.pop()

    def sheet(self, matrix, u0, u1, v0, v1, thickness, mat, holes=(), cell=0.03):
        """Sheet metal in the local x/y plane, z from 0 to thickness, with rectangular holes (u0, u1, v0, v1)."""
        def cuts(a, b, values):
            marks = sorted({round(q, 6) for q in [a, b, *values] if a - 1e-6 <= q <= b + 1e-6})
            result = []
            for s, e in zip(marks, marks[1:]):
                parts = max(1, int(math.ceil((e - s) / cell)))
                result += [s + (e - s) * i / parts for i in range(parts)]
            return result + [marks[-1]]

        us = cuts(u0, u1, [q for h in holes for q in h[:2]])
        vs = cuts(v0, v1, [q for h in holes for q in h[2:]])
        solid = np.ones((len(us) - 1, len(vs) - 1), bool)
        for i in range(len(us) - 1):
            for j in range(len(vs) - 1):
                cu, cv = (us[i] + us[i + 1]) / 2, (vs[j] + vs[j + 1]) / 2
                solid[i, j] = not any(h[0] < cu < h[1] and h[2] < cv < h[3] for h in holes)
        self.push(matrix)
        grid = [(u, v) for u in us for v in vs]
        row = len(vs)
        for z, nz in ((0, -1), (thickness, 1)):
            faces = [[i * row + j, (i + 1) * row + j, (i + 1) * row + j + 1, i * row + j + 1] for i in range(len(us) - 1) for j in range(row - 1) if solid[i, j]]
            self.add([(u, v, z) for u, v in grid], [(0, 0, nz)] * len(grid), faces, mat)
        p, n, faces = [], [], []

        def wall(a, b, normal):
            k = len(p)
            p.extend([(*a, 0), (*b, 0), (*b, thickness), (*a, thickness)])
            n.extend([normal] * 4)
            faces.append([k, k + 1, k + 2, k + 3])

        filled = np.pad(solid, 1)
        for i in range(len(us) - 1):
            for j in range(row - 1):
                if not solid[i, j]:
                    continue
                if not filled[i, j + 1]:
                    wall((us[i], vs[j]), (us[i], vs[j + 1]), (-1, 0, 0))
                if not filled[i + 2, j + 1]:
                    wall((us[i + 1], vs[j]), (us[i + 1], vs[j + 1]), (1, 0, 0))
                if not filled[i + 1, j]:
                    wall((us[i], vs[j]), (us[i + 1], vs[j]), (0, -1, 0))
                if not filled[i + 1, j + 2]:
                    wall((us[i], vs[j + 1]), (us[i + 1], vs[j + 1]), (0, 1, 0))
        self.add(p, n, faces, mat)
        self.pop()

    def grid(self, origin, u, v, count_u, count_v, mat):
        """Flat rectangle with many points, normal = u x v."""
        origin, u, v = (np.asarray(q, float) for q in (origin, u, v))
        p = [origin + u * i / count_u + v * j / count_v for i in range(count_u + 1) for j in range(count_v + 1)]
        w = count_v + 1
        faces = [[i * w + j, (i + 1) * w + j, (i + 1) * w + j + 1, i * w + j + 1] for i in range(count_u) for j in range(count_v)]
        self.add(p, [np.cross(u, v)] * len(p), faces, mat)

    def mesh_patch(self, matrix, outline, mat, back=True):
        """Flat piece of perforated sheet (transparent texture), polygon in local x/y."""
        self.push(matrix)
        triangles = tessellate_polygon([[Vector((a, b, 0)) for a, b in outline]])
        self.add([(a, b, 0) for a, b in outline], [(0, 0, 1)] * len(outline), triangles, mat)
        self.pop()

    def tube(self, points, radius, mat, sides=8, caps=False, smooth_steps=0, uv_scale=1.0):
        points = np.asarray(points, float)
        if smooth_steps:
            points = curve(points, smooth_steps)
        count = len(points)
        tangents = np.gradient(points, axis=0)
        tangents /= np.maximum(np.linalg.norm(tangents, axis=1, keepdims=True), 1e-12)
        side = np.cross(tangents[0], Y if abs(tangents[0][1]) < 0.9 else X)
        angles = np.linspace(0, math.tau, sides + 1)
        p, n, uv, faces, length = [], [], [], [], 0
        for i in range(count):
            t = tangents[i]
            side = unit(side - t * np.dot(side, t))
            up = np.cross(t, side)
            if i:
                length += np.linalg.norm(points[i] - points[i - 1])
            circle = np.cos(angles)[:, None] * side + np.sin(angles)[:, None] * up
            p.append(points[i] + circle * (radius[i] if np.ndim(radius) else radius))
            n.append(circle)
            uv.append(np.stack([angles / math.tau * 0.0125 * max(1, round((radius if not np.ndim(radius) else radius[0]) * math.tau / 0.0125)), np.full_like(angles, length)], 1) * uv_scale)
        for i in range(count - 1):
            for s in range(sides):
                a = i * (sides + 1) + s
                faces.append([a, a + 1, a + sides + 2, a + sides + 1])
        self.add(np.concatenate(p), np.concatenate(n), faces, mat, np.concatenate(uv))
        if caps:
            for i, sign in ((0, -1), (count - 1, 1)):
                ring = p[i][:-1]
                self.add(ring, [tangents[i] * sign] * len(ring), [[0, k, k + 1] for k in range(1, len(ring) - 1)], mat)

    # ---- small hardware
    def screw(self, at, axis, radius=0.0028, mat="Screw", height=None):
        """Pan head screw with a cross slot."""
        height = height or radius * 0.55
        m = frame_axis(at, axis)
        self.lathe(m, [(radius, 0), (radius, height * 0.45), (radius * 0.82, height * 0.85), (radius * 0.55, height), (0, height)], mat, 14, 50)
        self.push(m)
        for size in ((radius * 1.05, radius * 0.24), (radius * 0.24, radius * 1.05)):
            self.quad((0, 0, height + 0.00004), X, Y, size[0], size[1], "SlotDark")
        self.pop()

    def thumb_screw(self, at, axis, mat="ScrewBlack"):
        m = frame_axis(at, axis)
        teeth = 20
        outline = [((0.0046 if i % 2 else 0.0052) * math.cos(i * math.pi / teeth), (0.0046 if i % 2 else 0.0052) * math.sin(i * math.pi / teeth)) for i in range(teeth * 2)]
        self.prism(m, outline, 0.0008, 0.0068, mat, bevel=0.0004, smooth=0)
        self.lathe(m, [(0.0056, 0), (0.0056, 0.0009), (0, 0.0009)], mat, 16)
        self.push(m)
        self.quad((0, 0, 0.00685), X, Y, 0.0062, 0.0012, "SlotDark")
        self.quad((0, 0, 0.00685), X, Y, 0.0012, 0.0062, "SlotDark")
        self.pop()

    def triangles(self):
        return sum(len(f) - 2 for f in self.faces)


def curve(points, steps):
    """Smooth curve through all points (centripetal Catmull-Rom)."""
    points = np.asarray(points, float)
    q = np.vstack([2 * points[0] - points[1], points, 2 * points[-1] - points[-2]])
    result = []
    for i in range(1, len(q) - 2):
        p0, p1, p2, p3 = q[i - 1:i + 3]
        t0 = 0
        t1 = t0 + max(np.linalg.norm(p1 - p0) ** 0.5, 1e-4)
        t2 = t1 + max(np.linalg.norm(p2 - p1) ** 0.5, 1e-4)
        t3 = t2 + max(np.linalg.norm(p3 - p2) ** 0.5, 1e-4)
        for t in np.linspace(t1, t2, steps, endpoint=False):
            a1 = (t1 - t) / (t1 - t0) * p0 + (t - t0) / (t1 - t0) * p1
            a2 = (t2 - t) / (t2 - t1) * p1 + (t - t1) / (t2 - t1) * p2
            a3 = (t3 - t) / (t3 - t2) * p2 + (t - t2) / (t3 - t2) * p3
            b1 = (t2 - t) / (t2 - t0) * a1 + (t - t0) / (t2 - t0) * a2
            b2 = (t3 - t) / (t3 - t1) * a2 + (t - t1) / (t3 - t1) * a3
            result.append((t2 - t) / (t2 - t1) * b1 + (t - t1) / (t2 - t1) * b2)
    result.append(points[-1])
    return np.array(result)


def circle(radius, count, centre=(0, 0), start=0.0):
    return [(centre[0] + radius * math.cos(start + i * math.tau / count), centre[1] + radius * math.sin(start + i * math.tau / count)) for i in range(count)]


def rounded(x0, x1, y0, y1, radius, steps=5):
    result = []
    for cx, cy, a in ((x1 - radius, y1 - radius, 0), (x0 + radius, y1 - radius, 90), (x0 + radius, y0 + radius, 180), (x1 - radius, y0 + radius, 270)):
        for i in range(steps + 1):
            w = math.radians(a + 90 * i / steps)
            result.append((cx + radius * math.cos(w), cy + radius * math.sin(w)))
    return result


def wires(geo, path, offsets, across, radius, mats, sides=6, steps=10, squeeze=0.8, noise=0.0004, seed=1):
    """Bundle of single wires along a path. offsets: list of (a, b) at the ends, across: direction of a at the start."""
    rnd = random.Random(seed)
    centre = curve(path, steps)
    count = len(centre)
    tangents = np.gradient(centre, axis=0)
    tangents /= np.maximum(np.linalg.norm(tangents, axis=1, keepdims=True), 1e-12)
    a = np.asarray(across, float)
    sides_a, sides_b = [], []
    for t in tangents:
        a = unit(a - t * np.dot(a, t))
        sides_a.append(a)
        sides_b.append(np.cross(t, a))
    s = np.linspace(0, 1, count)
    pinch = 1 - (1 - squeeze) * np.sin(s * math.pi) ** 0.6
    for number, (oa, ob) in enumerate(offsets):
        phase, amount = rnd.uniform(0, 6.28), rnd.uniform(0.3, 1) * noise
        wobble = np.sin(s * rnd.uniform(5, 11) + phase) * np.sin(s * math.pi) * amount
        points = centre + np.array(sides_a) * (oa * pinch + wobble)[:, None] + np.array(sides_b) * (ob * pinch - wobble)[:, None]
        geo.tube(points, radius, mats[number % len(mats)], sides)
    return centre, sides_a, sides_b, pinch


# ---------------------------------------------------------------- fan

def fan_wheel(geo, radius, hub, height, blades, mat="PlasticFan", pitch_in=48, pitch_out=24, sweep=0.5, ring=False, sticker="hub_fan",
              hub_mat=None, stations=6, chord_steps=5, thickness=0.0011, cover=0.96, direction=1):
    """Wheel around local Y. The hub sticker faces +Y, the air leaves towards -Y."""
    hub_mat = hub_mat or mat
    outer = radius - (0.0016 if ring else 0)
    for b in range(blades):
        base = b * math.tau / blades
        top, bottom, rows = [], [], []
        for i in range(stations + 1):
            f = i / stations
            r = hub * 0.97 + (outer - hub * 0.97) * f
            pitch = math.radians(pitch_in + (pitch_out - pitch_in) * f ** 0.8)
            width = min(math.tau * r / blades * cover * (0.9 + 0.18 * math.sin(f * math.pi * 0.9)), height * 0.94 / math.sin(pitch) * 1.15)
            rise = min(width * math.sin(pitch), height * 0.94)
            lean = sweep * f ** 1.5
            row = []
            for j in range(chord_steps + 1):
                g = j / chord_steps - 0.5
                angle = base + direction * (lean + g * width * math.cos(pitch) / r)
                camber = 0.10 * width * (1 - 4 * g * g) * 0.6
                row.append((r * math.cos(angle), g * rise + camber * math.cos(pitch), r * math.sin(angle)))
            rows.append(row)
        grid = np.array(rows)
        du = np.gradient(grid, axis=0)
        dv = np.gradient(grid, axis=1)
        normal = np.cross(du, dv)
        normal /= np.linalg.norm(normal, axis=2, keepdims=True)
        if normal[..., 1].mean() < 0:
            normal = -normal
        s, c = stations + 1, chord_steps + 1
        edge = np.ones((s, c))
        edge[:, 0] = edge[:, -1] = 0.35
        up = grid + normal * (thickness / 2 * edge)[..., None]
        down = grid - normal * (thickness / 2 * edge)[..., None]
        faces = [[i * c + j, (i + 1) * c + j, (i + 1) * c + j + 1, i * c + j + 1] for i in range(stations) for j in range(chord_steps)]
        geo.add(up.reshape(-1, 3), normal.reshape(-1, 3), faces, mat)
        geo.add(down.reshape(-1, 3), -normal.reshape(-1, 3), faces, mat)
        border = [(i, 0) for i in range(s)] + [(s - 1, j) for j in range(1, c)] + [(i, c - 1) for i in range(s - 2, -1, -1)]
        middle = grid.mean((0, 1))
        p, n, faces = [], [], []
        for (i0, j0), (i1, j1) in zip(border, border[1:]):
            k = len(p)
            p += [up[i0, j0], up[i1, j1], down[i1, j1], down[i0, j0]]
            out = np.cross(up[i1, j1] - up[i0, j0], normal[i0, j0])
            if np.dot(out, up[i0, j0] - middle) < 0:
                out = -out
            n += [out] * 4
            faces.append([k, k + 1, k + 2, k + 3])
        geo.add(p, n, faces, mat)
    h = height / 2
    m = frame_axis((0, 0, 0), Y)
    geo.lathe(m, [(0, -h * 0.96), (hub * 0.9, -h * 0.96), (hub, -h * 0.8), (hub, h * 0.72), (hub * 0.93, h * 0.93), (hub * 0.84, h), (0, h)], hub_mat, 28, 50)
    if sticker:
        geo.decal(sticker, (0, h, 0), X, -Z, height=hub * 1.5)
    if ring:
        geo.lathe(m, [(radius, -h * 0.85), (radius, h * 0.85), (outer, h * 0.85), (outer, -h * 0.85), (radius, -h * 0.85)], mat, 48, 30)


def case_fan(geo, matrix, size, depth=0.025, frame_mat="PlasticBlack", cable=False, wheel_mat="PlasticFan", light=None, blades=9, pads=True):
    """Frame of a case fan. Local z: air direction (motor struts at the end), middle of the frame at the origin.
    Returns the wheel (Geo) and its matrix."""
    geo.push(matrix)
    half, r = size / 2, size / 2 * 0.955
    corner = size * 0.045
    outline = rounded(-half, half, -half, half, corner, 4)
    hole = circle(r, 48)
    screw = half * 0.875
    flange = 0.0035
    small = [circle(size * 0.0185, 10, (sx * screw, sy * screw)) for sx in (-1, 1) for sy in (-1, 1)]
    for z0 in (-depth / 2, depth / 2 - flange):
        geo.prism(np.eye(4), outline, z0, z0 + flange, frame_mat, [hole] + small, bevel=0.0005)
    geo.lathe(np.eye(4), [(r + 0.0022, -depth / 2 + flange * 0.5), (r + 0.0022, depth / 2 - flange * 0.5)], frame_mat, 48)
    geo.lathe(np.eye(4), [(r, depth / 2 - 0.0004), (r, -depth / 2 + 0.0004)], frame_mat, 48)
    if light:
        geo.lathe(np.eye(4), [(r - 0.0002, -depth / 2 + 0.0072), (r - 0.0002, -depth / 2 + 0.0030)], light, 48)
        geo.ring((0, 0, -depth / 2 - 0.0006), Z, r + 0.0004, r + 0.0030, 0.0008, light, 48, 0.0002)
    hub = size * 0.165
    for i in range(4):
        a = math.radians(45 + 90 * i + 14)
        b = math.radians(45 + 90 * i)
        start = np.array([hub * 0.9 * math.cos(a), hub * 0.9 * math.sin(a), 0])
        end = np.array([(r + 0.001) * math.cos(b), (r + 0.001) * math.sin(b), 0])
        along = end - start
        geo.push(frame(start, along, np.cross(Z, along)))
        geo.box((0, -0.0016, depth / 2 - 0.0042), (np.linalg.norm(along), 0.0016, depth / 2 - 0.0004), frame_mat, 0.0005)
        geo.pop()
    geo.cylinder((0, 0, depth / 2 - 0.0046), Z, hub, 0.0046, frame_mat, 28, 0.0006)
    geo.decal("hub_fan", (0, 0, depth / 2), X, Y, height=hub * 1.6)
    if pads:
        for sx in (-1, 1):
            for sy in (-1, 1):
                for z in (-depth / 2, depth / 2 - flange):
                    if (sx + sy) and z > 0:
                        continue
                    geo.ring((sx * screw, sy * screw, z - 0.0003), Z, size * 0.0186, size * 0.031, flange + 0.0006, "Rubber", 10, 0)
    geo.pop()
    wheel = Geo()
    fan_wheel(wheel, r - 0.0012, hub * 1.02, depth * 0.72, blades, wheel_mat, 46, 26, 0.45)
    local = np.eye(4)
    local[:3, 3] = (0, 0, -0.0016)
    # local Y of the wheel points against the air direction (towards the viewer in front of the fan)
    return wheel, matrix @ local @ frame((0, 0, 0), X, -Z)


# ---------------------------------------------------------------- export

class Part:
    """Tree of nodes of one glb file."""

    def __init__(self, name):
        self.name, self.nodes = name, []

    def node(self, name, geo, matrix=None, parent=None):
        self.nodes.append((name, geo, np.eye(4) if matrix is None else np.asarray(matrix, float), parent))
        return name

    def empty(self, name, at, right=X, up=Y, parent=None, scale=1.0):
        """Empty node, the plane (normal = local +Z) is right x up. scale: size of the text that the game writes there."""
        self.nodes.append((name, None, frame(at, right, up) @ np.diag([scale, scale, scale, 1.0]), parent))

    def export(self, folder, shadow=True, rays=40, distance=0.05, strength=0.8):
        bpy.ops.object.select_all(action="SELECT")
        bpy.ops.object.delete()
        for mesh in list(bpy.data.meshes):
            bpy.data.meshes.remove(mesh)
        swap = np.array([[1, 0, 0, 0], [0, 0, -1, 0], [0, 1, 0, 0], [0, 0, 0, 1]], float)
        solid_p, solid_f, base = [], [], 0
        for name, geo, matrix, parent in self.nodes:
            if geo is None or not geo.count or name.startswith(("Cable", "SlotCover", "Panel")):
                continue
            p = np.concatenate(geo.p) @ matrix[:3, :3].T + matrix[:3, 3]
            solid_p.append(p)
            solid_f += [[i + base for i in f] for f, m in zip(geo.faces, geo.mats) if m not in ("DecalSheet", "DecalSheet2", "GlowSheet", "Glass", "GlassClear")]
            base += len(p)
        tree = BVHTree.FromPolygons(np.concatenate(solid_p).tolist(), solid_f) if shadow and solid_p else None
        objects, total = {}, 0
        for name, geo, matrix, parent in self.nodes:
            if geo is None:
                item = bpy.data.objects.new(name, None)
                item.empty_display_size = 0.02
            else:
                mesh = build_mesh(name, geo, matrix, tree, rays, distance, strength)
                item = bpy.data.objects.new(name, mesh)
                total += geo.triangles()
            bpy.context.scene.collection.objects.link(item)
            blender = swap @ matrix @ swap.T
            from mathutils import Matrix
            item.matrix_world = Matrix(blender.tolist())
            objects[name] = item
        for name, geo, matrix, parent in self.nodes:
            if parent:
                keep = objects[name].matrix_world.copy()
                objects[name].parent = objects[parent]
                objects[name].matrix_parent_inverse.identity()
                bpy.context.view_layer.update()
                objects[name].matrix_basis = objects[parent].matrix_world.inverted() @ keep
        os.makedirs(folder, exist_ok=True)
        path = os.path.join(folder, self.name + ".glb")
        bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", export_yup=True, export_apply=False, export_image_format="NONE",
                                  export_animations=False, export_skins=False, export_morph=False, export_vertex_color="ACTIVE",
                                  export_all_vertex_colors=False, export_active_vertex_color_when_no_material=True)
        points = np.concatenate([np.concatenate(g.p) @ m[:3, :3].T + m[:3, 3] for _, g, m, _ in self.nodes if g is not None and g.count])
        lo, hi = points.min(0) * 1000, points.max(0) * 1000
        names = [n for n, *_ in self.nodes]
        print(f"PART {self.name}: {total} triangles, {os.path.getsize(path) // 1024} KB, x {lo[0]:.0f}..{hi[0]:.0f} y {lo[1]:.0f}..{hi[1]:.0f} z {lo[2]:.0f}..{hi[2]:.0f} mm, nodes {' '.join(names)}", flush=True)


_directions = None


def occlusion(points, normals, tree, rays, distance):
    """Share of free sky above every vertex, near walls count less with the distance."""
    global _directions
    if _directions is None or len(_directions) != rays:
        i = np.arange(rays) + 0.5
        z = np.sqrt(1 - i / rays)
        a = i * 2.399963
        r = np.sqrt(1 - z * z)
        _directions = np.stack([r * np.cos(a), r * np.sin(a), z], 1)
    result = np.ones(len(points))
    cache = {}
    for i, (p, n) in enumerate(zip(points, normals)):
        key = (*np.round(p, 5), *np.round(n, 1))
        if key in cache:
            result[i] = cache[key]
            continue
        side = unit(np.cross(n, X if abs(n[0]) < 0.8 else Y))
        turn = np.stack([side, np.cross(n, side), n], 1)
        origin = Vector((p + n * 0.00035).tolist())
        blocked = 0.0
        for d in (_directions @ turn.T).tolist():
            hit = tree.ray_cast(origin, d, distance)[3]
            if hit is not None:
                blocked += 1 - 0.75 * hit / distance
        cache[key] = result[i] = 1 - blocked / rays
    return result


def build_mesh(name, geo, matrix, tree, rays, distance, strength):
    p, n, uv = np.concatenate(geo.p), np.concatenate(geo.n), np.concatenate(geo.uv)
    if tree is not None:
        world_p = p @ matrix[:3, :3].T + matrix[:3, 3]
        world_n = n @ matrix[:3, :3].T
        open_sky = occlusion(world_p, world_n, tree, rays, distance)
        shade = 1 - strength * (1 - open_sky) ** 1.1
    else:
        shade = np.ones(len(p))
    mesh = bpy.data.meshes.new(name)
    q = np.stack([p[:, 0], -p[:, 2], p[:, 1]], 1)
    m = np.stack([n[:, 0], -n[:, 2], n[:, 1]], 1)
    mesh.from_pydata(q.tolist(), [], geo.faces, shade_flat=False)
    names = sorted(set(geo.mats))
    for value in names:
        mesh.materials.append(material(value))
    table = {value: i for i, value in enumerate(names)}
    mesh.polygons.foreach_set("material_index", [table[value] for value in geo.mats])
    corners = np.empty(len(mesh.loops), int)
    mesh.loops.foreach_get("vertex_index", corners)
    layer = mesh.uv_layers.new(name="UVMap")
    layer.data.foreach_set("uv", uv[corners].astype(np.float32).ravel())
    colours = mesh.color_attributes.new("Shade", "FLOAT_COLOR", "POINT")
    colours.data.foreach_set("color", np.stack([shade, shade, shade, np.ones_like(shade)], 1).astype(np.float32).ravel())
    mesh.color_attributes.active_color = colours
    mesh.normals_split_custom_set_from_vertices(m.tolist())
    return mesh
