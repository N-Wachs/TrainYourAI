"""Second texture coordinates and bounce light for the garage, calculated with Cycles.

Two pictures sets: light_on_<n>.exr (lamps on, without the direct light of the two lamps, the game adds that itself with shadows)
and light_off_<n>.exr (power cut: only the emergency lamp and the evening behind the windows).
A value of 1 means: a white surface looks white. Godot uses the same unit for its lightmaps.
"""
import math
import os

import bpy
import numpy as np
from mathutils import Vector

from roomlib import PROJECT, TO_BLENDER

FOLDER = os.path.join(PROJECT, "game", "textures", "room")

# The same numbers are in GarageRoom.cs: energy of the lights in units of Godot.
LAMP = {"position": (0, 2.435, 0.3), "size": (1.2, 0.13), "energy": 17.0, "color": (1.0, 0.875, 0.71)}
DESK = {"position": (-0.60, 1.195, -3.20), "direction": (0.445, -0.84, 0.31), "energy": 0.22, "color": (1.0, 0.72, 0.42)}
WINDOW_GLOW = 6.0
EMERGENCY_GLOW = 42.0
# During a power cut the eyes get used to the dark, so the evening light counts more.
WINDOW_SHARE = {"on": 1.0, "off": 22.0}


def unwrap(objects):
    for item in objects:
        layer = item.data.uv_layers.new(name="LightMap")
        item.data.uv_layers.active = layer
        bpy.ops.object.select_all(action="DESELECT")
        item.select_set(True)
        bpy.context.view_layer.objects.active = item
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.0012, area_weight=0.0, correct_aspect=False, scale_to_bounds=False)
        bpy.ops.object.mode_set(mode="OBJECT")
        item.data.uv_layers[0].active_render = True
        print("unwrapped", item.name)


def _emission(name, strength):
    found = bpy.data.materials.get(name)
    if found:
        shader = next(node for node in found.node_tree.nodes if node.type == "BSDF_PRINCIPLED")
        shader.inputs["Emission Strength"].default_value = strength


def _pass(objects, images, size, samples, direct, indirect):
    scene = bpy.context.scene
    settings = scene.render.bake
    settings.use_pass_direct = direct
    settings.use_pass_indirect = indirect
    settings.use_pass_color = False
    settings.margin = 6
    scene.cycles.samples = samples
    results = []
    for item, image in zip(objects, images):
        for slot in item.material_slots:
            nodes = slot.material.node_tree.nodes
            node = nodes.get("BakeTarget") or nodes.new("ShaderNodeTexImage")
            node.name = "BakeTarget"
            node.image = image
            nodes.active = node
        bpy.ops.object.select_all(action="DESELECT")
        item.select_set(True)
        bpy.context.view_layer.objects.active = item
        bpy.ops.object.bake(type="DIFFUSE", pass_filter={name for name, on in (("DIRECT", direct), ("INDIRECT", indirect)) if on},
                            margin=6, use_clear=True, uv_layer="LightMap")
        pixels = np.empty(size * size * 4, np.float32)
        image.pixels.foreach_get(pixels)
        results.append(pixels.reshape(size, size, 4)[..., :3].copy())
        print("baked", item.name, direct, indirect, "mean", results[-1].mean())
    return results


def _calm(picture):
    """Removes single bright dots (fireflies) and very fine grain, keeps edges between islands."""
    stack = np.stack([np.roll(picture, (dy, dx), (0, 1)) for dy in (-1, 0, 1) for dx in (-1, 0, 1)])
    middle = np.median(stack, 0)
    reference = middle.sum(-1, keepdims=True)
    weights = np.exp(-((stack.sum(-1, keepdims=True) - reference) / (0.12 * reference + 0.004)) ** 2)
    mean = (stack * weights).sum(0) / weights.sum(0)
    return mean


def _save(name, picture, size, folder):
    image = bpy.data.images.new(name, size, size, alpha=False, float_buffer=True)
    image.colorspace_settings.name = "Non-Color"
    pixels = np.ones((size, size, 4), np.float32)
    pixels[..., :3] = np.maximum(picture, 0)
    image.pixels.foreach_set(pixels.ravel())
    image.filepath_raw = os.path.join(folder, name + ".exr")
    image.file_format = "OPEN_EXR"
    settings = bpy.context.scene.render.image_settings
    settings.file_format = "OPEN_EXR"
    settings.color_depth = "16"
    settings.exr_codec = "ZIP"
    image.save_render(image.filepath_raw)
    print("saved", image.filepath_raw, os.path.getsize(image.filepath_raw) // 1024, "KB")


def bake(objects, moving, samples=256, size=1024, lamps=(LAMP,), desk_lamp=DESK, folder=FOLDER, window_samples=1):
    """lamps and desk_lamp: position, size, energy and colour in units of Godot. The defaults belong to room.glb.
    window_samples: so many times more samples for the evening light, its small windows make the most grain in large rooms."""
    os.makedirs(folder, exist_ok=True)
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    preferences = bpy.context.preferences.addons["cycles"].preferences
    preferences.compute_device_type = "OPTIX"
    preferences.get_devices()
    for device in preferences.devices:
        device.use = device.type == "OPTIX"
    scene.cycles.device = "GPU"
    scene.cycles.max_bounces = 8
    scene.cycles.diffuse_bounces = 6
    scene.cycles.sample_clamp_indirect = 4
    scene.cycles.caustics_reflective = False
    scene.cycles.caustics_refractive = False
    scene.cycles.use_adaptive_sampling = False
    scene.view_settings.view_transform = "Raw" if "Raw" in [i.identifier for i in scene.view_settings.bl_rna.properties["view_transform"].enum_items] else "Standard"
    world = bpy.data.worlds.new("Dark")
    scene.world = world
    world.use_nodes = True
    for node in world.node_tree.nodes:
        if node.type == "BACKGROUND":
            node.inputs[1].default_value = 0

    # Walls let nothing in from behind, so nothing else is needed outside.
    images = [bpy.data.images.new("Bake" + item.name, size, size, alpha=False, float_buffer=True) for item in objects]
    for image in images:
        image.colorspace_settings.name = "Non-Color"

    # A Godot area light of energy E gives E * cos / distance^2 like a small flat lamp, a Blender area light of P watts P / pi^2 * cos / distance^2.
    lights, up_lights = [], []
    for number, entry in enumerate(lamps):
        lamp_data = bpy.data.lights.new("Lamp", "AREA")
        lamp_data.shape = "RECTANGLE"
        lamp_data.size, lamp_data.size_y = entry["size"]
        lamp_data.energy = entry["energy"] * math.pi ** 2
        lamp_data.color = entry["color"]
        lamp = bpy.data.objects.new(f"LampLight{number}", lamp_data)
        lamp.location = TO_BLENDER @ Vector(entry["position"])
        scene.collection.objects.link(lamp)
        lights.append(lamp)
        if entry.get("up"):
            # share of the light that goes up to the ceiling, only calculated here, the game adds nothing for it
            up_data = lamp_data.copy()
            up_data.energy = lamp_data.energy * entry["up"]
            # large and soft, otherwise the ceiling is too bright directly above the lamp
            up_data.size, up_data.size_y = entry["size"][0] + 1.6, entry["size"][1] + 1.6
            up = bpy.data.objects.new(f"UpLight{number}", up_data)
            up.location = TO_BLENDER @ (Vector(entry["position"]) + Vector((0, 0.10, 0)))
            up.rotation_euler = (math.pi, 0, 0)
            up.hide_render = True
            scene.collection.objects.link(up)
            up_lights.append(up)
    desk_data = bpy.data.lights.new("Desk", "SPOT")
    desk_data.energy = desk_lamp["energy"] * 4 * math.pi ** 2
    desk_data.color = desk_lamp["color"]
    desk_data.spot_size = math.radians(116)
    desk_data.shadow_soft_size = 0.02
    desk = bpy.data.objects.new("DeskLight", desk_data)
    desk.location = TO_BLENDER @ Vector(desk_lamp["position"])
    desk.rotation_mode = "QUATERNION"
    desk.rotation_quaternion = (TO_BLENDER.to_3x3() @ Vector(desk_lamp["direction"])).to_track_quat("-Z", "Y")
    scene.collection.objects.link(desk)
    lights.append(desk)

    for name in ("GlowLamp", "GlowDesk", "GlowEmergency", "GlowWindow", "GlowGreen", "GlowRed", "GlowCyan"):
        _emission(name, 0)

    bounce = _pass(objects, images, size, samples, False, True)
    for light in lights:
        light.hide_render = True
    if up_lights:
        for light in up_lights:
            light.hide_render = False
        upward = _pass(objects, images, size, samples, True, True)
        bounce = [first + second for first, second in zip(bounce, upward)]
        for light in up_lights:
            light.hide_render = True
    _emission("GlowWindow", WINDOW_GLOW)
    window = _pass(objects, images, size, samples * window_samples, True, True)
    _emission("GlowWindow", 0)
    _emission("GlowEmergency", EMERGENCY_GLOW)
    emergency = _pass(objects, images, size, samples, True, True)

    for index in range(len(objects)):
        evening = _calm(window[index])
        on = _calm(bounce[index]) + evening * WINDOW_SHARE["on"]
        off = _calm(emergency[index]) + evening * WINDOW_SHARE["off"]
        _save(f"light_on_{index}", on, size, folder)
        _save(f"light_off_{index}", off, size, folder)

