"""Checks garage_1 to garage_3 without Blender: walkways, collision boxes, free space for PCs and server racks.

python blender/room/check_garages.py
"""
import json
import math
import os
import struct
import sys
from collections import defaultdict

import numpy as np

MODELS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "game", "models", "room")
PLAYER = 0.30           # radius of the player
WALKWAY = 0.40          # half of the smallest walkway of 0.8 m
CELL = 0.05
LIGHTED = ("Fixtures", "Furniture", "Clutter")


def read_glb(path):
    with open(path, "rb") as file:
        data = file.read()
    length = struct.unpack("<I", data[12:16])[0]
    content = json.loads(data[20:20 + length])
    binary = data[20 + length + 8:]
    points, places, triangles = [], {}, 0
    for node in content["nodes"]:
        x, y, z, w = node.get("rotation", [0, 0, 0, 1])
        if "mesh" not in node:
            places[node["name"]] = (node.get("translation", [0, 0, 0]), math.degrees(2 * math.atan2(y, w)))
            continue
        for primitive in content["meshes"][node["mesh"]]["primitives"]:
            triangles += content["accessors"][primitive["indices"]]["count"] // 3
            if node["name"] in LIGHTED:
                accessor = content["accessors"][primitive["attributes"]["POSITION"]]
                view = content["bufferViews"][accessor["bufferView"]]
                start = view.get("byteOffset", 0) + accessor.get("byteOffset", 0)
                points.append(np.frombuffer(binary, np.float32, accessor["count"] * 3, start).reshape(-1, 3))
    return np.concatenate(points), places, triangles, len(data)


def inside(points, center, size, grow=0.0):
    half = np.array(size) / 2 + grow
    return (np.abs(points - np.array(center)) <= half).all(1)


def check(number):
    points, places, triangles, size = read_glb(os.path.join(MODELS, f"garage_{number}.glb"))
    with open(os.path.join(MODELS, f"garage_{number}.json"), encoding="utf-8") as file:
        data = json.load(file)
    print(f"--- garage_{number}: {triangles} triangles, {size / 1e6:.1f} MB")
    errors = []
    width, height, depth = data["size"]
    boxes = [box for box in data["collision"] if not box["name"].startswith("Wall") and box["name"] not in ("Floor", "Ceiling")]

    # meshes the player would walk through
    body = points[(points[:, 1] > 0.12) & (points[:, 1] < 1.75)]
    body = body[(np.abs(body[:, 0]) < width / 2 - 0.13) & (np.abs(body[:, 2]) < depth / 2 - 0.13)]
    free = np.ones(len(body), bool)
    for box in boxes:
        free &= ~inside(body, box["center"], box["size"], 0.05)
        if box["center"][1] - box["size"][1] / 2 < 0.1 and box["size"][1] > 0.6:
            # what stands on a table cannot be reached by the body of the player
            free &= ~inside(body, (box["center"][0], 1, box["center"][2]), (box["size"][0], 3, box["size"][2]), 0.14)
    # allowed as in the first version of the game: stool below the desk, open door of the fuse box
    desk = places["Place_Monitor"][0]
    fuse = places["Place_FuseBox"][0]
    free &= ~inside(body, (desk[0] - 0.42, 0.25, desk[2] + 0.42), (0.55, 0.5, 0.5))
    free &= ~inside(body, (fuse[0] + 0.3, 1.5, fuse[2] - 0.17), (0.5, 0.8, 0.5))
    cells = defaultdict(int)
    for x, y, z in body[free]:
        cells[(round(x * 4) / 4, round(y * 4) / 4, round(z * 4) / 4)] += 1
    for cell, count in sorted(cells.items()):
        if count > 8:
            errors.append(f"mesh without collision near {cell}: {count} points")

    # boxes that are larger than what stands there
    for box in boxes:
        if box["cooling"]:
            continue
        part = points[inside(points, box["center"], box["size"], 0.02)]
        if not len(part):
            errors.append(f"empty collision box {box['name']}")
            continue
        low, high = np.array(box["center"]) - np.array(box["size"]) / 2, np.array(box["center"]) + np.array(box["size"]) / 2
        gap = np.maximum(part.min(0) - low, high - part.max(0))
        if gap.max() > 0.18:
            errors.append(f"collision box {box['name']} is {gap.max():.2f} m larger than its mesh")

    # free space: largest PC (0.25 x 0.58 x 0.55 m), rack (0.6 x 2.1 x 0.9 m) and 1.2 m in front of it
    for name, (position, yaw) in places.items():
        if name.startswith("Place_Pc"):
            hit = inside(points, (position[0], position[1] + 0.30, position[2]), (0.25, 0.56, 0.55))
            under = points[inside(points, (position[0], position[1], position[2]), (0.7, 0.012, 2.6))]
            if hit.any():
                errors.append(f"{name}: {hit.sum()} points inside of the PC, for example {points[hit][0].round(2)}")
            if not len(under):
                errors.append(f"{name}: nothing below the PC")
        if name.startswith("Place_Rack"):
            for what, center, extent in (("rack", (position[0], position[1] + 1.07, position[2]), (0.6, 2.1, 0.9)),
                                         ("space in front of the rack", (position[0], position[1] + 1.07, position[2] + 1.05), (0.6, 2.1, 1.2))):
                hit = inside(points, center, extent)
                if hit.any():
                    errors.append(f"{name}: {hit.sum()} points inside of the {what}, for example {points[hit][0].round(2)}")

    # walking: grid with all boxes made larger by the radius, start at the place of the player
    for cooling, racks in ((0, 0), (5, 2)):
        blocks = [box for box in boxes if not box["cooling"] or box["cooling"] <= cooling]
        blocks = [box for box in blocks if box["center"][1] - box["size"][1] / 2 < 1.75]
        blocks += [{"center": [*places[name][0]], "size": [0.6, 2, 0.9]} for name in data["racks"][:racks]]
        columns, rows = int(width / CELL), int(depth / CELL)
        x = -width / 2 + (np.arange(columns) + 0.5) * CELL
        z = -depth / 2 + (np.arange(rows) + 0.5) * CELL
        gx, gz = np.meshgrid(x, z)

        def reachable(radius):
            open_cells = (np.abs(gx) < width / 2 - radius) & (np.abs(gz) < depth / 2 - 0.04 - radius)
            for box in blocks:
                dx = np.maximum(np.abs(gx - box["center"][0]) - box["size"][0] / 2, 0)
                dz = np.maximum(np.abs(gz - box["center"][2]) - box["size"][2] / 2, 0)
                open_cells &= np.hypot(dx, dz) >= radius
            seen = np.zeros_like(open_cells)
            start = (int((places["Place_Start"][0][2] + depth / 2) / CELL), int((places["Place_Start"][0][0] + width / 2) / CELL))
            if not open_cells[start]:
                errors.append("the player starts inside of something")
                return seen
            stack = [start]
            seen[start] = True
            while stack:
                row, column = stack.pop()
                for r, c in ((row + 1, column), (row - 1, column), (row, column + 1), (row, column - 1)):
                    if 0 <= r < rows and 0 <= c < columns and open_cells[r, c] and not seen[r, c]:
                        seen[r, c] = True
                        stack.append((r, c))
            return seen

        wide = reachable(WALKWAY)
        targets = {"Place_FuseBox": 0.95, "Place_Hatch": 0.95, "Place_Monitor": 1.0}
        targets.update({name: 1.0 for name in places if name.startswith("Place_Pc")})
        targets.update({name: 1.0 for name in data["racks"]})
        for name, reach in targets.items():
            px, _, pz = places[name][0]
            distance = np.hypot(gx - px, gz - pz)[wide].min() if wide.any() else 99
            if distance > reach:
                errors.append(f"{name} cannot be reached on a walkway of 0.8 m (cooling {cooling}): nearest place {distance:.2f} m away")
        print(f"cooling {cooling}, racks {racks}: {wide.sum() * CELL * CELL:.1f} m2 on walkways of 0.8 m, {reachable(PLAYER).sum() * CELL * CELL:.1f} m2 for the player")

    for name, value in data["places"].items():
        position, yaw = places[name]
        if max(abs(a - b) for a, b in zip(position, value["position"])) > 0.002 or abs((yaw - value["yaw_degrees"] + 180) % 360 - 180) > 0.1:
            errors.append(f"{name}: json and model are different")
    for error in errors:
        print("  !", error)
    return not errors


if __name__ == "__main__":
    results = [check(number) for number in (1, 2, 3)]
    sys.exit(0 if all(results) else 1)
