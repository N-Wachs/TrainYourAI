"""Creates the sticker sheet of the servers. Run with a normal Python: python make_decals.py <texture folder>"""
import json
import math
import os
import random
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFont

OUT = sys.argv[1]
FONTS = "C:/Windows/Fonts/"
SIZE = 2048
random.seed(11)

atlas = Image.new("RGBA", (SIZE, SIZE), (128, 128, 128, 0))
cursor = {"x": 4, "y": 4, "row": 0}
regions = {}
pictures = []

WHITE, DARK = (232, 234, 236), (30, 32, 36)
STRATO, COLOSSUM = (126, 186, 174), (214, 96, 76)


def font(name, px):
    return ImageFont.truetype(FONTS + name, px)


def place(name, image):
    """Collects a picture, all are put on the sheet at the end, the tallest first."""
    pictures.append((name, image))


def paste(name, image):
    w, h = image.size
    if cursor["x"] + w + 4 > SIZE:
        cursor["x"], cursor["y"], cursor["row"] = 4, cursor["y"] + cursor["row"] + 6, 0
    x, y = cursor["x"], cursor["y"]
    if y + h > SIZE:
        raise RuntimeError("Sticker sheet is full at " + name)
    atlas.paste(image, (x, y))
    cursor["x"] += w + 6
    cursor["row"] = max(cursor["row"], h)
    regions[name] = [x / SIZE, 1 - (y + h) / SIZE, (x + w) / SIZE, 1 - y / SIZE, w / h]


def text_image(name, value, face, fill, height, spacing=0, shear=0.0, mark=None):
    f = font(face, height)
    widths = [f.getlength(c) + spacing for c in value]
    extra = int(height * 1.15) if mark else 0
    img = Image.new("RGBA", (int(sum(widths)) + extra + 30, int(height * 1.3)), fill + (0,))
    d = ImageDraw.Draw(img)
    x = 8 + extra
    for c, w in zip(value, widths):
        d.text((x, 0), c, font=f, fill=fill + (255,))
        x += w
    if mark:
        mark(d, 6, height * 0.20, height * 0.80, fill + (255,))
    if shear:
        img = img.transform(img.size, Image.AFFINE, (1, shear, -shear * height * 0.5, 0, 1, 0), Image.BICUBIC)
    box = img.getbbox()
    place(name, img.crop((box[0] - 2, box[1] - 2, box[2] + 2, box[3] + 2)))


def layers(d, x, a, s, c):
    """Three slanted layers, the sign of Stratorack."""
    for i in range(3):
        y = a + i * s * 0.34
        d.polygon([(x + s * .22, y), (x + s, y), (x + s * .78, y + s * .22), (x, y + s * .22)], fill=c)


def pillar(d, x, a, s, c):
    """Arch with columns, the sign of Colossum."""
    d.rectangle([x, a, x + s, a + s * .2], fill=c)
    for i in range(3):
        d.rectangle([x + s * (.04 + .36 * i), a + s * .28, x + s * (.24 + .36 * i), a + s], fill=c)


def barcode(d, x, y, w, h, fill=(20, 20, 20, 255)):
    end = x + w
    while x < end:
        bar = random.choice([2, 2, 3, 5])
        d.rectangle([x, y, min(x + bar - 1, end), y + h], fill=fill)
        x += bar + random.choice([2, 3, 4])


def square_code(d, x, y, cells, px, fill=(20, 20, 20, 255)):
    for i in range(cells):
        for j in range(cells):
            corner = (i < 4 and j < 4) or (i < 4 and j > cells - 5) or (i > cells - 5 and j < 4)
            if corner:
                a, b = (i if i < 4 else i - cells + 4), (j if j < 4 else j - cells + 4)
                on = a in (0, 3) or b in (0, 3)
            else:
                on = random.random() < 0.5
            if on:
                d.rectangle([x + i * px, y + j * px, x + (i + 1) * px - 1, y + (j + 1) * px - 1], fill=fill)


def sheet(w, h, fill, radius=8):
    img = Image.new("RGBA", (w, h), fill[:3] + (0,))
    d = ImageDraw.Draw(img)
    d.rounded_rectangle([0, 0, w - 1, h - 1], radius, fill=fill)
    return img, d


# Logos
text_image("stratorack", "stratorack", "bahnschrift.ttf", WHITE, 100, 12, 0, layers)
text_image("colossum", "COLOSSUM", "ariblk.ttf", (240, 234, 230), 88, 8, 0, pillar)
text_image("stratorack_colour", "stratorack", "bahnschrift.ttf", STRATO, 80, 10, 0, layers)
text_image("colossum_colour", "COLOSSUM", "ariblk.ttf", COLOSSUM, 66, 6, 0, pillar)
text_image("stellage", "STELLAGE", "bahnschrift.ttf", (188, 192, 198), 70, 26)
text_image("core_stratorack", "A-CORE", "bahnschrift.ttf", WHITE, 110, 12)
text_image("core_colossum", "TITAN", "impact.ttf", (244, 238, 232), 116, 12, 0.12)
text_image("air", "AIR FLOW  >>>", "arialbd.ttf", (190, 194, 198), 34, 4)
text_image("uplink", "UPLINK", "arialbd.ttf", (205, 208, 212), 34, 5)
text_image("push", "PUSH UNTIL IT CLICKS", "arialbd.ttf", (205, 208, 212), 32, 4)
for number in range(1, 6):
    text_image(f"number{number}", str(number), "bahnschrift.ttf", (205, 208, 212), 70)

# Data stickers, one per kind and brand
LINES = {
    "gpu": ("GPU MODULE", "4 to 8 accelerators", "54.5V DC  max. very much"),
    "ram": ("MEMORY MODULE", "80 sticks, all plugged in", "Remembers more than you"),
    "ssd": ("STORAGE MODULE", "Hot swap  -  not hot to eat", "Do not shake, it is thinking"),
    "cpu": ("PROCESSOR MODULE", "Multi socket  LGA-9001", "Contains only a few bugs"),
    "psu": ("POWER UNIT", "INPUT 380-415V~ 3 phase 32A", "Hazardous area. No user parts."),
    "network": ("NETWORK UNIT", "24 x 100G  +  5 x uplink", "Have you tried turning it off?"),
}
for kind, (title, line, joke) in LINES.items():
    for brand, back, front, face in (("stratorack", (222, 228, 225, 255), (34, 52, 48, 255), "bahnschrift.ttf"), ("colossum", (32, 27, 27, 255), (236, 226, 220, 255), "ariblk.ttf")):
        img, d = sheet(560, 250, back)
        d.text((18, 10), brand.upper(), font=font(face, 40), fill=front)
        d.rectangle([18, 66, 542, 69], fill=front)
        d.text((18, 78), title, font=font("arialbd.ttf", 30), fill=front)
        d.text((18, 116), line, font=font("arial.ttf", 23), fill=front)
        d.text((18, 144), joke, font=font("arial.ttf", 23), fill=front)
        d.rectangle([14, 178, 430, 242], fill=(240, 240, 236, 255))
        barcode(d, 24, 184, 396, 32)
        d.text((26, 219), f"S/N {brand[0].upper()}{kind[0].upper()}-{random.randint(1000, 9999)}-{random.randint(10000, 99999)}", font=font("consolab.ttf", 21), fill=(20, 20, 20, 255))
        d.rectangle([444, 144, 546, 242], fill=(240, 240, 236, 255))
        square_code(d, 450, 148, 15, 6)
        place(f"data_{kind}_{brand}", img)

img, d = sheet(420, 170, (238, 238, 232, 255), 6)
barcode(d, 16, 14, 388, 66)
d.text((18, 86), "P/N 777-019U   REV 2.0", font=font("consolab.ttf", 26), fill=(25, 25, 25, 255))
d.text((18, 122), "S/N 60113-08-442", font=font("consolab.ttf", 26), fill=(25, 25, 25, 255))
place("serial", img)

img, d = sheet(360, 130, (222, 178, 40, 255), 6)
d.polygon([(60, 20), (106, 104), (14, 104)], outline=(20, 20, 20, 255), width=7)
d.text((51, 44), "!", font=font("arialbd.ttf", 50), fill=(20, 20, 20, 255))
d.text((120, 16), "HEAVY MODULE", font=font("arialbd.ttf", 27), fill=(20, 20, 20, 255))
d.text((120, 52), "lift with two friends", font=font("arial.ttf", 24), fill=(20, 20, 20, 255))
d.text((120, 82), "or one good robot", font=font("arial.ttf", 24), fill=(20, 20, 20, 255))
place("warning_heavy", img)

img, d = sheet(360, 130, (222, 178, 40, 255), 6)
d.polygon([(60, 20), (106, 104), (14, 104)], outline=(20, 20, 20, 255), width=7)
d.polygon([(64, 42), (46, 74), (59, 74), (54, 96), (76, 62), (62, 62)], fill=(20, 20, 20, 255))
d.text((120, 16), "HIGH VOLTAGE", font=font("arialbd.ttf", 27), fill=(20, 20, 20, 255))
d.text((120, 52), "wait 5 minutes before", font=font("arial.ttf", 24), fill=(20, 20, 20, 255))
d.text((120, 82), "you open this cover", font=font("arial.ttf", 24), fill=(20, 20, 20, 255))
place("warning_volt", img)

for name, value, face, back, front in (("hub_stratorack", "S", "bahnschrift.ttf", (24, 30, 29), STRATO), ("hub_colossum", "C", "ariblk.ttf", (32, 20, 19), COLOSSUM), ("hub_fan", "48V", "bahnschrift.ttf", (26, 27, 30), (190, 194, 200))):
    img = Image.new("RGBA", (220, 220), back + (0,))
    d = ImageDraw.Draw(img)
    d.ellipse([1, 1, 218, 218], fill=back + (255,))
    d.ellipse([10, 10, 209, 209], outline=front + (255,), width=5)
    f = font(face, 110 if len(value) == 1 else 62)
    box = f.getbbox(value)
    d.text((110 - (box[0] + box[2]) / 2, 108 - (box[1] + box[3]) / 2), value, font=f, fill=front + (255,))
    place(name, img)

for i, lines in enumerate((("ACCEL-X1", "2607 A4", "TWN 90317"), ("SWITCH 9K", "G2610 41B", "EF7731"), ("PWR-54V", "S1200A", "221 K0P"), ("BMC-128", "25Q128", "2619"))):
    img = Image.new("RGBA", (210, 120), (170, 172, 172, 0))
    d = ImageDraw.Draw(img)
    for r, line in enumerate(lines):
        d.text((6, 4 + r * 36), line, font=font("consolab.ttf", 34), fill=(170, 172, 172, 255))
    d.ellipse([186, 98, 204, 116], fill=(150, 152, 152, 255))
    place(f"chip{i}", img)

# Labels of drives and of the memory sticks
for brand, back, front, accent in (("stratorack", (226, 230, 228, 255), (30, 44, 41, 255), (95, 143, 134, 255)), ("colossum", (30, 27, 28, 255), (236, 230, 226, 255), (184, 80, 63, 255))):
    img, d = sheet(500, 330, back, 6)
    d.rectangle([0, 86, 500, 100], fill=accent)
    d.text((18, 10), brand.upper(), font=font("bahnschrift.ttf", 58), fill=front)
    d.text((18, 112), "ENTERPRISE DRIVE", font=font("arialbd.ttf", 32), fill=front)
    d.text((18, 154), "5V 1.8A  12V 1.1A  hot swap", font=font("arial.ttf", 25), fill=front)
    d.text((18, 186), "Seal broken = your problem", font=font("arial.ttf", 25), fill=front)
    d.rectangle([14, 226, 380, 318], fill=(240, 240, 236, 255))
    barcode(d, 24, 234, 346, 46)
    d.text((26, 286), "WWN 5000 7C50 AF11", font=font("consolab.ttf", 25), fill=(20, 20, 20, 255))
    place(f"drive_{brand}", img)
    img, d = sheet(460, 90, back, 4)
    d.text((12, 4), brand.upper(), font=font("bahnschrift.ttf", 36), fill=front)
    d.text((12, 48), "RDIMM ECC  8Rx4  1.1V", font=font("arialbd.ttf", 26), fill=front)
    barcode(d, 330, 12, 116, 66, front)
    place(f"stick_{brand}", img)

# Asset tag, checked sticker, power sign
img, d = sheet(260, 110, (224, 226, 228, 255), 10)
d.text((16, 8), "INVENTORY", font=font("arialbd.ttf", 26), fill=DARK + (255,))
d.text((16, 40), "GARAGE-042", font=font("consolab.ttf", 40), fill=DARK + (255,))
place("inventory", img)
img, d = sheet(130, 130, (40, 120, 70, 255), 64)
d.text((22, 24), "QC", font=font("arialbd.ttf", 56), fill=(240, 240, 240, 255))
d.text((16, 84), "PASSED", font=font("arialbd.ttf", 22), fill=(240, 240, 240, 255))
place("qc", img)
img = Image.new("RGBA", (100, 100), WHITE + (0,))
d = ImageDraw.Draw(img)
d.arc([14, 16, 86, 88], -60, 240, fill=WHITE + (255,), width=9)
d.line([50, 6, 50, 48], fill=WHITE + (255,), width=9)
place("power", img)

# Numbers of the slots and ports
for name, count, columns, first in (("ports", 12, 12, 1), ("slots", 20, 20, 1)):
    pitch = 1000 // columns
    img = Image.new("RGBA", (pitch * columns, 44), WHITE + (0,))
    d = ImageDraw.Draw(img)
    f = font("arialbd.ttf", 32)
    for i in range(count):
        value = str(i + first)
        d.text((pitch * (i + 0.5) - f.getlength(value) / 2, 2), value, font=f, fill=WHITE + (255,))
    place(name, img)

# Height units on the rails of the rack, 38 at the top
unit_px, units = 50, 38
img = Image.new("RGBA", (50, unit_px * units), WHITE + (0,))
d = ImageDraw.Draw(img)
f = font("bahnschrift.ttf", 32)
for i in range(units):
    value = str(units - i)
    y = i * unit_px
    d.text((25 - f.getlength(value) / 2, y + 6), value, font=f, fill=(196, 200, 204, 255))
    d.line([2, y + 1, 48, y + 1], fill=(150, 154, 160, 255), width=3)
# The long strip is cut into two pieces that lie on their side
half = units // 2 * unit_px
place("units_high", img.crop((0, 0, 50, half)).rotate(90, expand=True))
place("units_low", img.crop((0, half, 50, half * 2)).rotate(90, expand=True))

for name, image in sorted(pictures, key=lambda entry: -entry[1].size[1]):
    paste(name, image)

atlas.save(os.path.join(OUT, "server_decals.png"), optimize=True)
with open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "decals.json"), "w", newline="\n") as file:
    json.dump(regions, file, indent=1)
print("used height", cursor["y"] + cursor["row"])
