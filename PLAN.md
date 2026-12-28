# TrainYourAI - Game Plan

"TrainYourAI" is the working title. Status: the game is complete, update 1 (December 2026) is built in. How and why it was changed is in `PLAN_UPDATE_1.md`. `ui_drafts/` shows the approved look, its rules can be older than this plan.

Contents: 1 Concept, 2 Core loop, 3 The AI, 4 Training and parameters, 5 Money, 6 Hardware, 7 Power and heat, 8 Garage and controls, 9 PC interface, 10 Balancing, 11 Art and sound, 12 Technology, 13 Phases, 14 Risks, 15 Not planned

---

## 1. Concept

An arcade-like incremental game in first person. You sit in a closed garage with an old PC and train your own AI, from random characters up to real conversations. The AI earns money, the money buys hardware, the hardware holds bigger models.

**The number everything revolves around is the parameter count.** The first model has a few thousand. A few hundred billion (B) is the late game, after that it continues endlessly.

### Decisions

| Topic | Decision |
|---|---|
| Feel | Arcade, simple, fast rewards. Fun beats realism |
| Technical terms | Real terms (token, parameter, VRAM), each explained in one simple sentence |
| Language | AI and interface in English |
| Tokenizer | A project of its own: find the best tokens by hand, limited number, can be changed at any time, several are possible, needs no PC |
| Training | The player rates the answers of the model. Without ratings it learns nothing. No time limit, the size sets the ceiling |
| Kind of a model | The mix of datasets decides it. There is no base model that is specialized later |
| Finished models | Never change again. They belong together with a copy of their tokenizer |
| Machines | A machine is a PC or a server. A model has to fit into one machine, memory is never added up. Every machine has one job: training, RSI or token search |
| Memory | VRAM, or VRAM and RAM. The part in the RAM runs 5 times slower. The market does not care |
| Storage | Every model needs storage on the SSDs, as much as it has parameters. At first three models fit |
| RSI | On a free machine a finished model rates for the player, who can still rate as well |
| Token search | On a free machine a finished model searches for tokens |
| Feedback | No hint whether a rating was right. Only the tests show it |
| Losing | Not possible, mistakes only cost time and money |
| Using a PC | The camera moves to the monitor until only the screen and its edge are visible, always in 3D |
| Building PCs | 8 parts by invented brands. Order, 30 seconds of delivery, install by hand |
| Graphics | Realistic with a lot of detail, above all the inside of the PCs. Made in Blender |
| Time | Real time, no day cycle, nothing runs while the game is closed |
| Length | 3 to 5 hours up to 300B parameters, then endless |
| Work split | Claude writes everything, the user tests and approves |

---

## 2. Core loop

```
find tokens -> choose size, datasets, tokenizer -> rate answers <-> test -> finish
     ^                                                                        |
     |                                                                        v
build and upgrade PCs <- money <- release on the market <- quantize <- keep or throw away
```

| Loop | Length | What happens |
|---|---|---|
| Short | 10 to 20 s | Send a prompt, watch the answers appear, rate them |
| Medium | About 5 min | One model from the start to its release |
| Long | 20 to 40 min | New stage of the AI, new PC, new kind of model |

There is always one visible next goal ("Next: Voltara V3, $86 missing").

**The first minutes:** the garage is lit dimly, the monitor is dark. The player switches the old PC on, finds the first tokens, trains a model with a few thousand parameters and sells it. Then the first better GPU is ordered and installed. There is no separate tutorial, hints appear when something happens for the first time.

---

## 3. The AI

### Stages

| Stage | From parameters | What the AI produces |
|---|---|---|
| 1 Noise | 1K | `xq7 ;;kfz aa#p` |
| 2 Syllables | 50K | `the ing stro wan` |
| 3 Words | 1M | `dog the under blue eats` |
| 4 Sentences | 30M | `The dog eats the moon because it is Tuesday.` |
| 5 Conversation | 1B | Answers questions, sometimes confidently wrong |
| 6 Genius | 30B | Good answers |

Stages 1 to 4 are generated (stage 3 and 4 with a small word model that learned from `corpus.txt`), 5 and 6 use prewritten answers. The displayed parameters are a game value and not the size of this small model.

### Tokenizer

1. Choose which owned datasets the texts come from.
2. Click two neighbours in the text, for example `t` + `h`.
3. Find the other places. At 80 % the rest snaps together and `th` becomes a token. Quick hits build a combo, every fourth one finds a further place for free. The CPU searches along.
4. `th` + `e` can become `the` afterwards. The longest known token always wins, so `th` can be deleted without losing `the`.

- **Limit:** `10 * (memory of all machines / 20 MB) ^ 0.28`: 10 tokens at the start, about 100 with 100 GB, 1,000 with 300 TB, at most 5,000. Every token can be deleted and replaced, a new text is available at any time.
- **Whole words:** from a limit of 100 tokens on, a whole word can be marked in one go.
- **Value:** letters per token, really measured with the texts of a dataset. This is how much faster a model answers, from 1.0 to almost 4.
- **Token search:** a finished model on a free machine tries again and again. One attempt takes 2 s with 100 tok/s (faster models proportionally less, without a limit), 5 s with 50, 10 s with 25, 80 s with 10, 200 s with 5 and at most 600 s (`searchTimes` in `balance.json`). The chance is 80 % for the biggest model and 15 points less for every tenfold smaller one, at least 20 %. Bigger models find better tokens. In a full tokenizer it replaces tokens that are never used, otherwise it pauses.
- **Fitting:** it is measured with the mix of the model, so a tokenizer for code helps little with cooking recipes.
- Up to 12 tokenizers, each with a subtitle: datasets and speed.
- A model takes a copy. Later changes only help new models.

---

## 4. Training

### Planning

- **Machine:** one running machine without a job. One training at a time.
- **Size:** 1,000 parameters up to the limit of the memory of this machine, data and free storage. A mark shows where the VRAM ends.
- **Datasets:** ordinary ones like books, forums or open-source code, later paid ones like closed-source code. They are mixed in percent.
- **Data limit:** a dataset that supports 5B parameters is enough for 10B if it makes up half of the mix.
- **Kind:** when 40 % or more come from one field, the model becomes a specialist of this field, otherwise General. The value factor is full from 60 % on. With less than 20 % general texts it never learns to speak properly (quality down to 70 %).
- Datasets with a strong character can be heard: a lot of "Angry Forum Posts" makes the AI rude.

| Kind | Texts available from | Value |
|---|---|---|
| General | Start | x 1 |
| Storyteller | 500K parameters | x 1.15 |
| Multilingual | 8M | x 1.2 |
| Homework | 80M | x 1.3 |
| Assistant | 700M | x 1.5 |
| Coding | 5B | x 1.7 |
| Researcher | 40B | x 2 |
| Medicine | 250B | x 2.3 |

Every kind gets new datasets without end, the kinds take turns. Below 30M parameters a specialist practises the normal focuses of its size.

### Rating

1. **Choose a focus** for 5 ratings, for example Spelling, Grammar, Facts or Debugging. 31 of them exist, which ones are offered depends on the size and the kind.
2. **Send one of three suggested prompts.**
3. The model writes its answers token by token, with the real tokens of its own tokenizer. Answers have several sentences (about 220 to 380 letters, small models 24 to 32 words of noise or syllables). Slow models and bad tokenizers slow the training down.
4. **Rate:** pick the best of three, sort three answers, decide good or bad (counts 70 %), or click the misspelled word.

- **No visible solution:** wrong answers consist of tokens of the tokenizer as well and have about the same length. Choosing by long or few tokens is right in at most 45 % of the cases (permanent test).
- **About 15 good ratings bring a model close to its ceiling** (0.88 with changing focus). With medium and bad ones a model takes roughly 5 to 9 minutes.
- A good rating closes 17 % of the gap to the ceiling, less if the same focus is already well trained. A medium one brings 35 % of this. A bad one lowers the quality by 6 % and can be made up for.
- Quality: 80 % general ability, 20 % the skills that matter for the kind.
- **Streak:** a flame counts good ratings in a row. It changes nothing in the game.

### Answer speed

`25 tok/s * VRAM / (parameters * slowness) * card * CPU * heat`, slowness `1 + 4 * share in RAM`. A model that fills the VRAM answers with 25 tok/s.

### Tests

The player can test the model at any time, similar to the Artificial Analysis Intelligence Index. Six tests are chosen by size and kind, the result shows percent for each test and one **AI Index**, compared with the last test and with the best finished model. The training pauses for 3 to 45 seconds, depending on the answer speed.

The names of the later tests are real (GSM8K, Global-MMLU, AA-Omniscience, AutomationBench, AA-Briefcase, Terminal-Bench, FrontierCode, HLE-Diamond, CritPt), the scores are made up. If the game is ever published, the names have to be checked or replaced.

### RSI

A finished model rates on a free machine and has to fit into it. It picks the right answer in 20 to 95 % of the cases, depending on its quality and its size compared with the new model, usually less often than a careful player.

- The player chooses what it practises: any number of focuses, or all. It always takes the weakest of them.
- It starts to read when the trained model has written all answers. How long it reads depends on its speed on this machine, 0.2 to 40 seconds.
- The player can still rate, whoever is first counts.
- The job stays on the machine and continues with the next training.

### Finishing

The player finishes when the tests hardly improve. The model can be kept or thrown away. New hardware, places and datasets are unlocked by the biggest model with a quality of at least 50 %.

### Parameter display

`1,000` to `99,999` in full, then `140.6K`, `7.42M`, `1.47B`, `2.05T`. The LED board in the garage shows the biggest or the running model and flashes at 10K, 100K, 1M and so on.

---

## 5. Money

### Quantizing and releasing

A model has 12 layers that can be switched from 16 to 8 to 4 bit. Tall bars are sensitive layers and lose more quality. Smaller models run on more devices: up to 50 % of the size "Laptops too" (x 1.4 buyers), up to 35 % "Even phones" (x 1.9). Every model can be released once.

### Market

One release per kind. It earns money passively, but **its value sinks** down to 40 %, half of the way every 3 minutes. A new release of the same kind replaces the old one.

Start value per second: `5.2 * 0.35 * sqrt((parameters + 15,000) / 1000) * kind * quality ^ 1.5 * buyers * novelty`

- **Novelty:** 1.8 times as big as the last release brings the full value, the same size still 70 %, clearly weaker ones cannot be released.
- **Trends:** every 6 to 8 minutes one kind earns double for 2 minutes.
- A model on sale runs from the SSD. If it is deleted, its release ends.
- Viral moments were removed, because rating works the same way.
- Electricity costs at most 35 % of the income. The balance never falls below 0.

---

## 6. Hardware

### Parts of a PC

A PC only runs with all 8 parts. Every part has one clear purpose.

| Part | Purpose | Tiers | Brands (invented) |
|---|---|---|---|
| Case | Room for GPUs (2 or 4), less heat | 3 | Boxwood, Monolit |
| Motherboard | Number of GPU slots (1 to 4) | 4 | Motherlode, Baseline |
| CPU | Finds matches in the tokenizer (x 1 to x 6), up to +50 % answer speed | 6 | Corvex, Quillon, Tessarix |
| CPU cooler | Less heat from this PC | 4 | Brrr, Zephyrine |
| RAM | Room for bigger models, 5 times slower than VRAM. Holds as much as the GPU of the same tier and costs 40 % of it | 12, then endless | Memento, Hippocamp, Engramm |
| GPU | VRAM: size of the model at full speed | 12, then endless | Voltara, Pyrrhon, Boreon, Obsidra |
| SSD | Storage for finished models, holds 6 times the VRAM of the same tier | 12, then endless | Attik, Hoardr |
| Power supply | Watts for all parts of this PC | 4, then endless | Ohmage, Steadfast |

- Every brand sells every tier. **GPU and CPU brands differ in values:** Pyrrhon answers 10 % faster but needs 25 % more power, Boreon needs 20 % less power and costs 8 % more, Voltara is in the middle. Corvex is cheap and thirsty, Quillon economical.
- All other brands differ as well, for example cheaper, more memory or less heat. No brand is always the best (permanent test).
- The look changes with the tier: three generations for every kind of part, four for GPUs.
- There are no sockets or other traps. The shop only checks what is easy to understand: free slot, room in the case, watts, SSD size. If something does not fit, the button leads to the part that solves it.
- All prices and values are in `game/data/hardware.json`.

### Memory and parameters

**One parameter needs 1 KB.** So 1,000 parameters = 1 MB, 1M = 1 GB, 1B = 1 TB. This holds for VRAM, RAM and SSD storage. It is not realistic (in reality about 2 bytes), but easy to calculate, and the GPUs go from 10 MB to more than 20 TB. The rules calculate in parameters, only the display uses MB, GB and TB (`NumberTexts.Memory`).

### GPUs

Values of Voltara. A new tier appears in the shop when a model has reached 75 % of the VRAM of the tier before.

| Tier | VRAM | Watts | Price | Power costs per second |
|---|---|---|---|---|
| 1 | 10 MB | 60 | owned | $0.06 |
| 2 | 37.5 MB | 75 | $145 | $0.11 |
| 3 | 141 MB | 95 | $345 | $0.21 |
| 4 | 527 MB | 120 | $830 | $0.40 |
| 5 | 1.98 GB | 150 | $2,900 | $0.78 |
| 6 | 7.42 GB | 180 | $11,500 | $1.51 |
| 7 | 27.8 GB | 220 | $45,000 | $2.92 |
| 8 | 104 GB | 260 | $140,000 | $5.65 |
| 9 | 391 GB | 300 | $420,000 | $10.94 |
| 10 | 1.47 TB | 350 | $1.25M | $21.19 |
| 11 | 5.50 TB | 400 | $4M | $41.04 |
| 12 | 20.6 TB | 450 | $13M | $79.47 |
| 13+ | x 3.75 each | +50 each | x 2.4 each | x 1.94 each |

Tier 13 and up are generated by the formula, together with datasets from number 9 on (x 8 size, x 3.95 price). This is the endless part.

Old parts can be sold for 25 % of their price or moved to another PC.

### PCs

The first PC is an old, complete office tower. For every further PC the player first sets up a place in the garage and then **builds the whole PC from its 8 parts**.

| PC | Place available from (biggest model) | Price of the place | Needs |
|---|---|---|---|
| 2 | 100K | $250 | |
| 3 | 30M | $12,000 | Garage 2 |
| 4 | 100M | $40,000 | Garage 2 |

More GPUs in one PC need a motherboard with more slots.

### Servers

One rack is one server and one machine. It has 5 free bays for modules in any mix, one bay for the power unit and one for the network unit.

| Module | Purpose | Needed |
|---|---|---|
| GPU module | VRAM, 8.8 TB in tier 1, x 3.75 per tier. $2.4M, later x 1.95 per tier | At least 1 |
| Memory, storage, processor module | RAM, storage, faster answers | No |
| Power unit | Watts for the whole rack | Yes |
| Network unit | Every further GPU module costs speed, a better unit loses less | Yes |

- Brands: Stratorack and Colossum. All modules have endless tiers.
- Modules are pushed in from the front. **The rack has no door and no cover plates, it is always open**, so its content can be seen from the room.
- Buying a module for a full rack only shows a warning.

### Ordering and installing

1. Order in the shop app. Several parts can be ordered at once, they arrive in one package.
2. **30 seconds of delivery**, with a countdown on the PC and on the phone. The old hardware continues to work.
3. A knock on the garage door, the package slides through a hatch. The garage stays closed.
4. Carry the package to the PC and open it.
5. Switch off the PC, open the side panel, the camera moves to the open case.
6. Pull out the old part, put in the new one (it snaps into place), plug in the cable, close the panel, switch it on. A new PC is built in this order: motherboard, CPU, cooler, RAM, SSD, power supply, GPU, cables, side panel.

Changing one part should take 20 to 35 seconds, building a complete PC 2 to 3 minutes. Nothing can break or be installed wrongly, fitting places light up.

From the 4th PC on, an **electric screwdriver** is available that does steps 5 and 6 while holding one key, so that later upgrades do not become a chore.

---

## 7. Power and heat

Both exist from the start, with one simple rule each. They are the reason to look after the garage and not only the screen.

| | Power | Heat |
|---|---|---|
| Source | Watts of all running PCs | The same watts |
| Limit | Fuse box of the garage | Cooling of the garage |
| Too much | The fuse trips, all PCs are off until the player flips the switch at the fuse box | Answers slow down gradually, at most by 50 % |
| Warning | From 90 %: lights flicker, the fuse box hums | The air shimmers, fans get louder, thermometer on the wall turns red |
| Solution | Buy a bigger fuse, or switch off a PC | Buy better cooling |

A tripped fuse never costs progress, only the time to walk there. The shop warns before a purchase if the part exceeds the limit.

| Level | Fuse | Cooling | Watts |
|---|---|---|---|
| 1 | Old fuse | Open hatch | 150 |
| 2 | New fuse | Desk fan | 1,000 |
| 3 | Second circuit | Air conditioner | 2,500 |
| 4 | Industrial connection | Large ventilation pipe | 6,000 |
| 5 | Own transformer | Liquid cooling | 15,000 |
| 6+ | generated | generated | x 1.8 each, price x 2.2 each |

Cooling levels are visible objects in the garage and are placed automatically.

---

## 8. Garage and controls

### Room

Closed rooms, no house and no outside. Moving is a short fade to black, running trainings continue.

| Level | Room | Machines | Available from | Price |
|---|---|---|---|---|
| 1 | Garage, 6 x 7 m | 2 PCs | Start | - |
| 2 | Bigger garage, about 8 x 8 m | 4 PCs | 30M | $30,000 |
| 3 | Workshop with a server corner, about 10 x 9 m | 4 PCs, 1 server | 3B | $1.5M |
| 4 | Server room, the workshop with a second rack | 4 PCs, 2 servers | 40B | $8M |

Reserved places are marked on the floor. PCs are placed there automatically, there is no free building. The garage visibly changes with progress: dark and empty at first, later full of lights, cables and fans.

All PCs are controlled from every monitor, so the player never has to run around for menus.

### Controls

| Input | Action |
|---|---|
| WASD, mouse | Walk, look |
| E | Use, pick up, sit down at the PC |
| Left click | Interface, remove or insert a part |
| Right click or Esc | Leave the PC or the open case, one step back |
| Tab | Phone with money, parameters, deliveries, next goal |
| Esc in the garage | Pause menu |

No jumping, no running, no health.

### Looking at the monitor

- E starts a camera movement of about 0.6 seconds until the monitor fills the display.
- The player always stays in the 3D room, there is no 2D interface on top. At the end only the screen and the edge of the monitor are visible, nothing around it.
- The mouse works directly on the 3D screen. The texture has exactly the resolution at which it is displayed, so text stays sharp.
- The monitor has a 16:9 screen. Other window formats get black bars.
- Leaving plays the movement backwards. The game never pauses while sitting at the PC.

---

## 9. PC interface

A small operating system, reduced to a few apps. **It is first built as HTML, CSS and JavaScript** and only moved into Godot after approval.

| App | Content |
|---|---|
| Training | Planning (machine, size, datasets, tokenizer), rating, tests, finishing |
| Machines | All PCs and servers with their jobs, starting and stopping RSI and token search |
| Tokenizer | All tokenizers, finding, sorting and deleting tokens |
| Models | Finished models, storage, deleting |
| Market | Quantize and release, what is on sale |
| Chat | "Ask AI" sends a random question to a finished model. No typing |
| Shop | Parts of PCs and servers with pictures of the real models, datasets, garage, places, fuse and cooling, own parts |

- The top bar is always visible: money, income per second, parameters of the biggest model, power, temperature.
- Every technical term has a tooltip with one sentence, for example: "VRAM: fast memory of the GPUs. Models that fit in it completely run at full speed."
- Style: modern from the start, with rounded surfaces, clear type and one accent colour, dark or light. The crosshair hint, the pause menu and the phone use the same style (`UiStyle.cs`).

---

## 10. Balancing

A scripted player plays the whole game with the real rules (`simulation.tests/PacingTests.cs`): all machines, RSI, token search, garages and servers. Its speed is calibrated with the save game of the user. Average of 8 games per style, in hours and minutes:

| Playing style | RSI possible | Garage 2 | First server | 300B | 1,000T | Longest time without something new |
|---|---|---|---|---|---|---|
| Fast | 0:19 | 0:48 | 1:48 | 3:02 | 5:12 | 9 min |
| Normal | 0:31 | 1:13 | 2:25 | 3:57 | 6:47 | 14 min |
| Relaxed | 0:38 | 1:21 | 2:38 | 4:14 | 7:50 | 14 min |

- `PACING_SEEDS=8` plays more games, `PACING_DIARY=1` prints every purchase.
- RSI in every training saves about 20 % of the time, token search about 4 %.
- The most sensitive values are `MarketFactor` in `Game.Market.cs` and the prices of the GPUs.
- The play time of the user is more important than the script. It has to be compared after the first real playthrough.

---

## 11. Art and sound

### Look: realistic with a lot of detail

The PCs and their parts are the stars of the game and get the most detail. The player is very close to them while installing, so they have to look good from 20 cm away.

- **Materials:** physically based (colour, roughness, metal, normal map). Brushed metal, plastic with fine grain, circuit boards, dust, scratches, fingerprints. The old office tower is yellowed and worn, late hardware is clean and new.
- **PC parts:** GPUs with fans that really turn, heat sink fins, screws, connectors, circuit board and backplate. Mainboard with slots, capacitors and ports. Power supply with grille and label. Sleeved cables that bend.
- **Garage:** concrete with cracks and oil stains, plaster, sheet metal door, wood with grain, real clutter.
- **Light:** baked indirect light for the room, reflections, real shadows. Monitor, LEDs and lamp create the mood.
- **Labels:** invented brands only, matching the names in chapter 6.

### Models (Blender)

| Group | Models | Detail |
|---|---|---|
| Parts | All kinds of parts in 3 generations per brand, GPUs in 4, cables | very high |
| PCs | Old office tower, cases of 2 brands in 3 sizes, all with an opening side | very high |
| Workplace | Desk, chair, monitor, keyboard, mouse, phone | high |
| Servers | Rack, 6 modules of 2 brands in 2 generations, cables | very high |
| Garage technology | Fuse box, 5 cooling levels, thermometer, LED board | medium |
| Rooms and other | Three rooms with baked light, door with hatch, lamp, shelf, clutter, package (closed, open) | medium |

About 45 models. Every model is checked as rendered pictures from close up before it is exported as `.glb`. Free materials and models (for example Poly Haven, CC0) may be used for the room and clutter, sources in `CREDITS.md`. PCs and parts are made for this game.

### Performance

- Goal: 60 frames per second at 1080p on an RTX 2060 (the user's card), also with 4 full PCs and 2 full racks.
- Fine details such as small screws and board traces come from normal maps, larger ones are modelled.
- Simpler versions of the PCs from a distance, the inside is only drawn while a case is open or has a window.

### Sound

- Fans and hum of the PCs, getting louder with the hardware
- Clicks and snaps while building, knock for deliveries, fuse tripping
- Rising tone while a training run progresses, clear sounds for release and milestones
- Quiet background music, can be switched off
- Only sounds with a free licence, sources in `CREDITS.md`

---

## 12. Technology

- Godot 4.8 .NET (already in the neighbouring folder `../Godot_v4.8-stable_mono_win64/`), C#, net10.0, Forward Plus. This matches the CarGame project.
- Game logic is separated from Godot, as in Fabrikant: testable, and balancing can run without starting the game.

```
TrainYourAI/
  PLAN.md
  CLAUDE.md, AGENTS.md, GEMINI.md    identical notes for agents
  TrainYourAI.sln
  simulation/                        game rules, plain C#, never references Godot
    GameState.cs                     running game, all player commands go through it
    Training/                        training runs, models, limits, answer speed, quantizing
    Language/                        tokenizer, token model, prewritten answers
    Economy/                         money, releases, market, trends
    Hardware/                        PCs, parts, orders, power, heat
    SaveGame/
  simulation.tests/                  xUnit tests and the scripted player
  game/                              Godot project
    data/                            all numbers and texts as JSON
      corpus/                        texts for the tokenizer and the model
    scenes/  scripts/  models/  sounds/
  blender/                           Blender sources
  ui_drafts/                         HTML drafts
```

### Rules

- All prices, limits and texts are in `game/data/`, not in the code.
- The simulation runs in fixed steps of 0.1 seconds. The display smooths the counters in between.
- Parameters and money are `double`, which is enough for the endless part.
- Tokenizer and model are calculated on a background thread, the result is cached.
- Randomness uses a seed, so tests are repeatable.
- Saving: automatically every 30 seconds and after purchases, one JSON file with a version number, the previous one is kept as a backup. Parts on the way or half installed are saved as well.

### Tests

- Tokenizer: splitting and joining returns the original text
- Training: limits, several PCs, several trainings at the same time, VRAM and RAM, finishing early
- Economy: the balance never goes below 0, the value of a release never rises by itself
- Saving: save and load gives the same state
- Balancing: the scripted player reaches 300B in 3 to 5 hours and never waits longer than about 15 minutes for something new

---

## 13. Phases

Every phase ends with something the user can try out. The next phase starts only after approval.

### Phase 0: Setup
- Git, solution, the three projects, `.gitignore`, agent notes
- **Done when:** the empty Godot project starts and an example test passes

### Phase 1: Garage as a rough version
- Room from simple boxes, walking, using objects
- Camera movement to the monitor with a test picture and back
- **Done when:** walking and sitting down feel good

### Phase 2 to 5: the whole game in one go
- Decided by the user on 2026-12-27: rules, interface, realistic garage, PC parts, delivery and installing, sounds and saving are built together
- **Done when:** the game can be played from the first start to 300B without errors. Then the user plays it and says what is fun and what is not

### Phase 6: Look, sound, balancing
- All remaining models (further parts, cases, cooling) in the approved style of phase 2b
- Light, effects, sounds, music
- Balancing with the measured times of the user
- Pause menu, settings (volume, mouse, resolution)
- **Done when:** a full playthrough takes 3 to 5 hours and feels complete

---

## 14. Risks

| Risk | Countermeasure |
|---|---|
| Installing becomes repetitive (about 70 purchases in one playthrough) | Several parts per package, short steps, electric screwdriver |
| Output of the real model is boring or unreadable | Test with the corpus at the start of phase 3, before the interface depends on it. Corpus with simple, funny sentences |
| Jump from the real model to prewritten text is noticeable | Blend both between 30M and 1B, same style in corpus and answers |
| Conversation repeats itself | Templates with exchangeable words, recently used answers are blocked |
| Long waits in the late game | Test with the scripted player, about 15 minutes at most |
| Realistic models take much more work than low poly | Style sample first, detail only where the player is close, free materials for the room |
| Realistic light changes the colours of the interface on the 3D screen | The screen gets a material that cancels this out, checked by the self test pictures |
| Power and heat are annoying | Warning before every purchase, no lasting damage, limits can be adjusted in data |

---

## 15. Not planned

To keep it simple, the following are left out: house and outside world, employees, competitors, day cycle, offline progress, restart with bonuses (prestige), free placement of furniture, real AI services over the internet, multiplayer, German translation.
