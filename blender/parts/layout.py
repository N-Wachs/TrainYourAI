"""Shared measurements of all PC parts (metres, Godot axes: Y up, +Z front, components of the board point to -X).

Board origin: upper rear corner of the board, back side. z runs to the front, y downwards (negative), height h = -x.
"""

PCB = 0.0016                    # thickness of the circuit board
BOARD_DEPTH = 0.244             # z
BOARD_HEIGHT = {1: 0.244, 2: 0.244, 3: 0.305, 4: 0.305}

CPU_Z, CPU_Y = 0.100, -0.075
SOCKET_H = 0.0062               # upper side of the socket above the board surface
CPU_H = 0.0034                  # thickness of the CPU above that

RAM_Z = (0.1900, 0.1995, 0.2090, 0.2185)
RAM_Y = -0.0745
SLOT_Y = [-0.165 - i * 0.04064 for i in range(4)]
SLOT_Z0, SLOT_Z1 = 0.048, 0.137

ATX_Z, ATX_Y = 0.2335, -0.121   # 24 pin connector
EPS_Z, EPS_Y = 0.036, -0.0105   # 8 pin connector of the CPU
SATA_Z, SATA_Y = 0.2300, -0.206
CHIPSET_Z, CHIPSET_Y = 0.196, -0.222

GPU_POWER_Z = 0.150             # power connector of every GPU, faces -X
GPU_POWER_H = 0.1120            # its opening above the board surface
GPU_LENGTH = {1: 0.176, 2: 0.248, 3: 0.308, 4: 0.320}   # by generation

REAR_FAN_H, REAR_FAN_Y = 0.105, -0.075  # middle of the rear fan above the board surface

STANDOFF = 0.0065


class CaseSize:
    def __init__(self, kind, width, height, depth, tray_gap, board_top, psu_bottom, front_fans, fan_size, bezel):
        self.kind, self.w, self.h, self.d = kind, width, height, depth
        self.tray_x = width / 2 - tray_gap
        self.board_x = self.tray_x - STANDOFF           # back side of the board
        self.surface_x = self.board_x - PCB
        self.rear_z = -depth / 2 + 0.004                # outer side of the rear wall
        self.board_z = self.rear_z + 0.0025
        self.board_y = board_top
        self.psu_y = psu_bottom
        self.psu_x = self.tray_x - 0.0775
        self.front_fans, self.fan_size = front_fans, fan_size
        self.front_z = depth / 2 - bezel                # outer side of the front sheet


CASES = {
    "old": CaseSize("old", 0.200, 0.420, 0.420, 0.0165, 0.3190, 0.3225, 1, 0.092, 0.030),
    "mini": CaseSize("mini", 0.200, 0.420, 0.420, 0.0165, 0.4060, 0.0135, 2, 0.120, 0.028),
    "tower": CaseSize("tower", 0.220, 0.500, 0.480, 0.0200, 0.4580, 0.0165, 3, 0.120, 0.032),
    "big": CaseSize("big", 0.250, 0.580, 0.550, 0.0240, 0.5250, 0.0200, 3, 0.140, 0.036),
}
SSD_POSITION = {}               # middle of the back side of the SSD in the case
for _name, _case in CASES.items():
    if _name == "old":
        SSD_POSITION[_name] = (-0.0560, 0.2420, 0.110)
    else:
        SSD_POSITION[_name] = (_case.tray_x - 0.002, _case.board_y - 0.075, _case.board_z + 0.317)
