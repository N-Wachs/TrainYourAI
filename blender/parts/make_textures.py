"""Creates all shared textures of the PC parts. Run with a normal Python: python make_textures.py <output folder>"""
import json
import math
import os
import random
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

import layout as L

OUT = sys.argv[1]
os.makedirs(OUT, exist_ok=True)
FONTS = "C:/Windows/Fonts/"
rng = np.random.default_rng(7)
random.seed(7)


def noise(size, low, high, stretch=(1, 1)):
    """Tileable noise with frequencies between low and high (cycles per picture), 0..1 with middle 0.5."""
    fy = np.fft.fftfreq(size)[:, None] * size * stretch[1]
    fx = np.fft.fftfreq(size)[None, :] * size * stretch[0]
    f = np.sqrt(fx * fx + fy * fy)
    band = np.exp(-(f / high) ** 2) * (1 - np.exp(-(f / max(low, 1e-3)) ** 2))
    spectrum = np.fft.fft2(rng.standard_normal((size, size))) * band
    result = np.real(np.fft.ifft2(spectrum))
    return np.clip(0.5 + result / (result.std() * 6), 0, 1)


def normal_from(height, strength):
    dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * strength
    dy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * strength
    n = np.dstack([-dx, dy, np.ones_like(height)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    return n * 0.5 + 0.5


def save(name, array):
    if isinstance(array, np.ndarray):
        array = Image.fromarray((np.clip(array, 0, 1) * 255 + 0.5).astype(np.uint8))
    array.save(os.path.join(OUT, name + ".png"), optimize=True)
    print(name, array.size, os.path.getsize(os.path.join(OUT, name + ".png")) // 1024, "KB")


def orm(rough, metal=None, ao=None):
    return np.dstack([np.ones_like(rough) if ao is None else ao, rough, np.zeros_like(rough) if metal is None else metal])


def lerp(a, b, t):
    return a + (b - a) * t


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def colour(hex_text):
    return np.array([int(hex_text[i:i + 2], 16) / 255 for i in (0, 2, 4)])


def scratches(size, count, length, width=1, curve=0.3):
    image = Image.new("L", (size, size), 0)
    draw = ImageDraw.Draw(image)
    for _ in range(count):
        x, y = random.random() * size, random.random() * size
        angle = random.random() * math.tau
        points = []
        for _ in range(12):
            points.append((x, y))
            x += math.cos(angle) * length / 12
            y += math.sin(angle) * length / 12
            angle += random.uniform(-curve, curve) * 0.2
        shade = random.randint(50, 220)
        for ox in (-size, 0, size):
            for oy in (-size, 0, size):
                draw.line([(px + ox, py + oy) for px, py in points], fill=shade, width=width)
    return np.asarray(image) / 255.0


# ---------------------------------------------------------------- simple surfaces

def surfaces():
    s = 1024
    # Fine leather-like grain of injection moulded plastic
    grain = noise(s, 40, 130)
    grain = smooth(0.35, 0.65, grain)
    save("plastic_normal", normal_from(grain, 0.55))
    wear = noise(s, 1, 6)
    fine = scratches(s, 160, 160)
    dust = noise(s, 100, 500) ** 3
    rough = 0.5 + (grain - 0.5) * 0.10 + (wear - 0.5) * 0.12 - fine * 0.10 + dust * 0.10
    save("plastic_orm", orm(rough))

    # Powder coated sheet metal
    peel = noise(s, 60, 190)
    save("paint_normal", normal_from(peel, 0.9))
    rough = 0.5 + (peel - 0.5) * 0.12 + (noise(s, 1, 5) - 0.5) * 0.10 - scratches(s, 60, 220) * 0.12
    save("paint_orm", orm(rough))

    # Brushed metal, lines run along U
    lines = noise(s, 1, 420, (40, 1)) * 0.6 + noise(s, 1, 200, (12, 1)) * 0.4
    save("brushed_normal", normal_from(lines, 1.1))
    rough = 0.5 + (lines - 0.5) * 0.65 + (noise(s, 1, 5) - 0.5) * 0.25 - scratches(s, 30, 200) * 0.1
    save("brushed_orm", orm(rough))

    # Galvanised steel: crystals of zinc
    count = 420
    px, py = rng.random(count) * s, rng.random(count) * s
    shade = rng.random(count)
    yy, xx = np.mgrid[0:s, 0:s].astype(np.float32)
    warp = 26
    xx = xx + (noise(s, 4, 30) - 0.5) * warp * 3
    yy = yy + (noise(s, 4, 30) - 0.5) * warp * 3
    best = np.full((s, s), 1e9, np.float32)
    crystal = np.zeros((s, s), np.float32)
    for i in range(count):
        dx = np.abs(xx - px[i])
        dx = np.minimum(dx, s - dx)
        dy = np.abs(yy - py[i])
        dy = np.minimum(dy, s - dy)
        d = dx * dx + dy * dy
        nearer = d < best
        best = np.where(nearer, d, best)
        crystal = np.where(nearer, shade[i], crystal)
    stain = noise(s, 1, 6)
    marks = scratches(s, 90, 260)
    value = 0.70 + (crystal - 0.5) * 0.045 + (stain - 0.5) * 0.08 + (noise(s, 100, 500) - 0.5) * 0.05 + marks * 0.05
    save("steel_albedo", np.dstack([value * 0.985, value, value * 1.005]))
    save("steel_orm", orm(0.46 + (crystal - 0.5) * 0.05 + (stain - 0.5) * 0.16 - marks * 0.12))

    # Yellowed plastic of an old office PC: uneven yellowing, dirt, scratches
    yellow = noise(s, 1, 3)
    dirt = smooth(0.35, 1.0, noise(s, 1, 9)) * 0.20 + smooth(0.62, 0.95, noise(s, 60, 300)) * 0.5
    base = lerp(colour("cbc4b0")[None, None], colour("bcac88")[None, None], yellow[..., None])
    base = lerp(base, colour("5d4e37")[None, None], (dirt * 0.42)[..., None])
    marks = scratches(s, 110, 180)
    base = lerp(base, colour("6b5d45")[None, None], (marks * 0.35)[..., None])
    bright = scratches(s, 60, 120)
    base = lerp(base, colour("ded5ba")[None, None], (bright * 0.4)[..., None])
    save("old_plastic_albedo", base)
    save("old_plastic_normal", normal_from(smooth(0.35, 0.65, noise(s, 130, 420)), 0.35))
    save("old_plastic_orm", orm(0.55 + (yellow - 0.5) * 0.12 + dirt * 0.25 + marks * 0.1))


# ---------------------------------------------------------------- woven sleeve, holes, radiator

def patterns():
    s = 512
    yy, xx = np.mgrid[0:s, 0:s] / s
    n = 8
    a = (xx + yy) * n
    b = (xx - yy) * n
    ha = np.abs(np.sin(a * math.pi))
    hb = np.abs(np.sin(b * math.pi))
    over = (np.floor(a) + np.floor(b)) % 2
    height = np.where(over > 0.5, 0.55 + 0.45 * ha, 0.55 * hb)
    threads = 0.5 + 0.5 * np.sin(np.where(over > 0.5, b, a) * math.tau * 4)
    height = height * 0.9 + threads * 0.1
    save("sleeve_normal", normal_from(height, 5))
    save("sleeve_albedo", np.dstack([0.45 + 0.55 * height] * 3))

    # Sheet metal with holes (alpha). One picture shows 8 x 8 round holes or a honeycomb.
    def holes(name, centres, inside, bevel):
        best = np.full((s, s), 1e9)
        for cx, cy in centres:
            for ox in (-1, 0, 1):
                for oy in (-1, 0, 1):
                    best = np.minimum(best, inside(xx - cx - ox, yy - cy - oy))
        alpha = np.clip(0.5 + best * s * 0.5, 0, 1)
        rim = np.clip(best / bevel, 0, 1)
        shade = 0.45 + 0.55 * rim
        save(name + "_albedo", np.dstack([shade, shade, shade, alpha]))
        save(name + "_normal", normal_from(np.sqrt(np.clip(1 - (1 - rim) ** 2, 0, 1)), 3))

    count = 8
    centres = [((i + 0.5 * (j % 2) + 0.25) / count, (j + 0.5) / count) for i in range(count) for j in range(count)]
    holes("holes_round", centres, lambda x, y: np.sqrt(x * x + y * y) - 0.36 / count, 0.10 / count)
    # Honeycomb: 6 columns and rows with the distance 1/6, slightly stretched in Y (1.0 instead of 0.866)
    count = 6

    def hexagon(x, y):
        x, y = np.abs(x) * count, np.abs(y) * count * 0.8660254 * 1.1547
        y = y * 0.8660254
        return (np.maximum(x, x * 0.5 + y * 0.8660254) - 0.435) / count

    centres = [((i + 0.5 * (j % 2) + 0.25) / count, (j + 0.5) / count) for i in range(count) for j in range(count)]
    holes("holes_hex", centres, hexagon, 0.05 / count)

    # Core of a radiator: flat tubes and folded fins between them. One picture = 4 tubes, 24 folds
    rows = 4
    v = (yy * rows) % 1
    tube = (np.abs(v - 0.5) > 0.40).astype(float)
    fold = np.abs(((xx * 24 + np.where(np.floor(yy * rows) % 2 > 0, 0.5, 0)) % 1) * 2 - 1)
    slant = np.abs(((xx * 24 + v * 0.5) % 1) * 2 - 1)
    fin = np.clip(1 - np.abs(slant - 0.5) * 5, 0, 1)
    shade = np.where(tube > 0, 0.85, 0.10 + 0.75 * fin)
    save("radiator_albedo", np.dstack([shade] * 3))
    save("radiator_normal", normal_from(np.where(tube > 0, 1.0, fin * 0.6), 2.5))


# ---------------------------------------------------------------- circuit board

def circuit_board():
    final = 2048
    s = final * 2
    k = s / 305.0       # pixels per millimetre
    copper = Image.new("L", (s, s), 0)
    pads = Image.new("L", (s, s), 0)
    silk = Image.new("L", (s, s), 0)
    vias = Image.new("L", (s, s), 0)
    pour = Image.new("L", (s, s), 0)
    dc, dp, ds, dv, du = (ImageDraw.Draw(i) for i in (copper, pads, silk, vias, pour))

    def P(z, y):
        return z * k, y * k

    def via(z, y, r=0.32):
        x, yy = P(z, y)
        dv.ellipse([x - r * k, yy - r * k, x + r * k, yy + r * k], fill=150)
        dv.ellipse([x - r * k * 0.45, yy - r * k * 0.45, x + r * k * 0.45, yy + r * k * 0.45], fill=255)

    def trace(points, width=0.18, shade=200, ends=True):
        dc.line([P(*p) for p in points], fill=shade, width=max(2, round(width * k)), joint="curve")
        if ends:
            via(*points[0])
            via(*points[-1])

    def bent(z0, y0, z1, y1, first="z"):
        """Connection with 45 degree corners."""
        dz, dy = z1 - z0, y1 - y0
        diag = min(abs(dz), abs(dy))
        sz, sy = math.copysign(1, dz), math.copysign(1, dy)
        if abs(dz) > abs(dy):
            straight = (abs(dz) - diag) * (0.5 if first == "z" else 0.2)
            return [(z0, y0), (z0 + sz * straight, y0), (z0 + sz * (straight + diag), y1), (z1, y1)]
        straight = (abs(dy) - diag) * (0.5 if first == "z" else 0.2)
        return [(z0, y0), (z0, y0 + sy * straight), (z1, y0 + sy * (straight + diag)), (z1, y1)]

    def rect(draw, z0, y0, z1, y1, **style):
        x0, a = P(min(z0, z1), min(y0, y1))
        x1, b = P(max(z0, z1), max(y0, y1))
        draw.rectangle([x0, a, x1, b], **style)

    fonts = {}

    def text(z, y, value, size=1.7, turn=0):
        key = round(size * k)
        font = fonts.setdefault(key, ImageFont.truetype(FONTS + "consolab.ttf", key))
        box = font.getbbox(value)
        img = Image.new("L", (box[2] + 4, box[3] + 4), 0)
        ImageDraw.Draw(img).text((2, 0), value, font=font, fill=235)
        if turn:
            img = img.rotate(turn, expand=True)
        silk.paste(255, [int(z * k), int(y * k)] + [int(z * k) + img.size[0], int(y * k) + img.size[1]], img)

    # Large copper areas with soft borders
    for _ in range(46):
        z, y = random.uniform(-5, 300), random.uniform(-5, 300)
        w, h = random.uniform(8, 45), random.uniform(8, 45)
        c = random.uniform(1, 6)
        points = [(z + c, y), (z + w - c, y), (z + w, y + c), (z + w, y + h - c), (z + w - c, y + h), (z + c, y + h), (z, y + h - c), (z, y + c)]
        du.polygon([P(*p) for p in points], fill=random.choice([0, 90, 160, 255]))

    cz, cy = L.CPU_Z * 1000, -L.CPU_Y * 1000
    # Memory lanes: CPU to the RAM slots, with length matching waves
    for i in range(64):
        y0 = cy - 21 + i * 0.66
        y1 = 12 + i * 1.95
        z_end = 186 + random.choice([0, 9.5, 19, 28.5])
        p = bent(cz + 24, y0, z_end, y1)
        if i % 3 == 0:
            z_a, y_a = p[0]
            wave = [(z_a, y_a)]
            for step in range(9):
                z_b = z_a + 2 + step * 0.9
                wave += [(z_b, y_a), (z_b, y_a + 0.45), (z_b + 0.45, y_a + 0.45), (z_b + 0.45, y_a)]
            p = wave + p[1:]
        trace(p, 0.17)
    # PCI Express lanes: pairs from the CPU and the chipset to the slots
    for slot in range(4):
        sy = -L.SLOT_Y[slot] * 1000
        for lane in range(16):
            z_t = 54 + lane * 5
            for pair in (0, 0.42):
                if slot == 0:
                    trace(bent(cz - 20 + lane * 2.6 + pair, cy + 24, z_t + pair, sy - 4), 0.18)
                else:
                    trace([(z_t + pair, sy - 36.5), (z_t + pair, sy - 24), (z_t + pair + 1.2, sy - 22.8), (z_t + pair + 1.2, sy - 4)], 0.18)
    hz, hy = L.CHIPSET_Z * 1000, -L.CHIPSET_Y * 1000
    for i in range(22):
        trace(bent(cz + 6 + i * 0.7, cy + 25, hz - 12 + i * 1.0, hy - 15, "y"), 0.17)
        trace(bent(hz + 13, hy - 12 + i * 1.1, 228, 186 + i * 2.2), 0.17)
        trace(bent(hz - 13, hy - 10 + i * 0.9, 150 - (i % 5) * 1.5, 190 + i * 4.6), 0.17)
        trace(bent(hz - 9 + i * 0.8, hy + 14, 20 + i * 9.5, 291 - (i % 3) * 1.4), 0.17)
    for i in range(26):
        trace(bent(4 + (i % 4) * 0.8, 20 + i * 5.1, cz - 26, cy - 20 + i * 1.5), 0.2)
    # Strip without a board (z above 244 mm): dense area for graphics cards and memory
    for i in range(150):
        z, y = random.uniform(246, 300), random.uniform(3, 300)
        trace(bent(z, y, min(302, max(246, z + random.uniform(-26, 26))), min(302, max(2, y + random.uniform(-30, 30)))), 0.2)
    # Small random connections everywhere
    for _ in range(1500):
        z, y = random.uniform(4, 301), random.uniform(4, 301)
        z1, y1 = z + random.uniform(-9, 9), y + random.uniform(-9, 9)
        trace(bent(z, y, z1, y1), random.choice([0.15, 0.2, 0.3]), random.choice([150, 180, 200]), random.random() < 0.7)
    for _ in range(3800):
        via(random.uniform(2, 303), random.uniform(2, 303), random.choice([0.22, 0.28, 0.34]))

    # Footprints of tiny components with pads, outline and name
    number = 1
    occupied = []

    def footprint(z, y, w, h, name, turned):
        nonlocal number
        pw, ph = (w * 0.28, h) if not turned else (w, h * 0.28)
        rect(dp, z - w / 2, y - h / 2, z - w / 2 + pw, y - h / 2 + ph, fill=255)
        rect(dp, z + w / 2 - pw, y + h / 2 - ph, z + w / 2, y + h / 2, fill=255)
        if random.random() < 0.5:
            rect(ds, z - w / 2 - 0.35, y - h / 2 - 0.35, z + w / 2 + 0.35, y + h / 2 + 0.35, outline=200, width=round(0.13 * k))
        if random.random() < 0.55:
            text(z - w / 2, y + h / 2 + 0.45, f"{name}{number}", 1.15)
        number += 1

    for _ in range(900):
        z, y = random.uniform(5, 300), random.uniform(5, 300)
        if any(abs(z - a) < 4 and abs(y - b) < 3 for a, b in occupied):
            continue
        occupied.append((z, y))
        turned = random.random() < 0.4
        w, h = random.choice([(1.6, 0.8), (1.0, 0.5), (2.0, 1.25)])
        if turned:
            w, h = h, w
        footprint(z, y, w, h, random.choice("RRRCCCLDQ"), turned)

    # Outlines and names of the big components
    def frame(z0, y0, z1, y1, name, size=2.2, at=None):
        rect(ds, z0, y0, z1, y1, outline=225, width=round(0.2 * k))
        if name:
            a, b = at or (z0, y1 + 0.6)
            text(a, b, name, size)

    frame(cz - 29, cy - 31, cz + 29, cy + 31, None)
    for i, z in enumerate(L.RAM_Z):
        frame(z * 1000 - 3.9, 3.2, z * 1000 + 3.9, 146.2, f"DIMM_{'AABB'[i]}{i % 2 + 1}", 1.6, (z * 1000 - 3.8, 147))
    for i, y in enumerate(L.SLOT_Y):
        frame(46.6, -y * 1000 - 4.6, 139.5, -y * 1000 + 4.6, f"PCIEX16_{i + 1}", 2.0, (142, -y * 1000 - 1))
    frame(L.ATX_Z * 1000 - 5.2, 93, L.ATX_Z * 1000 + 5.4, 149, "ATX_24P", 1.7, (222, 150))
    frame(25, 3.4, 47, 17.4, "CPU_PWR", 1.7, (26, 18.4))
    frame(hz - 21, hy - 21, hz + 21, hy + 21, None)
    text(150, 153, "REV 1.2", 2.2)
    text(8, 298.6, "MADE IN A GARAGE   NOT A TOY", 1.8)
    for z, y in ((6.35, 10.2), (6.35, 165.1), (6.35, 287), (163.8, 10.2), (163.8, 165.1), (163.8, 287), (237.5, 160), (237.5, 238)):
        x, yy = P(z, y)
        r = 4.2 * k
        dp.ellipse([x - r, yy - r, x + r, yy + r], fill=255)
        for a in range(8):
            via(z + 3.4 * math.cos(a * math.pi / 4), y + 3.4 * math.sin(a * math.pi / 4), 0.4)

    def small(image):
        return np.asarray(image.resize((final, final), Image.LANCZOS)) / 255.0

    copper, pads, silk, vias, pour = (small(i) for i in (copper, pads, silk, vias, pour.filter(ImageFilter.GaussianBlur(3))))
    weave = noise(final, 200, 700)
    cloud = noise(final, 1, 6)
    silk = silk * (1 - pads) * (1 - np.clip(vias * 1.2, 0, 1) * 0.8)

    def paint(name, mask, trace_colour, pour_colour, silk_colour, tin):
        base = np.ones((final, final, 3)) * colour(mask)
        base = lerp(base, colour(pour_colour)[None, None], (pour * 0.75)[..., None])
        base = lerp(base, colour(trace_colour)[None, None], (copper * 0.95)[..., None])
        base = lerp(base, colour(trace_colour)[None, None] * 1.25, (np.clip(vias, 0, 0.6) * 1.1)[..., None])
        base = lerp(base, base * 0.25, (smooth(0.75, 1.0, vias))[..., None])
        base = base * (0.92 + 0.10 * cloud + 0.06 * weave)[..., None]
        base = lerp(base, colour(tin)[None, None], pads[..., None])
        base = lerp(base, colour(silk_colour)[None, None], (silk * 0.92)[..., None])
        save(name, base)

    paint("pcb_green_albedo", "0c3a22", "1d6b3c", "11482a", "d9ddd2", "c9b27a")
    paint("pcb_black_albedo", "121417", "2b3036", "191c20", "c9ccd0", "c9b27a")
    height = copper * 0.55 + pour * 0.18 + pads * 0.4 + silk * 0.35 - smooth(0.7, 1, vias) * 0.7 + weave * 0.16
    save("pcb_normal", normal_from(height, 1.0))
    rough = 0.42 - copper * 0.06 + weave * 0.08 + silk * 0.3 + (cloud - 0.5) * 0.12 - pads * 0.08
    save("pcb_orm", orm(rough, np.clip(pads * 0.9, 0, 1) * (1 - silk)))


# ---------------------------------------------------------------- stickers and logos

def decals():
    size = 2048
    atlas = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    regions = {}
    cursor = {"x": 4, "y": 4, "row": 0}

    def place(name, image, height_mm=None):
        w, h = image.size
        if cursor["x"] + w + 4 > size:
            cursor["x"], cursor["y"], cursor["row"] = 4, cursor["y"] + cursor["row"] + 6, 0
        x, y = cursor["x"], cursor["y"]
        if y + h > size:
            raise RuntimeError("Sticker sheet is full at " + name)
        atlas.paste(image, (x, y))
        cursor["x"] += w + 6
        cursor["row"] = max(cursor["row"], h)
        regions[name] = [x / size, 1 - (y + h) / size, (x + w) / size, 1 - y / size, w / h]

    def font(name, px):
        return ImageFont.truetype(FONTS + name, px)

    def logo(name, value, face, fill, height=92, spacing=0, shear=0.0, mark=None):
        f = font(face, height)
        widths = [f.getlength(c) + spacing for c in value]
        extra = int(height * 1.1) if mark else 0
        img = Image.new("RGBA", (int(sum(widths)) + extra + 20, int(height * 1.15)), fill + (0,))
        d = ImageDraw.Draw(img)
        x = 8 + extra
        for c, w in zip(value, widths):
            d.text((x, -height * 0.06), c, font=f, fill=fill + (255,))
            x += w
        if mark:
            mark(d, 6, height * 0.14, height * 0.86, fill + (255,))
        if shear:
            img = img.transform(img.size, Image.AFFINE, (1, shear, -shear * height * 0.5, 0, 1, 0), Image.BICUBIC)
        box = img.getbbox()
        place(name, img.crop((box[0] - 2, box[1] - 2, box[2] + 2, box[3] + 2)))

    white = (232, 234, 236)
    dark = (38, 40, 44)

    def bolt(d, x, a, s, c):
        d.polygon([(x + s * .55, a), (x + s * .05, a + s * .58), (x + s * .42, a + s * .58), (x + s * .28, a + s), (x + s * .85, a + s * .38), (x + s * .48, a + s * .38)], fill=c)

    def flame(d, x, a, s, c):
        d.polygon([(x + s * .5, a), (x + s * .95, a + s * .6), (x + s * .7, a + s), (x + s * .62, a + s * .62), (x + s * .38, a + s), (x + s * .05, a + s * .7)], fill=c)

    def ripple(d, x, a, s, c):
        for i in range(3):
            d.arc([x + i * s * .14, a + i * s * .14, x + s - i * s * .14, a + s - i * s * .14], 200, 20, fill=c, width=int(s * .07))
            d.arc([x + i * s * .14, a + i * s * .14, x + s - i * s * .14, a + s - i * s * .14], 60, 130, fill=c, width=int(s * .07))

    def block(d, x, a, s, c):
        d.rectangle([x + s * .2, a, x + s * .75, a + s], fill=c)

    def ring(d, x, a, s, c):
        d.ellipse([x + s * .05, a + s * .05, x + s * .95, a + s * .95], outline=c, width=int(s * .13))

    logo("voltara", "VOLTARA", "bahnschrift.ttf", white, 96, 14, 0, bolt)
    logo("pyrrhon", "PYRRHON", "impact.ttf", (240, 236, 230), 92, 9, 0.22, flame)
    logo("boreon", "boreon", "segoeuisl.ttf", white, 96, 8, 0, ripple)
    logo("motherlode", "MOTHERLODE", "arialbd.ttf", white, 80, 5, 0, block)
    logo("baseline", "BASELINE", "bahnschrift.ttf", white, 80, 16)
    logo("brrr", "BRRR", "impact.ttf", white, 100, 16, 0.15)
    logo("zephyrine", "zephyrine", "segoeuil.ttf", white, 90, 6, 0, ripple)
    logo("memento", "MEMENTO", "arialbd.ttf", white, 70, 8)
    logo("hippocamp", "HIPPOCAMP", "bahnschrift.ttf", white, 80, 12)
    logo("ohmage", "OHMAGE", "arialbd.ttf", white, 80, 10, 0, ring)
    logo("steadfast", "STEADFAST", "bahnschrift.ttf", white, 80, 14)
    logo("hoardr", "HOARDR", "impact.ttf", white, 90, 14)
    logo("attik", "attik", "segoeuib.ttf", white, 90, 2)
    logo("boxwood", "BOXWOOD", "bahnschrift.ttf", (176, 178, 180), 70, 22)
    logo("monolit", "monolit", "segoeuisl.ttf", (110, 114, 120), 80, 12)
    logo("corvex", "CORVEX", "arialbd.ttf", (52, 54, 58), 100, 8)
    logo("quillon", "Quillon", "georgia.ttf" if os.path.exists(FONTS + "georgia.ttf") else "segoeuib.ttf", (52, 54, 58), 100, 6)
    logo("dvd", "DVD-ROM  16x", "arialbd.ttf", (90, 82, 66), 44, 2)
    logo("tier", "GAMING-FREE HARDWARE", "bahnschrift.ttf", (150, 154, 160), 40, 6)

    def barcode(d, x, y, w, h, fill=(20, 20, 20, 255)):
        end = x + w
        while x < end:
            bar = random.choice([2, 2, 3, 5])
            d.rectangle([x, y, min(x + bar - 1, end), y + h], fill=fill)
            x += bar + random.choice([2, 3, 4])

    def sheet(w, h, fill, radius=8):
        img = Image.new("RGBA", (w, h), fill[:3] + (0,))
        d = ImageDraw.Draw(img)
        d.rounded_rectangle([0, 0, w - 1, h - 1], radius, fill=fill)
        return img, d

    # Data sticker of the power supplies
    for name, brand, back, front, watt in (("psu_ohmage", "OHMAGE", (196, 190, 172, 255), (30, 30, 30, 255), "SWITCHING POWER SUPPLY"),
                                           ("psu_steadfast", "STEADFAST", (24, 27, 32, 255), (226, 228, 230, 255), "FULLY MODULAR  GOLD-ISH")):
        img, d = sheet(760, 400, back, 10)
        d.text((24, 14), brand, font=font("bahnschrift.ttf", 64), fill=front)
        d.text((24, 84), watt, font=font("arialbd.ttf", 26), fill=front)
        rows = [("DC OUTPUT", "+3.3V", "+5V", "+12V", "-12V", "+5Vsb"), ("MAX LOAD", "20A", "20A", "62.5A", "0.3A", "3A"), ("COMBINED", "110W", "", "750W", "3.6W", "15W")]
        for r, row in enumerate(rows):
            for c, value in enumerate(row):
                x = 24 + (0 if c == 0 else 170 + (c - 1) * 108)
                w = 168 if c == 0 else 106
                y = 128 + r * 42
                d.rectangle([x, y, x + w, y + 40], outline=front, width=2)
                d.text((x + 8, y + 9), value, font=font("arialbd.ttf", 21), fill=front)
        d.text((24, 266), "AC INPUT 100-240V~ 10A 50-60Hz", font=font("arialbd.ttf", 22), fill=front)
        d.text((24, 296), "WARNING: do not open, do not lick. No user", font=font("arial.ttf", 20), fill=front)
        d.text((24, 320), "serviceable parts inside. Hazardous area.", font=font("arial.ttf", 20), fill=front)
        d.rectangle([500, 262, 742, 384], fill=(240, 240, 236, 255))
        barcode(d, 514, 272, 214, 74)
        d.text((516, 350), "SN 0042-7719-A1", font=font("consolab.ttf", 23), fill=(20, 20, 20, 255))
        place(name, img)

    img, d = sheet(420, 170, (238, 238, 232, 255), 6)
    barcode(d, 16, 14, 388, 66)
    d.text((18, 86), "P/N 100-337X   REV 1.2", font=font("consolab.ttf", 26), fill=(25, 25, 25, 255))
    d.text((18, 122), "S/N 20418-55-901", font=font("consolab.ttf", 26), fill=(25, 25, 25, 255))
    place("serial", img)

    img, d = sheet(300, 120, (222, 178, 40, 255), 6)
    d.polygon([(52, 18), (92, 98), (12, 98)], outline=(20, 20, 20, 255), width=7)
    d.text((44, 42), "!", font=font("arialbd.ttf", 48), fill=(20, 20, 20, 255))
    d.text((108, 18), "HOT SURFACE", font=font("arialbd.ttf", 25), fill=(20, 20, 20, 255))
    d.text((108, 50), "wait 5 minutes", font=font("arial.ttf", 23), fill=(20, 20, 20, 255))
    d.text((108, 78), "before touching", font=font("arial.ttf", 23), fill=(20, 20, 20, 255))
    place("warning", img)

    img, d = sheet(130, 130, (40, 120, 70, 255), 64)
    d.text((22, 24), "QC", font=font("arialbd.ttf", 56), fill=(240, 240, 240, 255))
    d.text((16, 84), "PASSED", font=font("arialbd.ttf", 22), fill=(240, 240, 240, 255))
    place("qc", img)

    # Hub stickers of the fans
    for name, value, face, back, front in (("hub_voltara", "V", "bahnschrift.ttf", (18, 20, 24), (60, 130, 235)),
                                           ("hub_pyrrhon", "P", "impact.ttf", (22, 20, 19), (232, 88, 30)),
                                           ("hub_boreon", "b", "segoeuil.ttf", (30, 34, 36), (70, 195, 185)),
                                           ("hub_fan", "12V", "bahnschrift.ttf", (26, 27, 30), (190, 194, 200))):
        img = Image.new("RGBA", (260, 260), back + (0,))
        d = ImageDraw.Draw(img)
        d.ellipse([1, 1, 258, 258], fill=back + (255,))
        d.ellipse([12, 12, 247, 247], outline=front + (255,), width=5)
        f = font(face, 130 if len(value) == 1 else 74)
        box = f.getbbox(value)
        d.text((130 - (box[0] + box[2]) / 2, 128 - (box[1] + box[3]) / 2), value, font=f, fill=front + (255,))
        if len(value) > 1:
            d.text((74, 176), "DC 0.18A", font=font("arialbd.ttf", 24), fill=front + (255,))
            d.text((66, 58), "BRUSHLESS", font=font("arialbd.ttf", 22), fill=front + (255,))
        place(name, img)

    # Laser marks on chips
    for i, lines in enumerate((("CNTRL-88X", "2207 A4", "TWN 90317"), ("NOVA LAN", "G2210 41B", "EF7731"), ("AUDIOX", "S1200A", "221 K0P"), ("SPI-128M", "25Q128", "2219"))):
        img = Image.new("RGBA", (210, 120), (170, 172, 172, 0))
        d = ImageDraw.Draw(img)
        for r, line in enumerate(lines):
            d.text((6, 4 + r * 36), line, font=font("consolab.ttf", 34), fill=(170, 172, 172, 255))
        d.ellipse([186, 98, 204, 116], fill=(150, 152, 152, 255))
        place(f"chip{i}", img)

    # Label of the memory modules and the drives
    img, d = sheet(560, 130, (234, 234, 228, 255), 5)
    d.text((14, 8), "MEMENTO", font=font("arialbd.ttf", 44), fill=(24, 24, 24, 255))
    d.text((14, 62), "DDR  UDIMM  1.35V  CL18", font=font("arialbd.ttf", 26), fill=(24, 24, 24, 255))
    d.text((14, 94), "do not forget to plug in both", font=font("arial.ttf", 22), fill=(24, 24, 24, 255))
    barcode(d, 390, 16, 154, 70)
    d.text((392, 94), "MM-2x-0451", font=font("consolab.ttf", 24), fill=(24, 24, 24, 255))
    place("ram_memento", img)

    img, d = sheet(420, 600, (36, 40, 48, 255), 10)
    d.rectangle([0, 390, 420, 420], fill=(214, 150, 60, 255))
    d.text((26, 40), "attik", font=font("segoeuib.ttf", 120), fill=(236, 236, 232, 255))
    d.text((30, 190), "SOLID STATE DRIVE", font=font("arialbd.ttf", 34), fill=(214, 150, 60, 255))
    d.text((30, 236), "2.5 inch   SATA 6 Gb/s", font=font("arial.ttf", 28), fill=(200, 202, 204, 255))
    d.text((30, 440), "DC +5V 1.4A", font=font("arialbd.ttf", 26), fill=(200, 202, 204, 255))
    d.rectangle([28, 484, 392, 580], fill=(236, 236, 232, 255))
    barcode(d, 40, 492, 340, 52)
    d.text((44, 548), "S/N AT-7741-20885", font=font("consolab.ttf", 26), fill=(20, 20, 20, 255))
    place("ssd_attik", img)

    img, d = sheet(420, 440, (228, 226, 218, 255), 6)
    d.text((20, 14), "PLATTERS", font=font("arialbd.ttf", 62), fill=(30, 50, 110, 255))
    d.text((20, 86), "Hard Disk Drive 40 GB", font=font("arialbd.ttf", 30), fill=(30, 30, 30, 255))
    for i, line in enumerate(("7200 RPM  IDE  CHS 16383/16/63", "Do not cover this hole ->", "Drop it and everything is gone.", "+5V 0.7A   +12V 0.9A")):
        d.text((20, 140 + i * 34), line, font=font("arial.ttf", 26), fill=(30, 30, 30, 255))
    barcode(d, 20, 300, 380, 76)
    d.text((24, 384), "WX-99-181-77204", font=font("consolab.ttf", 30), fill=(20, 20, 20, 255))
    place("hdd", img)

    # Badges on the front of the old PC
    img, d = sheet(260, 260, (64, 74, 92, 255), 26)
    d.rounded_rectangle([10, 10, 249, 249], 20, outline=(190, 194, 200, 255), width=5)
    d.text((34, 40), "office", font=font("segoeuib.ttf", 68), fill=(226, 228, 232, 255))
    d.text((34, 112), "mate", font=font("segoeuib.ttf", 68), fill=(226, 228, 232, 255))
    d.text((36, 200), "PRO 3000", font=font("arialbd.ttf", 34), fill=(214, 150, 60, 255))
    place("badge_old", img)
    img, d = sheet(220, 220, (206, 204, 192, 255), 10)
    d.ellipse([60, 16, 160, 116], fill=(48, 104, 160, 255))
    d.text((88, 26), "Y2K", font=font("arialbd.ttf", 26), fill=(240, 240, 240, 255), anchor=None)
    d.text((40, 126), "Year 2000", font=font("arialbd.ttf", 30), fill=(40, 40, 40, 255))
    d.text((46, 164), "probably ok", font=font("arial.ttf", 26), fill=(40, 40, 40, 255))
    place("badge_y2k", img)

    # Port symbols
    img = Image.new("RGBA", (90, 90), white + (0,))
    d = ImageDraw.Draw(img)
    d.arc([14, 16, 76, 78], -60, 240, fill=white + (255,), width=8)
    d.line([45, 6, 45, 42], fill=white + (255,), width=8)
    place("power", img)
    solid = Image.new("RGBA", (40, 40), white + (255,))
    place("solid", solid)

    # Colour below transparent pixels stays the one of the surroundings, no dark borders
    save("decals", atlas)
    path = os.path.join(os.path.dirname(os.path.abspath(__file__)), "decals.json")
    second = {}
    if os.path.exists(path):           # keeps the entries of the second sheet
        with open(path) as file:
            second = {name: value for name, value in json.load(file).items() if len(value) > 5}
    with open(path, "w") as file:
        json.dump(regions | second, file, indent=1)
    print("used height", cursor["y"] + cursor["row"])


# ---------------------------------------------------------------- update 1: more colours of the circuit board

def pcb_colours():
    """Blue and red boards of the first graphics cards, made from the green one (its pads and prints keep their colour)."""
    source = np.asarray(Image.open(os.path.join(OUT, "pcb_green_albedo.png")).convert("RGB")) / 255.0
    r, g, b = source[..., 0], source[..., 1], source[..., 2]
    green = np.clip((g - np.maximum(r, b)) / np.maximum(g, 1e-3) * 2.2, 0, 1)[..., None]
    for name, mix in (("pcb_blue_albedo", (0.30, 0.72, 1.75)), ("pcb_red_albedo", (1.75, 0.22, 0.24))):
        save(name, lerp(source, np.dstack([g * mix[0], g * mix[1], g * mix[2]]), green))


# ---------------------------------------------------------------- update 1: second sheet with logos, labels and displays

def decals2():
    """The first sheet is full. Entries of this one have the number of the sheet at the end. Also used for lit displays (GlowSheet)."""
    size = 2048
    atlas = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    regions = {}
    cursor = {"x": 4, "y": 4, "row": 0}

    images = {}

    def place(name, image):
        images[name] = image

    def paste(name, image):
        w, h = image.size
        if cursor["x"] + w + 4 > size:
            cursor["x"], cursor["y"], cursor["row"] = 4, cursor["y"] + cursor["row"] + 6, 0
        x, y = cursor["x"], cursor["y"]
        if y + h > size:
            raise RuntimeError("Sticker sheet is full at " + name)
        atlas.paste(image, (x, y))
        cursor["x"] += w + 6
        cursor["row"] = max(cursor["row"], h)
        regions[name] = [x / size, 1 - (y + h) / size, (x + w) / size, 1 - y / size, w / h, 2]

    def font(name, px):
        return ImageFont.truetype(FONTS + name, px)

    def logo(name, value, face, fill, height=70, spacing=0, shear=0.0):
        f = font(face, height)
        widths = [f.getlength(c) + spacing for c in value]
        img = Image.new("RGBA", (int(sum(widths)) + 40, int(height * 1.35)), fill + (0,))
        d = ImageDraw.Draw(img)
        x = 14
        for c, w in zip(value, widths):
            d.text((x, 0), c, font=f, fill=fill + (255,))
            x += w
        if shear:
            img = img.transform(img.size, Image.AFFINE, (1, shear, -shear * height * 0.5, 0, 1, 0), Image.BICUBIC)
        box = img.getbbox()
        place(name, img.crop((box[0] - 2, box[1] - 2, box[2] + 2, box[3] + 2)))

    def mark(name, fill, draw, s=150):
        """Drawn 4 times larger for smooth edges."""
        img = Image.new("RGBA", (s * 4, s * 4), fill + (0,))
        draw(ImageDraw.Draw(img), s * 4, fill + (255,))
        small = img.resize((s, s), Image.LANCZOS)
        flat = Image.new("RGBA", (s, s), fill + (255,))
        flat.putalpha(small.getchannel("A"))
        place(name, flat)

    white, dark, violet, amber = (232, 234, 236), (38, 40, 44), (176, 140, 255), (240, 160, 70)
    regular, bold = "bahnschrift.ttf", "arialbd.ttf"

    # Logos: new brands, and dark ones for light surfaces
    logo("obsidra", "OBSIDRA", regular, white, 78, 26)
    logo("tessarix", "TESSARIX", "consolab.ttf", (44, 40, 52), 84, 8)
    logo("tessarix_light", "TESSARIX", "consolab.ttf", (214, 200, 240), 60, 8)
    logo("engramm", "engramm", "segoeuib.ttf", white, 84, 6)
    logo("boreon_dark", "boreon", "segoeuisl.ttf", dark, 84, 8)
    logo("ohmage_dark", "OHMAGE", bold, dark, 72, 10)
    logo("attik_dark", "attik", "segoeuib.ttf", dark, 80, 2)
    logo("memento_dark", "MEMENTO", bold, dark, 62, 8)
    logo("corvex_light", "CORVEX", bold, white, 64, 8)
    logo("quillon_light", "Quillon", "georgia.ttf", white, 70, 6)
    logo("brrr_dark", "BRRR", "impact.ttf", dark, 70, 12, 0.15)
    logo("zephyrine_dark", "zephyrine", "segoeuil.ttf", dark, 66, 6)

    # Marks of the brands
    def bolt(d, s, c):
        d.polygon([(s * a, s * b) for a, b in ((.58, .02), (.14, .58), (.44, .58), (.30, .98), (.86, .38), (.54, .38))], fill=c)

    def flame(d, s, c):
        d.polygon([(s * a, s * b) for a, b in ((.5, .02), (.94, .6), (.72, .98), (.62, .62), (.38, .98), (.06, .7))], fill=c)

    def ripple(d, s, c):
        for i in range(3):
            q = .06 + i * .14
            d.arc([s * q, s * q, s * (1 - q), s * (1 - q)], 200, 20, fill=c, width=int(s * .07))
            d.arc([s * q, s * q, s * (1 - q), s * (1 - q)], 60, 130, fill=c, width=int(s * .07))

    def shard(d, s, c):
        """Three leaning crystals that grow out of one base."""
        for points in (((.04, .94), (.10, .52), (.24, .38), (.34, .94)), ((.38, .94), (.40, .22), (.66, .04), (.60, .94)), ((.65, .94), (.74, .44), (.96, .62), (.86, .94))):
            d.polygon([(s * a, s * b) for a, b in points], fill=c)

    def neuron(d, s, c):
        ends = [(.5, .06), (.92, .32), (.84, .84), (.30, .94), (.06, .52), (.18, .16)]
        for a, b in ends:
            d.line([(s * .5, s * .5), (s * a, s * b)], fill=c, width=int(s * .045))
            d.ellipse([s * (a - .06), s * (b - .06), s * (a + .06), s * (b + .06)], fill=c)
        d.ellipse([s * .36, s * .36, s * .64, s * .64], fill=c)

    def tesserae(d, s, c):
        for i in range(3):
            for j in range(3):
                if (i, j) != (1, 1):
                    a, b = .06 + i * .31, .06 + j * .31
                    d.polygon([(s * a, s * b), (s * (a + .26), s * b), (s * (a + .26), s * (b + .26)), (s * a, s * (b + .26))], fill=c)
        d.polygon([(s * .5, s * .36), (s * .64, s * .5), (s * .5, s * .64), (s * .36, s * .5)], fill=c)

    for name, draw in (("voltara", bolt), ("pyrrhon", flame), ("boreon", ripple), ("obsidra", shard), ("engramm", neuron), ("tessarix", tesserae)):
        mark("mark_" + name, white, draw)
    mark("mark_tessarix_dark", (44, 40, 52), tesserae)
    mark("mark_boreon_dark", dark, ripple)

    # Hub stickers
    for name, draw, back, front in (("hub_obsidra", shard, (16, 14, 20), violet), ("hub_plain", None, (30, 31, 34), (150, 154, 160)), ("hub_light", None, (206, 208, 208), (60, 64, 70))):
        big = 1040
        img = Image.new("RGBA", (big, big), back + (0,))
        d = ImageDraw.Draw(img)
        d.ellipse([4, 4, big - 5, big - 5], fill=back + (255,))
        d.ellipse([48, 48, big - 49, big - 49], outline=front + (255,), width=20)
        if draw:
            inner = Image.new("RGBA", (560, 560), front + (0,))
            draw(ImageDraw.Draw(inner), 560, front + (255,))
            img.paste(inner, (240, 240), inner)
        else:
            d.text((big / 2, big * 0.40), "DC 12V", font=font(bold, 170), fill=front + (255,), anchor="mm")
            d.text((big / 2, big * 0.58), "0.12 A", font=font(bold, 120), fill=front + (255,), anchor="mm")
            d.text((big / 2, big * 0.74), "SLEEVE BEARING", font=font(bold, 66), fill=front + (255,), anchor="mm")
        place(name, img.resize((200, 200), Image.LANCZOS))

    # Laser marks and codes on CPUs
    def code(d, x, y, s, fill, cells=14):
        step = s / cells
        for i in range(cells):
            for j in range(cells):
                if i == 0 or j == cells - 1 or (j == 0 and i % 2 == 0) or (i == cells - 1 and j % 2) or random.random() < 0.45:
                    d.rectangle([x + i * step, y + j * step, x + (i + 1) * step - 1, y + (j + 1) * step - 1], fill=fill)

    ink = (70, 72, 78)
    for name, lines, fill in (("laser_corvex", ("CX-2C  1.42V", "BATCH 0714-K", "ASSEMBLED IN A SHED"), ink), ("laser_quillon", ("QN 8C  1.05V", "LOT 22-1180", "WRITE GENTLY"), ink),
                              ("laser_tessarix", ("TX 16C  1.51V", "TILE 4/9 OK", "CAUTION: WARM"), ink), ("laser_light", ("ES 0042-B7", "UNLOCKED", "NOT A COASTER"), (170, 172, 178))):
        img = Image.new("RGBA", (330, 112), fill + (0,))
        d = ImageDraw.Draw(img)
        for r, line in enumerate(lines):
            d.text((4, 2 + r * 35), line, font=font("consolab.ttf", 27), fill=fill + (255,))
        place(name, img)
    for name, fill in (("matrix_dark", ink), ("matrix_light", (190, 192, 198))):
        img = Image.new("RGBA", (112, 112), fill + (0,))
        code(ImageDraw.Draw(img), 0, 0, 112, fill + (255,))
        place(name, img)

    # Labels
    def barcode(d, x, y, w, h, fill=(20, 20, 20, 255)):
        end = x + w
        while x < end:
            bar = random.choice([2, 2, 3, 5])
            d.rectangle([x, y, min(x + bar - 1, end), y + h], fill=fill)
            x += bar + random.choice([2, 3, 4])

    def sheet(w, h, fill, radius=8):
        img = Image.new("RGBA", (w, h), fill[:3] + (0,))
        d = ImageDraw.Draw(img)
        d.rounded_rectangle([0, 0, w - 1, h - 1], radius, fill=fill)
        return img, d

    black, paper, grey = (22, 22, 24, 255), (232, 232, 226, 255), (150, 152, 156, 255)
    img, d = sheet(560, 124, (112, 48, 84, 255), 5)
    d.text((14, 8), "HIPPOCAMP", font=font(regular, 46), fill=(246, 232, 240, 255))
    d.text((14, 66), "DDR  UDIMM  1.35V  CL16", font=font(bold, 24), fill=(246, 232, 240, 255))
    d.text((14, 94), "remembers most things", font=font("arial.ttf", 20), fill=(246, 232, 240, 255))
    d.rectangle([392, 12, 546, 112], fill=paper)
    barcode(d, 400, 20, 138, 56)
    d.text((402, 82), "HC-1x-0077", font=font("consolab.ttf", 22), fill=black)
    place("ram_hippocamp", img)

    img, d = sheet(560, 124, (28, 24, 20, 255), 5)
    d.rectangle([0, 0, 12, 124], fill=amber + (255,))
    d.text((28, 4), "engramm", font=font("segoeuib.ttf", 50), fill=amber + (255,))
    d.text((28, 70), "16 CHIPS PER SIDE  1.30V", font=font(bold, 24), fill=(232, 226, 216, 255))
    d.text((28, 97), "more room for thoughts", font=font("arial.ttf", 20), fill=(232, 226, 216, 255))
    d.rectangle([402, 12, 546, 112], fill=paper)
    barcode(d, 410, 20, 128, 56)
    d.text((411, 82), "EG-2x-331", font=font("consolab.ttf", 22), fill=black)
    place("ram_engramm", img)

    img, d = sheet(420, 560, (24, 24, 26, 255), 10)
    d.rectangle([0, 0, 420, 150], fill=(206, 150, 44, 255))
    d.text((24, 26), "HOARDR", font=font("impact.ttf", 100), fill=(24, 24, 26, 255))
    d.text((26, 172), "SOLID STATE STORAGE", font=font(bold, 32), fill=(206, 150, 44, 255))
    d.text((26, 214), "2.5 inch   never deletes", font=font("arial.ttf", 28), fill=(206, 208, 210, 255))
    d.rectangle([26, 440, 394, 536], fill=paper)
    barcode(d, 38, 448, 344, 52)
    d.text((42, 504), "S/N HD-0099-55120", font=font("consolab.ttf", 26), fill=black)
    place("ssd_hoardr", img)

    img, d = sheet(180, 600, paper, 6)
    turned = Image.new("RGBA", (600, 180), paper[:3] + (0,))
    t = ImageDraw.Draw(turned)
    t.rectangle([0, 150, 600, 180], fill=(214, 150, 60, 255))
    t.text((18, 0), "attik", font=font("segoeuib.ttf", 84), fill=black)
    t.text((20, 104), "NVM STICK  22 x 80", font=font(bold, 26), fill=black)
    barcode(t, 380, 20, 200, 70)
    t.text((382, 98), "AT-M2-60113", font=font("consolab.ttf", 28), fill=black)
    img.alpha_composite(turned.rotate(90, expand=True))
    place("ssd_attik_m2", img)

    img, d = sheet(700, 330, (216, 214, 204, 255), 8)
    d.rectangle([0, 0, 700, 92], fill=(52, 54, 58, 255))
    d.text((20, 8), "OHMAGE", font=font(bold, 72), fill=(232, 232, 226, 255))
    d.text((420, 14), "BRONZE-ISH", font=font(bold, 38), fill=(206, 146, 90, 255))
    d.text((420, 56), "active cooling", font=font("arial.ttf", 26), fill=(206, 208, 210, 255))
    for c, value in enumerate(("+3.3V 20A", "+5V 22A", "+12V 74A")):
        d.rectangle([20 + c * 222, 234, 232 + c * 222, 276], outline=black, width=2)
        d.text((34 + c * 222, 240), value, font=font(bold, 27), fill=black)
    d.text((20, 288), "Do not open. We mean it this time.", font=font("arial.ttf", 25), fill=black)
    place("psu_ohmage_2", img)

    img, d = sheet(520, 250, (40, 62, 92, 255), 6)
    d.text((20, 12), "STEADFAST", font=font(regular, 74), fill=white + (255,))
    d.text((22, 96), "AC 230V 5A    DC 12V 12A", font=font(bold, 28), fill=white + (255,))
    d.text((22, 134), "it just keeps going", font=font("arial.ttf", 28), fill=white + (255,))
    d.rectangle([330, 176, 504, 236], fill=paper)
    barcode(d, 338, 182, 158, 48)
    place("psu_steadfast_1", img)

    # Small technical prints
    for name, value, fill in (("print_waterblock", "FULL COVER  Ni/Cu  G 1/4", white), ("print_vapor", "VAPOR CHAMBER  2.9 SLOT  NO WARRANTY", white),
                              ("print_vapor_dark", "ALU UNIBODY  DOUBLE AXIAL  2.0 SLOT", dark), ("print_ember", "WARNING: EMBERS INSIDE", (240, 120, 60)), ("print_facets", "CUT, NOT PRESSED", violet)):
        logo(name, value, regular, fill, 30, 4)

    # ---- lit displays: bright lines on black
    def screen(name, w, h, draw, radius=22):
        big = Image.new("RGBA", (w * 2, h * 2), (6, 8, 12, 255))
        draw(ImageDraw.Draw(big), w * 2, h * 2)
        flat = big.resize((w, h), Image.LANCZOS)
        shape = Image.new("L", (w * 2, h * 2), 0)
        ImageDraw.Draw(shape).rounded_rectangle([0, 0, w * 2 - 1, h * 2 - 1], radius * 2, fill=255)
        flat.putalpha(shape.resize((w, h), Image.LANCZOS))
        place(name, flat)

    def wave(d, x0, x1, middle, high, fill, width=6, seed=1, bumps=3):
        rnd = random.Random(seed)
        parts = [(rnd.uniform(.5, 1), rnd.uniform(1, 6), rnd.uniform(0, 6)) for _ in range(bumps)]
        points = [(x0 + (x1 - x0) * i / 90, middle - high * sum(a * math.sin(f * i / 90 * math.tau + p) for a, f, p in parts) / bumps) for i in range(91)]
        d.line(points, fill=fill, width=width, joint="curve")

    def cooler_screen(d, w, h):
        c = (63, 224, 208, 255)
        d.arc([w * .06, h * .06, w * .94, h * .94], 135, 405, fill=(24, 60, 64, 255), width=22)
        d.arc([w * .06, h * .06, w * .94, h * .94], 135, 310, fill=c, width=22)
        for i in range(28):
            a = math.radians(135 + i * 10)
            d.line([(w / 2 + w * .38 * math.cos(a), h / 2 + h * .38 * math.sin(a)), (w / 2 + w * .345 * math.cos(a), h / 2 + h * .345 * math.sin(a))], fill=c if i < 18 else (40, 80, 84, 255), width=5)
        # Snowflake above the place of the name
        for k in range(6):
            a = math.radians(k * 60 + 30)
            x, y, r = w / 2, h * .30, w * .085
            d.line([(x, y), (x + r * math.cos(a), y + r * math.sin(a))], fill=white + (255,), width=7)
            for side in (-.5, .5):
                q = .6
                d.line([(x + r * q * math.cos(a), y + r * q * math.sin(a)), (x + r * q * math.cos(a) + r * .35 * math.cos(a + side * 2), y + r * q * math.sin(a) + r * .35 * math.sin(a + side * 2))], fill=white + (255,), width=5)
        wave(d, w * .24, w * .76, h * .72, h * .06, c, 7, 4)
        d.text((w / 2, h * .87), "PUMP OK", font=font(regular, 34), fill=(150, 220, 220, 255), anchor="mm")

    screen("screen_cooler", 330, 330, cooler_screen, 40)

    def tower_screen(d, w, h):
        for i in range(24):
            level = .25 + .6 * abs(math.sin(i * .55)) * (1 - i / 60)
            c = (120 + i * 5, 190, 255, 255)
            d.rectangle([w * .04 + i * w * .0385, h * (.92 - level * .75), w * .04 + i * w * .0385 + w * .024, h * .92], fill=c)

    screen("screen_brrr", 260, 90, tower_screen, 10)

    def psu_screen(front, seed):
        def draw(d, w, h):
            d.text((w * .05, h * .08), "LOAD", font=font(regular, 46), fill=(170, 176, 186, 255))
            d.text((w * .95, h * .08), "STABLE", font=font(regular, 46), fill=front, anchor="ra")
            for i in range(20):
                on = i < 13
                d.rectangle([w * .05 + i * w * .0455, h * .36, w * .05 + i * w * .0455 + w * .034, h * .54], fill=front if on else (32, 38, 48, 255))
            wave(d, w * .05, w * .95, h * .77, h * .13, front, 7, seed)
        return draw

    screen("screen_ohmage", 330, 170, psu_screen((255, 178, 70, 255), 3), 10)
    screen("screen_steadfast", 330, 170, psu_screen((80, 160, 255, 255), 8), 10)

    def card_screen(front, second, seed):
        def draw(d, w, h):
            for k in range(1, 8):
                d.line([(w * k / 8, 0), (w * k / 8, h)], fill=(18, 24, 32, 255), width=2)
            wave(d, w * .03, w * .97, h * .5, h * .34, second, 7, seed, 4)
            wave(d, w * .03, w * .97, h * .55, h * .30, front, 10, seed + 5, 3)
        return draw

    screen("screen_voltara", 420, 110, card_screen((90, 165, 255, 255), (40, 80, 150, 255), 11), 8)
    screen("screen_obsidra", 420, 110, card_screen((178, 120, 255, 255), (84, 50, 140, 255), 21), 8)

    # Lit lines with a transparent background
    def lines(name, w, h, colour_, draw):
        img = Image.new("RGBA", (w * 2, h * 2), colour_ + (0,))
        draw(ImageDraw.Draw(img), w * 2, h * 2, colour_ + (255,))
        small = img.resize((w, h), Image.LANCZOS)
        flat = Image.new("RGBA", (w, h), colour_ + (255,))
        flat.putalpha(small.getchannel("A"))
        place(name, flat)

    def cracks(d, w, h, c):
        rnd = random.Random(5)

        def crack(x, y, a, length, width):
            while length > 0:
                step = rnd.uniform(.02, .06) * w
                x1, y1 = x + step * math.cos(a), y + step * math.sin(a)
                d.line([(x, y), (x1, y1)], fill=c, width=max(3, int(width)))
                if rnd.random() < .33 and width > 5:
                    crack(x1, y1, a + rnd.choice((-1, 1)) * rnd.uniform(.5, 1.1), length * .5, width * .55)
                x, y, a = x1, y1, a + rnd.uniform(-.45, .45) - (y1 / h - .5) * .35
                length -= step
                width *= .985

        crack(0, h * .55, -.1, w * 1.05, 13)

    lines("cracks", 760, 180, (178, 120, 255), cracks)

    def dendrites(d, w, h, c):
        rnd = random.Random(12)
        nodes = [(w * (.04 + .92 * i / 9), h * rnd.uniform(.28, .72)) for i in range(10)]
        for (x0, y0), (x1, y1) in zip(nodes, nodes[1:]):
            d.line([(x0, y0), (x1, y1)], fill=c, width=7)
        for x, y in nodes:
            for _ in range(2):
                a = rnd.uniform(0, math.tau)
                x1, y1 = x + w * .035 * math.cos(a), min(h * .94, max(h * .06, y + h * .45 * math.sin(a)))
                d.line([(x, y), (x1, y1)], fill=c, width=4)
                d.ellipse([x1 - 7, y1 - 7, x1 + 7, y1 + 7], fill=c)
            d.ellipse([x - 15, y - 15, x + 15, y + 15], fill=c)

    lines("dendrites", 760, 110, (255, 160, 62), dendrites)

    def channels(d, w, h, c):
        rows = 9
        for i in range(rows):
            y = h * (.08 + .84 * i / (rows - 1))
            d.line([(w * .06, y), (w * .94, y)], fill=c, width=int(h * .045))
            if i < rows - 1:
                x = w * .94 if i % 2 == 0 else w * .06
                d.line([(x, y), (x, y + h * .84 / (rows - 1))], fill=c, width=int(h * .045))

    lines("channels", 330, 330, (63, 224, 208), channels)
    glow = Image.new("RGBA", (40, 40), (255, 255, 255, 255))
    place("solid2", glow)

    for name, image in sorted(images.items(), key=lambda item: -item[1].size[1]):     # highest first, saves room
        paste(name, image)
    save("decals2", atlas)
    path = os.path.join(os.path.dirname(os.path.abspath(__file__)), "decals.json")
    with open(path) as file:
        first = {name: value for name, value in json.load(file).items() if len(value) == 5}
    with open(path, "w") as file:
        json.dump(first | regions, file, indent=1)
    print("used height", cursor["y"] + cursor["row"])


if __name__ == "__main__":
    wanted = sys.argv[2:] or ["surfaces", "patterns", "circuit_board", "pcb_colours", "decals", "decals2"]
    for name in wanted:
        globals()[name]()
