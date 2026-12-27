# TrainYourAI - agent notes

Sync rule: `CLAUDE.md`, `AGENTS.md` and `GEMINI.md` in this folder are identical. After changing one, copy it to the other two.

Incremental game in first person: train an AI in a garage, earn money, upgrade PCs. Hobby project. The full design and all phases are in `PLAN.md`. Read it before working on a feature.

## Working rules

- The user approved building the whole game at once. After that: changes only as the user wishes.
- New windows and big redesigns of the PC interface are made as HTML in `ui_drafts/` first, unless the user says otherwise.
- Realistic look with a lot of detail, above all the inside of the PCs. Invented brands only.
- Code, comments, file names and texts of the game in English.

## Structure

- `simulation/` - game rules as plain C#. Must never reference Godot. All commands go through `Game` (partial class: hardware, tokenizer, training, market), everything that is saved is in `GameState`. `simulation.tests/` - xUnit tests, `PacingTests` plays the whole game with a scripted player.
- `game/` - Godot project. Displays the state and sends commands to the simulation. Numbers are in `game/data/balance.json`, texts in `game/data/content/`.
- `game/scripts/interface/` - the PC interface. `game/scripts/garage/` - PCs in the room, packages, installing. `game/scripts/models/` - materials for the models.
- `blender/` - Python scripts that build all models. The `.glb` files contain no pictures, the materials are set in Godot by their names. `tools/sound/` makes the sounds.
- `GarageGame.cs` - main script, switches between walking, sitting and pause. `Player.cs` - walking, view, object under the crosshair (`IUsable` on the collision body).
- Installing: the state in `Game` changes first, `PcView.cs` always follows `State.Pcs` and plays the animation afterwards. So leaving in the middle is safe.
- `garage/SaveStore.cs` - save game with a backup, in `user://`. The self test uses its own folder `user://selftest/`.
- Memory: one parameter needs 1 KB. The rules calculate in parameters, texts for VRAM, RAM and storage use `NumberTexts.Memory`.
- `ComputerStation.cs` - PC with monitor, the interface is drawn into a texture (`InterfaceViewport.cs`) and always stays on the 3D screen. Never draw it as 2D above the view, the user does not want that. `MonitorView.cs` - camera movement, turns mouse positions into positions on the screen.
- The interface is always 1600 x 900 in its own coordinates. The texture has the resolution at which it is displayed while seated.
- `ui_drafts/pc_interface/index.html` - draft with the approved look of the interface. Its rules are older than `PLAN.md`.
- `UiStyle.cs` - modern look of all interface elements (colours, font, buttons), the same as in the draft. No old-fashioned or retro interface.
- `InputActions.cs` - all keys. Change the mouse mode only through `MouseCapture`.

## Commands

- Engine: `../Godot_v4.8-stable_mono_win64/Godot_v4.8-stable_mono_win64_console.exe`, Godot 4.8 .NET, net10.0.
- Blender without a window: `E:/Programme/Blender/blender.exe --background --factory-startup --python <script>`.
- Run `dotnet build` before starting from the command line.
- Tests: `dotnet test simulation.tests`
- Self test in the game (about 2 minutes, can save pictures): `--path game -- selftest [folder]`. It ignores real keys and mouse. Also try other window formats with `--resolution 1680x720`.

## Pitfalls

- Tone mapping is linear, so the interface keeps its colours on the 3D screen. Changing it needs a correction in the screen material.
- Right click is handled in `GarageGame._Input`, because panels of the interface would swallow it.
