# Names of models, nodes and files for update 1

Fixed for packages E (garages), F (PC parts) and G (servers) and for the Godot code of wave 2. Units are metres, Godot axes (Y up). Models contain no pictures, materials are set in Godot by their names.

## PC parts (F), `game/models/parts/`

- File: `<kind>_<brand>_<generation>.glb`, for example `cpu_corvex_2.glb`. Exceptions: `case_<brand>_<size 1-3>`, `board_<brand>_<slots 1-4>`, `case_old`.
- Generations by tier index (starts at 0): 1 = 0 to 3, 2 = 4 to 8, 3 = from 9. For GPUs: 1 = 0 to 1, 2 = 2 to 5, 3 = 6 to 10, 4 = from 11.
- Kinds with few tiers (CPU 6, cooler 4): CPU 1 = 0 to 1, 2 = 2 to 3, 3 = from 4. Cooler 1 = 0, 2 = 1 to 2, 3 = from 3. Power supply 1 = 0, 2 = 1 to 2, 3 = from 3.
- Brand index: existing brands keep theirs. New: GPU 3 `obsidra`, CPU 2 `tessarix`, RAM 2 `engramm`.
- Existing nodes stay: `Slot_Board`, `Slot_Psu`, `Slot_Ssd`, `Slot_Cpu`, `Slot_Cooler`, `Slot_Ram`, `Slot_Gpu1` to `Slot_Gpu4`, `Panel_Side`, `RearFan`, `Fan_Rear`, `Fan_Front_N`, `Fan_N`, `SlotCover_N`, `Header_Small`, `Header_Large`, `Label`. Measurements in `blender/parts/layout.py`.

## Servers (G), `game/models/server/`

- `rack.glb`: origin in the middle of the bottom, front faces +Z. Nodes `Slot_Server1` (lowest) to `Slot_Server4`, `Cover_1` to `Cover_4` (blind plates of empty bays), `Door` if there is one.
- Parts: `srv_<kind>_<brand>_<generation>.glb`, brands 0 `stratorack`, 1 `colossum`, generations 1 to 2 (tier index 0 to 3, from 4). Kinds as for PCs.
- `srv_case_*`: origin in the middle of the bottom at the front edge, pulls out along +Z. Nodes `Panel_Top`, `Slot_Board`, `Slot_Psu`, `Slot_Ssd`, `Label`, `Power_Button`.
- `srv_board_*`: `Slot_Cpu`, `Slot_Cooler`, `Slot_Ram`, `Slot_Gpu1` to `Slot_Gpu8`. All parts: `Label`, fans `Fan_N`.

## Garages (E), `game/models/room/`

- `garage_1.glb` to `garage_3.glb`. The current `room.glb` stays until wave 2.
- Meshes with baked light: `Shell`, `Fixtures`, `Furniture`, `Clutter`. Moving: `Hatch_Flap`, `Fuse_Switch`, `Fluid`.
- Empties: `Place_Pc1` to `Place_Pc4`, `Place_Rack`, `Place_Monitor`, `Place_Keyboard`, `Place_Mouse`, `Place_Hatch`, `Place_FuseBox`, `Place_LedBoard`, `Place_Thermometer`, `Place_Cooling1` to `Place_Cooling5`, `Place_Start`. With the same meaning as the constants in `GarageRoom.cs`.
- `garage_<n>.json`: size of the room, lamps with their energy, collision boxes (centre, size).
- Light: `game/textures/room/garage_<n>/light_on_<0-3>.exr` and `light_off_<0-3>.exr`.
