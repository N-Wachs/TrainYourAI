# TrainYourAI

TrainYourAI is a first-person incremental game built with Godot 4.8 (.NET / C#). Start in a small garage with an old PC, craft tokenizers, train AI models, release them on the market, and reinvest your earnings into better GPUs, server racks, and larger rooms.

## Download and Play

1. Download the latest `TrainYourAI-<version>-windows.zip` from the Releases page.
2. Extract the archive.
3. Run `TrainYourAI.exe`.

The exported Windows build checks for new releases on startup and can install updates from inside the game.

## Repository Structure

- `simulation/` - Game rules and state in plain C# (no Godot dependency).
- `simulation.tests/` - xUnit tests, including full-game pacing tests.
- `game/` - Godot 4.8 (.NET) project, scenes, scripts, data, models, and audio.
- `blender/` - Python scripts used to build the 3D models.
- `tools/sound/` - Scripts for synthesizing and levelling game audio.
- `tools/epic/` - Loads the plugin for Epic Online Services.
- `ui_drafts/` - HTML drafts of the interface.
- `docs/` - Notes about multiplayer and finished plans.

## Building from Source

Requires Godot 4.8 .NET, .NET 10 SDK (or newer) and Python. The first command loads the plugin for Epic Online Services, without access data multiplayer is off:

```powershell
python tools/epic/get_plugin.py
dotnet build
dotnet test simulation.tests
```

Then open `game/project.godot` in Godot 4.8 .NET or run it from the command line.

## Music and Audio Credits

Some background music tracks (`music_5.ogg`, `music_6.ogg`, and `music_7.ogg` in `game/sounds/`) were generated using **Google DeepMind's Lyria 4** music generation model.

All other music tracks, Freesound CC0 recordings, and synthesized sound effects are listed in [CREDITS.md](CREDITS.md). Third-party engine and runtime notices are in [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).

## License

See [LICENSE](LICENSE). The repository is public so the game can be downloaded and the source code can be read, but it is not open source.
