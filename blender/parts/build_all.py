"""Builds the PC parts: blender --background --factory-startup --python build_all.py -- <output folder> [name beginnings ...]"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import importlib

arguments = sys.argv[sys.argv.index("--") + 1:]
folder, names = os.path.abspath(arguments[0]), arguments[1:]


def wanted(name):
    return not names or any(name.startswith(n) for n in names)


for module in ("gpus", "boards", "cpus", "coolers", "memory", "drives", "psus", "cases", "cables"):
    if os.path.exists(os.path.join(os.path.dirname(os.path.abspath(__file__)), module + ".py")):
        importlib.import_module(module).run(folder, wanted)
