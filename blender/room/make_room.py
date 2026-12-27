"""Builds the garage with everything that never moves, plus hatch flap, fuse switch and thermometer column.

blender --background --factory-startup --python blender/room/make_room.py -- [bake] [samples] [size]
Without "bake" only the model is exported. With "bake" the bounce light is calculated with Cycles into game/textures/room/light_*.exr.
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy  # noqa: E402

import clutter  # noqa: E402
import furniture  # noqa: E402
import light_bake  # noqa: E402
from roomlib import export, reset  # noqa: E402


def merge(name, models):
    first = models[0]
    for other in models[1:]:
        base = len(first.vertices)
        first.vertices += other.vertices
        first.faces += [[i + base for i in face] for face in other.faces]
        for key in ("uvs", "mats", "wear", "sharp"):
            getattr(first, key).extend(getattr(other, key))
    return first.finish(name)


def main():
    arguments = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    reset()
    shelf, place = furniture.left_shelf()
    groups = [
        merge("Shell", [furniture.shell()]),
        merge("Fixtures", [furniture.pipes(), furniture.door(), furniture.lamp(), furniture.fuse_box(), furniture.thermometer(), furniture.led_board()]),
        merge("Furniture", [furniture.main_desk(), furniture.workbench(), furniture.right_bench(), shelf]),
        merge("Clutter", [clutter.left_side(place), clutter.right_side()]),
    ]
    moving = []
    for name, build in (("Hatch_Flap", furniture.hatch_flap), ("Fuse_Switch", furniture.fuse_switch), ("Fluid", furniture.thermometer_fluid)):
        model, origin = build()
        moving.append(model.finish(name, origin))
    light_bake.unwrap(groups)
    export("room")
    if "bake" in arguments:
        numbers = [int(a) for a in arguments if a.isdigit()]
        light_bake.bake(groups, moving, *(numbers or [256, 1024]))


main()
