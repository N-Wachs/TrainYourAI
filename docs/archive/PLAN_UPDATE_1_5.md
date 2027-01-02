# TrainYourAI - Plan for update 1.5.0: Multiplayer

Status: approved by the user on 2026-12-31, including the recommendations in chapter 11. Step 1 is finished: the user approved the look in `ui_drafts/update_1_5/` on 2026-12-31 without changes. The code is made on the branch `update-1.5.0`, steps 0 and 2 to 5 are finished, in step 6 the user tested a guest through Epic with a second Windows account on the same PC on 2027-01-01, everything worked. Two different internet connections are not tested. `PLAN.md` stays valid for everything that is not mentioned here.

Contents: 1 Goal, 2 Rules, 3 In the garage, 4 On the PC, 5 Lobby and menus, 6 Special cases, 7 Technology, 8 Steps, 9 Tests, 10 Risks, 11 Decided suggestions, 12 Not in 1.5.0

---

## 1. Goal

Up to four players share one garage: same money, same PCs, same models. One of them hosts, the others join. The connection runs through Epic Online Services, no own server is needed. Players are simple beans for now, real characters come later if multiplayer proves to be fun.

---

## 2. Rules

Decided by the user:

| Topic | Decision |
|---|---|
| Players | Up to 4 including the host |
| Rights | Everyone can do everything in the game. Only the host can remove players from the lobby |
| Colours | Blue, green, yellow, purple. Given out randomly, each only once |
| Username | Required for online. Duplicates are allowed, it is only for display |
| Save games | Several named online saves, stored at the host. The solo game stays separate |
| Pause | Esc only opens the own menu, the game continues |
| Rating | One shared task, the first click counts. Sorting happens in one shared order |
| Token search | Same tokenizer: shared text. Different tokenizers: different texts |
| PC pages | Everyone chooses page, category and selection for themselves |
| Open PC | Several players can work on it at the same time |
| Bigger garage | All move at once, as in solo |
| Messages | Online only adds joining and leaving. Existing messages (delivery, training finished) appear for all |
| Host leaves | The lobby ends, guests return to their solo game |
| Balancing | Unchanged, looked at after the first real rounds |
| Communication | None in the game |
| Connection | Always through Epic's relay, so players do not see each other's IP |

---

## 3. In the garage

**Bean**
- A capsule in the player colour with two eyes, so you can see where it looks. Name above it, always turned to you.
- Beans walk through each other. Closer than about 0.8 m they become transparent. While you sit at the monitor or work on a PC, beans in front of your camera are hidden.
- Footsteps of others are heard from their direction.

**Icon above the bean**, small and grey:

| Icon | Meaning |
|---|---|
| Monitor | Is at the PC |
| Screwdriver | Works on an open PC or rack |
| Pause | Has the menu open |

The bean stays where the player was standing.

**Outline**
- New, also in solo: the object under the crosshair gets a thin white outline. Today there is only the dot and the text with E and F.
- Objects that others look at get an outline in their colour. Several players: the outlines lie around each other, your own white is always the innermost.
- Applies to everything that can be used: PC, rack, power button, monitor, package, fuse box.

**Open PC**
- Several players can work on it. Everyone sees parts coming and going, and what the others point at in their colour.
- If two want to use the same part or place, the first one gets it. The second one gets a short message.
- It closes when the last player has left. Until then it cannot be switched on. If someone leaves with "switch on", it starts as soon as the last one is out.

**Package**
- Only one player can carry it, everyone sees it in front of the bean.
- If the carrier leaves the lobby, it drops to the floor there.

---

## 4. On the PC

**Cursors**
- Your own cursor has your colour, but only online. Others are shown in their colour with a small name.
- Fully visible if the other player sees the same thing (same page, category and selection). Otherwise faded, because it would point at something different for you.
- Only cursors of players on the same page are visible.

**Dock on the left**
- A small cursor symbol in the player colour on every page where another player is. Two or three players: the symbols stand in a row.

**Shared things**

| Page | What is shared |
|---|---|
| Training | Task, answers, writing speed, sorting order, focus. The first click counts |
| Tokenizer | Text, found places and progress per tokenizer. The first click of a pair belongs to each player, once the pair is chosen it is shared |
| Result of a training | Appears for everyone. The first decision counts |
| Everything else | Values are the same, the selection is your own |

**Protection against late clicks:** every click says which task it was meant for. If someone else was faster, it is ignored instead of counting for the next task.

---

## 5. Lobby and menus

**Pause menu** gets the item "Multiplayer". In a lobby, the menu has: Continue, Players, Settings, What's new, Leave lobby (host: Close lobby), Save and quit. "New game" is missing there.

**First time:** short notice that Epic processes technical data (IP address, anonymous device ID) for the connection. After that the username. Without agreement nothing is sent to Epic, the solo game never contacts Epic.

**Lobby list:** name, host, players (2/4), garage, lock symbol for password lobbies. Search by name, refresh button. Lobbies with another game version are greyed out with "Has version 1.5.1".

**Create lobby**
1. Choose an online save: continue, new game, or copy of the solo game. Rename and delete are here as well.
2. Lobby name, open or with password.

**Joining** is possible at any time while a place is free. After joining you stand at the starting point of the garage.

**Players window:** names with colours. The host sees "Remove" for everyone. Removed players cannot return to this lobby.

**Limits:** username 2 to 16 characters, lobby name 3 to 24, password 4 to 32.

---

## 6. Special cases

| Case | What happens |
|---|---|
| Host or guest joins from solo | The solo game is saved and stands still. Afterwards it continues exactly there |
| Guest loses the connection | Message, back to the solo game. Their bean disappears for the others, their colour becomes free |
| Host crashes | The online save is at most 30 seconds old, as in solo |
| Lobby is full or closed meanwhile | Message, the list refreshes |
| Wrong password | Message, after 3 attempts no more for this lobby |
| Two buy something with the last money | The host decides in order of arrival, the second one gets "Not enough money" |
| Someone deletes the model that another one is looking at | The page jumps to the next model, as today when something disappears |
| Someone switches off all PCs while others are at the monitor | All stand up, as in solo |
| A model is released with "Keep, quantize and release" | Only the player who clicked gets the market page |
| No internet or Epic is down | Multiplayer shows the reason, solo works normally |
| Update window appears | Never while in a lobby |

---

## 7. Technology

### 7.1 Who calculates

The host runs the only real simulation. Guests have a copy of the state for display and never calculate it further themselves. So nothing can drift apart, and random events only happen once.

- **Commands:** all commands (buy, install, rate and so on, about 50 places in the code) go through one new layer. In solo and at the host they run directly, at guests they are sent to the host. Commands use numbers instead of objects, because objects do not exist across the network.
- **Reading** stays as it is: the pages keep asking their local `Game`. That saves most of the rebuild.
- **State:** complete once when joining, then only the parts that changed, about 5 to 10 times per second. A late solo save has about 190 KB, compressed 62 KB, so sending everything again and again is not possible.
- Changes are written into the existing objects of the guest. The pages and the 3D PCs remember these objects, exchanging them would break them.
- **Positions, view direction and cursor:** about 15 times per second, smoothed in between.

### 7.2 What has to change in the rules

- Text for the token search per tokenizer instead of one for the whole game.
- Shared sorting order moves from the page into the state.
- Rating tasks get a number.
- Position and carrier of the package become part of the online session.

### 7.3 Where it goes

| Place | Content |
|---|---|
| `simulation/Online/` | Commands, state changes, checks. Plain C# without Godot, so it can be tested |
| `game/scripts/online/` | Epic, lobby, players, beans, cursors |
| `ui_drafts/update_1_5/` | HTML drafts |

### 7.4 Safety

- The host checks every command, limits how many per second are allowed and how long texts may be. A manipulated guest can do nothing that a normal player could not do as well.
- The password is never written into the public lobby data. The host checks it when somebody joins.
- Names are shown as plain text, so they cannot change the display.

### 7.5 Access data and public repository

- The Epic data stays outside of the repository. The release workflow gets it from GitHub secrets, a local build from the private folder.
- The workflow stops if one of the values or the file name appears in the repository.
- Builds without access data work, only multiplayer is switched off.
- The Epic SDK is not put into the repository, because its licence for that is unclear. The workflow downloads the plugin and checks its checksum. `THIRD_PARTY_NOTICES.md` is extended.
- The finished game contains the data, this cannot be avoided. Before the release the client policy is reduced to what is needed.

---

## 8. Steps

| Step | Content | Done when |
|---|---|---|
| 0 | Wait for 1.4.0, create the branch, include the plugin, adapt the workflow | The game with plugin builds and exports, also in the workflow |
| 1 | HTML drafts: menus, lobby list, create lobby, players, cursors, dock symbols, icons above the bean | **The user has approved the look** |
| 2 | Command layer and state copy, without network | Solo plays exactly as before, a copy stays identical over a whole played game |
| 3 | Connection, lobby, password, online saves, joining and leaving | Two games on one PC are in the same garage |
| 4 | Garage: beans, outlines, icons, package, working together on a PC | Everything from chapter 3 works |
| 5 | PC: cursors, dock symbols, shared rating and token search | Everything from chapter 4 works |
| 6 | Tests, performance, private test build | **The user tests with a friend** |
| 7 | Improvements from the test, client policy, notes, update log | **The user approves the release** |

Steps 4 and 5 are independent of each other after step 3. If the test in step 6 is no fun, the outline and the command layer still remain useful, the rest can be left out of the release.

---

## 9. Tests

- **Rules:** the scripted player plays the whole game, a copy follows only through the sent changes. At the end both must be identical.
- **Commands:** every command as a guest, late clicks, two at the same time, invalid and too large data.
- **Two to four games on one PC** through an internal direct connection, each with its own `APPDATA`. This way is not visible to players.
- **Bad connection:** 200 ms delay and lost packets.
- **Real:** two PCs on different internet connections through Epic. Only possible with a second person, because one PC always counts as the same Epic player.
- **Updater:** real update from 1.4.0 to 1.5.0, because new DLLs are added.
- **Self test** of the solo game stays complete.

---

## 10. Risks

| Risk | Answer |
|---|---|
| Strangers in open lobbies can sell or delete everything | Password lobbies, removing players, automatic backup (see 11.1) |
| Guests feel a delay when clicking | Buttons react at once, the result comes a moment later. Measured in step 3 |
| The state copy misses something and shows wrong values | Test over the whole game. In play, a checksum is compared regularly, if it differs the state is sent again |
| Four players make the game too fast | Known, balancing comes after the test |
| Insulting names in open lobbies | No filter in 1.5.0. The host can remove players, but not strangers' lobby names in the list |
| Outline costs performance or looks bad on detailed models | Tried first in step 4, otherwise a soft glow |
| Epic changes conditions or ends the service | Network and game are separated, another service could be put in its place |
| All players need the same version | The version is shown in the list, the updater offers the new one |

---

## 11. Decided suggestions

The user approved all four recommendations: 1 to 3 are built, 4 is not.

1. **Automatic backup:** each time a lobby is opened, the online save is copied. If someone ruins everything, the host can go back to it. *Recommendation: yes, little work and the only protection against vandals.*
2. **Lobby list shows a warning for open lobbies:** "Everyone can join and sell everything" when creating one. *Recommendation: yes.*
3. **Your own colour is visible to you:** small colour dot with your name at the edge of the screen, because you cannot see your own bean. *Recommendation: yes.*
4. **Name on the outline:** the name appears next to the object another player looks at. *Recommendation: no, colour is enough and it gets crowded quickly.*

---

## 12. Not in 1.5.0

Real characters, chat, voice, pings, taking over as host, copies of the save for guests, more than 4 players, visible LAN mode, statistics per player.
