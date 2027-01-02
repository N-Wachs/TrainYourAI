# TrainYourAI - agent notes

Sync rule: `CLAUDE.md`, `AGENTS.md` and `GEMINI.md` in this folder are identical. After changing one, copy it to the other two.

Incremental game in first person: train an AI in a garage, earn money, upgrade PCs. Hobby project. The full design is in `PLAN.md`. Read it before working on a feature. `PLAN_UPDATE_1.md` explains the changes of update 1, `PLAN_UPDATE_1_5.md` the multiplayer of 1.5.0.

## Working rules

- The user approved building the whole game at once. After that: changes only as the user wishes.
- New windows and big redesigns of the PC interface are made as HTML in `ui_drafts/` first, unless the user says otherwise.
- Realistic look with a lot of detail, above all the inside of the PCs. Invented brands only.
- Code, comments, file names and texts of the game in English.

## Structure

- `simulation/` - game rules as plain C#. Must never reference Godot. All commands go through `Game` (partial class: hardware, machines, tokenizer, token search, training, RSI, market), everything that is saved is in `GameState`. `simulation.tests/` - xUnit tests, `PacingTests` plays the whole game with a scripted player.
- `simulation/Online/` - several players in one game, without any network code. Only the host has the real game and calls `Step`. A guest has a copy (`Game.CreateCopy`): each command method first does its checks, then `if (Send(new ...)) return ...;`, and only then changes something. The host runs it in `Game.Execute`, which trusts nothing. `StateSender` finds the changes for the guests, `Game.Apply` writes them into the existing objects.
- A new command needs: the record in `GameCommand.cs`, `Send` in the method, a case in `Game.Execute.cs` and a use in `OnlineTests.AGuestCanDoEverything`. A new list or object in `GameState` that changes often should become a thing of its own in `SharedState.GetThings`, everything else is sent by itself. Models and tokenizers are only sent after a change that `SharedState.GetStamp` notices.
- `simulation/Online/HostSession.cs` and `GuestSession.cs` - joining, password, colours, limits and updates, tested in `SessionTests`. All messages are in `OnlineMessage.cs`, `PacketStream` cuts them into packets because Epic only takes about 1,100 bytes.
- `game/scripts/online/` - `OnlineHub` (autoload) holds the connection. Every change between solo and a lobby builds the scene anew, the new `GarageGame` takes its game from the hub. `EpicLobbies` is the real service, `LocalLobbies` only for the online test. `OnlineFlow` decides which window comes next, `OnlineWindow` shows it. Nothing may contact Epic before the player has agreed.
- Epic shows a new lobby in the search only after up to about 4 seconds or more and allows about 30 searches per minute and player. So the open list refreshes itself every 4 seconds (`OnlineFlow.KeepListFresh`).
- In a lobby Esc only opens the menu, the tree is never paused. A guest never saves (`GarageGame.Save`). Commands of a guest give no result at once, what is created comes with the next update.
- What players see of each other is no part of `GameState`: `Presence.cs` (place, view, activity, page, cursor, about 15 times per second) and the one `PackageState`, both in the sessions. `PlayersInRoom.cs` shows it and sends the own one. `Game.OpenMachines` is not saved and keeps a machine off while somebody works on it.
- `garage/Outlines.cs` - lines around objects, also in solo: copies of the shapes on render layer 20 are drawn into a mask, a shader draws the lines. New usable objects need an `OutlineTarget` and a name in `PlayersInRoom.GetName` and `FindTarget`.
- A page of the PC interface on which something can be chosen gives it in `InterfacePage.Selection` as names with spaces between them (`Choices`), otherwise cursors of others point at the wrong thing. A button with such a name as `PlaceName` gets a line in the colour of every other player who has chosen it. Names with `~` do not fade the cursor.
- `simulation/Training/TrainingPlan.cs` - what is chosen for the next training, one for all players of a lobby, in the sessions and not saved. Changes only as `PlanEdit` through `PcInterface.EditPlan`. A slider has to be grabbed before it can be moved, the shares of the datasets are locked together because each changes the others. A guest shows its own changes at once and repeats them on top of the plan of the host until that has seen them.
- All saves are below one folder: `savegame.json` (solo) and `online/`. The player can choose another one (`GameSettings.SaveFolder`, empty means `user://`), `settings.json` and `visit.json` always stay in `user://`. `simulation/Saves/SaveFolders.cs` copies, compares and only then deletes, `SaveFolderFlow.cs` asks the player. If the chosen folder is missing at the start, nothing is saved until the player has decided.
- Online saves are in `online/<id>/` of the save folder with `info.json` and a `backup/` from before the last lobby.
- `game/addons/epic-online-services-godot/` - plugin for Epic Online Services, not in the repository because it contains the SDK of Epic. `tools/epic/get_plugin.py` loads it.
- `game/` - Godot project. Displays the state and sends commands to the simulation. Numbers are in `game/data/`: `hardware.json` (parts, servers, garages, power), `datasets.json` (datasets, kinds, focuses, tests), `balance.json` (the rest). Texts in `game/data/content/`.
- `game/scripts/interface/` - the PC interface. `game/scripts/garage/` - PCs in the room, packages, installing. `game/scripts/models/` - materials for the models.
- `Pc` is every machine, also a server (`Form`). A model has to fit into one machine, never add up the memory of several. `MachineJob` is its job. All texts about machines come from `simulation/Texts/MachineTexts.cs`.
- `blender/` - Python scripts that build all models. The `.glb` files contain no pictures, the materials are set in Godot by their names. Names of files, nodes and places are in `blender/NAMES.md`. `tools/sound/cut_recordings.py` cuts the recordings from Freesound (runs in Blender, sources in `CREDITS.md`), `tools/sound/make_sounds.py` makes the other sounds.
- `GarageGame.cs` - main script, switches between walking, sitting and pause. `Player.cs` - walking, view, object under the crosshair (`IUsable` on the collision body).
- `GarageRoom.cs` builds the room of the current garage level from `garage_<n>.glb` and `.json` (`RoomPlan.cs`), only this one is loaded. `MachineView.cs` is the base of `PcView.cs` and `RackView.cs`.
- Server racks have no door and no cover plates, the user wants to see the modules at any time.
- Installing: the state in `Game` changes first, `MachineView.cs` always follows `State.Pcs` and plays the animation afterwards. So leaving in the middle is safe.
- `garage/SaveStore.cs` - save game with a backup, in `user://`. The self test uses its own folder `user://selftest/`.
- `game/data/update_log.json` - versions and their features, the newest first. **The first entry is the version of the game.** For a release add a new entry with version, date and features, the player sees everything since the last visit. Rules in `simulation/Updates/`.
- `game/scripts/updates/` - `UpdateFlow.cs` runs once after the start: what is new, then the search for a newer release on GitHub. The download is unpacked into `.update/` in the folder of the game, the new version starts there without a window (`install-update`), waits for the end of the game, swaps the files and starts it. Only active in the exported game, never in the self test.
- `.github/workflows/release.yml` - every push to `main` runs the tests and makes a draft release with the complete game as a ZIP. The user publishes it. If the version is already published, the draft is called "Test build". The updater needs the file name `TrainYourAI-<version>-windows.zip` and the tag `v<version>`.
- Memory: one parameter needs 1 KB. The rules calculate in parameters, texts for VRAM, RAM and storage use `NumberTexts.Memory`.
- `ComputerStation.cs` - PC with monitor, the interface is drawn into a texture (`InterfaceViewport.cs`) and always stays on the 3D screen. Never draw it as 2D above the view, the user does not want that. `MonitorView.cs` - camera movement, turns mouse positions into positions on the screen.
- The interface is always 1600 x 900 in its own coordinates. The texture has the resolution at which it is displayed while seated.
- `ui_drafts/pc_interface/index.html` - draft with the approved look of the interface. Its rules are older than `PLAN.md`.
- `UiStyle.cs` - modern look of all interface elements (colours, font, buttons), the same as in the draft. No old-fashioned or retro interface.
- `InputActions.cs` - all keys. Change the mouse mode only through `MouseCapture`.

## Commands

- Engine: `../Godot_v4.8-stable_mono_win64/Godot_v4.8-stable_mono_win64_console.exe`, Godot 4.8 .NET, net10.0.
- Blender without a window: `E:/Programme/Blender/blender.exe --background --factory-startup --python <script>`.
- Once after cloning or in a new worktree: `python tools/epic/get_plugin.py`, otherwise the build stops with a hint.
- Run `dotnet build` before starting from the command line.
- Export: `--headless --path game --export-release "Windows Desktop" <folder>/TrainYourAI.exe`, needs the export templates. `LICENSE`, `THIRD_PARTY_NOTICES.md`, `CREDITS.md` and `licenses/` belong into every published build.
- Tests: `dotnet test simulation.tests`. Faster in parts at the same time after one build: `--no-build --filter "FullyQualifiedName~PacingTests"` and `!~`. Tests that measure time belong into `TimingTests`, they run alone after the others.
- Which tests to run (the two slow ones, `PacingTests` and `PcJobsTests.CpuOptimizerSkipsAndPausesWhenAllUsefulTokensFound`, take minutes, the rest is fast):
  - While working: only the test classes that fit the change, without the two slow ones unless the change concerns them.
  - `PacingTests`: only after changes of game rules or balance (prices, income, training, tokens, hardware), not for pure interface changes.
  - Self test: only when something in `game/` or its behaviour changes. Online tests: only when something the players share changes.
  - Before every pull request: all unit tests once, at the end. Repeat only what a later change can affect.
- Self test in the game (about 3 minutes, can save pictures): `--path game -- selftest [folder]`. It ignores real keys and mouse. Also try other window formats with `--resolution 1680x720`.

- Online test with two games on one PC (about 1 minute): start both at the same time with an own `APPDATA` each and the same empty folder: `--path game -- onlinetest host <folder>` and `... guest <folder>`. `onlinetest epic <folder>` opens a real lobby at Epic for a moment, needs the access data. A real guest through Epic needs a second PC or a second Windows account on the same PC (start the game with `runas`), Epic counts each account as its own player.
- Test with four games (figures, package, working together, cursors, sorting, about 1 minute): the same with `onlinetest party0 <folder>` (host) to `party3`. For a bad connection put a UDP relay with delay and loss in front of port 47815 and write its port into `<folder>/detour.txt`.

## Publishing an update

1. Add a new entry at the top of `game/data/update_log.json` (version, date, title, features). Short texts for players, no technical details. Never change the version of a published entry.
2. Run the tests and the self test. After changes in `game/scripts/updates/` also test a real update: export a copy with a lower version that asks a local server instead of GitHub, in its own folder and with its own `APPDATA`. Include a locked game file, the old version has to come back.
3. Push to `main` only when the user says so. The workflow takes about 15 minutes and creates the draft `v<version>`. Pushing again before publishing replaces the ZIP of the same draft.
4. Publish only when the user says so. All players are offered the version at their next start, and the tag can never be changed or deleted afterwards. A mistake is fixed with a new, higher version.

- A push without a new entry only creates a "Test build" draft. Never publish it.
- A broken updater cannot repair itself, players would have to download the next version by hand. So keep the name of the ZIP, the form of the tag, `TrainYourAI.exe` and the feature lines in the release text (`- **Name**: text`), published versions rely on them.
- The new version installs itself, so `install-update <process> <folder>` has to keep working for the calls of all older versions.
- The access data of Epic is never in the repository, not even in an ignored file. The workflow writes it next to the finished game from the GitHub secrets `EPIC_PRODUCT_ID`, `EPIC_SANDBOX_ID`, `EPIC_DEPLOYMENT_ID`, `EPIC_CLIENT_ID` and `EPIC_CLIENT_SECRET`. Without them multiplayer is off in that build.
- The repository is public: no passwords, keys, private data or files with an unclear licence. New sounds, pictures or libraries go into `CREDITS.md` or `THIRD_PARTY_NOTICES.md`.

## Pitfalls

- A normal start uses the save game of the user in AppData. For checks use the self test, or set `APPDATA` to another folder.
- Run Godot with `--headless --import` after new or changed models.
- Tone mapping is linear, so the interface keeps its colours on the 3D screen. Changing it needs a correction in the screen material.
- Right click is handled in `GarageGame._Input`, because panels of the interface would swallow it.
