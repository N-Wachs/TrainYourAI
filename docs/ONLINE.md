# Multiplayer

How the multiplayer of TrainYourAI is built. Read this before changing anything that the players of a lobby share. Why it was decided this way is in `archive/PLAN_UPDATE_1_5.md`.

## Structure

- `simulation/Online/` - several players in one game, without any network code. Only the host has the real game and calls `Step`. A guest has a copy (`Game.CreateCopy`): each command method first does its checks, then `if (Send(new ...)) return ...;`, and only then changes something. The host runs it in `Game.Execute`, which trusts nothing. `StateSender` finds the changes for the guests, `Game.Apply` writes them into the existing objects.
- A new command needs: the record in `GameCommand.cs` and its `JsonDerivedType`, `Send` in the method, a case in `Game.Execute.cs` and a use in `OnlineTests.AGuestCanDoEverything`. A new list or object in `GameState` that changes often should become a thing of its own in `SharedState.GetThings`, everything else is sent by itself. Models and tokenizers are only sent after a change that `SharedState.GetStamp` notices.
- `simulation/Online/HostSession.cs` and `GuestSession.cs` - joining, password, colours, limits and updates, tested in `SessionTests`. All messages are in `OnlineMessage.cs`, `PacketStream` cuts them into packets because Epic only takes about 1,100 bytes.
- `game/scripts/online/` - `OnlineHub` (autoload) holds the connection. Every change between solo and a lobby builds the scene anew, the new `GarageGame` takes its game from the hub. `EpicLobbies` is the real service, `LocalLobbies` only for the online test. `OnlineFlow` decides which window comes next, `OnlineWindow` shows it. Nothing may contact Epic before the player has agreed.
- Epic shows a new lobby in the search only after up to about 4 seconds or more and allows about 30 searches per minute and player. So the open list refreshes itself every 4 seconds (`OnlineFlow.KeepListFresh`).
- In a lobby Esc only opens the menu, the tree is never paused. A guest never saves (`GarageGame.Save`). Commands of a guest give no result at once, what is created comes with the next update.
- What players see of each other is no part of `GameState`: `Presence.cs` (place, view, activity, page, cursor, about 15 times per second) and the one `PackageState`, both in the sessions. `PlayersInRoom.cs` shows it and sends the own one. `Game.OpenMachines` is not saved and keeps a machine off while somebody works on it.
- A page of the PC interface on which something can be chosen gives it in `InterfacePage.Selection` as names with spaces between them (`Choices`), otherwise cursors of others point at the wrong thing. A button with such a name as `PlaceName` gets a line in the colour of every other player who has chosen it. Names with `~` do not fade the cursor.
- `simulation/Training/TrainingPlan.cs` - what is chosen for the next training, one for all players of a lobby, in the sessions and not saved. Changes only as `PlanEdit` through `PcInterface.EditPlan`. A slider has to be grabbed before it can be moved, the shares of the datasets are locked together because each changes the others. A guest shows its own changes at once and repeats them on top of the plan of the host until that has seen them.
- Online saves are in `online/<id>/` of the save folder with `info.json` and a `backup/` from before the last lobby.
- `game/addons/epic-online-services-godot/` - plugin for Epic Online Services, not in the repository because it contains the SDK of Epic. `tools/epic/get_plugin.py` loads it.
- `ILobbySession` is what host and guest have in common, `OnlineHub.Session` is the one of this player. Only what really differs asks for `Host` or `Guest`.
- A new message needs: the record with its `JsonDerivedType` in `OnlineMessage.cs`, a case in `Receive` of the other side and an entry in `MessageTests`. Messages of guests are limited unless `HostSession.IsLimited` names them as free.
- Messages only have to fit to the same version, the host refuses every other one. So every released change needs a new version. `Hello`, `Refused`, the order of `RefusalReason` and the packets must stay readable for all versions.

## Tests

- Online test with two games on one PC (about 1 minute): start both at the same time with an own `APPDATA` each and the same empty folder: `--path game -- onlinetest host <folder>` and `... guest <folder>`. `onlinetest epic <folder>` opens a real lobby at Epic for a moment, needs the access data. A real guest through Epic needs a second PC or a second Windows account on the same PC (start the game with `runas`), Epic counts each account as its own player.
- Test with four games (figures, package, working together, cursors, sorting, about 1 minute): the same with `onlinetest party0 <folder>` (host) to `party3`. For a bad connection put a UDP relay with delay and loss in front of port 47815 and write its port into `<folder>/detour.txt`.
