"""Builds garage_1.glb to garage_3.glb with their json files and, with "bake", their bounce light.

blender --background --factory-startup --python blender/room/make_garages.py -- <number> [number ...] [bake] [samples=256] [size=1024]
The light goes to game/textures/room/garage_<n>/light_*.exr. New light pictures and masks need the import settings of the old ones:
the part [params] of light_on_0.exr.import and mask_left.png.import. Afterwards run check_garages.py.
"""
import json
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy  # noqa: E402

import roomlib  # noqa: E402

roomlib.ECONOMY = True

import garages  # noqa: E402
import light_bake  # noqa: E402
from roomlib import MODELS, PROJECT, empty, export, reset  # noqa: E402

TEXTURES = os.path.join(PROJECT, "game", "textures", "room")


def merge(name, models):
    first = models[0]
    for other in models[1:]:
        base = len(first.vertices)
        first.vertices += other.vertices
        first.faces += [[i + base for i in face] for face in other.faces]
        for key in ("uvs", "mats", "wear", "sharp"):
            getattr(first, key).extend(getattr(other, key))
    return first.finish(name)


def rounded_values(value):
    if isinstance(value, float):
        return round(value, 4)
    if isinstance(value, dict):
        return {key: rounded_values(item) for key, item in value.items()}
    if isinstance(value, (list, tuple)):
        return [rounded_values(item) for item in value]
    return value


def write_json(garage):
    """Everything the game needs besides the model. Units: metres, degrees, energies of Godot."""
    w, h, d = garage.width, garage.height, garage.depth
    hatch = garage.places["Place_Hatch"][0]
    data = {
        "size": [w, h, d],
        "lamps": [{**{key: value for key, value in lamp.items() if key != "up"}, "rotation_degrees": [-90, 0, 0], "range": 9 if garage.number == 1 else 11, "attenuation": 2, "light_size": 0.35, "specular": 0.8} for lamp in garage.lamps],
        "desk_lamp": {**garage.desk_lamp, "angle": 62, "angle_attenuation": 0.7, "attenuation": 2, "range": 3, "light_size": 0.02},
        "emergency_lamp": garage.emergency_lamp,
        "reflection_probe": {"position": [0, h / 2, 0], "size": [w + 0.02, h + 0.02, d + 0.02], "origin_offset": [0, 0.15, 0], "max_distance": 12 if garage.number == 1 else 15},
        "door": {"center": [garage.door_x, 1.12, garage.d - 0.035], "size": [2.9, 2.2]},
        "hatch": {**garage.hatch, "package": hatch},
        "player": garage.player,
        "places": {name: {"position": position, "yaw_degrees": yaw} for name, (position, yaw) in garage.places.items()},
        "pcs": [{"place": f"Place_Pc{number}", "open_yaw_degrees": yaw} for number, yaw in sorted(garage.pc_yaw.items())],
        "racks": [name for name in ("Place_Rack1", "Place_Rack2") if name in garage.places],
        "collision": garage.solids,
        "wall_materials": garage.wall_materials,
    }
    path = os.path.join(MODELS, f"garage_{garage.number}.json")
    lines = []
    for key, value in rounded_values(data).items():
        # one line per entry, so that changes stay readable
        if isinstance(value, list) and value and isinstance(value[0], dict):
            text = "[\n" + ",\n".join("    " + json.dumps(item) for item in value) + "\n  ]"
        elif key in ("places", "wall_materials"):
            text = "{\n" + ",\n".join(f"    {json.dumps(name)}: {json.dumps(item)}" for name, item in value.items()) + "\n  }"
        else:
            text = json.dumps(value)
        lines.append(f"  {json.dumps(key)}: {text}")
    with open(path, "w", encoding="utf-8", newline="\n") as file:
        file.write("{\n" + ",\n".join(lines) + "\n}\n")
    print("WROTE", path)


def make(number, with_light, samples, size):
    reset()
    garage = garages.ALL[number]()
    normal_materials = dict(roomlib.MATERIALS)
    roomlib.MATERIALS.update({name: (color, 0, 0.8) for name, color in garage.bake_colors.items()})
    groups = [merge(name, models) for name, models in garage.groups.items()]
    moving = [model.finish(name, origin) for name, model, origin in garage.moving]
    for name, (position, yaw) in garage.places.items():
        empty(name, position, yaw)
    empty("Place_Start", garage.player["position"])
    light_bake.unwrap(groups)
    export(f"garage_{number}")
    write_json(garage)
    roomlib.MATERIALS.update(normal_materials)
    if with_light:
        light_bake.bake(groups, moving, samples, size, garage.lamps, garage.desk_lamp, os.path.join(TEXTURES, f"garage_{number}"), 8)


def main():
    arguments = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    values = dict(argument.split("=") for argument in arguments if "=" in argument)
    numbers = [int(argument) for argument in arguments if argument.isdigit()] or [1, 2, 3]
    for number in numbers:
        make(number, "bake" in arguments, int(values.get("samples", 256)), int(values.get("size", 1024)))


main()
