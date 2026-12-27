"""CPUs: Corvex (warm, massive lids), Quillon (cool, open silicon), Tessarix (violet, everything made of tiles).

Origin: middle of the lower side, lies on the socket. The upper side faces -X and is always CPU_H high, there lies the cooler.
Generation 1: small lid with parts around it, 2: large lid, 3: high-end. The steel frame of the socket leaves 18.6 mm around
the middle free at the height of 1.3 to 2.3 mm.
"""
from common import *

TOP = L.CPU_H
MARK = [(-0.0225, -0.0185, -0.0225, -0.0185)]      # corner with the golden triangle


def base(geo, mat, contacts=21):
    h_box(geo, -0.0225, 0.0225, -0.0225, 0.0225, 0, 0.0012, mat, 0.0002)
    step = 0.0399 / contacts
    for i in range(contacts):                 # contacts on the lower side
        for j in range(contacts):
            geo.quad((0.00005, (j - (contacts - 1) / 2) * step, (i - (contacts - 1) / 2) * step), Y, Z, step * 0.58, step * 0.58, "Gold")


def corner_mark(geo, mat="Gold", size=0.0028, at=-0.0218, h=0.00125):
    geo.push(face_frame())
    geo.add([(at, at, h), (at + size, at, h), (at, at + size, h)], [(0, 0, 1)] * 3, [[0, 1, 2]], mat)
    geo.pop()


def cap_row(geo, z0, z1, y0, y1, count, size=(0.0011, 0.0016), h=0.0012, tall=0.0008):
    """Tidy row of ceramic capacitors from one corner to the other."""
    for i in range(count):
        t = i / max(1, count - 1)
        z, y = z0 + (z1 - z0) * t, y0 + (y1 - y0) * t
        w, d = size
        h_box(geo, z - w / 2, z + w / 2, y - d / 2, y + d / 2, h, h + tall, "Ceramic", 0)
        for side in (-1, 1):
            h_box(geo, z - w / 2 - 0.00003, z + w / 2 + 0.00003, y + side * d * 0.36 - d * 0.15, y + side * d * 0.36 + d * 0.15, h, h + tall + 0.00004, "Nickel", 0)


def label_field(geo, y, width, height=0.0066, mat="InkBlack", h=TOP):
    """Printed dark field behind the name, the text of the game is light."""
    geo.prism(face_frame(), rounded(-width / 2, width / 2, y - height / 2, y + height / 2, 0.0008, 3), h, h + 0.00003, mat, bevel=0)


def corvex_1(geo):
    base(geo, "Substrate")
    f = face_frame()
    a = 0.0122
    lid = [(-a, -a + 0.004), (-a + 0.004, -a), (a, -a), (a, a), (-a, a)]
    geo.prism(f, [(p * 1.09, q * 1.09) for p, q in lid], 0.0012, 0.0018, "Nickel", bevel=0.0002, smooth=0)
    geo.prism(f, lid, 0.0017, TOP, "Nickel", bevel=0.0006, smooth=0)
    geo.decal("corvex", (-TOP, 0.0068, 0.0004), Z, Y, height=0.0033)
    geo.decal("laser_corvex", (-TOP, 0.0014, 0.0004), Z, Y, height=0.0052)
    label_field(geo, -0.0066, 0.0226, 0.0052)
    corner_mark(geo)
    # Around the lid lie the parts that later move below it
    for side in (-1, 1):
        cap_row(geo, -0.0100, 0.0100, side * 0.0164, side * 0.0164, 9)
        cap_row(geo, side * 0.0166, side * 0.0166, -0.0095, 0.0095, 7, (0.0016, 0.0011))
    tiny_parts(geo, (-0.0212, 0.0212, 0.0186, 0.0212), 12, 3, MARK, 0.0012, apart=True)
    tiny_parts(geo, (-0.0180, 0.0212, -0.0212, -0.0186), 10, 4, MARK, 0.0012, apart=True)
    return -0.0066, 0.42


def corvex_2(geo):
    base(geo, "Substrate")
    f = face_frame()
    a, b = 0.0180, 0.0158
    lower = [(-a, -b), (-b, -b), (-b, -a), (b, -a), (b, -b), (a, -b), (a, b), (b, b), (b, a), (-b, a), (-b, b), (-a, b)]
    geo.prism(f, lower, 0.0012, 0.0024, "Nickel", bevel=0.0003, smooth=0)
    geo.prism(f, rounded(-b, b, -b, b, 0.0010, 3), 0.0022, TOP, "Nickel", bevel=0.0005)
    geo.decal("corvex", (-TOP, 0.0104, 0), Z, Y, height=0.0042)
    geo.decal("laser_corvex", (-TOP, 0.0034, -0.0036), Z, Y, height=0.0062)
    geo.decal("matrix_dark", (-TOP, 0.0034, 0.0114), Z, Y, height=0.0056)
    label_field(geo, -0.0076, 0.0290)
    corner_mark(geo)
    tiny_parts(geo, (-0.0215, 0.0215, 0.0192, 0.0212), 14, 3, MARK, 0.0012, apart=True)
    tiny_parts(geo, (-0.0215, 0.0215, -0.0212, -0.0192), 14, 4, MARK, 0.0012, apart=True)
    return -0.0076, 0.54


def corvex_3(geo):
    """Lid with eight arms like a spider, gold plated, rows of capacitors between the arms."""
    base(geo, "SubstrateBlack", 17)
    f = face_frame()
    a, b, arm = 0.0182, 0.0138, 0.0042
    outline = []
    for turn in range(4):
        w = turn * math.pi / 2
        for p, q in ((b, -b), (b, -0.0088 - arm / 2), (a, -0.0088 - arm / 2), (a, -0.0088 + arm / 2), (b, -0.0088 + arm / 2), (b, 0.0088 - arm / 2), (a, 0.0088 - arm / 2), (a, 0.0088 + arm / 2), (b, 0.0088 + arm / 2)):
            outline.append((p * math.cos(w) - q * math.sin(w), p * math.sin(w) + q * math.cos(w)))
    geo.prism(f, outline, 0.0012, 0.0024, "GoldSatin", bevel=0.0003, smooth=0)
    c = 0.0030
    geo.prism(f, [(-b + c, -b), (b - c, -b), (b, -b + c), (b, b - c), (b - c, b), (-b + c, b), (-b, b - c), (-b, -b + c)], 0.0022, TOP - 0.0002, "GoldSatin", bevel=0.0005, smooth=0)
    geo.prism(f, [(-0.0118, -0.0094), (-0.0094, -0.0118), (0.0094, -0.0118), (0.0118, -0.0094), (0.0118, 0.0094), (0.0094, 0.0118), (-0.0094, 0.0118), (-0.0118, 0.0094)], TOP - 0.0003, TOP, "NickelBlack", bevel=0.0001, smooth=0)
    geo.decal("corvex_light", (-TOP, 0.0070, 0), Z, Y, height=0.0034)
    geo.decal("laser_light", (-TOP, 0.0010, -0.0032), Z, Y, height=0.0048)
    geo.decal("matrix_light", (-TOP, 0.0010, 0.0084), Z, Y, height=0.0042)
    for side in (-1, 1):
        geo.prism(f, rounded(-0.0100, 0.0100, -0.0035 if side < 0 else -0.0103, -0.0031 if side < 0 else -0.0099, 0.0001, 1), TOP, TOP + 0.00004, "Gold", bevel=0)
        cap_row(geo, -0.0045, 0.0045, side * 0.0160, side * 0.0160, 6, (0.0010, 0.0024), tall=0.0010)
        cap_row(geo, side * 0.0160, side * 0.0160, -0.0045, 0.0045, 6, (0.0024, 0.0010), tall=0.0010)
        cap_row(geo, -0.0180, 0.0180, side * 0.0206, side * 0.0206, 20, (0.0010, 0.0016))
    corner_mark(geo)
    return -0.0067, 0.42


def quillon_1(geo):
    """Round lid on a blue board."""
    base(geo, "SubstrateBlue")
    m = face_frame()
    geo.lathe(m, [(0.0150, 0.0012), (0.0150, 0.0019), (0.0147, 0.0022), (0.0134, 0.0022), (0.0132, 0.0024), (0.0132, TOP - 0.0005), (0.0127, TOP), (0, TOP)], "Nickel", 48, 40)
    geo.decal("quillon", (-TOP, 0.0058, 0), Z, Y, height=0.0042)
    geo.decal("laser_quillon", (-TOP, 0.0000, 0.0020), Z, Y, height=0.0044)
    label_field(geo, -0.0060, 0.0200, 0.0046)
    corner_mark(geo)
    for sz in (-1, 1):
        for sy in (-1, 1):
            for k in range(3):
                h_box(geo, sz * (0.0150 + k * 0.0022) - 0.0008, sz * (0.0150 + k * 0.0022) + 0.0008, sy * 0.0160 - 0.0013, sy * 0.0160 + 0.0013, 0.0012, 0.0019, "Ceramic", 0.0001)
    cap_row(geo, -0.0200, 0.0200, 0.0206, 0.0206, 14, (0.0009, 0.0015))
    cap_row(geo, -0.0170, 0.0200, -0.0206, -0.0206, 13, (0.0009, 0.0015))
    return -0.0060, 0.37


def quillon_2(geo):
    base(geo, "SubstrateBlue")
    f = face_frame()
    a = 0.0180
    geo.prism(f, rounded(-a, a, -a, a, 0.0030, 5), 0.0012, 0.0022, "Nickel", bevel=0.0003)
    geo.prism(f, [(-0.0165, -0.0120), (-0.0120, -0.0165), (0.0165, -0.0165), (0.0165, 0.0120), (0.0120, 0.0165), (-0.0165, 0.0165)], 0.0020, TOP, "Nickel", bevel=0.0005, smooth=0)
    geo.decal("quillon", (-TOP, 0.0095, -0.0010), Z, Y, height=0.0050)
    geo.decal("laser_quillon", (-TOP, 0.0024, -0.0038), Z, Y, height=0.0062)
    geo.decal("matrix_dark", (-TOP, 0.0024, 0.0112), Z, Y, height=0.0054)
    label_field(geo, -0.0076, 0.0290)
    corner_mark(geo)
    tiny_parts(geo, (-0.0215, 0.0215, 0.0192, 0.0212), 14, 3, MARK, 0.0012, apart=True)
    tiny_parts(geo, (-0.0215, 0.0215, -0.0212, -0.0192), 14, 4, MARK, 0.0012, apart=True)
    return -0.0076, 0.54


def quillon_3(geo):
    """No lid any more: seven blue pieces of silicon in a steel ring."""
    base(geo, "SubstrateBlack", 17)
    f = face_frame()
    a = 0.0182
    inner = [(-0.0150, -0.0062), (0.0150, -0.0062), (0.0150, 0.0118), (0.0118, 0.0150), (-0.0118, 0.0150), (-0.0150, 0.0118)]
    geo.prism(f, rounded(-a, a, -a, a, 0.0030, 5), 0.0012, TOP - 0.0003, "Nickel", [inner], bevel=0.0004)
    # Dies: one in the middle for the connections, three on each side for the work
    dies = [(-0.0038, 0.0038, -0.0040, 0.0130, "DieTeal")]
    for side in (-1, 1):
        for k in range(3):
            y = -0.0038 + k * 0.0061
            dies.append((*sorted((side * 0.0050, side * 0.0132)), y, y + 0.0052, "DieBlue" if (k + side) % 2 else "DieBlueLight"))
    for z0, z1, y0, y1, mat in dies:
        h_box(geo, z0 - 0.0004, z1 + 0.0004, y0 - 0.0004, y1 + 0.0004, 0.0012, 0.0016, "InkBlack", 0.0001)
        h_box(geo, z0, z1, y0, y1, 0.0014, TOP, mat, 0.00015)
        for k in range(1, 4):                 # fine lines of the cores
            z = z0 + (z1 - z0) * k / 4
            geo.quad((-TOP - 0.00002, (y0 + y1) / 2, z), Z, Y, 0.00008, (y1 - y0) * 0.94, "InkBlack")
        geo.quad((-TOP - 0.00002, (y0 + y1) / 2, (z0 + z1) / 2), Z, Y, (z1 - z0) * 0.94, 0.00008, "InkBlack")
    label_field(geo, -0.0098, 0.0272, 0.0056, h=TOP - 0.0003)
    geo.decal("quillon", (-TOP + 0.0003, -0.0149, -0.0062), Z, Y, height=0.0030)
    geo.decal("matrix_dark", (-TOP + 0.0003, -0.0148, 0.0118), Z, Y, height=0.0030)
    corner_mark(geo)
    for side in (-1, 1):
        cap_row(geo, -0.0195, 0.0195, side * 0.0204, side * 0.0204, 24, (0.0009, 0.0016))
        cap_row(geo, side * 0.0204, side * 0.0204, -0.0170, 0.0170, 18, (0.0016, 0.0009))
    return -0.0098, 0.50


def tessarix_1(geo):
    """Fired ceramic with a small gold lid."""
    base(geo, "CeramicViolet", 19)
    f = face_frame()
    geo.prism(f, rounded(-0.0181, 0.0181, -0.0181, 0.0181, 0.0010, 2), 0.0012, 0.0026, "CeramicViolet", bevel=0.0003)
    geo.prism(f, rounded(-0.0126, 0.0126, -0.0060, 0.0142, 0.0006, 2), 0.0026, 0.0028, "Gold", bevel=0.0001)
    geo.prism(f, rounded(-0.0112, 0.0112, -0.0046, 0.0128, 0.0010, 2), 0.0026, TOP, "GoldSatin", bevel=0.0003)
    geo.decal("tessarix", (-TOP, 0.0084, 0), Z, Y, height=0.0026)
    geo.decal("laser_tessarix", (-TOP, 0.0016, -0.0010), Z, Y, height=0.0060)
    label_field(geo, -0.0112, 0.0290, 0.0060, h=0.0026)
    corner_mark(geo, "Gold", 0.0034, -0.0176, 0.00262)
    for k in range(9):                         # gold ends of the layers
        for side in (-1, 1):
            geo.quad((-0.0019, side * 0.01812, -0.0144 + k * 0.0036), Z * side, -X, 0.0012, 0.0008, "Gold")
            geo.quad((-0.0019, -0.0144 + k * 0.0036, side * 0.01812), -Y * side, -X, 0.0012, 0.0008, "Gold")
    return -0.0112, 0.53


def tessarix_2(geo):
    """Six cornered lid with engraved triangles."""
    base(geo, "SubstrateViolet")
    f = face_frame()
    r = 0.0182
    corners = [(r * math.cos(math.radians(60 * k)), r * 0.98 * math.sin(math.radians(60 * k))) for k in range(6)]
    geo.prism(f, [(p * 1.0, q * 1.12) for p, q in corners], 0.0012, 0.0022, "Nickel", bevel=0.0003, smooth=0)
    geo.prism(f, [(p * 0.92, q * 1.03) for p, q in corners], 0.0020, TOP, "Nickel", bevel=0.0006, smooth=0)
    for k in (1, 2, 4, 5):                    # engraved lines to the corners, the middle stays free for the text
        p, q = np.array(corners[k]) * [0.92, 1.03]
        d = unit(np.array([p, q, 0]))
        geo.push(f @ frame(d * 0.0130 + [0, 0, TOP + 0.00002], d, np.cross(Z, d)))
        geo.quad((0, 0, 0), X, Y, 0.0050, 0.00018, "InkBlack")
        geo.pop()
    for k in range(6):
        a, b = (np.array([*(np.array(corners[(k + s) % 6]) * [0.79, 0.88]), 0]) for s in (0, 1))
        d = b - a
        geo.push(f @ frame((a + b) / 2 + [0, 0, TOP + 0.00002], d, np.cross(Z, d)))
        geo.quad((0, 0, 0), X, Y, np.linalg.norm(d), 0.00018, "InkBlack")
        geo.pop()
    geo.decal("tessarix", (-TOP, 0.0084, 0), Z, Y, height=0.0027)
    geo.decal("laser_tessarix", (-TOP, 0.0022, -0.0040), Z, Y, height=0.0056)
    geo.decal("mark_tessarix_dark", (-TOP, 0.0024, 0.0094), Z, Y, height=0.0064)
    label_field(geo, -0.0062, 0.0240, 0.0052)
    corner_mark(geo)
    for sz in (-1, 1):
        for sy in (-1, 1):
            tiny_parts(geo, (*sorted((sz * 0.0150, sz * 0.0212)), *sorted((sy * 0.0140, sy * 0.0212))), 9, 7 + sz + 3 * sy, MARK, 0.0012, apart=True)
    return -0.0062, 0.44


def tessarix_3(geo):
    """Mosaic: sixteen tiles of silicon in a gold frame."""
    base(geo, "SubstrateBlack", 17)
    f = face_frame()
    a, b = 0.0182, 0.0150
    geo.prism(f, rounded(-a, a, -a, a, 0.0014, 3), 0.0012, 0.0026, "NickelBlack", bevel=0.0003)
    geo.prism(f, rounded(-b, b, -0.0074, b, 0.0008, 2), 0.0024, TOP - 0.0001, "GoldSatin", [rounded(-b + 0.0011, b - 0.0011, -0.0074 + 0.0011, b - 0.0011, 0.0004, 2)], bevel=0.0002)
    shades = ("DieViolet", "DieVioletLight", "DieVioletDark")
    cells = [(0, 0, 2, 2, 1), (2, 0, 1, 1, 0), (3, 0, 1, 1, 2), (4, 0, 1, 2, 0), (2, 1, 2, 1, 1), (0, 2, 1, 1, 2), (1, 2, 1, 1, 0), (2, 2, 1, 2, 2), (3, 2, 2, 2, 0), (0, 3, 2, 1, 1)]
    w, h = (2 * b - 0.0026) / 5, (b + 0.0074 - 0.0026) / 4
    for i, j, cw, ch, shade in cells:
        z0, y0 = -b + 0.0013 + i * w, -0.0074 + 0.0013 + j * h
        h_box(geo, z0 + 0.00022, z0 + cw * w - 0.00022, y0 + 0.00022, y0 + ch * h - 0.00022, 0.0024, TOP, shades[shade], 0.00018)
    label_field(geo, -0.0114, 0.0290, 0.0056, h=0.0026)
    for side in (-1, 1):
        geo.prism(f, rounded(-0.0150, 0.0150, -0.01475 if side < 0 else -0.00835, -0.01445 if side < 0 else -0.00805, 0.0001, 1), 0.0026, 0.00264, "Gold", bevel=0)
    geo.decal("tessarix_light", (-0.0026, -0.0163, 0), Z, Y, height=0.0019)
    corner_mark(geo)
    for side in (-1, 1):
        cap_row(geo, -0.0195, 0.0195, side * 0.0204, side * 0.0204, 26, (0.0008, 0.0016))
        cap_row(geo, side * 0.0204, side * 0.0204, -0.0170, 0.0170, 18, (0.0016, 0.0009))
    return -0.0114, 0.52


BUILD = {f"cpu_{brand}_{number}": globals()[f"{brand}_{number}"] for brand in ("corvex", "quillon", "tessarix") for number in (1, 2, 3)}


def run(folder, wanted):
    for name, build in BUILD.items():
        if wanted(name):
            geo = Geo()
            y, scale = build(geo)
            part = Part(name)
            part.node("Body", geo)
            part.empty("Label", (-0.00345, y, 0), Z, Y, scale=scale)
            part.export(folder, distance=0.01)
