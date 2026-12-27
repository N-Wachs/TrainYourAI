"""Positions shared by make_textures.py (draws the prints) and the Blender scripts (map them onto the objects)."""

LABEL_SIZE = 2048

# x, y, width, height in pixels, y from the top
LABELS = {
    "shipping": (0, 0, 560, 400),
    "fragile": (0, 410, 560, 160),
    "paint_1": (570, 0, 1000, 256),
    "paint_2": (570, 266, 1000, 256),
    "paint_3": (570, 532, 1000, 256),
    "box_fan": (0, 580, 460, 460),
    "box_moving": (570, 800, 640, 420),
    "crate": (1220, 800, 560, 200),
    "warning": (1590, 0, 300, 300),
    "fuses": (1220, 1010, 720, 70),
    "thermometer": (1760, 1090, 280, 900),
    "gauge": (1220, 1090, 300, 300),
    "toolbox": (0, 1050, 520, 110),
    "cooler": (0, 1170, 560, 150),
    "poster": (0, 1330, 480, 680),
    "calendar": (490, 1330, 420, 600),
    "led": (920, 1400, 800, 60),
    "plan": (920, 1596, 400, 450),
    "licence": (920, 1470, 520, 120),
    "sign_server": (1590, 310, 440, 237),
    "sign_extinguisher": (1590, 560, 220, 220),
}

KEYBOARD_SIZE = (0.44, 0.14)
_UNIT = 0.019


def _keys():
    result = []

    def row(y, texts, x=0.0, start=0.0095, gap=0.0165):
        x += start
        for text in texts:
            width = 1.0
            if isinstance(text, tuple):
                text, width = text
            if text is not None:
                result.append((text, x, y, width * _UNIT - 0.0012, _UNIT - 0.0012))
            x += width * _UNIT

    top = 0.012
    row(top, ["Esc", (None, 1), "F1", "F2", "F3", "F4", (None, 0.5), "F5", "F6", "F7", "F8", (None, 0.5), "F9", "F10", "F11", "F12",
              (None, 0.25), "Prt", "Scr", "Brk"])
    y = top + _UNIT * 1.3
    row(y, ["^", "1", "2", "3", "4", "5", "6", "7", "8", "9", "0", "-", "=", ("Back", 2), (None, 0.25), "Ins", "Home", "PgU",
            (None, 0.25), "Num", "/", "*", "-"])
    y += _UNIT
    row(y, [("Tab", 1.5), "Q", "W", "E", "R", "T", "Y", "U", "I", "O", "P", "[", "]", ("\\", 1.5), (None, 0.25), "Del", "End", "PgD",
            (None, 0.25), "7", "8", "9", "+"])
    y += _UNIT
    row(y, [("Caps", 1.75), "A", "S", "D", "F", "G", "H", "J", "K", "L", ";", "'", ("Enter", 2.25), (None, 3.5), "4", "5", "6", "+"])
    y += _UNIT
    row(y, [("Shift", 2.25), "Z", "X", "C", "V", "B", "N", "M", ",", ".", "/", ("Shift", 2.75), (None, 1.25), "^", (None, 1.25), "1", "2", "3", "Ent"])
    y += _UNIT
    row(y, [("Ctrl", 1.25), ("Sys", 1.25), ("Alt", 1.25), ("", 6.25), ("Alt", 1.25), ("Fn", 1.25), ("Menu", 1.25), ("Ctrl", 1.25),
            (None, 0.25), "<", "v", ">", (None, 0.25), ("0", 2), ".", "Ent"])
    return result


KEYS = _keys()
