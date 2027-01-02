# TrainYourAI - Plan for update 1

Status: approved by the user on 2026-12-27, with at most 4 subagents at the same time. Step 0 and wave 1a (A to D) are finished on the branch `update-1`. Wave 1b (E, F, G) is finished and merged. The user approved the look of garages, servers and PC parts on 2026-12-28 and released wave 2. Wave 2 (H, I, J, K) and the finish are done on 2026-12-28. The final numbers are in `PLAN.md` and the data files, the ones below are the starting values. Based on the feedback of the first full playthrough. `PLAN.md` stays valid for everything that is not mentioned here and is updated at the end.

Contents: 1 Findings, 2 New rules, 3 How the work is split, 4 Step 0, 5 Wave 1, 6 Your check, 7 Wave 2, 8 Finish, 9 Assumptions, 10 Risks

---

## 1. Findings

Measured with your save game (5.8 hours, best model 60T) and the real rules.

| Feedback | Cause |
|---|---|
| Power runs out | Fuse and cooling end at level 5 (15,000 W), the power supply at 2,500 W. `PLAN.md` promised endless levels, they were never built |
| Only General at the start and at the end | The five other kinds all start between 30M and 10B. Their last dataset ends at 600B, after that only General gets new ones |
| Hardware looks the same | CPU, cooler, RAM, SSD and power supply have one model per brand for all tiers. GPUs change only twice |
| Tokens stay at two letters | The limit grows by only 10 per tenfold memory. Your 109 tokens reach 1.6 letters per token |
| Token view gives the answer away | Always choosing the answer with the longest tokens is right in 80 % of the "Letters" tasks and 100 % of the "Syllables" tasks. Pure guessing would be 33 % |

**More tokens make the last problem worse:** with 1,000 whole words, the same trick finds 91 % in "Spelling" and about 80 % in "Small talk" and "Idioms". So both have to be solved together. One reason is that only the good answers are part of the texts in which tokens are found.

---

## 2. New rules

All numbers are starting values, the balancing in wave 2 sets the final ones.

### 2.1 Machines instead of shared memory

- A machine is a PC or a server. **A model has to fit into one machine**, memory is no longer added up.
- Every machine has one job: `Free`, `Training`, `RSI` or `Token search`.
- One training at a time, as now. RSI needs one machine, token search can run on several.
- Storage (SSD) stays shared, because finished models only lie there.
- The token limit still uses the memory of all machines, so every machine helps.

**Example:** PC 1 has 16 GB, PC 2 has 6 GB. PC 1 trains a 16 GB model, a finished 6 GB model does RSI on PC 2. A second 16 GB model does not fit on PC 2.

**Shown everywhere in the same way:**

| Place | Text |
|---|---|
| Looking at a PC from outside, bottom of the display | `PC 2 - VRAM 6 GB, RAM 4 GB - RSI: General 4` |
| Choosing a model, it fits | `Needs 5.2 GB. PC 2 has 6 GB VRAM. Fits` |
| Fits only with RAM | `Needs 8 GB. PC 2 has 6 GB VRAM + 4 GB RAM. Fits, but slower` |
| Does not fit | `Needs 16 GB. PC 2 has 6 GB VRAM + 4 GB RAM. Does not fit` |

RAM is only mentioned when the VRAM alone is not enough.

### 2.2 RSI

- **Earlier:** the place for PC 2 is available from 100K parameters for about $250 (now 5M and $3,000). That is after about 25 instead of 55 minutes.
- **Choose what it trains:** any number of focuses, or "All". Among the chosen ones it always takes the weakest.
- **Speed:** how long RSI reads depends on the tokens per second and the tokenizer of its model on its machine, no longer a fixed 2.5 seconds. A model that fills its VRAM needs about as long as before, a small one on a strong machine almost no time.
- The job stays on the machine and continues with the next training. Focuses that the new model does not have are skipped.

### 2.3 Token search by a model

A finished model on a free machine searches for tokens for one tokenizer.

| Rule | Value |
|---|---|
| Time per attempt | `1,000 / tokens per second`, at least 10 s, at most 60 s. 100 tok/s = 10 s, 33 tok/s = 30 s |
| Chance | 80 % for your biggest model, 15 points less for every tenfold smaller, at least 20 % |
| Failed | No token, the next attempt starts |
| Better tokens | All candidates are sorted by how many tokens they really save. The biggest model picks from the best 5, the weakest from the best 100 |
| Candidates | Whole words and frequent word parts from the datasets of the tokenizer |
| Tokenizer full | Tokens that are never used any more are replaced first (`th` after `the`, `that` and `this` exist). Otherwise the search pauses |

Because the chance compares with your own biggest model, it works in the early game too.

**New token limit:** `10 * (memory / 20 MB) ^ 0.28`. Exponent and maximum (first 5,000) are in the data files, so the number can be changed later.

| Memory of all machines | Now | New |
|---|---|---|
| 20 MB | 10 | 10 |
| 1 GB | 26 | 30 |
| 100 GB | 46 | 108 |
| 10 TB | 66 | 393 |
| 300 TB | 81 | about 1,000 |

1,000 real tokens reach about 2.7 letters per token, 3,000 about 3.8. Models keep writing with their real tokens.

**By hand:** from a limit of 100 tokens on, a whole word can be marked in one go. Then its other places are searched as now. So the manual way stays useful.

### 2.4 Answers without a visible solution

- Noisy answers consist of **random tokens of the tokenizer**, not random letters. All three answers use the same share of known tokens and have about the same length.
- The difference is only in the order and the content: which tokens stand next to each other, where words end, what makes sense.
- Spelling mistakes swap known tokens, so a wrong word does not fall apart into single letters.
- Medium and bad answers are also part of the texts for tokens.
- **Measured goal:** choosing by longest, shortest, most or fewest tokens is right in at most 45 % for every focus, with 20, 100 and 1,000 tokens. This becomes a permanent test.

### 2.5 Datasets

- New kinds appear one after another, and each gets new datasets until the end.
- **Two new kinds** fill the gaps: Storyteller (early) and Medicine (late), each with 3 focuses, texts and a test.

| Kind | Now from | New from |
|---|---|---|
| General | Start | Start |
| Storyteller (new) | - | 500K |
| Multilingual | 30M | 8M |
| Homework | 100M | 80M |
| Assistant | 400M | 700M |
| Coding | 1B | 5B |
| Researcher | 10B | 40B |
| Medicine (new) | - | 250B |

- Endless part: every kind gets generated datasets (8 times the size each). The kinds take turns, so a new one unlocks about every 1.3 times of growth.
- Below 30M parameters, a specialist practises the normal focuses of its size (syllables, words). Its own focuses start with sentences.

### 2.6 Garage

| Level | Room | Machines | Available from | Price |
|---|---|---|---|---|
| 1 | Today's garage without the right rack | 2 PCs | Start | - |
| 2 | Bigger garage, about 8 x 8 m | 4 PCs | 30M | $20,000 |
| 3 | Workshop with a server corner, about 10 x 9 m | 4 PCs + 1 server | 3B | $200,000 |
| 4 | Server room, same workshop with a second rack | 4 PCs + 2 servers | 40B | $1,500,000 |

- Moving: short fade to black, then everything stands in the new room. Running trainings continue.
- The places for PC 3 and 4 are bought one by one. The empty rack comes with the garage, everything inside it has to be bought.
- Fuse, cooling and power supply become endless.

### 2.7 Hardware

- **Three generations of looks** for every kind of PC part: old and simple, modern, high-end. GPUs get four.
- **Every brand gets a real difference**, for example cheaper, quieter (less heat), more economical or faster. Today this is only true for GPU and CPU.
- One additional brand each for GPU, CPU and RAM.

### 2.8 Servers (confirmed by the user on 2026-12-27, rules are built)

**One rack is one server and one machine.** It has 7 bays:

| Bays | Module | Purpose | Needed |
|---|---|---|---|
| 5, free choice | GPU module | VRAM, as much as several graphics cards together | At least 1 |
| | Memory module | RAM | No |
| | Storage module | Storage for finished models | No |
| | Processor module | Faster answers | No |
| 1, fixed | Power unit | Watts for the whole rack | Yes |
| 1, fixed | Network unit | Connects the modules. The better it is, the faster they work together | Yes |

- The player decides the mix, for example 4 GPU modules and 1 memory module.
- VRAM and RAM of the modules in one rack add up. Two racks are never added up.
- Modules are pushed into the bay from the front and snap in. No case, no motherboard, no screws.
- Every module has endless tiers and two brands (Stratorack, Colossum).
- This replaces the servers with 8 parts of a PC from the first version of package A.

---

## 3. How the work is split

```
Step 0 (main agent): commit, split shared files, fixed interfaces
   |
Wave 1a, 4 subagents: A Rules | B Tokens | C Texts | D Drafts
   |
Wave 1b, 3 subagents: E Garages | F PC parts | G Servers
   |
Your check: HTML drafts and pictures of the models
   |
Wave 2, 4 subagents: H Interface 1 | I Interface 2 | J Garage in Godot | K Balancing
   |
Finish (main agent): merge, all tests, self test, notes -> you play
```

**So that they do not get in each other's way:**

1. Every subagent works in its own Git worktree on its own branch.
2. Every file has exactly one owner per wave. Whoever needs a change in another file reports it, the main agent makes it.
3. The interfaces are fixed in step 0 and compile from the start. Nobody waits for the result of another package.
4. Every package ends with its own checks. The main agent reviews and merges one branch after the other and runs all tests each time.
5. Your graphics card is shared: light baking (E) runs alone, not at the same time as other Blender renders.

---

## 4. Step 0: Foundation (main agent)

1. First commit of the current state. Worktrees are impossible without it.
2. Split `balance.json` into `balance.json` (general), `hardware.json` (parts, garage, power) and `datasets.json` (datasets, kinds, focuses, tests).
3. Move RSI from `Game.Training.cs` to `Training/Game.Rsi.cs`.
4. Create the new types and commands, with simple placeholders inside:
   - `PartId` gets `Form` (`pc` or `server`), `Pc` gets `Form` and `Job`
   - `MachineJob`: type, model, chosen focuses, tokenizer, progress
   - `TrainingRun.PcIndex`, `GameState.GarageLevel`
   - `GetFit(parameters, pc)`: fits, share in RAM, VRAM, RAM
   - `StartRsi`, `StartTokenSearch`, `StopJob`, `BuyGarage`
   - `TokenizerRules.FindCandidates`
5. Fix the names of models, slots and materials for E, F and G in `blender/NAMES.md`.
6. Save games: version 2. An old save is kept as `savegame_v1.json`, then a new game starts.

**Done when:** all 45 existing tests pass and the game starts.

---

## 5. Wave 1 (parallel, first A to D, then E to G)

### A Rules: machines, power, garage
- **Files:** `simulation/Hardware/`, `simulation/Training/Game.Training.cs`, `Game.Rsi.cs`, `simulation/Economy/`, `Game.cs`, `hardware.json`, new `MachineTests.cs`
- **Tasks:** 2.1, 2.2, 2.6 and the values of 2.7. Endless fuse, cooling and power supply. Low-level rule for specialists from 2.5. New next goals (garage, server, free machine).
- **Done when:** tests cover fitting per machine, every job, switching off a machine with a job, moving with a running training, a full rack, power up to tier 30

### B Tokens
- **Files:** `simulation/Language/Tokenizer.cs`, `Game.Tokenizer.cs`, new `TokenSearch.cs`, new `TokenTests.cs`
- **Tasks:** 2.3. Splitting has to become much faster: at the moment every token is tried at every position, which is too slow for thousands.
- **Done when:** time, chance and quality of the search are tested over many attempts, 5,000 tokens are measured in under 50 ms, no search blocks the picture

### C Texts, answers and datasets
- **Files:** `TaskMaker.cs`, `Speech.cs`, `GameData.cs`, `game/data/content/`, `datasets.json`, new `AnswerTests.cs`
- **Tasks:** 2.4 and 2.5. Texts for Storyteller and Medicine, more texts per dataset group, names for the endless datasets.
- **Done when:** the 45 % goal is reached for every focus, all tasks still have exactly one right solution, the unlock order is tested up to 1,000T

### D Interface drafts (HTML)
- **Files:** `ui_drafts/update_1/`
- **Tasks:** four clickable drafts in the approved look: machines with jobs and RSI with focus choice, training plan with machine choice, tokenizer with 1,000 tokens (search field, sorting, running search), shop for garage and server. Plus the line at the bottom when looking at a PC.
- **Done when:** all states exist (fits, fits with RAM, does not fit, no model, full) at 1600 x 900

### E Garages
- **Files:** `blender/room/`, `game/models/room/`, `game/textures/room/`
- **Tasks:** level 1 without the right rack, levels 2 and 3 as new rooms with door, fuse box, coolings and marked places. Level 4 is room 3 with a second rack place. Baked light for each room.
- **Done when:** pictures of all rooms from eye height, all places as named points in the model

### F PC parts
- **Files:** `blender/parts/`, `game/models/parts/`, `game/textures/parts/`, `PartMaterials.cs`, `PartModels.cs`
- **Tasks:** generations and new brands from 2.7
- **Done when:** close-up pictures of every part, all parts fit the existing slots, generations can be told apart from 1 m

### G Servers
- **Files:** new `blender/server/`, `game/models/server/`, `game/textures/server/`, new `ServerMaterials.cs`
- **Tasks:** rack with 5 module bays, one bay for power and one for network, the six modules of 2.8 in two brands and two generations, cables at the back, status lights
- **Done when:** pictures of the empty, half-full and full rack and of every module, slot names match `NAMES.md`

---

## 6. Your check

You look at the four HTML drafts and the pictures from E, F and G and say what should change. Only approved drafts go into Godot. The rules A to C are merged meanwhile.

---

## 7. Wave 2 (parallel)

### H Interface: training and RSI
- **Files:** `PlanView`, `TrainingPlan`, `RatingView`, `TestView`, `TrainingPage`, `ModelsPage`, `ChatPage`, new `MachinesPage`
- **Done when:** the approved drafts work with the real rules, the fit text is the same everywhere

### I Interface: tokenizer and shop
- **Files:** `TokenizerPage`, `TokenPaper`, `TokenLayer`, `TokenChip`, `ShopPage`, `MarketPage`, `DatasetChip`
- **Done when:** 5,000 tokens scroll smoothly, every endless level can be bought

### J Garage in Godot
- **Files:** `GarageRoom`, `GaragePlaces`, `GarageGame`, `GarageMood`, `Hud`, `Phone`, everything in `scripts/garage/` except `PartModels`
- **Tasks:** three rooms, moving, rack and servers with installing, line with VRAM, RAM and job when looking at a machine, display on the case
- **Done when:** every machine can be reached, built and opened in every room, at least 60 fps with 4 PCs and 2 full racks on your RTX 2060

### K Balancing
- **Files:** `PacingTests.cs`, numbers in `balance.json`, `hardware.json`, `datasets.json`
- **Tasks:** the scripted player uses machines, RSI, token search, garages and servers. Your save game is the reference for real speed.
- **Goals:** RSI after about 25 min, garage 2 after about 80 min, first server after about 2.5 hours, never more than 15 min without something new, 300B in 3 to 5 hours, power never stops an upgrade permanently
- **Done when:** all three playing styles reach the goals and 1,000T

Shared files of the interface (`Ui.cs`, `UiStyle.cs`, `PcInterface.cs`, `InterfacePageId.cs`) are prepared by the main agent before wave 2 starts.

---

## 8. Finish (main agent)

1. Merge everything, run all tests.
2. Extend `SelfTest.cs`: both moves, server, RSI with chosen focuses, token search. Run it in three window formats.
3. Measure the speed, check pictures of all rooms.
4. Update `PLAN.md` and the three agent notes.
5. You play. After that, only changes you want.

---

## 9. Assumptions

Confirmed by the user on 2026-12-27:

- One training at a time. Other machines do RSI or search for tokens.
- Your current save game does not continue in the new version, it is only kept as a file.
- Servers cannot be linked to hold one bigger model together.
- Two new kinds of datasets: Storyteller and Medicine.
- Four garage levels, the last one brings the second rack. At most 4 PCs and 2 servers (before: 4 servers).
- The drafts of package D are approved except for the servers. The game stays dark, no light style.

---

## 10. Risks

| Risk | Countermeasure |
|---|---|
| Memory per machine slows down the late game, because 6 PCs no longer add up | K measures this first, before all other numbers |
| Without the token trick, early tasks become too hard | Good answers stay pronounceable, bad ones clearly are not. You judge it while playing |
| RSI from minute 25 makes rating by hand pointless | RSI is right less often than a careful player and occupies a machine |
| Three rooms with baked light need more memory on the graphics card | Only the current room is loaded |
| 11 packages use many tokens | Never more than 4 subagents at the same time |

---

## 11. Idea for later

Several trainings at the same time, if the player has the machines for them. Not part of this update. The job of each machine (`MachineJob`) should not make this harder than necessary, but nothing is built for it now.

---

## 12. Notes from wave 1a for later packages

- **Playable state:** the version on `main`. On `update-1` the rules are ahead of the interface: servers, garages, token search and focus choice have no buttons yet.
- **Self test:** stops at "all six places are bought", because garage 1 has room for two PCs. It has to be adapted in the finish, the checks after it (interface, saving) do not run until then.
- **H:** `PlanView` still adds up the memory of all running PCs for its VRAM mark. `Game.StartHelper`, `StopHelper`, `GetHelperProblem`, `run.HelperModelId` and `HelperPc` are only there for the old interface and are removed with it.
- **I:** the tokenizer page has to handle `MarkedWord` and `Target`, call `ClickWord`, and correct the tip about the token limit. `UiStyle.GetKindColor` needs colours for `story` and `medicine`. Buying a module for a full rack without one of its kind: a warning instead of blocking, unless the user objects.
- **K:** 300B is reached after 1.8 h (fast), 3.0 h (normal) and 4.0 h (relaxed). Fast is too short, relaxed waits up to 19 min without a purchase. The scripted player does not use PC 2 to 4, RSI, token search or the second rack yet.

### Notes from wave 1b (for J)

**Garages (E)**
- After creating the `LightmapGIData`, set its bounds: `RenderingServer.LightmapSetProbeBounds(data.GetRid(), new Aabb(new Vector3(-w/2, 0, -d/2), new Vector3(w, h, d)))`. The current garage probably misses this too.
- Per room, read from the json: `wall_materials`, `open_yaw_degrees`, and `cooling` of the collision boxes (null = always there, otherwise from that cooling level on: 2 or 5).
- `garage_2` has 2 area lamps, `garage_3` has 3.
- The racks stand at y = 0.03 on a raised floor, there is no collision step.
- `Place_MousePad` is an extra empty. The sheet "Fuse plan" still says "Rack right".
- Not tested in the real game yet, only in the preview scene.

**Servers (G)**
- `ServerMaterials.Load("rack")`, `GetModuleName(kind, brand, tier)`, `SetLights(model, brightness, busy, time)`. Do not use the light part of `PartView` on the same model.
- Modules are children of `Slot_Bay1` to `Slot_Bay5`, `Slot_Psu` and `Slot_Network`. They move from (0, 0, 0.7) to (0, 0, 0). Hide the matching `Cover_*`.
- The rack has no door (wish of the user on 2026-12-28): it is always open, so the modules can be seen from the room.
- Cables are shown by state: `srv_cable_power_<1-5>`, `srv_cable_network_<1-5>`, `srv_cable_power_network`, `srv_cable_power_mains`.
- All fans turn the same way. `Power_Button` presses along -Z.
- `ServerMaterials` uses material names of `PartMaterials`. A full rack has about 500,000 triangles and 360 to 440 draw calls, the frame rate is not measured yet.

**PC parts (F)**
- `PartModels.GetGpuSize` is replaced by `GetGeneration(kind, tier)`. Cables use `Math.Min(generation, 3)`.
- `PartView.AddName` picks the text colour by brand (dark for Ohmage, Boreon and Attik), the text size comes from the scale of the `Label` node.
- Materials named `Glow*` go dark without power.
- For I: the shop still shows the same drawn symbol for every generation of a brand, so the new models are not visible there. `PartPictures` shows RAM almost only from its edge, a camera angle more from the front (+Z) would be better.
- For the finish: the frame rate with a garage full of top PCs is not measured. Pyrrhon 4 has 26,000 triangles, Boreon 3 has 22,700 (goal was 22,000).

---

## 13. Rules for wave 2 (H, I, J, K)

**Decisions of the user**
- The racks have no door, they are always open.
- Buying a module for a full rack without one of its kind: a warning, never blocked.
- The shop shows pictures of the real models instead of drawn symbols.

**Prepared by the main agent**
- Page `Machines` in the dock (`InterfacePageId`, icon, empty `MachinesPage`), `PcInterface.OpenMachine(Pc)` and `OpenTokenizer(Tokenizer)`.
- `UiStyle.Teal` for the token search, colours for `story` and `medicine`.
- `simulation/Texts/MachineTexts.cs`: all texts about machines (fit, job, line in the garage, missing parts). Use it, never write these texts a second time.

**Who owns what, in addition to section 7**

| Package | Files |
|---|---|
| H | `MachineTexts.cs`, `ModelTabs`, `MemoryZones`, `DigitRow`, `RatingDots`, `AnswerCard`, `ResultDialog`, `IndexCurve`, `StreakFlame`, `StorageBar`, `LayerButton`, new `MachineTextTests.cs` |
| I | `PartPictures.cs`, `PartModels.cs`, `PartTexts.cs`, `Pictures.cs`, `TokenPainter`, `TokenSwitch` |
| J | `ServerMaterials.cs`, `ComputerStation.cs`, `MonitorView.cs`, `Player.cs`, `Sound.cs`, everything else in `scripts/garage/` |
| K | `PacingTests.cs`, the numbers in the data files |
| Main agent | `Ui*.cs`, `UiStyle.cs`, `PcInterface.cs`, `InterfacePage*.cs`, `Section.cs`, `TipBox.cs`, `MessageBox.cs`, `SelfTest.cs`, the rest of `simulation/`, `PLAN*.md`, the agent notes |

Whoever needs a change in a file of somebody else writes it in the report, with the exact change. `StartHelper`, `StopHelper`, `GetHelperProblem`, `HelperModelId` and `HelperPc` are removed by the main agent after H and J are merged, so neither of them may use them any more.

**Working in the worktree**
- Never start the game normally and never touch the folder of the game in AppData: a normal start uses the save game of the user. For checks use an own scene that creates `Game` with a prepared `GameState` and makes pictures, started with `--path game res://<scene>.tscn`. Do not commit this scene.
- Everything that draws needs the graphics card. Before it: `mkdir E:/Documents/Coding/Godot/TrainYourAI/.claude/gpu.lock`, wait if it exists. Afterwards `rmdir`, also after an error. Hold it only for the run itself.
- Keep checks short, about a minute. Run independent slow commands at the same time, for example the pacing tests and all other tests (`--filter "FullyQualifiedName~PacingTests"` and `!~`) after one common build.
