"""Makes all tiling textures and the masks of the garage with numpy and Pillow (normal Python, not Blender).

python blender/room/make_textures.py [name ...]
Every surface gets three files: <name>_a.png (colour), <name>_n.png (normal), <name>_r.png (roughness).
All of them tile, because the noise is made in the frequency domain.
"""
import math
import os
import sys

import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont

FOLDER = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "game", "textures", "room")
FONTS = "C:/Windows/Fonts/"


# ---------- noise ----------

def noise(width, height, seed, low, high, slope=1.0, stretch=(1.0, 1.0)):
    """Tiling noise with 0 mean and deviation 1. low/high = waves per picture height, slope = how fast fine waves get weaker."""
    generator = np.random.default_rng(seed)
    white = generator.standard_normal((height, width)).astype(np.float32)
    spectrum = np.fft.rfft2(white)
    fy = np.fft.fftfreq(height)[:, None] * height * stretch[1]
    fx = np.fft.rfftfreq(width)[None, :] * height * stretch[0]
    frequency = np.sqrt(fx * fx + fy * fy)
    weight = np.where((frequency >= low) & (frequency <= high), 1.0 / np.maximum(frequency, 1) ** slope, 0)
    result = np.fft.irfft2(spectrum * weight, s=(height, width))
    result -= result.mean()
    return (result / (result.std() + 1e-9)).astype(np.float32)


def smooth(edge0, edge1, value):
    t = np.clip((value - edge0) / (edge1 - edge0), 0, 1)
    return t * t * (3 - 2 * t)


def mix(a, b, t):
    if np.ndim(a) == 3 or np.ndim(b) == 3 or np.ndim(a) == 1 or np.ndim(b) == 1:
        t = t[..., None]
    return a * (1 - t) + b * t


def color(text):
    return np.array([int(text[i:i + 2], 16) / 255 for i in (0, 2, 4)], np.float32)


def blur(value, radius):
    """Tiling Gauss blur in the frequency domain."""
    height, width = value.shape
    fy = np.fft.fftfreq(height)[:, None]
    fx = np.fft.rfftfreq(width)[None, :]
    return np.fft.irfft2(np.fft.rfft2(value) * np.exp(-2 * (math.pi * radius) ** 2 * (fx * fx + fy * fy)),
                         s=value.shape).astype(np.float32)


def sample(value, x, y):
    height, width = value.shape
    return value[np.mod(np.round(y).astype(int), height), np.mod(np.round(x).astype(int), width)]


def warp(value, amount, seed, low=2, high=60):
    height, width = value.shape
    y, x = np.mgrid[0:height, 0:width]
    return sample(value, x + amount * noise(width, height, seed, low, high, 1.2),
                  y + amount * noise(width, height, seed + 1, low, high, 1.2))


def cells(size, count, seed):
    """Distance to the border between random cells, tiling, in pixels. Used for cracks."""
    generator = np.random.default_rng(seed)
    points = generator.random((count, 2)) * size
    points = np.concatenate([points + np.array([dx, dy]) * size for dx in (-1, 0, 1) for dy in (-1, 0, 1)])
    points = points[((points > -size * 0.5) & (points < size * 1.5)).all(1)]
    y, x = np.mgrid[0:size, 0:size].astype(np.float32)
    first = np.full((size, size), 1e9, np.float32)
    second = first.copy()
    for px, py in points.astype(np.float32):
        distance = np.hypot(x - px, y - py)
        second = np.where(distance < first, first, np.minimum(second, distance))
        first = np.minimum(first, distance)
    return second - first


def scratches(size, count, seed, min_length, max_length, direction=None, spread=math.pi):
    """Tiling fine lines, 0 to 1."""
    generator = np.random.default_rng(seed)
    picture = Image.new("L", (size, size), 0)
    draw = ImageDraw.Draw(picture)
    for _ in range(count):
        x, y = generator.random(2) * size
        angle = (direction if direction is not None else 0) + generator.normal(0, spread)
        length = generator.uniform(min_length, max_length)
        bend = generator.normal(0, 0.15)
        brightness = int(generator.uniform(40, 255))
        points = []
        for step in range(7):
            points.append((x, y))
            x += math.cos(angle) * length / 6
            y += math.sin(angle) * length / 6
            angle += bend / 6
        for dx in (-size, 0, size):
            for dy in (-size, 0, size):
                draw.line([(px + dx, py + dy) for px, py in points], fill=brightness, width=1)
    return np.asarray(picture, np.float32) / 255


# ---------- output ----------

def save(name, picture, suffix=""):
    os.makedirs(FOLDER, exist_ok=True)
    array = (np.clip(picture, 0, 1) * 255 + 0.5).astype(np.uint8)
    path = os.path.join(FOLDER, name + suffix + ".png")
    os.makedirs(os.path.dirname(path), exist_ok=True)
    Image.fromarray(array).save(path, optimize=True)
    print(os.path.basename(path), array.shape, os.path.getsize(path) // 1024, "KB")


def normal_map(height, strength):
    """height in pixels of the picture, OpenGL direction (green = up)."""
    dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * 0.5 * strength
    dy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * 0.5 * strength
    length = np.sqrt(dx * dx + dy * dy + 1)
    return np.stack([-dx / length, dy / length, 1 / length], -1) * 0.5 + 0.5


def surface(name, albedo, height, strength, roughness):
    save(name, albedo, "_a")
    save(name, normal_map(height, strength), "_n")
    save(name, roughness, "_r")


# ---------- surfaces ----------

def plaster():
    """Painted wall plaster, 2.4 m: roller texture, small bumps, faint cloudy differences."""
    n = 2048
    clouds = noise(n, n, 1, 1, 24, 1.3)
    roller = noise(n, n, 2, 90, 420, 0.4)
    trowel = noise(n, n, 3, 6, 60, 1.1, (1.2, 1))
    grains = np.clip(noise(n, n, 4, 150, 700, 0.2) - 2.1, 0, 2)
    pits = np.clip(noise(n, n, 5, 60, 300, 0.3) - 2.5, 0, 1.2)
    height = 0.55 * trowel * 2.2 + roller * 0.35 + grains * 1.1 - pits * 2.0
    base = color("c9c5ba")
    albedo = base * (1 + 0.022 * clouds + 0.012 * roller + 0.012 * trowel)[..., None]
    albedo = mix(albedo, color("8f897c"), np.clip(pits * 0.7, 0, 0.7))
    rough = 0.78 + 0.03 * clouds + 0.03 * roller
    surface("plaster", albedo, height, 0.55, rough)


def brick():
    """Raw bricks under the plaster, 1 m: 4 bricks wide, 12 rows (24 x 7.1 cm)."""
    n = 1024
    y, x = np.mgrid[0:n, 0:n].astype(np.float32)
    x = x + 2.0 * noise(n, n, 10, 6, 60, 1)
    y = y + 2.0 * noise(n, n, 11, 6, 60, 1)
    row = np.floor(y / (n / 12))
    shifted = x + (row % 2) * n / 8
    column = np.floor(shifted / (n / 4))
    u = shifted - column * n / 4
    v = y - row * n / 12
    edge = np.minimum(np.minimum(u, n / 4 - u), np.minimum(v, n / 12 - v))
    stone = smooth(5, 11, edge + 1.2 * noise(n, n, 12, 20, 200, 0.7))
    generator = np.random.default_rng(13)
    table = generator.random((12, 4))
    tone = table[row.astype(int) % 12, column.astype(int) % 4]
    fine = noise(n, n, 14, 20, 400, 0.7)
    bricks = mix(color("8a4a35"), color("a9694b"), tone) * (1 + 0.10 * fine + 0.06 * noise(n, n, 15, 3, 20, 1))[..., None]
    mortar = color("a39d90") * (1 + 0.08 * noise(n, n, 16, 40, 400, 0.4))[..., None]
    albedo = mix(mortar, bricks, stone)
    height = stone * 7 + fine * 0.7 - np.clip(noise(n, n, 17, 30, 150, 0.4) - 1.8, 0, 2) * 2.5
    surface("brick", albedo, height, 0.7, 0.9 + 0.04 * fine)


def concrete():
    """Smoothed concrete floor, 3 m: clouds, fine stones, pores, small scratches."""
    n = 2048
    clouds = noise(n, n, 20, 1, 40, 1.35)
    medium = noise(n, n, 21, 20, 200, 0.9)
    fine = noise(n, n, 22, 200, 900, 0.2)
    pores = np.clip(noise(n, n, 23, 120, 500, 0.2) - 2.6, 0, 1)
    stones = smooth(1.5, 2.0, noise(n, n, 24, 60, 220, 0.5))
    lines = scratches(n, 420, 25, 60, 500)
    albedo = color("85827b") * (1 + 0.075 * clouds + 0.045 * medium + 0.035 * fine)[..., None]
    albedo = mix(albedo, color("a29d92"), stones * 0.25)
    albedo = mix(albedo, color("45423d"), np.clip(pores * 1.3, 0, 0.8))
    albedo = mix(albedo, color("b5b1a7"), lines * 0.14)
    height = medium * 0.35 + fine * 0.16 + clouds * 0.6 - pores * 4 - lines * 0.4
    rough = 0.66 + 0.07 * clouds + 0.04 * medium + 0.03 * fine + 0.08 * lines
    surface("concrete", albedo, height, 0.6, rough)


def wood_grain(n, seed, planks):
    """Grain along the picture width. Returns grain -1..1, pores, distance to the plank edge in pixels, plank number."""
    y, x = np.mgrid[0:n, 0:n].astype(np.float32)
    plank_height = n / planks
    plank = np.floor(y / plank_height).astype(int)
    generator = np.random.default_rng(seed)
    centers = generator.uniform(-0.6, 1.6, planks)
    offsets = generator.integers(0, n, planks)
    bend = noise(n, n, seed + 1, 1, 8, 1.0, (3.5, 0.6))
    fine_bend = noise(n, n, seed + 2, 3, 40, 1.2, (4, 1))
    v = y / plank_height - plank
    shift = offsets[plank]
    bend = sample(bend, x + shift, y + shift)
    fine_bend = sample(fine_bend, x + shift, y)
    distance = np.abs(v - centers[plank] + 0.07 * bend) * 8 + 0.12 * fine_bend
    ring = distance - np.floor(distance)
    grain = np.where(ring < 0.82, ring / 0.82, (1 - ring) / 0.18) * 2 - 1
    pores = np.clip(sample(noise(n, n, seed + 3, 60, 900, 0.15, (14, 1)), x + shift, y) - 1.3, 0, 1.5)
    edge = np.minimum(v, 1 - v) * plank_height
    return grain, pores, edge, plank


def wood_desk():
    """Oiled oak boards, 1 m, 5 boards glued together."""
    n = 2048
    grain, pores, edge, plank = wood_grain(n, 30, 5)
    tones = np.random.default_rng(31).uniform(-1, 1, 5)[plank]
    streak = noise(n, n, 32, 6, 400, 0.6, (12, 1))
    wear = noise(n, n, 33, 1, 12, 1.2)
    base = mix(color("8f6a45"), color("634529"), np.clip(0.42 + 0.26 * grain + 0.09 * streak + 0.13 * tones, 0, 1))
    base = mix(base, color("2f1c10"), np.clip(pores * 0.34, 0, 0.6))
    base *= (1 + 0.035 * wear)[..., None]
    joint = 1 - smooth(0.5, 2.5, edge)
    base = mix(base, color("24150c"), joint * 0.75)
    lines = scratches(n, 90, 34, 30, 380, 0, 0.5)
    base = mix(base, color("b08a62"), lines * 0.18)
    height = -pores * 0.45 - joint * 2.0 - lines * 0.5 + 0.12 * grain
    rough = 0.44 + 0.05 * wear + 0.12 * np.clip(pores, 0, 1) + 0.2 * joint + 0.12 * lines
    surface("wood_desk", base, height, 0.5, rough)


def wood_rough():
    """Old pine boards for workbench, shelves and crates, 1 m, 6 boards with gaps, knots, stains."""
    n = 1024
    grain, pores, edge, plank = wood_grain(n, 40, 6)
    tones = np.random.default_rng(41).uniform(-1, 1, 6)[plank]
    streak = noise(n, n, 42, 4, 300, 0.6, (10, 1))
    dirt = noise(n, n, 43, 1, 30, 1.1)
    base = mix(color("b0905f"), color("7a5c3a"), np.clip(0.45 + 0.24 * grain + 0.10 * streak + 0.16 * tones, 0, 1))
    y, x = np.mgrid[0:n, 0:n].astype(np.float32)
    generator = np.random.default_rng(44)
    knots = np.zeros((n, n), np.float32)
    for board in range(6):
        for _ in range(generator.integers(0, 3)):
            cx, cy = generator.random() * n, (board + generator.uniform(0.3, 0.7)) * n / 6
            dx = (x - cx + n / 2) % n - n / 2
            radius = generator.uniform(8, 15)
            distance = np.hypot(dx / 1.6, y - cy) / radius
            knots = np.maximum(knots, np.exp(-distance ** 2) * (0.75 + 0.25 * np.cos(distance * 9)))
    base = mix(base, color("4a2c17"), np.clip(knots, 0, 0.9))
    base = mix(base, color("4b3a29"), np.clip(0.18 + 0.16 * dirt, 0, 0.6))
    base = mix(base, color("4b331e"), np.clip(pores * 0.4, 0, 0.6))
    gap = 1 - smooth(1.0, 3.2, edge)
    base = mix(base, color("1a120b"), gap * 0.9)
    lines = scratches(n, 120, 45, 20, 240, 0, 0.6)
    base = mix(base, color("d0ac7c"), lines * 0.25)
    height = 0.3 * grain - pores * 0.8 - gap * 5 - lines * 0.7 + 0.25 * streak
    surface("wood_rough", base, height, 0.6, 0.74 + 0.05 * dirt + 0.05 * np.clip(pores, 0, 1))


def metal_paint():
    """Neutral powder coating, 0.5 m, is tinted in the game. Orange peel, scratches, stains."""
    n = 1024
    peel = noise(n, n, 50, 60, 200, 0.5)
    clouds = noise(n, n, 51, 1, 20, 1.2)
    fine = scratches(n, 160, 52, 15, 260)
    specks = smooth(2.4, 2.9, noise(n, n, 53, 60, 300, 0.4))
    tone = 0.80 + 0.025 * clouds + 0.10 * fine * 0.6 - specks * 0.25
    height = peel * 0.22 - fine * 0.35 - specks * 0.8
    rough = 0.46 + 0.05 * clouds + 0.14 * fine + 0.2 * specks
    surface("metal_paint", np.repeat(tone[..., None], 3, 2), height, 0.6, rough)


def metal_bare():
    """Galvanised / brushed steel, 0.5 m."""
    n = 1024
    brushed = noise(n, n, 60, 20, 500, 0.35, (18, 1))
    crystals = noise(n, n, 61, 10, 70, 0.6)
    crystals = np.round(crystals * 1.5) / 1.5
    fine = scratches(n, 300, 62, 20, 300)
    clouds = noise(n, n, 63, 1, 16, 1.2)
    tone = 0.62 + 0.035 * brushed + 0.022 * crystals + 0.03 * clouds + 0.08 * fine
    albedo = tone[..., None] * np.array([1.0, 1.0, 1.015], np.float32)
    rough = 0.40 + 0.05 * clouds + 0.03 * brushed + 0.02 * crystals + 0.10 * fine
    surface("metal_bare", albedo, brushed * 0.18 - fine * 0.4, 0.5, rough)


def rust():
    n = 1024
    big = noise(n, n, 70, 2, 40, 1.0)
    fine = noise(n, n, 71, 30, 400, 0.6)
    base = mix(color("4a2413"), color("9a5527"), smooth(-1.6, 1.6, big + 0.5 * fine))
    base = mix(base, color("2b1a12"), smooth(1.0, 2.2, noise(n, n, 72, 20, 200, 0.7)) * 0.7)
    surface("rust", base, fine * 1.0 + big * 1.2, 0.6, 0.86 + 0.04 * fine)


def cardboard():
    """0.5 m, flutes along the height, fibres, small creases."""
    n = 1024
    y, x = np.mgrid[0:n, 0:n].astype(np.float32)
    flutes = np.sin(x / n * 2 * math.pi * 75 + 0.4 * noise(n, n, 80, 2, 20, 1))
    fibres = noise(n, n, 81, 60, 700, 0.3, (1, 5))
    clouds = noise(n, n, 82, 1, 24, 1.2)
    creases = scratches(n, 28, 83, 60, 420)
    creases = blur(creases, 1.2) * 2
    dots = smooth(2.3, 2.9, noise(n, n, 84, 100, 500, 0.3))
    base = color("a98055") * (1 + 0.020 * flutes + 0.035 * fibres + 0.045 * clouds)[..., None]
    base = mix(base, color("6d4d30"), dots * 0.45)
    base = mix(base, color("c7a279"), np.clip(creases, 0, 1) * 0.35)
    surface("cardboard", base, flutes * 0.30 + fibres * 0.12 - creases * 0.9, 0.7, 0.86 + 0.02 * fibres)


def rubber():
    n = 512
    fine = noise(n, n, 90, 30, 250, 0.4)
    clouds = noise(n, n, 91, 1, 14, 1.2)
    base = color("26262a") * (1 + 0.10 * fine + 0.10 * clouds)[..., None]
    base = mix(base, color("6a665e"), np.clip(0.10 + 0.10 * clouds, 0, 0.4))
    surface("rubber", base, fine * 0.4, 0.6, 0.82 + 0.05 * clouds)


def plastic():
    """Grained plastic, 0.12 m, neutral, tinted in the game."""
    n = 512
    leather = np.clip(noise(n, n, 100, 50, 170, 0.3), -1.5, 1.5)
    clouds = noise(n, n, 101, 1, 12, 1.2)
    fine = scratches(n, 30, 102, 20, 160)
    tone = 0.80 + 0.012 * leather + 0.015 * clouds + 0.05 * fine
    surface("plastic", np.repeat(tone[..., None], 3, 2), leather * 0.45 - fine * 0.4, 0.5,
            0.52 + 0.04 * clouds + 0.03 * leather + 0.1 * fine)


def fabric():
    """Woven fabric for chair and mouse pad, 0.1 m, neutral."""
    n = 512
    y, x = np.mgrid[0:n, 0:n].astype(np.float32)
    threads = 40
    a = np.sin(x / n * 2 * math.pi * threads)
    b = np.sin(y / n * 2 * math.pi * threads)
    checker = np.sign(np.sin(x / n * math.pi * threads * 2 + 0.01) * np.sin(y / n * math.pi * threads * 2 + 0.01))
    weave = np.where(checker > 0, np.abs(a), np.abs(b))
    fuzz = noise(n, n, 110, 40, 256, 0.3)
    tone = 0.62 + 0.22 * weave + 0.05 * fuzz + 0.03 * noise(n, n, 111, 1, 10, 1)
    surface("fabric", np.repeat(tone[..., None], 3, 2), weave * 2.2 + fuzz * 0.3, 0.7, 0.93 + 0 * tone)


def grime():
    """Tiling mask for all objects: red = dust and dirt, green = paint chips, blue = large differences."""
    n = 1024
    dirt = smooth(-0.6, 2.6, noise(n, n, 120, 2, 200, 1.05) + 0.35 * noise(n, n, 121, 40, 400, 0.5))
    chips = noise(n, n, 122, 5, 300, 0.95) + 0.25 * noise(n, n, 123, 100, 500, 0.3)
    chips = np.clip(0.5 + chips * 0.16, 0, 1)
    large = np.clip(0.5 + 0.18 * noise(n, n, 124, 1, 8, 1), 0, 1)
    save("grime", np.stack([dirt, chips, large], -1))


# ---------- masks of whole walls ----------

def crack_line(draw, generator, x, y, angle, length, width, depth=0):
    """Random walk with branches."""
    main_angle = angle
    step = 7
    points = [(x, y)]
    for index in range(int(length / step)):
        angle += generator.normal(0, 0.34)
        angle += (main_angle - angle) * 0.12
        x += math.cos(angle) * step
        y += math.sin(angle) * step
        points.append((x, y))
        if depth < 2 and generator.random() < 0.035:
            crack_line(draw, generator, x, y, angle + generator.choice([-1, 1]) * generator.uniform(0.5, 1.2),
                       length * generator.uniform(0.2, 0.45), max(1, width - 1), depth + 1)
    share = len(points)
    for index in range(share - 1):
        fade = 1 - index / share
        draw.line(points[index:index + 2], fill=int(90 + 165 * fade), width=max(1, round(width * (0.4 + 0.6 * fade))))


def wall_mask(name, length, seed, holes, cracks, runs):
    """red = water stains, green = missing plaster, blue = cracks, alpha = dirt. Whole wall, 2.7 m high.
    holes: (x m, height m, radius m), cracks: (x m, height m, direction degrees down, length m), runs: (x m, height m, width m)."""
    height_px = 1344
    scale = height_px / 2.7
    width_px = int(round(length * scale / 4) * 4)
    y, x = np.mgrid[0:height_px, 0:width_px].astype(np.float32)
    up = (height_px - y) / scale
    along = x / scale
    big = noise(width_px, height_px, seed, 2, 60, 1.15)
    fine = noise(width_px, height_px, seed + 1, 20, 400, 0.7)

    hole = np.zeros_like(x)
    for hx, hy, radius in holes:
        distance = np.hypot((along - hx), (up - hy) * 1.25) / radius
        hole = np.maximum(hole, 1.25 - distance + 0.16 * big + 0.05 * fine)
    hole = smooth(0.24, 0.27, hole)

    fine_scale = 1792 / 2.7  # the lines are drawn finer and then made smaller
    picture = Image.new("L", (round(length * fine_scale), 1792), 0)
    draw = ImageDraw.Draw(picture)
    generator = np.random.default_rng(seed + 2)
    for cx, cy, direction, crack_length in cracks:
        crack_line(draw, generator, cx * fine_scale, (2.7 - cy) * fine_scale, math.radians(direction), crack_length * fine_scale, 3)
    crack = np.asarray(picture.resize((width_px, height_px), Image.LANCZOS), np.float32) / 255

    stain = np.zeros_like(x)
    streaks = noise(width_px, height_px, seed + 3, 4, 300, 0.7, (1, 14))
    for rx, ry, run_width in runs:
        across = np.abs(along - rx + 0.03 * big) / run_width
        down = np.clip((ry - up), 0, 3)
        body = np.exp(-(across * (1 + 0.25 * down)) ** 2 * 2) * smooth(-0.02, 0.05, ry - up) * np.exp(-down * 1.0)
        stain = np.maximum(stain, body * np.clip(0.65 + 0.38 * streaks, 0, 1.3))
    damp = smooth(0.42, 0.0, up - 0.09 * big) * 0.55
    stain = np.maximum(stain, damp * (0.7 + 0.25 * fine))

    dirt = 0.10 + 0.08 * big + 0.05 * fine
    dirt += 0.42 * np.exp(-up * 5.0) + 0.18 * np.exp(-(2.7 - up) * 6)
    dirt += 0.22 * np.exp(-along * 6) + 0.22 * np.exp(-(length - along) * 6)
    dirt += 0.12 * np.clip(streaks, 0, 2) * np.exp(-(2.7 - up) * 1.6)
    save(name, np.stack([stain, hole, crack, dirt], -1))


def floor_mask():
    """6 x 7 m, top of the picture = back wall. red = oil, green = light worn way, blue = cracks, alpha = dirt."""
    scale = 200
    width_px, height_px = 1200, 1400
    y, x = np.mgrid[0:height_px, 0:width_px].astype(np.float32)
    mx, mz = x / scale - 3, y / scale - 3.5
    big = noise(width_px, height_px, 200, 2, 60, 1.15)
    fine = noise(width_px, height_px, 201, 20, 400, 0.7)
    oil = np.zeros_like(x)
    generator = np.random.default_rng(202)
    spots = [(0.35, 0.9, 0.34, 1), (0.62, 1.22, 0.16, 0.9), (-0.55, 1.9, 0.22, 0.6), (1.35, 2.3, 0.2, 0.7), (-1.5, -0.2, 0.14, 0.7),
             (0.15, 0.35, 0.10, 0.8), (1.9, 1.1, 0.13, 0.6), (-0.9, -1.7, 0.09, 0.5)]
    spots += [(generator.uniform(-2, 2), generator.uniform(-2, 3), generator.uniform(0.012, 0.045), generator.uniform(0.5, 1)) for _ in range(70)]
    spots += [(0.4 + generator.normal(0, 0.4), 1 + generator.normal(0, 0.4), generator.uniform(0.01, 0.03), 0.9) for _ in range(40)]
    for sx, sz, radius, strength in spots:
        distance = np.hypot(mx - sx, mz - sz) / radius
        value = 1.15 - distance + 0.22 * big * min(1, radius * 6) + 0.05 * fine
        ring = smooth(0.05, 0.4, value) * (0.55 + 0.45 * smooth(0.2, 0.9, value))
        oil = np.maximum(oil, ring * strength)
    way = np.exp(-((mx - 0.15 * np.sin(mz)) / 0.75) ** 2) * smooth(-3.0, -2.2, mz) * (0.6 + 0.25 * big)
    for side in (-0.72, 0.72):
        way = way - 0.35 * np.exp(-((mx - side) / 0.10) ** 2) * smooth(-0.8, 0.8, mz) * np.clip(0.7 + 0.5 * big, 0, 1.4)
    picture = Image.new("L", (width_px * 2, height_px * 2), 0)
    draw = ImageDraw.Draw(picture)
    line_generator = np.random.default_rng(203)
    for cx, cz, direction, length in ((-3, 0.6, 12, 2.4), (1.0, 2.33, 250, 1.7), (3, -1.2, 170, 1.6), (-1, -1.0, 60, 1.1), (2.0, 3.5, 262, 1.0)):
        crack_line(draw, line_generator, (cx + 3) * scale * 2, (cz + 3.5) * scale * 2, math.radians(direction), length * scale * 2, 3, 1)
    crack = np.asarray(picture.resize((width_px, height_px), Image.LANCZOS), np.float32) / 255
    border = np.minimum(np.minimum(3 - np.abs(mx), 3.5 - np.abs(mz)), 3)
    dirt = 0.16 + 0.13 * big + 0.06 * fine + 0.6 * np.exp(-border * 5.5)
    save("mask_floor", np.stack([oil, np.clip(way, 0, 1), crack, dirt], -1))


def masks():
    wall_mask("mask_back", 6.0, 210, [(5.35, 0.42, 0.42), (0.35, 1.95, 0.22)],
              [(0.9, 2.7, 75, 1.7), (4.6, 2.7, 110, 1.3), (5.2, 0.8, 250, 0.9)], [(0.55, 2.7, 0.22), (4.9, 2.7, 0.35), (3.1, 2.7, 0.12)])
    wall_mask("mask_left", 7.0, 230, [(6.45, 0.30, 0.38), (3.0, 2.35, 0.25)],
              [(1.6, 2.7, 80, 1.1), (3.05, 2.2, 95, 1.9), (6.3, 0.6, 270, 1.2)], [(3.0, 2.7, 0.35), (6.2, 2.7, 0.18), (0.4, 2.7, 0.15)])
    wall_mask("mask_right", 7.0, 250, [(0.7, 0.55, 0.36), (4.9, 1.95, 0.20), (2.3, 0.2, 0.3)],
              [(0.9, 0.9, 285, 1.6), (4.8, 2.7, 85, 1.6), (6.3, 2.7, 100, 0.8)], [(0.8, 2.7, 0.3), (4.4, 2.7, 0.16), (6.0, 2.7, 0.28)])
    wall_mask("mask_door", 6.0, 270, [(0.42, 0.35, 0.33)],
              [(1.3, 2.35, 230, 0.6), (4.7, 2.35, 310, 0.7), (0.5, 0.9, 280, 1.0)], [(0.9, 2.7, 0.2), (5.3, 2.7, 0.3)])
    # ceiling, 6 x 7 m: cracks and damp spots without a direction, read as if it were a wall 6 m long
    size = 1024
    big, fine = noise(size, size, 290, 2, 60, 1.15), noise(size, size, 291, 20, 400, 0.7)
    picture = Image.new("L", (size * 2, size * 2), 0)
    draw = ImageDraw.Draw(picture)
    generator = np.random.default_rng(292)
    for x, y, direction, length in ((0.1, 0.35, 20, 0.5), (0.98, 0.7, 200, 0.55), (0.6, 0.02, 80, 0.3)):
        crack_line(draw, generator, x * size * 2, y * size * 2, math.radians(direction), length * size * 2, 4, 1)
    crack = np.asarray(picture.resize((size, size), Image.LANCZOS), np.float32) / 255
    y, x = np.mgrid[0:size, 0:size].astype(np.float32) / size
    damp = np.zeros_like(x)
    for cx, cy, radius in ((0.03, 0.42, 0.16), (0.93, 0.08, 0.2), (0.7, 0.93, 0.12)):
        value = 1.1 - np.hypot(x - cx, y - cy) / radius + 0.2 * big
        damp = np.maximum(damp, smooth(0, 0.12, value) * 0.35 + 0.5 * smooth(0.0, 0.10, value) * smooth(0.32, 0.10, value))
    border = np.minimum(np.minimum(x, 1 - x), np.minimum(y, 1 - y)) * 6
    save("mask_ceiling", np.stack([damp, np.zeros_like(x), crack, 0.16 + 0.12 * big + 0.05 * fine + 0.3 * np.exp(-border * 5)], -1))
    floor_mask()


# ---------- printed things ----------

def font(size, bold=True, name=None):
    return ImageFont.truetype(FONTS + (name or ("arialbd.ttf" if bold else "arial.ttf")), size)


def centered(draw, box, text, size, fill, bold=True, name=None):
    face = font(size, bold, name)
    left, top, right, bottom = draw.textbbox((0, 0), text, font=face)
    x = (box[0] + box[2] - right - left) / 2
    y = (box[1] + box[3] - bottom - top) / 2
    draw.text((x, y), text, font=face, fill=fill)


def barcode(draw, x, y, width, height, seed, fill="#111111"):
    generator = np.random.default_rng(seed)
    position = x
    while position < x + width:
        bar = int(generator.integers(1, 5))
        draw.rectangle((position, y, min(x + width, position + bar - 1), y + height), fill=fill)
        position += bar + int(generator.integers(1, 5))


# name: (x, y, width, height) in pixels of labels.png (2048 x 2048), the Blender scripts read the same table from label_table.py
from label_table import LABELS, LABEL_SIZE  # noqa: E402


def labels():
    picture = Image.new("RGB", (LABEL_SIZE, LABEL_SIZE), "#808080")

    def new(name, background):
        x, y, width, height = LABELS[name]
        part = Image.new("RGB", (width, height), background)
        return part, ImageDraw.Draw(part), width, height

    def put(name, part, wear=0.12):
        x, y, width, height = LABELS[name]
        array = np.asarray(part, np.float32) / 255
        rub = noise(width, height, sum(map(ord, name)), 2, 200, 0.9)
        array = array * (1 + 0.03 * rub)[..., None]
        array = mix(array, np.array([0.62, 0.57, 0.49], np.float32), smooth(1.5, 2.6, rub) * wear * 3)
        picture.paste(Image.fromarray((np.clip(array, 0, 1) * 255).astype(np.uint8)), (x, y))

    part, draw, w, h = new("shipping", "#ece9e2")
    draw.rectangle((6, 6, w - 7, h - 7), outline="#111", width=4)
    draw.rectangle((6, 6, w - 7, 80), fill="#111")
    centered(draw, (0, 6, w, 80), "PAKKHOPP EXPRESS", 46, "#f2efe8", name="bahnschrift.ttf")
    draw.text((24, 100), "TO:", font=font(24), fill="#111")
    draw.text((84, 98), "THE GARAGE", font=font(34), fill="#111")
    draw.text((84, 140), "Hatch in the door", font=font(26, False), fill="#111")
    draw.line((6, 190, w - 7, 190), fill="#111", width=4)
    draw.text((24, 202), "FRAGILE ELECTRONICS   2.4 kg", font=font(24), fill="#111")
    barcode(draw, 30, 246, w - 60, h - 300, 5)
    centered(draw, (0, h - 46, w, h - 12), "PH 0042 7781 9034 11", 24, "#111", name="consola.ttf")
    put("shipping", part, 0.03)

    part, draw, w, h = new("fragile", "#c9361f")
    centered(draw, (0, 6, w, h * 0.62), "FRAGILE", 84, "#f5efe6", name="bahnschrift.ttf")
    centered(draw, (0, h * 0.58, w, h - 8), "HANDLE WITH CARE", 32, "#f5efe6", name="bahnschrift.ttf")
    put("fragile", part, 0.03)

    paints = [("paint_1", "#d8d3c4", "#27507a", "WANDALIN", "WALL PAINT", "white matt 10 l"),
              ("paint_2", "#e6dfcf", "#9c2f22", "ROSTFREI", "METAL PRIMER", "red brown 2.5 l"),
              ("paint_3", "#dcdccf", "#3b6b3f", "GRUNZLACK", "GLOSS PAINT", "forest green 2.5 l")]
    for name, background, accent, brand, kind, detail in paints:
        part, draw, w, h = new(name, background)
        for copy in range(2):
            left = copy * w // 2
            draw.rectangle((left, 40, left + w // 2, 126), fill=accent)
            centered(draw, (left, 40, left + w // 2, 126), brand, 58, "#f4f1e8", name="bahnschrift.ttf")
            centered(draw, (left, 136, left + w // 2, 180), kind, 36, "#22252a")
            centered(draw, (left, 184, left + w // 2, 220), detail, 26, "#22252a", False)
            draw.ellipse((left + 24, 150, left + 90, 216), fill=accent)
        draw.rectangle((0, 0, w, 16), fill=accent)
        draw.rectangle((0, h - 16, w, h), fill=accent)
        put(name, part, 0.14)

    part, draw, w, h = new("box_fan", "#e8e4da")
    draw.rectangle((0, 0, w, 110), fill="#1f3f63")
    centered(draw, (0, 0, w, 110), "WINDIG", 84, "#f0ede4", name="bahnschrift.ttf")
    for radius in range(30, 130, 14):
        draw.ellipse((w / 2 - radius, 250 - radius, w / 2 + radius, 250 + radius), outline="#1f3f63", width=4)
    centered(draw, (0, h - 90, w, h - 10), "TABLE FAN 40 W", 38, "#1f3f63")
    put("box_fan", part)

    part, draw, w, h = new("box_moving", "#a98055")
    centered(draw, (0, 30, w, 190), "MOVE EASY", 88, "#4a2f1a", name="bahnschrift.ttf")
    centered(draw, (0, 190, w, 260), "CHRISTMAS STUFF", 40, "#1d2a55", name="ariali.ttf")
    for index in range(3):
        left = w / 2 - 150 + index * 110
        draw.polygon([(left, 340), (left + 40, 290), (left + 80, 340)], fill="#4a2f1a")
        draw.rectangle((left + 28, 340, left + 52, 390), fill="#4a2f1a")
    put("box_moving", part, 0.0)

    part, draw, w, h = new("crate", "#8a6641")
    centered(draw, (0, 0, w, h * 0.6), "NOVA PARTS", 80, "#2a1c10", name="bahnschrift.ttf")
    centered(draw, (0, h * 0.55, w, h), "LOT 17 - THIS SIDE UP", 34, "#2a1c10", name="bahnschrift.ttf")
    put("crate", part, 0.0)

    part, draw, w, h = new("warning", "#e2b714")
    draw.polygon([(w / 2, 24), (w - 40, h - 80), (40, h - 80)], fill="#141414")
    draw.polygon([(w / 2, 60), (w - 74, h - 98), (74, h - 98)], fill="#e2b714")
    bolt = [(0.54, 0.28), (0.40, 0.54), (0.49, 0.54), (0.44, 0.74), (0.62, 0.46), (0.52, 0.46), (0.60, 0.28)]
    draw.polygon([(px * w, py * h) for px, py in bolt], fill="#141414")
    centered(draw, (0, h - 76, w, h - 8), "400 V", 48, "#141414", name="bahnschrift.ttf")
    put("warning", part, 0.05)

    part, draw, w, h = new("fuses", "#dedbd2")
    for index in range(12):
        left = index * w / 12
        draw.rectangle((left + 4, 6, left + w / 12 - 4, h - 7), outline="#333", width=2)
        centered(draw, (left, 0, left + w / 12, h * 0.55), f"F{index + 1}", 26, "#222")
        centered(draw, (left, h * 0.45, left + w / 12, h), "B16", 20, "#444", False)
    put("fuses", part, 0.03)

    part, draw, w, h = new("thermometer", "#e9e4d6")
    top, bottom = 90, h - 150
    centered(draw, (0, 14, w, 70), "°C", 48, "#222")
    for degree in range(0, 61):
        y = bottom - (bottom - top) * degree / 60
        length = 46 if degree % 10 == 0 else 30 if degree % 5 == 0 else 18
        for direction in (-1, 1):
            start = w / 2 + direction * 26
            draw.line((start, y, start + direction * length, y), fill="#b3261b" if degree >= 40 else "#222", width=3)
        if degree % 10 == 0:
            face = font(34)
            draw.text((w / 2 + 80, y - 20), str(degree), font=face, fill="#b3261b" if degree >= 40 else "#222")
            text = str(degree)
            draw.text((w / 2 - 80 - draw.textlength(text, font=face), y - 20), text, font=face, fill="#b3261b" if degree >= 40 else "#222")
    centered(draw, (0, h - 60, w, h - 14), "GRADUS", 30, "#555", name="bahnschrift.ttf")
    put("thermometer", part, 0.04)

    part, draw, w, h = new("gauge", "#ece8dc")
    center = (w / 2, h / 2)
    for index in range(41):
        angle = math.radians(135 + 270 * index / 40)
        inner = 0.36 if index % 5 == 0 else 0.40
        draw.line([(center[0] + math.cos(angle) * w * r, center[1] + math.sin(angle) * w * r) for r in (inner, 0.45)], fill="#222", width=4 if index % 5 == 0 else 2)
        if index % 10 == 0:
            centered(draw, (center[0] + math.cos(angle) * w * 0.28 - 20, center[1] + math.sin(angle) * w * 0.28 - 20,
                            center[0] + math.cos(angle) * w * 0.28 + 20, center[1] + math.sin(angle) * w * 0.28 + 20), str(index // 5), 28, "#222")
    centered(draw, (0, h * 0.66, w, h * 0.76), "bar", 24, "#222")
    put("gauge", part, 0.0)

    part, draw, w, h = new("toolbox", "#8d1f1a")
    centered(draw, (0, 0, w, h), "SCHRAUBOLD", 74, "#eee6d8", name="bahnschrift.ttf")
    put("toolbox", part, 0.05)

    part, draw, w, h = new("cooler", "#20262b")
    centered(draw, (0, 0, w, h * 0.6), "GLACIUS", 76, "#dfe7ea", name="bahnschrift.ttf")
    centered(draw, (0, h * 0.55, w, h), "LIQUID COOLING UNIT 12 kW", 30, "#8fd0d8", name="bahnschrift.ttf")
    put("cooler", part, 0.0)

    part, draw, w, h = new("poster", "#1d3a45")
    draw.rectangle((24, 24, w - 25, h - 25), outline="#d9cba3", width=6)
    draw.ellipse((w * 0.2, h * 0.16, w * 0.8, h * 0.16 + w * 0.6), fill="#d98a3d")
    for index in range(6):
        y = h * 0.16 + w * 0.6 - 20 - index * 26
        draw.rectangle((w * 0.15, y, w * 0.85, y + 5 + 2 * (5 - index)), fill="#1d3a45")
    points = [(24, h * 0.70), (w * 0.25, h * 0.48), (w * 0.42, h * 0.60), (w * 0.62, h * 0.42), (w * 0.82, h * 0.58), (w - 25, h * 0.52), (w - 25, h * 0.78), (24, h * 0.78)]
    draw.polygon(points, fill="#12262e")
    centered(draw, (0, h * 0.78, w, h * 0.88), "MOUNT SILICON", 58, "#d9cba3", name="bahnschrift.ttf")
    centered(draw, (0, h * 0.87, w, h * 0.94), "VISIT THE VALLEY 1984", 28, "#d9cba3", name="bahnschrift.ttf")
    put("poster", part, 0.08)

    part, draw, w, h = new("calendar", "#efece4")
    draw.rectangle((0, 0, w, h * 0.42), fill="#4d6b52")
    draw.polygon([(0, h * 0.42), (w * 0.3, h * 0.15), (w * 0.55, h * 0.36), (w * 0.75, h * 0.2), (w, h * 0.42)], fill="#2f4635")
    centered(draw, (0, h * 0.43, w, h * 0.52), "OCTOBER", 44, "#a02c20", name="bahnschrift.ttf")
    for index in range(31):
        column, row = (index + 3) % 7, (index + 3) // 7
        cx, cy = w * (0.09 + column * 0.137), h * (0.58 + row * 0.083)
        centered(draw, (cx - 20, cy - 16, cx + 20, cy + 16), str(index + 1), 28, "#a02c20" if column == 6 else "#222", False)
        if index < 16:
            draw.line((cx - 16, cy - 14, cx + 16, cy + 14), fill="#1c3d8f", width=3)
    put("calendar", part, 0.03)

    part, draw, w, h = new("led", "#0b0c0e")
    centered(draw, (0, 0, w, h), "PARAMETERS OF YOUR LARGEST MODEL", 40, "#8d9196", name="bahnschrift.ttf")
    put("led", part, 0.0)

    part, draw, w, h = new("licence", "#e9e6da")
    draw.rectangle((4, 4, w - 5, h - 5), outline="#111", width=4)
    centered(draw, (0, 0, w, h), "T-YAI 175", 92, "#14161c", name="bahnschrift.ttf")
    put("licence", part, 0.1)

    part, draw, w, h = new("sign_server", "#e4e6e6")
    draw.rectangle((0, 0, w, h * 0.42), fill="#1f4f86")
    centered(draw, (0, 0, w, h * 0.40), "SERVER AREA", 58, "#f2f2ee", name="bahnschrift.ttf")
    centered(draw, (0, h * 0.44, w, h * 0.70), "KEEP THE AIR WAYS CLEAR", 30, "#20262e", name="bahnschrift.ttf")
    centered(draw, (0, h * 0.70, w, h * 0.94), "NO LIQUIDS", 34, "#a0261c", name="bahnschrift.ttf")
    put("sign_server", part, 0.05)

    part, draw, w, h = new("sign_extinguisher", "#b3221a")
    draw.rectangle((6, 6, w - 7, h - 7), outline="#f0ece6", width=5)
    draw.rounded_rectangle((w * 0.34, h * 0.34, w * 0.62, h * 0.86), 16, fill="#f0ece6")
    draw.rectangle((w * 0.43, h * 0.24, w * 0.53, h * 0.35), fill="#f0ece6")
    draw.polygon([(w * 0.36, h * 0.17), (w * 0.66, h * 0.13), (w * 0.66, h * 0.19), (w * 0.36, h * 0.25)], fill="#f0ece6")
    draw.line([(w * 0.46, h * 0.27), (w * 0.28, h * 0.30), (w * 0.24, h * 0.48), (w * 0.25, h * 0.66)], fill="#f0ece6", width=9, joint="curve")
    put("sign_extinguisher", part, 0.05)

    part, draw, w, h = new("plan", "#e6e2d6")
    centered(draw, (0, 10, w, 60), "FUSE PLAN", 36, "#1d2430", name="bahnschrift.ttf")
    rows = ["Main lamp", "Desk", "Workbench left", "Rack right", "Rack right", "Door", "Cooling", "Cooling", "Free", "Do not touch!", "???", "Radio"]
    for index, text in enumerate(rows):
        y = 70 + index * 31
        draw.line((16, y, w - 16, y), fill="#555", width=2)
        draw.text((24, y + 3), f"F{index + 1}", font=font(22), fill="#222")
        draw.text((90, y - 5), text, font=font(24, True, "segoepr.ttf" if os.path.exists(FONTS + "segoepr.ttf") else None), fill="#a0261c" if "not" in text else "#1c3d8f")
    draw.line((78, 70, 78, 70 + 12 * 31), fill="#555", width=2)
    put("plan", part, 0.05)

    save("labels", np.asarray(picture, np.float32) / 255)
    save("keyboard", np.asarray(keyboard(), np.float32) / 255)


def keyboard():
    """Printed letters, black background with light letters, same positions as the keys in Blender."""
    from label_table import KEYS, KEYBOARD_SIZE
    scale = 1024 / KEYBOARD_SIZE[0]
    picture = Image.new("RGB", (1024, 384), "#000000")
    draw = ImageDraw.Draw(picture)
    for text, x, y, width, depth in KEYS:
        if not text:
            continue
        size = 19 if len(text) == 1 else 11
        left, top = x * scale + 6, y * scale + (3 if len(text) == 1 else 6)
        draw.text((left, top), text, font=font(size, False), fill="#ffffff")
    return picture


# ---------- cleaner masks for the bigger garages ----------

def clean_wall_mask(name, length, height, seed, cracks=(), runs=(), dirtiness=0.5):
    """Wall without holes, the same channels as wall_mask. Smaller, because there are no fine edges of plaster."""
    scale = 256
    height_px, width_px = round(height * scale), round(length * scale)
    y, x = np.mgrid[0:height_px, 0:width_px].astype(np.float32)
    up, along = (height_px - y) / scale, x / scale
    big, fine = noise(width_px, height_px, seed, 2, 60, 1.15), noise(width_px, height_px, seed + 1, 20, 400, 0.7)
    picture = Image.new("L", (width_px * 3, height_px * 3), 0)
    draw = ImageDraw.Draw(picture)
    generator = np.random.default_rng(seed + 2)
    for cx, cy, direction, crack_length in cracks:
        crack_line(draw, generator, cx * scale * 3, (height - cy) * scale * 3, math.radians(direction), crack_length * scale * 3, 3)
    crack = np.asarray(picture.resize((width_px, height_px), Image.LANCZOS), np.float32) / 255
    streaks = noise(width_px, height_px, seed + 3, 4, 300, 0.7, (1, 14))
    stain = np.zeros_like(x)
    for rx, ry, run_width in runs:
        across = np.abs(along - rx + 0.03 * big) / run_width
        down = np.clip(ry - up, 0, 3)
        body = np.exp(-(across * (1 + 0.25 * down)) ** 2 * 2) * smooth(-0.02, 0.05, ry - up) * np.exp(-down * 1.3)
        stain = np.maximum(stain, body * np.clip(0.55 + 0.38 * streaks, 0, 1.2) * 0.7)
    stain = np.maximum(stain, smooth(0.25, 0.0, up - 0.05 * big) * 0.3 * dirtiness)
    dirt = 0.08 + 0.06 * big + 0.03 * fine + 0.42 * np.exp(-up * 6.0) + 0.14 * np.exp(-(height - up) * 7)
    dirt += 0.16 * np.exp(-along * 7) + 0.16 * np.exp(-(length - along) * 7) + 0.08 * np.clip(streaks, 0, 2) * np.exp(-(height - up) * 1.6)
    save(name, np.stack([stain, np.zeros_like(x), crack, dirt * dirtiness * 1.6], -1))


def clean_floor_mask(name, width, depth, seed, spots, cracks, dirtiness, ways):
    """Like floor_mask, top of the picture = back wall. spots: (x, z, radius, strength), ways: (x1, z1, x2, z2, half width)."""
    scale = 128
    width_px, height_px = round(width * scale), round(depth * scale)
    y, x = np.mgrid[0:height_px, 0:width_px].astype(np.float32)
    mx, mz = x / scale - width / 2, y / scale - depth / 2
    big, fine = noise(width_px, height_px, seed, 2, 60, 1.15), noise(width_px, height_px, seed + 1, 20, 400, 0.7)
    oil = np.zeros_like(x)
    for sx, sz, radius, strength in spots:
        value = 1.15 - np.hypot(mx - sx, mz - sz) / radius + 0.22 * big * min(1, radius * 6) + 0.05 * fine
        oil = np.maximum(oil, smooth(0.05, 0.4, value) * (0.55 + 0.45 * smooth(0.2, 0.9, value)) * strength)
    way = np.zeros_like(x)
    for x1, z1, x2, z2, half in ways:
        t = np.clip(((mx - x1) * (x2 - x1) + (mz - z1) * (z2 - z1)) / ((x2 - x1) ** 2 + (z2 - z1) ** 2), 0, 1)
        distance = np.hypot(mx - x1 - t * (x2 - x1), mz - z1 - t * (z2 - z1))
        way = np.maximum(way, np.exp(-(distance / half) ** 2) * (0.6 + 0.25 * big))
    picture = Image.new("L", (width_px * 3, height_px * 3), 0)
    draw = ImageDraw.Draw(picture)
    generator = np.random.default_rng(seed + 3)
    for cx, cz, direction, length in cracks:
        crack_line(draw, generator, (cx + width / 2) * scale * 3, (cz + depth / 2) * scale * 3, math.radians(direction), length * scale * 3, 3, 1)
    crack = np.asarray(picture.resize((width_px, height_px), Image.LANCZOS), np.float32) / 255
    border = np.minimum(width / 2 - np.abs(mx), depth / 2 - np.abs(mz))
    dirt = (0.16 + 0.13 * big + 0.06 * fine + 0.6 * np.exp(-border * 5.5)) * dirtiness
    save(name, np.stack([oil, np.clip(way, 0, 1), crack, dirt], -1))


def clean_ceiling_mask(name, seed, cracks, dirtiness):
    size = 768
    big, fine = noise(size, size, seed, 2, 60, 1.15), noise(size, size, seed + 1, 20, 400, 0.7)
    picture = Image.new("L", (size * 3, size * 3), 0)
    draw = ImageDraw.Draw(picture)
    generator = np.random.default_rng(seed + 2)
    for x, y, direction, length in cracks:
        crack_line(draw, generator, x * size * 3, y * size * 3, math.radians(direction), length * size * 3, 4, 1)
    crack = np.asarray(picture.resize((size, size), Image.LANCZOS), np.float32) / 255
    y, x = np.mgrid[0:size, 0:size].astype(np.float32) / size
    border = np.minimum(np.minimum(x, 1 - x), np.minimum(y, 1 - y)) * 8
    save(name, np.stack([np.zeros_like(x), np.zeros_like(x), crack, (0.14 + 0.10 * big + 0.04 * fine + 0.25 * np.exp(-border * 5)) * dirtiness], -1))


def garage_masks():
    """Masks of garage_2 (8 x 8 x 2.9 m) and garage_3 (10 x 9 x 3.2 m). garage_1 uses the masks from masks()."""
    clean_wall_mask("garage_2/mask_back", 8.0, 2.9, 310, [(2.0, 2.9, 80, 0.9)], [(7.6, 2.9, 0.25)], 0.7)
    clean_wall_mask("garage_2/mask_left", 8.0, 2.9, 320, [(4.2, 2.9, 100, 0.7)], [(1.0, 2.9, 0.2)], 0.7)
    clean_wall_mask("garage_2/mask_right", 8.0, 2.9, 330, [(6.6, 2.9, 95, 1.1)], [(0.3, 2.9, 0.25), (5.2, 2.9, 0.15)], 0.7)
    clean_wall_mask("garage_2/mask_door", 8.0, 2.9, 340, [(6.35, 2.35, 310, 0.5)], [(1.0, 2.9, 0.2)], 0.7)
    clean_ceiling_mask("garage_2/mask_ceiling", 350, [(0.05, 0.30, 10, 0.35), (0.80, 0.98, 250, 0.3)], 0.8)
    generator = np.random.default_rng(362)
    spots = [(0.4, 2.2, 0.26, 0.8), (0.75, 2.55, 0.12, 0.7), (-0.5, 1.5, 0.13, 0.6), (1.7, 0.9, 0.10, 0.6)]
    spots += [(generator.uniform(-2.6, 2.6), generator.uniform(-1, 3.5), generator.uniform(0.010, 0.030), generator.uniform(0.4, 0.9)) for _ in range(34)]
    clean_floor_mask("garage_2/mask_floor", 8.0, 8.0, 360, spots, [(-4.0, 0.9, 10, 1.6), (4.0, 2.9, 190, 1.3)], 0.75,
                     [(0.2, -2.6, -0.8, 3.4, 0.8), (0.2, -1.6, 2.6, -1.3, 0.6), (0.0, -1.8, -2.8, -1.8, 0.6)])
    clean_wall_mask("garage_3/mask_back", 10.0, 3.2, 410, [], [], 0.45)
    clean_wall_mask("garage_3/mask_left", 9.0, 3.2, 420, [(3.6, 3.2, 95, 0.5)], [], 0.45)
    clean_wall_mask("garage_3/mask_right", 9.0, 3.2, 430, [], [(8.0, 3.2, 0.2)], 0.45)
    clean_wall_mask("garage_3/mask_door", 10.0, 3.2, 440, [], [], 0.45)
    clean_ceiling_mask("garage_3/mask_ceiling", 450, [(0.95, 0.80, 200, 0.25)], 0.55)
    generator = np.random.default_rng(462)
    spots = [(-1.9, 2.6, 0.12, 0.5)]
    spots += [(generator.uniform(-3, 3), generator.uniform(-2, 4), generator.uniform(0.008, 0.020), generator.uniform(0.3, 0.7)) for _ in range(18)]
    clean_floor_mask("garage_3/mask_floor", 10.0, 9.0, 460, spots, [], 0.55,
                     [(-1.4, 3.6, -1.6, -2.8, 0.7), (-3.6, -2.6, -3.6, 1.2, 0.5), (-1.6, -2.4, 3.4, -2.2, 0.6)])


ALL = [plaster, brick, concrete, wood_desk, wood_rough, metal_paint, metal_bare, rust, cardboard, rubber, plastic, fabric, grime, masks, garage_masks, labels]

if __name__ == "__main__":
    wanted = sys.argv[1:]
    for function in ALL:
        if not wanted or function.__name__ in wanted:
            function()
