"""Memory: Memento (green, plain), Hippocamp (violet, waves), Engramm (amber and copper, twice as many chips).

Origin: board surface between the two slots, middle of the length. Two sticks in slot 2 and 4, so one stick may be 13 mm thick.
Generation 1: bare board, 2: heat spreader, 3: tall spreader with light.
"""
from common import *

GAP = L.RAM_Z[3] - L.RAM_Z[1]
HALF = 0.06665


def stick(geo, z, pcb, top):
    """Circuit board with contacts, the notch and the locks at both ends."""
    start = len(geo.p)
    h_box(geo, z - 0.0006, z + 0.0006, -HALF, HALF, 0.0080, top, pcb, 0.0002)
    h_box(geo, z - 0.0006, z + 0.0006, -HALF + 0.0025, -0.0068, 0.0036, 0.0081, pcb, 0.0002)
    h_box(geo, z - 0.0006, z + 0.0006, -0.0040, HALF - 0.0025, 0.0036, 0.0081, pcb, 0.0002)
    for i in range(start, len(geo.p)):
        p = geo.p[i]
        geo.uv[i] = np.stack([(0.2480 - p[:, 0]) / 0.305, 0.5 + p[:, 1] / 0.305], 1)
    for i in range(62):
        y = -HALF + 0.0040 + i * (2 * HALF - 0.008) / 61
        if not -0.0075 < y < -0.0033:
            for side in (-1, 1):
                geo.quad((-0.0060, y, z + side * 0.00064), Y, -X * side, 0.0013, 0.0046, "Gold")


def chips(geo, z, rows, count=8, width=0.0104, size=0.0125, first=0.0165, resistors=26, r_h=0.0113):
    """rows: number of rows of chips on both sides."""
    for side in (-1, 1):
        for row in range(rows):
            h = first + row * (size + 0.0020)
            for i in range(count):
                y = -HALF + 0.0125 + i * (0.1160 / count) + (0.0065 if i >= count / 2 else 0)
                geo.box((-(h + size), y - width / 2, z + side * 0.0006), (-h, y + width / 2, z + side * 0.0016), "Chip", 0.0002)
                if side > 0:
                    geo.quad((-(h + size - 0.0014), y - width / 2 + 0.0014, z + 0.00162), Y, -X, 0.0008, 0.0008, "Ceramic")
        for i in range(resistors):
            y = -HALF + 0.008 + i * (0.1200 / resistors)
            geo.box((-(r_h + 0.0012), y - 0.0005, z + side * 0.0006), (-r_h, y + 0.0005, z + side * 0.0011), "Ceramic", 0)


def side_frame(z, side, off=0.0007):
    """Local x = length of the stick, y = up from the board, z = out of the stick on this side."""
    m = frame((0, 0, z + side * off), Y, -X)
    return m if side > 0 else m @ np.diag([1, 1, -1, 1.0])


def top_frame(h):
    """On the upper edge, seen from the open side of the case: local x = Z, y = Y."""
    return face_frame(h)


def memento_1(geo, z):
    stick(geo, z, "PcbGreen", 0.0315)
    chips(geo, z, 1)
    geo.decal("ram_memento", (-0.0225, 0.0180, z + 0.0016), Y, -X, width=0.0500)
    return (-0.0225, -0.0350, GAP + 0.0018), 0.85


def memento_2(geo, z):
    """Flat stamped aluminium sheets, held by two clips."""
    stick(geo, z, "PcbGreen", 0.0315)
    outline = [(-HALF + 0.0030, 0.0110), (HALF - 0.0030, 0.0110), (HALF - 0.0030, 0.0290), (HALF - 0.0080, 0.0335), (0.0140, 0.0335), (0.0110, 0.0320), (-0.0110, 0.0320), (-0.0140, 0.0335), (-HALF + 0.0080, 0.0335), (-HALF + 0.0030, 0.0290)]
    for side in (-1, 1):
        m = side_frame(z, side)
        slots = [rounded(s * 0.0400 + k * 0.0060 - 0.0015, s * 0.0400 + k * 0.0060 + 0.0015, 0.0150, 0.0285, 0.0012, 1) for s in (-1, 1) for k in (-2, -1, 0, 1, 2)]
        geo.prism(m, outline, 0, 0.0016, "Aluminium", slots, bevel=0.0004)
        geo.prism(m, rounded(-0.0235, 0.0235, 0.0140, 0.0292, 0.0015, 3), 0.0012, 0.0020, "AluminiumSilver", bevel=0.0003)
        if side > 0:
            geo.push(m)
            geo.decal("memento_dark", (0, 0.0254, 0.0020), X, Y, width=0.0360)
            geo.prism(np.eye(4), rounded(-0.0215, 0.0215, 0.0156, 0.0222, 0.0008, 2), 0.0019, 0.00206, "InkBlack", bevel=0)
            geo.pop()
    for y in (-0.0290, 0.0290):              # clips over the upper edge
        geo.prism(frame((0, y - 0.0040, z), Z, -X), [(-0.0031, 0.0200), (-0.0024, 0.0200), (-0.0024, 0.0338), (0.0024, 0.0338), (0.0024, 0.0200), (0.0031, 0.0200), (0.0031, 0.0346), (-0.0031, 0.0346)], -0.0080, 0, "Chrome", bevel=0.0001, smooth=0)
    geo.box((-0.0337, -HALF + 0.0085, z - 0.0021), (-0.0328, -0.0146, z + 0.0021), "Aluminium", 0.0003)
    geo.box((-0.0337, 0.0146, z - 0.0021), (-0.0328, HALF - 0.0085, z + 0.0021), "Aluminium", 0.0003)
    return (-0.0189, 0, GAP + 0.0028), 0.56


def memento_3(geo, z):
    """Tall comb of solid aluminium with a green line of light."""
    stick(geo, z, "PcbGreen", 0.0315)
    top = 0.0500
    for side in (-1, 1):
        m = side_frame(z, side)
        teeth = [(-HALF - 0.0005, 0.0100), (HALF + 0.0005, 0.0100), (HALF + 0.0005, 0.0400)]
        for k in range(14):                  # comb, from the right to the left
            y = HALF - 0.0040 - k * 0.0095
            teeth += [(y, 0.0400), (y - 0.0012, top - 0.004 * (k % 2)), (y - 0.0050, top - 0.004 * (k % 2)), (y - 0.0062, 0.0400)]
        teeth.append((-HALF - 0.0005, 0.0400))
        geo.prism(m, teeth, 0, 0.0040, "AluminiumSilver", bevel=0.0005, smooth=0)
        geo.prism(m, [(-HALF + 0.004, 0.0142), (HALF - 0.004, 0.0142), (HALF - 0.004, 0.0310), (HALF - 0.010, 0.0345), (-HALF + 0.010, 0.0345), (-HALF + 0.004, 0.0310)], 0.0038, 0.0046, "AluminiumGrey", bevel=0.0004, smooth=0)
        geo.prism(m, rounded(-HALF + 0.0060, HALF - 0.0060, 0.0362, 0.0382, 0.0009, 3), 0.0038, 0.0043, "GlowGreenSoft", bevel=0.0002)
        if side > 0:
            geo.push(m)
            geo.decal("memento", (-0.0290, 0.0240, 0.0046), X, Y, height=0.0076)
            geo.prism(np.eye(4), [(0.0040, 0.0160), (0.0056, 0.0160), (0.0110, 0.0330), (0.0094, 0.0330)], 0.0044, 0.0049, "AccentGreen", bevel=0.0001, smooth=0)
            geo.pop()
    # Bar of light between the teeth, seen from above
    geo.box((-0.0425, -HALF + 0.0020, z - 0.0009), (-0.0310, HALF - 0.0020, z + 0.0009), "GlowGreenSoft", 0.0003)
    return (-0.0240, 0.0360, GAP + 0.0055), 0.66


def hippocamp_1(geo, z):
    """Black board, a violet foil covers the chips of one side."""
    stick(geo, z, "PcbBlack", 0.0315)
    chips(geo, z, 1, 4, 0.0125)
    geo.prism(side_frame(z, 1, 0.0016), rounded(-0.0560, 0.0560, 0.0155, 0.0300, 0.0010, 2), 0, 0.00012, "CopperFoil", bevel=0)
    geo.decal("ram_hippocamp", (-0.0228, 0.0230, z + 0.00175), Y, -X, width=0.0540)
    return (-0.0228, -0.0290, GAP + 0.0019), 0.66


def hippocamp_2(geo, z):
    """Black spreader with slanted ribs and a wavy upper edge, no light."""
    stick(geo, z, "PcbBlack", 0.0315)
    edge = [(y, 0.0362 + 0.0022 * math.sin((y / HALF) * math.pi * 2.5)) for y in np.linspace(HALF, -HALF, 34)]
    for side in (-1, 1):
        m = side_frame(z, side)
        geo.prism(m, [(-HALF - 0.0005, 0.0100), (-HALF + 0.020, 0.0100), (-HALF + 0.024, 0.0125), (HALF - 0.024, 0.0125), (HALF - 0.020, 0.0100), (HALF + 0.0005, 0.0100), *edge], 0, 0.0024, "AluminiumBlack", bevel=0.0006)
        for k in range(5):
            a = 0.0300 + k * 0.0058
            for s in (-1, 1):
                geo.prism(m, [(s * a, 0.0150), (s * (a + 0.0022), 0.0150), (s * (a + 0.0096), 0.0325), (s * (a + 0.0074), 0.0325)], 0.0022, 0.0029, "AccentPink" if k == 0 else "AluminiumGrey", bevel=0.0002, smooth=0)
        if side > 0:
            geo.push(m)
            geo.decal("hippocamp", (0, 0.0270, 0.0024), X, Y, width=0.0430)
            geo.pop()
    cover = [(-(p[1] + 0.0002), p[0], z) for p in edge]
    geo.tube(cover, 0.0016, "AccentPink", 6, True)
    return (-0.0185, 0, GAP + 0.0033), 0.62


def hippocamp_3(geo, z):
    """Tall crest like the back of a seahorse, light flows through its waves."""
    stick(geo, z, "PcbBlack", 0.0315)
    ys = np.linspace(HALF, -HALF, 40)

    def crest(y, low, high, waves):
        u = y / HALF
        body = math.cos(u * math.pi / 2 * 0.82) ** 0.8
        return low + (high - low) * body + 0.0013 * math.cos(u * math.pi * waves)

    for side in (-1, 1):
        m = side_frame(z, side)
        lower = [(-HALF - 0.0005, 0.0100), (HALF + 0.0005, 0.0100)]
        geo.prism(m, lower + [(y, crest(y, 0.0290, 0.0370, 0)) for y in ys], 0.0006, 0.0042, "NickelBlack", bevel=0.0008)
        geo.prism(m, [(y, crest(y, 0.0240, 0.0310, 0)) for y in ys[4:-4]] + [(y, crest(y, 0.0225, 0.0290, 0)) for y in ys[4:-4][::-1]], 0.0040, 0.0047, "GlowVioletSoft", bevel=0.0002)
        if side > 0:
            geo.push(m)
            geo.decal("hippocamp", (0.0010, 0.0238, 0.0042), X, Y, width=0.0500)
            geo.pop()
    # Body of frosted light, seven arches
    geo.prism(side_frame(z - 0.0026, 1, 0), [(-HALF + 0.0010, 0.0250), (HALF - 0.0010, 0.0250)] + [(y * 0.985, crest(y, 0.0335, 0.0480, 11)) for y in np.linspace(HALF, -HALF, 100)], 0, 0.0052, "GlowVioletSoft", bevel=0.0009)
    for k in range(5):                         # dark ribs hold it
        y = (k - 2) * 0.0242
        high = crest(y, 0.0335, 0.0480, 0) + 0.0022
        geo.prism(frame((0, y - 0.0013, z), Z, -X), [(-0.0049, 0.0280), (0.0049, 0.0280), (0.0049, high - 0.0060), (0.0030, high), (-0.0030, high), (-0.0049, high - 0.0060)], -0.0026, 0, "NickelBlack", bevel=0.0004, smooth=0)
    return (-0.0152, 0.0, GAP + 0.0051), 0.62


def engramm_1(geo, z):
    """Black board, higher than the others, two rows of chips on each side."""
    stick(geo, z, "PcbBlack", 0.0400)
    chips(geo, z, 2, 8, 0.0108, 0.0100, 0.0148)
    geo.decal("ram_engramm", (-0.0258, 0.0200, z + 0.0016), Y, -X, width=0.0560)
    geo.prism(side_frame(z, 1, 0.0016), rounded(-0.0620, -0.0130, 0.0218, 0.0298, 0.0008, 2), 0, 0.0001, "InkBlack", bevel=0)
    return (-0.0258, -0.0375, GAP + 0.0019), 0.66


def engramm_2(geo, z):
    """Copper sheets with long grooves, a window shows the two rows of chips."""
    stick(geo, z, "PcbBlack", 0.0400)
    chips(geo, z, 2, 8, 0.0108, 0.0100, 0.0148, 0)
    for side in (-1, 1):
        m = side_frame(z, side, 0.0012)
        window = [(0.0140, 0.0150), (0.0560, 0.0150), (0.0600, 0.0190), (0.0600, 0.0350), (0.0180, 0.0350), (0.0140, 0.0310)]
        geo.prism(m, [(-HALF - 0.0005, 0.0105), (HALF + 0.0005, 0.0105), (HALF + 0.0005, 0.0390), (HALF - 0.0030, 0.0420), (-HALF + 0.0030, 0.0420), (-HALF - 0.0005, 0.0390)], 0, 0.0022, "CopperBrushed", [window], bevel=0.0005, smooth=0)
        for k in range(3):                     # bars in front of the window
            h = 0.0195 + k * 0.0055
            geo.prism(m, rounded(0.0135, 0.0605, h - 0.0008, h + 0.0008, 0.0006, 2), 0.0009, 0.0018, "CopperBrushed", bevel=0.0002)
        for k in range(2):
            h = 0.0135 + k * 0.0258
            geo.prism(m, rounded(-HALF + 0.0040, 0.0090, h - 0.0006, h + 0.0006, 0.0005, 2), 0.0020, 0.0027, "Copper", bevel=0.0002)
        geo.prism(m, rounded(-HALF + 0.0040, 0.0090, 0.0165, 0.0365, 0.0012, 2), 0.0020, 0.0025, "NickelBlack", bevel=0.0002)
        if side > 0:
            geo.push(m)
            geo.decal("engramm", (-0.0265, 0.0312, 0.0025), X, Y, height=0.0072)
            geo.pop()
    geo.box((-0.0418, -HALF + 0.0040, z - 0.0030), (-0.0405, HALF - 0.0040, z + 0.0030), "CopperBrushed", 0.0004)
    return (-0.0218, -0.0265, GAP + 0.0039), 0.58


def engramm_3(geo, z):
    """Black frame, copper pipe along the top, a glowing net of nerves on the side."""
    stick(geo, z, "PcbBlack", 0.0400)
    top = 0.0455
    for side in (-1, 1):
        m = side_frame(z, side)
        geo.prism(m, [(-HALF - 0.0005, 0.0100), (HALF + 0.0005, 0.0100), (HALF + 0.0005, top - 0.0060), (HALF - 0.0060, top), (-HALF + 0.0060, top), (-HALF - 0.0005, top - 0.0060)], 0, 0.0036, "AluminiumBlack", bevel=0.0007, smooth=0)
        geo.prism(m, rounded(-HALF + 0.0040, HALF - 0.0040, 0.0252, 0.0418, 0.0020, 3), 0.0034, 0.0040, "PlasticGloss", bevel=0.0002)
        geo.push(m)
        geo.decal("dendrites", (0, 0.0335, 0.0040), X, Y, width=0.1080, lit=True)
        if side > 0:
            geo.decal("engramm", (-0.0400, 0.0180, 0.0036), X, Y, height=0.0066)
        geo.pop()
    # Heat pipe on two copper saddles, between them light
    pipe = 0.0510
    ends = HALF - 0.0050
    geo.tube([(-0.0400, -ends, z), (-0.0460, -ends, z), (-pipe, -ends + 0.0055, z), (-pipe, -0.0200, z), (-pipe, 0.0200, z), (-pipe, ends - 0.0055, z), (-0.0460, ends, z), (-0.0400, ends, z)], 0.0030, "Copper", 12, False, 5)
    for y in (-0.0400, 0, 0.0400):
        geo.prism(frame((0, y - 0.0035, z), Z, -X), [(-0.0046, 0.0445), (0.0046, 0.0445), (0.0046, 0.0510), (0.0034, 0.0548), (-0.0034, 0.0548), (-0.0046, 0.0510)], -0.0070, 0, "CopperBrushed", bevel=0.0006, smooth=0)
    geo.box((-0.0474, -HALF + 0.0110, z - 0.0026), (-0.0440, HALF - 0.0110, z + 0.0026), "GlowAmber", 0.0006)
    return (-0.0180, 0.0260, GAP + 0.0043), 0.62


BUILD = {f"ram_{brand}_{number}": globals()[f"{brand}_{number}"] for brand in ("memento", "hippocamp", "engramm") for number in (1, 2, 3)}


def run(folder, wanted):
    for name, build in BUILD.items():
        if wanted(name):
            geo = Geo()
            for z in (0.0, GAP):
                label, scale = build(geo, z)
            part = Part(name)
            part.node("Body", geo)
            part.empty("Label", label, Y, -X, scale=scale)
            part.export(folder, distance=0.02)
