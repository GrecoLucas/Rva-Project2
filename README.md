# Arcane Restoration: The Forgotten City

> A VR wizard cleans a polluted, forgotten city with gesture magic and brings it back to life.

**Status:** in development (Phases 0–5 and 7 done, next: Phase 8, README, credits and video) · RVA (Virtual and Augmented Reality), Master at FEUP

**New to the project? Read the [Team guide](#team-guide-start-here) first.**

---

## Table of contents

1. [Team guide (start here)](#team-guide-start-here)
2. [Concept](#concept)
3. [Experience flow](#experience-flow)
4. [Magic system](#magic-system)
5. [Recycling and sorting](#recycling-and-sorting)
6. [How the city reacts](#how-the-city-reacts)
7. [Navigation](#navigation)
8. [Menus and widgets](#menus-and-widgets)
9. [Grading criteria mapping](#grading-criteria-mapping)
10. [Tech stack](#tech-stack)
11. [Planned architecture](#planned-architecture)
12. [Roadmap](#roadmap)
13. [Implementation plan (next phase)](#implementation-plan-next-phase)
14. [Playtest #1 notes and ideas](#playtest-1-notes-and-ideas)
15. [Stretch ideas](#stretch-ideas)
16. [Scope and risks](#scope-and-risks)
17. [How to run and test](#how-to-run-and-test)
18. [Credits](#credits)

---

## Team guide (start here)

### Where we are

Phases 0 to 5 and 7 are done. The game can be played from start to finish:
- the taxi opening, where a newspaper chooses the difficulty, the tutorial, and the tablet in the left hand;
- telekinesis and sorting into the ecopontos, with bins that pulse for the first sorts;
- four zones that go from grey to colour, with dirt on the ground that fades, and the message feed;
- residents who peek out, wave and help clean; animals, park children, graffiti, rain and the bus;
- the finale: everyone forms a circle around the plaza, facing the player, and celebrates; then the next day's newspaper, "The change starts with you".

What is left is Phase 8 (team names, report and video) and the open issue below. The plan for each phase is in [Implementation plan](#implementation-plan-next-phase).

**No sound on the Quest: cause found, fix to be confirmed on the headset** (13 Dec 2026). While the headset sleeps, Horizon OS forbids apps to play audio. With *Build and Run* and the headset off the head, the game opened its audio output then, and the system kept that output muted after the headset woke up. `Core/AudioRecovery.cs` now opens a new output each time the game resumes. If it is silent again:
1. close the game and open it with the headset already on;
2. look at `adb shell dumpsys audio`: the game's player should say `mutedState:none`, not `mutedState:appOps`;
3. look for `AudioRecovery` in `adb logcat -s Unity`.

| Phase | What | Status | Who |
|---|---|---|---|
| 0 – 3 | Setup, settings, menus, messages, residents | Done | — |
| 4 | [Tutorial](#phase-4-tutorial-done) | Done | — |
| 5 | [Circle finale and summary](#phase-5-circle-finale-and-summary-done) | Done | — |
| 6 | [New items and the pilhão](#phase-6-new-items-and-the-pilhão-removed) | Removed (not needed) | — |
| 7 | [Decorative dirt](#phase-7-decorative-dirt-done) | Done | — |
| 8 | [README, credits and video](#phase-8-readme-credits-and-video) | **Next** | everyone |

**Taking a task:** put your name in the *Who* column in your first commit on it, so two people don't do the same work. Anything that touches the scene follows [the scene rule](#the-scene-one-person-at-a-time).

### First time setup
1. Install Unity **6000.4.0f1** with Android Build Support (see [Requirements](#requirements)).
2. Clone the repository. In Unity Hub, choose **Add** and pick the repository folder. The first open takes a few minutes while Unity rebuilds `Library/`.
3. Open `Assets/_Project/Scenes/CityPlaza.unity` and press Play. To play it, follow [How to play in the simulator](#how-to-play-in-the-simulator).
4. The residents appear as their zone gets cleaner: 4 on Easy and Normal, 8 on Hard.
   - Their animator is in the repository (`Resources/Residents/ResidentAnimator.controller`).
   - If it is ever missing, use *Arcane Restoration > Build Resident Animator*.

### Git workflow

Start each phase from an up-to-date `main`, on its own branch:
```
git checkout main
git pull
git checkout -b feature/tutorial
```
- Commit small and often on your branch.
- When the phase works:
  1. bring in what the others pushed with `git merge main`;
  2. test again;
  3. merge into `main` and push, or push the branch and open a pull request.
- Commit each `.meta` file together with its asset; Unity creates them.
  - Move and rename assets inside Unity, not in the file explorer, so the `.meta` goes with them.
- Only commit what you changed on purpose. Unity sometimes rewrites files when it opens, such as `ProjectSettings/ProjectSettings.asset` or `Packages/packages-lock.json`. If `git status` lists a file you didn't touch, discard it with `git restore <file>`.
- Everything in the repository is in English: code, comments, README and commit messages.

#### The scene: one person at a time

`CityPlaza.unity` is one big text file, and git can't merge two people's scene changes well.
- **Before you change the scene**, say so in the group chat.
- When you are done:
  1. save it (Ctrl+S);
  2. commit and push it soon;
  3. tell the others.

  Everyone else pulls before touching the scene.
- Keep scene changes small:
  - build new things as prefabs in `Assets/_Project/Prefabs/` and only place them in the scene;
  - put the logic in scripts, not in scene settings.
- If git reports a conflict in the scene, don't edit the YAML by hand. Keep `main`'s version and redo your scene changes in Unity:
  ```
  git checkout --theirs Assets/_Project/Scenes/CityPlaza.unity
  git add Assets/_Project/Scenes/CityPlaza.unity
  ```
  During `git merge main`, *theirs* is `main`.

### Code conventions
- **Where scripts go.** Each script lives in `Assets/_Project/Scripts/<Area>/` with the namespace `ArcaneRestoration.<Area>`:

  | Area | What goes there |
  |---|---|
  | `Core` | Game flow and settings |
  | `Magic` | Wand and telekinesis |
  | `World` | Zones, waste, bins and city reactions |
  | `People` | Residents and park children |
  | `Tutorial` | The tutorial sequence |
  | `UI` | Menus, panels and messages |
  | `Editor` | Editor-only tools, in the `ArcaneRestoration.EditorTools` namespace |

- **Fields and properties:**
  - inspector fields are private, with `[SerializeField]`, the `m_` prefix and a `[Tooltip]`;
  - public properties are lowerCamelCase (`progress`, `isHeld`);
  - events are PascalCase (`StateChanged`).
- **Talk through events, not direct references:**

  | Event or call | What it is for |
  |---|---|
  | `GameFlow.StateChanged`, `GameFlow.GameStarted`, `GameFlow.state` | Follow the game state: Menu → Tutorial → Playing → Finale → Summary |
  | `GameFlow.instance.SetState(...)` | Change the game state |
  | `CleanableZone.ProgressChanged` / `ThresholdReached` (per zone) | A zone got cleaner or reached 25 / 50 / 75 / 100% |
  | `CityCleanlinessManager.ProgressChanged` / `CityCleaned` | The progress of the whole city |
  | `WasteItem.AnyGrabbed` / `AnyReleased` | An item was lifted or let go |
  | `CityCleanlinessManager.SortAttempted` | Every sort, right or wrong |
  | `MessageFeed.Show(text)` | Show a message to the player |
  | `FinaleCircle.celebrating` | The finale circle is celebrating (people cheer, pets hop) |

- **Scene layout:**
  - `--- Systems` holds the managers: game flow, spawner, messages, residents, the tutorial, the panels and the finale circle.
  - `--- Environment` and `--- Lighting` hold the city and its lighting.
  - There is one `Zone_*` per zone, with its trash area, bins, `ResidentSpots` and `Dirt`.
  - `Plaza_Center` is the middle of the plaza.
  - `NavMesh` holds the navigation mesh. If you move buildings or the ground, select it and press **Bake**.

### Where to tune the new parts
- **Tutorial:** the step thresholds (walk, turn, push/pull) and the child are on `--- Systems/Tutorial`. Its can and yellow bin are its children: move them there. The texts are in `Tutorial/TutorialSequence.cs`.
- **Bin hints:** how many sorts get hints and how far bins pulse, on `--- Systems/Sort Hints`.
- **Finale circle:** the centre, spacing, radius, wait and the delay before the summary, on `--- Systems/Finale Circle`.
- **Newspaper at the end:** the texts, the recycling facts and the layout in `UI/SummaryPanel.cs`.
- **Taxi:** the route, the ride time and the places of the player, driver, newspaper and screen are the constants at the top of `Intro/TaxiIntro.cs`. The ads are in `UI/NewspaperMenu.cs`; what each difficulty sets is in `Core/GameSettings.cs`.
- **Tablet:** its pose on the hand is at the top of `UI/HandTablet.cs`.
- **Graffiti:** how easily it washes off is set by the constants at the top of `World/GraffitiSurface.cs`.
- **Dirt:** the number, size and opacity of the patches, on each `Zone_*/Dirt`.

### Before you push
- The Console has no red errors after compiling.
- Play in the simulator: start, clean at least one zone, and check what your phase changed.
- Update your phase in this README: mark it *(done)* and add a short **What was done** list, like Phases 0 to 3.

---

## Concept

The player is a wizard who arrives in a **real, modern city**: a downtown plaza with shops, a bus stop, a fountain and a canal. The city has been neglected. The streets are covered in trash, the water is murky, a cloud of smog hangs over the market, the shops are closed and nobody walks around. Everything is grey and silent.

The wizard's job is to **clean the city**. With a magic wand the player lifts trash, sorts it into the correct recycling bins, sweeps away dust and smog, and purifies the polluted water. Every item cleaned and correctly sorted raises the city's **cleanliness**. As cleanliness rises, quality of life comes back: colour returns to the facades, street lights and shop signs turn on, shops reopen, music starts playing and people come back to the plaza.

Only the wand and the magic are fantastical. The city itself is a real, contemporary one, and nature is not the main point: a few street trees and planters may perk up, but the reward is a **liveable city**, not a forest.

**Message:** recycling, environmental responsibility, hope, and the positive impact of small actions. The experience is **non-violent** by design: the wizard only cleans and sorts.

---

## Experience flow

```
Taxi: settings on the seat screen, job ads in the newspaper = difficulty
   │   a 10-second ride along the east street (can be skipped)
   ▼
Tutorial (optional, skippable): walk, turn, lift the can, push/pull, sort it
   │   a child cheers: "People are watching you. Clean up the city!"
   ▼
Grey, dirty, silent plaza, with rats, birds, graffiti and rain
   │
   ▼
Clean the four zones, in any order
   │   cleanliness rises → colour, lights and people return
   ▼
City 100% clean
   │
   ▼
Finale: residents, children and pets form a circle around the plaza,
facing the player, and celebrate → the whole city gets its colour
   │
   ▼
Newspaper stand: "The change starts with you" (time, items sorted, accuracy, graffiti washed)
```

### Plaza layout

One small, polished plaza with four zones around it. Each zone has its own set of recycling bins (an *ecoponto*).

```
        ┌──────────────────────────┐          ┌──────────────────────────┐
        │       MAIN STREET        │          │   BUS STOP & PLAYGROUND  │
        │ cans, bottles, paper,    │          │ glass bottles, cans,     │
        │ cardboard, dust          │          │ cigarette butts, graffiti│
        └────────────┬─────────────┘          └─────────────┬────────────┘
                     │        ┌──────────────────────┐      │
                     └────────│     CENTRAL PLAZA    │──────┘
                     ┌────────│ start · finale spot  │──────┐
                     │        └──────────────────────┘      │
        ┌────────────┴─────────────┐          ┌─────────────┴────────────┐
        │     FOUNTAIN & CANAL     │          │      MARKET SQUARE       │
        │ floating trash,          │          │ organic waste, cardboard,│
        │ polluted water           │          │ overflowing bins, smog   │
        └──────────────────────────┘          └──────────────────────────┘
```

| Zone | What is dirty | Main mechanics |
|---|---|---|
| **Main Street** | Litter (cans, plastic bottles, paper, cardboard), dust and grime | Telekinesis + sorting, Whirlwind |
| **Bus Stop & Playground** | Glass bottles, cans, cigarette butts, graffiti and grime on walls | Telekinesis + sorting, Purify Water (wash walls) |
| **Fountain & Canal** | Floating trash, dark polluted water | Telekinesis (fish out trash), Purify Water |
| **Market Square** | Organic waste (fruit peels, leftovers), cardboard boxes, overflowing bins, a smog cloud | Telekinesis + sorting, Whirlwind (clear smog) |

Each zone has **6 pieces of trash** (24 in total), placed fairly close to its ecoponto. The first playtest had 47, and carrying them one by one got repetitive long before the end, so the furthest and most repeated items were removed.

The gestures are taught by **in-world hint boards** placed at the entrance of each zone. Each board shows the gesture as a short looping animation, plus the ecopontos colour legend. There is no narrator or guide character.

---

## Magic system

The core of the experience, and the most important grading criterion (interaction, 8 pts). The player does **not** press buttons to cast spells. The **controller is the wand**: the trigger holds a spell, and the movement of the wand is the spell.

| Mechanic | Gesture | Detection (heuristic) | Effect | Feedback |
|---|---|---|---|---|
| **Telekinesis** (Levitate & Sort) | Point at an item, hold the trigger, move the wand | Ray hit on a `WasteItem` while the trigger is held | The item floats at the end of the ray and follows the wand. The thumbstick pushes it away or pulls it closer. Releasing over a bin drops it in, and a quick flick throws it | Soft rumble while holding, a card with the material on the tablet, wand glows in the bin colour |
| **Whirlwind** | Hold the trigger and draw a circle in the air | Accumulated angle of the wand tip around its centroid (on the plane facing the player) ≥ 300°, inside a radius range and a time window | A small whirlwind sucks up scattered dust and small debris into one pile, and clears smog clouds | Haptic pulse on recognition, swirl particles, wind SFX |
| **Purify Water** | Aim at water (or a dirty wall) and hold the trigger, then sweep | Ray hit on `PollutedWater` / `DirtySurface` while the trigger is held | A cleansing stream; the hit area blends from murky to clear (shader mask / progress) | Continuous rumble, water stream particles, water SFX |
| **Finale** | None: at 100% cleanliness the city comes to the player | — | Residents, children and pets form a circle around the plaza, face the player and celebrate; the streets outside the zones get their colour | Haptic pulse, sparkles around the circle, celebration sound |

### Wand feedback
- **Colour:** the wand tip and its trail change colour with the active mode (telekinesis, whirlwind, water). While an item is held, the wand takes the colour of the bin the item belongs to.
- **Haptics:**
  - a short pulse when a gesture is recognized;
  - a continuous rumble while channelling;
  - a single pulse on a correct sort;
  - a double buzz on a wrong sort.
- **Sound:** each spell has its own SFX. A chime plays on a correct sort.

### Graffiti washing (implemented)

Washable graffiti uses five different drawings in muted colours that follow the city's palette. Aim at a graffiti within **5 metres** and hold **T on keyboard** or the **right trigger on Quest**. Water starts automatically. On keyboard, the centre of the screen determines the target. Hold the right mouse button and move the mouse to look around. The water stream comes from the wand tip and has spray particles, impact droplets and looping water sound. The washing prompt appears when graffiti is targeted.

Each graffiti tag contributes one cleaning task alongside the trash. Partial washing raises zone and city cleanliness continuously; reaching 100% requires washing every graffiti (its last 15% comes off by itself) as well as sorting all trash. Washing does not change recycling accuracy or the items-sorted counter. The wrist menu shows remaining graffiti separately. Restart reloads the scene and restores all paint.

### Mode selection
The active mode (Telekinesis / Whirlwind / Purify Water) is chosen with a **radial selector** on the wand's thumbstick or a wrist menu. Gestures are only checked for the active mode, which keeps false positives low.

### Why simple heuristics
Gestures are detected with **simple geometric heuristics** on the wand's trajectory (accumulated angle, displacement, speed, ray hits) instead of a template recognizer or machine learning. They are predictable, easy to tune and cheap on the Quest.

---

## Recycling and sorting

Trash is sorted into the Portuguese **ecopontos**:

| Bin | Colour | Accepts | Example items |
|---|---|---|---|
| Embalagens | 🟡 Yellow | Plastic and metal packaging | Plastic bottles, cans, bags |
| Papel / Cartão | 🔵 Blue | Paper and cardboard | Newspapers, boxes, flyers |
| Vidro | 🟢 Green | Glass | Glass bottles, jars |
| Orgânicos | 🟤 Brown | Organic waste | Fruit peels, food leftovers |
| Indiferenciado | ⚫ Grey | Everything else | Cigarette butts, dirty napkins |

- Every `WasteItem` has a `WasteCategory`, and every `RecyclingBin` accepts one category.
- While an item is levitated, a card on the **tablet** in the left hand shows its name, material and the bin it goes in. Nothing floats next to the item. The sorting teaches something along the way.
- **Correct bin:** the item is absorbed with a sparkle and a chime, the wand pulses, and the counter and zone cleanliness go up.
- **Wrong bin:** soft feedback, with **no penalty**. The bin spits the item back out with a red flash and a buzz, and the correct bin glows briefly.
- Sorting **accuracy** is tracked and shown in the end summary.

---

## How the city reacts

Each zone (`CleanableZone`) reports a **cleanliness** value from 0 to 1. The `CityCleanlinessManager` combines them into the city's total and raises events that the rest of the world listens to.

| Cleanliness drives… | How |
|---|---|
| **Colour** | Each zone goes from grey to full colour on its own. The city art uses the `City Lit` shader, which reads a world-space colour map (`CityColorMap`, one region per zone, soft edges), so a cleaned zone is in colour from anywhere in the plaza. Trash and ecopontos always stay in colour, so they are easy to spot |
| **Lights** | Street lights and shop signs turn on |
| **Shops** | Shutters open, awnings unfold, windows light up |
| **Air** | The smog fades and the sky clears |
| **People** | Residents peek out of their doors, wave, come out to help and celebrate (`Resident`); pedestrians, cyclists and pigeons are planned |
| **Sound** | Ambient city sounds and music layers fade in as the city improves |
| **Greenery** (subtle) | Street trees and planters perk up slightly, but nature stays a detail |
| **Quality of life meter** | A city-wide indicator on the HUD |

Each change happens **in real time** with particles, animations and colour transitions, so every action has a visible consequence.

### The living city (animals, park, rain, bus)

Children enter the cleaned park at 100% zone cleanliness, when residents are enabled. Three smaller characters walk in and chase a ball on the meadow. Animal defaults are three birds and two rats per zone, two cockroaches per prop (up to 14 per zone), and two pets per zone.

Light rain starts over the plaza and fades smoothly with total city cleanliness, stopping at 100%. The rain volume follows the player and drops stop on static roofs and ground.

Residents alternate between reserved bench seats and visits to the market. Market residents work behind the stalls, and the animator uses the existing sitting clip. At 75% total cleanliness, a city bus starts a route along the eastern street and pauses by the park. Stone paths link the central plaza to the four zones, with additional lawns beside the park and streets. If the player falls into a water volume, the water safety system returns them to a nearby dry, unobstructed NavMesh point.

Grass fills the remaining ground between paths throughout the plaza, with paved clearances around water, stalls, bins, benches and the bus shelter. Flowers grow across the plaza lawns and park meadow as players sort trash. Bench positions are prepared before static batching. Rats startled within 2.5 m run into a reachable sewer grate. Pigeons and crows within 2.3 m take flight away from the player, including while landing. Rats and birds begin returning after 8–12 seconds away if there is still trash in their zone. When the last piece is sorted, they leave for the rest of the run.

A wooden box at the park entrance supplies strands of lights. Grab a strand with the wand and bring it close to a prop to decorate it. Lights wrap around trees and park shrubs, street lights receive wreaths, and the inner plaza lamps get evergreen garlands with illuminated gold stars. You can also decorate the benches, market stalls, central monument and both rims of the fountain. The box supplies another strand after each placement.

The plaza gradually shifts from daylight to blue dusk between 65% and 96% cleanliness. The glow around installed bulbs grows stronger as daylight fades and stays visible through the finale.

---

## Navigation

- **Smooth locomotion** with the left thumbstick.
- **Sprint:** hold **A** on the right controller, or **Shift** on keyboard, to walk twice as fast (`Sprint`). Keyboard movement reads W/A/S/D directly through the rig locomotion provider and stops when the keys are released.
- **Smooth turn** with the right thumbstick at 100°/s by default. Snap turn stays available as an option in settings. Pulling the stick back does **not** turn the player around 180° (the XRI turn-around is off).
- **No jump and no teleport.** Jumping had no use in a flat plaza, and teleport had no valid targets, so it only showed a red arc that fell to the ground.
- **Turning while levitating:** while the wand holds an item, the right thumbstick's x-axis still turns the player and its y-axis pushes the item away or pulls it closer (`TurnWhileHolding`). The XRI default disables turning during a far grab and uses the x-axis to spin the item, which made it impossible to look around while carrying trash.
- **Comfort vignette** while moving and turning, turned on or off on the taxi's seat screen (`ComfortSettings`).
- The plaza is bounded, so the player can't walk out of the playable area.

Built on the locomotion providers from the XR Interaction Toolkit Starter Assets.

---

## Menus and widgets

The interface is part of the world instead of floating panels:
- **Newspaper** (on the player's lap in the taxi): three job ads choose the difficulty. Point at one and pull the trigger.

  | Ad | Difficulty | Trash | Residents |
  |---|---|---|---|
  | Neighbourhood helper | Easy | 10 | 4 |
  | Cleaning crew | Normal | 24 | 4 |
  | Plaza emergency | Hard | 48 | 8 |

- **Seat screen** (on the back of the taxi's front seat): Tutorial, Turn (smooth/snap), Comfort vignette, Quit.
- **Tablet** (always in the left hand; the left **Menu** button puts it away). It shows one page at a time, with the messages as notifications at the top:
  - during the tutorial: "Step n of 6", the step text with the Quest input and the simulator key, and Skip;
  - during the game, the city progress:
    - progress per zone (a bar that goes from soft red to soft green, and `sorted/total`);
    - items sorted, sorting accuracy %, and what the city cleaned ("The city helped");
    - a Hints toggle, Restart and Menu.
- **Messages:** what is happening and what to do next, on the tablet, with a sound and a pulse in the left hand.
- **Bin hints:** with hints on, the matching bins pulse in their colour for the first three sorts.
- **End summary** (a newspaper on a stand in front of the player): "The change starts with you", the time, items sorted by the player and by the neighbours, accuracy, graffiti washed, one recycling fact, Play again and Menu.

Built with world-space uGUI canvases + XR Interaction Toolkit UI interaction.

---

## Grading criteria mapping

| Criterion | How the project answers it |
|---|---|
| **Interaction (8 pts)** | Gesture-based magic instead of buttons: telekinesis, circle whirlwind, aim-and-sweep water stream. A circle finale where the whole city turns to the player. Sorting with feedback. Haptics on the controller |
| **Modeling & Animation (5 pts)** | Our own Blender models (trash items, ecopontos, fountain, canal, market stalls, bus shelter, playground) plus Kenney city kits (credited). Grey→colour transformation, animated residents, children and animals, all reacting to the player |
| **Creativity (5 pts)** | Magic in a real modern city, combined with a recycling message. The before/after of the plaza is the visual highlight, and the whole city gathers around the player at the end: "The change starts with you" |
| **Navigation** | Smooth locomotion + snap/smooth turn, comfort vignette |
| **Menus & widgets** | Part of the world: job ads in a newspaper, a screen in the taxi, a tablet in the left hand with progress, tutorial and messages, and a newspaper at the end |

---

## Tech stack

| | |
|---|---|
| Engine | Unity **6000.4.0f1** |
| Render pipeline | URP |
| XR | XR Interaction Toolkit 3.4.1, OpenXR (Meta Quest feature), XR Hands (installed, not used for spells) |
| UI | uGUI + TextMeshPro |
| Target device | **Meta Quest 3 / 3S** (Android build) |
| Input | Quest Touch controllers (controller = wand) |

---

## Planned architecture

```
Assets/_Project/
├── Scenes/            # CityPlaza (main scene), menu
├── Scripts/
│   ├── Core/          # Game state, events, settings
│   ├── Magic/         # Wand, gestures, spells
│   ├── World/         # Zones, waste, bins, water, city reactions (CityColorMap)
│   ├── People/        # Residents: spots, state machine, spawner; park children
│   ├── Tutorial/      # The tutorial sequence
│   ├── Editor/        # Editor-only tools (resident animator builder)
│   └── UI/            # Menus, HUD, hint boards
├── Shaders/           # City Lit (grey → colour per zone)
├── Resources/         # Residents/ResidentAnimator (built by the Editor tool)
├── Prefabs/           # Waste/, Ecoponto/, Environment/
├── Art/
│   ├── Models/        # Our own props (exported from ArtSource/)
│   ├── Textures/      # ArcanePalette (shared colour palette)
│   ├── Materials/
│   └── ThirdParty/    # Kenney packs (kept separate and credited)
└── Audio/

ArtSource/             # Blender sources (outside Assets/)
├── build_props.py     # Builds and exports every custom prop
└── ArcaneProps.blend
```

### Custom models

All custom props (ecopontos, 12 trash items, fountain, canal, market stall, bus shelter, bench, playground, trash pile, finale plinth) are built **procedurally in Blender** by `ArtSource/build_props.py`. Every prop shares one palette texture and one material, which keeps draw calls low on the Quest. To change or add a prop, edit the script and run:

```
blender --background --factory-startup --python ArtSource/build_props.py
```

It exports the FBX files into `Assets/_Project/Art/Models/` and saves `ArtSource/ArcaneProps.blend`.

Key components:

| Component | Responsibility |
|---|---|
| `Wand` | Tip position, active mode, colour and trail |
| `GestureTracker` | Records the wand-tip trajectory while the trigger is held and runs the heuristics (circle) |
| `TelekinesisController` | Lifts, holds (spring/damper follow), pushes/pulls and throws `WasteItem`s |
| `WhirlwindSpell` | Pulls dust and debris into a pile and clears smog |
| `WaterPurifySpell` | Stream emission and cleaning of `PollutedWater` / `DirtySurface` |
| `WasteItem` | Holds its `WasteCategory`, display name and label |
| `RecyclingBin` | Accepts or rejects items and triggers the feedback |
| `CleanableZone` | Tracks the cleanliness of one zone and raises `ThresholdReached` at 25 / 50 / 75 / 100% |
| `CityCleanlinessManager` | Combines the zones, counts sorts (player and residents) and raises `CityCleaned` |
| `GameSettings` | Player options in PlayerPrefs: trash amount, residents, tutorial, hints, turn, vignette |
| `GameFlow` | Game states (Menu → Tutorial → Playing → Finale → Summary), start and restart |
| `TrashSpawner` | Spawns a zone's share of the trash at random spawn points, with the zone's themed mix |
| `MenuRows` | Builds menu rows (button, toggle, dropdown, progress bar, text) at runtime from the VR Template list item prefabs |
| `TaxiIntro` | The opening: seats the player in the taxi, waits for a job, drives to the plaza and starts the run |
| `NewspaperMenu` | The newspaper in the taxi: three job ads that set the difficulty, and Skip ride |
| `StartMenu` | The settings screen in the taxi (Tutorial, Turn, Comfort vignette, Quit) |
| `HandTablet` | The tablet in the left hand: tutorial page, progress page and notifications |
| `SceneInstallers` | Installs the parts of the city built by code again when Restart or Menu reloads the scene |
| `MusicPlayer` | Loops the background music (`Resources/Music/BackgroundMusic.ogg`), also through Restart and Menu, and crossfades to the finale music and back. Both songs are commercial, so they are **not in the repository**: copy them into that folder before a build |
| `AudioRecovery` | Opens a new audio output when the Quest wakes up, because one opened while it sleeps stays muted |
| `WristMenu` | The tablet's progress page: zone progress, stats, Hints, Restart and Menu |
| `ComfortSettings` | Applies smooth/snap turn and the tunneling vignette from `GameSettings` to the rig |
| `MessageFeed` | Shows short messages on the tablet from a priority queue, with fade, cooldown, sound and haptics |
| `GameMessages` | Chooses the message for each game event (start, zone progress, first wrong sort, idle reminder, residents, clean city) |
| `ResidentSpot` | A shop front where a resident stands; snaps to the NavMesh and marks the helper spots |
| `Resident` | One resident's state machine (hidden → watching → waving → helping → celebrating → gathering), with head look, wave and carry |
| `ResidentManager` | Spawns the residents from the menu setting, spreads them over the zones and picks the helpers |
| `TutorialSequence` | The six tutorial steps in front of the spawn, with its own can and yellow bin; ends by starting the game |
| `TutorialPanel` | The tablet's tutorial page: the current step and Skip |
| `SortHints` | With hints on, the matching bins pulse when the player lifts an item (first 3 correct sorts) |
| `FinaleCircle` | At the finale, gives residents, children and pets a slot on a circle around the plaza; they face the player and celebrate, then the summary opens |
| `SummaryPanel` | The newspaper stand at the end: "The change starts with you", the run's numbers, one recycling fact, Play again and Menu |
| `ZoneDirt` | Stains, leaves and dust on a zone's ground (one mesh) that fade with the zone's progress |
| `GestureHintBoard` | Shows the looping gesture demo for its zone |
| `HapticsService` | Haptic patterns (pulse, rumble, double buzz) |
| `AudioDirector` | Music and ambient layers driven by cleanliness |
| `TurnWhileHolding` | Keeps the selected turn mode on the right thumbstick's x-axis while the wand levitates an item |
| `Sprint` | Doubles the move speed while A (right controller) is held |

---

## Roadmap

> ⚠ **Confirm the delivery date with the professor.** The assignment PDF says 18-Dec-2025, which is probably a typo.

### Phase 0: Setup
- [x] AI Navigation and a plaza `NavMeshSurface`; Kenney Mini Characters clip list
- [x] Quest 3 build working (Android profile, Meta OpenXR)
- [x] Testing without a headset through the XR Interaction Simulator
- [x] `_Project` folder structure
- [x] Plaza with the four zones and the player rig (`CityPlaza` scene, 40 × 40 m, boundary walls)

### Phase 1: Telekinesis and sorting (core loop)
- [x] `Wand` with colour and trail (modes come with the other spells)
- [x] Telekinesis: lift, follow, push/pull, release and throw (XRI `XRGrabInteractable` with far attach + velocity tracking, trigger to hold)
- [x] `WasteItem` + `WasteCategory` + floating label
- [x] `RecyclingBin` with correct and wrong feedback (VFX, SFX, haptics)
- [x] All four zones playable end to end: sorting raises each zone's colour

### Phase 2: Zones and the living city
Details for every item are in the [implementation plan](#implementation-plan-next-phase).
- [x] `CleanableZone` + `CityCleanlinessManager` with progress events
- [x] All four zones playable
- [x] Fix: trash dropped in the fountain or canal sinks out of sight, and the water never clears (`WaterVolume`, `ZoneWater`)
- [x] Configurable trash amount (24 / 36 / 48) spawned per zone (`TrashSpawner`, `GameSettings`, `GameFlow`)
- [x] Residents who watch from their doors, then come out and help clean (`Resident`, `ResidentManager`, Kenney Mini Characters)
- [ ] ~~New items with a tip on the label (milk carton, pizza box, broken mirror, aerosol, batteries) and a red **pilhão**~~ (removed: not needed)
- [x] Decorative dirt that fades as each zone gets cleaner (`ZoneDirt`)

### Phase 3: Art pass
- [x] Stylized low-poly **modern city** assets: buildings, shops, street props, bus stop, fountain, canal
- [x] Trash items and ecoponto models
- [x] Grey→colour per zone (`City Lit` shader + `CityColorMap`)
- [ ] Lights, shop shutters, clearing smog and a grey sky that clears
- [x] Animated residents (idle, wave, walk, pick up, cheer)

### Phase 4: Experience and UI
- [x] Start menu with settings: trash amount, number of residents, tutorial, turn mode, vignette (`StartMenu`)
- [x] Wrist menu: progress per zone, stats, hints toggle, restart (`WristMenu`)
- [x] Messages that explain what is happening and what to do next (`MessageFeed`, `GameMessages`)
- [x] Tutorial in the central plaza, skippable (`TutorialSequence`, `TutorialPanel`, `SortHints`)
- [x] Finale: residents, children and pets form a circle around the plaza, face the player and celebrate (`FinaleCircle`)
- [x] End summary screen: "The change starts with you" (`SummaryPanel`)
- [ ] Music and ambient layers driven by cleanliness

### Phase 5: Polish and delivery
- [x] Playtest #1 fixes: smooth turn, turning while levitating, trash cut from 47 to 24
- [x] Controls cleanup: sprint on A, no 180° turn-around, no jump, no teleport arc
- [x] Comfort vignette (XRI `TunnelingVignette`) for movement and turning
- [x] Quest performance: checked on the Quest, the frame rate is fine
- [ ] Tune gesture thresholds and telekinesis feel through playtests
- [ ] Bug fixing
- [ ] Report, credits and video

---

## Implementation plan (next phase)

Decided after the first playtest and a review against the grading criteria (Interaction 8, Modeling & animation 5, Creativity 5, Others 2). Three gaps stood out:
- There is **no start menu and no widgets** that change the experience, which the assignment requires.
- There are **no animations** in the scene.
- There is **no tutorial**.

**The idea.** The residents of the grey city watch the player from doors, balconies and shop windows. As each zone gets cleaner, they wave, come out and help clean the rest, and at the end they all gather in the plaza. This adds:
- imported, animated models that react to the player;
- the message that **small actions inspire others** (in line with the TEDx talk behind the assignment);
- room for more trash without a longer game, because the residents clean the last part of each zone.

**Out of scope for now:** the Whirlwind gesture (moved to [Stretch ideas](#stretch-ideas)).

**Order** (about 14 days, most important for the grade first): 0 → 0.5 → 1 → 2 → 2.5 → 3 → 4 → 5 → 7 → 8. Phase 6 was removed: the current trash is enough.

All new scripts go in `Assets/_Project/Scripts/`.

### Phase 0: Setup (done)
- Commit the playtest fixes and work directly in the main checkout with the Editor open.
- Import **Kenney Mini Characters** (CC0) into `Art/ThirdParty/Kenney/MiniCharacters/` and list the animations it ships. Missing ones (wave, cheer, pick up) are done procedurally on the bones.
- Install **AI Navigation** (`com.unity.ai.navigation`) and bake a `NavMeshSurface` on the plaza.
- **What was done:**
  - AI Navigation **2.0.11** (the version bundled with Unity 6000.4.0f1, so it installs offline).
  - `--- Environment/NavMesh` has a `NavMeshSurface`: physics colliders, a 44 Ã— 8 Ã— 44 m volume around the plaza, layers Ignore Raycast (water triggers) and UI left out. The Humanoid agent radius is now **0.25 m** (voxel 0.083 m) for the small characters. The ground colliders stop at the canal channel, so the NavMesh does not go into the canal. Select the object and click **Bake** to regenerate it after moving props.
  - **Kenney Mini Characters:** the 20 `character-*` FBX files use a **Generic** rig and all share the same **32 embedded clips**:
    - `static`, `idle`, `walk`, `sprint`, `jump`, `fall`, `crouch`, `sit`, `drive`, `die`;
    - `pick-up`, `emote-yes`, `emote-no`, `interact-left`, `interact-right`;
    - `holding-left/right/both` (and `-shoot` versions), `attack-melee-left/right`, `attack-kick-left/right`;
    - `wheelchair-sit`, `wheelchair-look-left/right`, `wheelchair-move-forward/back/left/right`.
  - There is no `wave` or `cheer`. In Phase 3, **cheer** uses `emote-yes`, **pick up** uses `pick-up`, and **wave** is done procedurally on the arm bone.

### Phase 0.5: Bug: the fountain and canal never get clean (done)
- **Cause:** the water has no collider. A released item becomes dynamic, sinks to the bottom, and the opaque murky water hides it. It can't be picked up again, so the zone never reaches 100%. The water also stays murky forever (`water_clean` is never used).
  - On top of that, the ground collider was one 200 x 200 m box that also covered the canal, so items released in the canal were pushed out of it or got stuck under the ground.
- **Fix:**
  - `World/WaterVolume.cs`: a trigger on the water surface that makes waste items float, so they stay visible and grabbable.
  - A safety net in `WasteItem`: an item that falls below the ground or water, or leaves the plaza, for more than 2 s returns to its start position.
  - `World/ZoneWater.cs` and a separate water material: the water goes from murky to clean with the zone's progress.
  - The decorative `Trash_Pile` shrinks away when its zone is clean.
- **What was done:**
  - `WaterVolume` triggers in the `Fountain` and `Canal_Segment` prefabs (layer Ignore Raycast). Items that enter them stop, float half out of the water with a slow bob and turn, and fall normally again once they are picked up and released.
  - `WasteItem`: `isFloating`, `BeginFloating()` and `ReturnHome()`; items below -3 m or more than 45 m from the plaza centre for 2 s go back to their start.
  - `Water.mat` (URP Lit) on `Fountain_Water` and `Canal_Water`; `ZoneWater` on `Zone_FountainCanal` blends murky to clean with the zone's progress.
  - `ShrinkWithZoneProgress` on `Trash_Pile`: it shrinks to 35% as the Market is cleaned and vanishes with a sparkle at 100%.
  - The ground collider is now four boxes around the canal channel, and two invisible walls close the canal ends so the player can't walk into it.
- **Check:** items dropped or thrown into the fountain and canal float and can be picked up; Fountain & Canal reaches 100% and its water turns blue.

### Phase 1: Settings, game flow and trash spawner (done)
- `Core/GameSettings.cs`: settings saved in PlayerPrefs:
  - trash amount: Few / Normal / Lots = 24 / 36 / 48;
  - residents: 0 / 4 / 8 (it was 0 / 10 / 20 until the Phase 3 playtest);
  - tutorial, hints, smooth turn and vignette.
- `Core/GameFlow.cs`: states Menu → Tutorial → Playing → Finale → Summary. Restart reloads the scene.
- `World/TrashSpawner.cs`: one per zone. It spawns its share of the trash at random spawn points, with a weighted, themed prefab list.
  - Spawn points come from the original 47 positions plus a few new ones.
  - The floating canal items stay hand-placed.
- `CleanableZone`: `Recount()` and a `ThresholdReached` event at 25 / 50 / 75 / 100%.
- `CityCleanlinessManager`: `ResetRun()`, a separate count for resident sorts (the player's accuracy stays the player's) and a `CityCleaned` event.
- **Check:** each setting gives the right number of items, and restart goes back to 0%.
- **What was done:**
  - The default trash amount is **Few (24)**, the length of playtest #1. Positions are random every run.
  - Each `Zone_*/Trash` has a `TrashSpawner` and a `SpawnPoints` child: the 44 ground positions of the original layout plus 7 new ones per zone (19 per zone, 14 at Fountain & Canal). The weights repeat the original mix of each zone, and each prefab rests in its most common original pose.
  - The hand-placed ground trash was removed; the 3 floating canal items stay and count towards Fountain & Canal's share.
  - `--- Systems/Game Flow` starts the game on load (`Auto Start`) until the start menu exists. `GameFlow.Restart()` reloads the plaza.
  - A zone with no trash yet reports 0% (it used to report 100%), so the plaza stays grey until the trash is spawned.
  - `WasteItem.RecordHome()` stores the spawn position for the safety net.

### Phase 2: Start menu, wrist menu and comfort (done)
- Built from the VR Template UI prefabs (`List Item Button / Slider / Toggle / Dropdown`, `Spatial Panel Scroll`).
- `UI/StartMenu.cs`: a world-space panel over the grey plaza with:
  - Start;
  - Tutorial on/off;
  - Trash amount and Number of residents (the assignment's "number of virtual elements");
  - Turn mode, Vignette and Quit.
- `UI/WristMenu.cs`: appears on the left hand with the palm up. It shows:
  - progress per zone, items sorted, accuracy and "the city helped: N";
  - a hints toggle, Restart and Menu.
- Comfort:
  - smooth or snap turn through `ControllerInputActionManager.smoothTurnEnabled` (`TurnWhileHolding` already follows it);
  - the Starter Assets `TunnelingVignette` for the comfort vignette.
- **Check:** every control responds to the ray on the Quest, and the settings take effect right away.
- **What was done:**
  - `UI/MenuRows.cs` instantiates the VR Template `List Item Button / Toggle / Dropdown / Slider` prefabs under the content of a `Spatial Panel Scroll`, fills their labels and binds them to `GameSettings`. The slider row is used read-only as a progress bar. Adding an option is one line of code.
  - `Prefabs/UI/StartMenu.prefab` (`StartMenu` + `MenuRows` + a nested `Spatial Panel Scroll`) stands in the central plaza, 1.5 m in front of the player's spawn. Start calls `GameFlow.StartRun()` (the tutorial first when it is on, then `StartGame()`, which spawns the trash for the chosen amount). Residents is used from Phase 3. The panel hides when the state leaves Menu.
  - `--- Systems/Game Flow` no longer starts on load (`Auto Start` off): the run starts from the menu. Restart reloads straight into a run; Menu reloads into the start menu.
  - `Prefabs/UI/WristMenu.prefab` uses the XRI `HandMenu` with the *Hands Interaction Demo* `Menu Controller / Hands Follow Preset` assets. Its palm anchors are the XR Origin controllers, found at runtime through the `XRInputModalityManager`, so the XR Origin prefab is not changed. The left **Menu** button (inline input action, as in `Sprint`) pins the panel 0.5 m in front of the player and unpins it. It refreshes on `ProgressChanged` and `SortAttempted`, not every frame.
  - `Core/ComfortSettings.cs` (`--- Systems/Comfort Settings`) sets `ControllerInputActionManager.smoothTurnEnabled` on both controllers (`TurnWhileHolding` follows it) and spawns the Starter Assets `TunnelingVignette` under the main camera, with the move, smooth turn and snap turn providers. Both follow `GameSettings.Changed`, so they change right away.
  - `CleanableZone` has a display name ("Main Street", "Bus Stop & Playground", "Fountain & Canal", "Market Square") for the menus and messages.

### Phase 2.5: Messages that explain what is happening (done)
- `UI/MessageFeed.cs`: short messages in a panel that lazily follows the player's view. Each has a colour, a sound and a 3–5 s duration. A priority queue and a cooldown keep them from piling up. The tutorial uses the same panel.
- `UI/GameMessages.cs`: picks the text for each event.

| Event | Example |
|---|---|
| Game start | "The city is grey and quiet. Sort the trash to bring it back to life." |
| Zone at 25% | "People on Main Street are watching you from their doors." |
| Zone at 75% | "The Market's residents came out to help you clean!" |
| Zone at 100% | "Fountain & Canal is clean! The water is clear again." |
| First wrong sort of a kind | "Pizza boxes go to the grey bin: the grease ruins paper recycling." |
| No sort for 45 s (hints on) | "Still 4 items left in the Market — look for the glowing trash." |
| City at 100% | "Everyone is gathering in the plaza. Join them!" |

- With hints off, only the progress messages appear.
- **What was done:**
  - `Prefabs/UI/MessageFeed.prefab` (`--- Systems/MessageFeed`): the XRI `LazyFollow` keeps it 1.6 m ahead of the view and 0.3 m below it, turned towards the player. `MessageFeed` builds its world-space canvas in code (dark panel, coloured accent, TextMeshPro text). Call `MessageFeed.Show(text, kind, priority, duration)` from anywhere:
    - kinds and colours: Info (blue), Progress (green), Hint (amber);
    - the highest priority goes first and cuts a lower one short; duplicates are ignored; at most 4 wait in the queue;
    - 0.3 s fade, 0.6 s cooldown between messages;
    - sound through `Feedback`: the new `Sound.MessageInfo` and `Sound.MessageProgress`, added at the end of the enum and using the existing Lift and SortCorrect clips.
  - `GameMessages` (on the same prefab):
    - start: "The city is grey and quiet. Sort the trash to bring it back to life.";
    - each zone at 25% ("… is getting its colour back."), 75% ("Almost there: N items left at …") and 100% ("… is clean!" plus a line for the zone: clear water, the trash pile gone…);
    - the first wrong sort of each category (hints on): where that item goes, with one fact about the category. Per-item tips come with Phase 6;
    - 45 s without sorting (hints on): "Still N items left at <zone with the most trash>. Look around its ecoponto.";
    - the clean city ("Everyone is gathering in the plaza. Join them!") and the summary ("The change starts with you."). The resident lines came with Phase 3.

### Phase 3: Residents (done)
- `People/ResidentSpot.cs`: markers at doors, balconies and shop windows, about 6 per zone. Each spot has an exit point and a "can help" flag. The Kenney buildings have no interiors, so the residents stand in openings, not behind glass.
- `People/Resident.cs`: a state machine driven by its zone's progress.
- **Walking arrivals and city strolls:** at 25% cleanliness, residents enter from a reachable street point outside the player's view, staggered by 0.5–3.5 seconds, then walk to their zone. They appear at full size without sparkle or scaling. All residents stroll between reachable destinations around the city, with short pauses; helpers still sort at 75% and stroll when no trash is available. After the finale gathering and cheer, everyone resumes walking.
- **Park layout:** the park and canal use the compact sorting station prefab from scene load. The park station sits on the south edge of the meadow. Park benches face the playground, street benches face their street and plaza benches face the centre. Carving obstacles keep pedestrians clear of the compact stations and seats.

| State | When | Behaviour |
|---|---|---|
| Hidden | start | not visible |
| Watching | 25% | appears and turns its head to follow the player |
| Waving | 50% | waves when the player is within 8 m |
| Helping | 75% (helpers only) | walks to the nearest free item, picks it up, carries it to the right bin and drops it in |
| Celebrating | 100% | cheers, then strolls around the zone |
| Gathering | finale | walks to the central plaza and cheers |

  - Helpers reserve the item they go for and never take one the player is holding.
- `People/ResidentManager.cs`: spawns the number of residents set in the menu. About 2 per zone are helpers (with a `NavMeshAgent`); the rest are a cheaper crowd (animations only).
- The residents use the `City Lit` shader if their textures allow it, so they turn from grey to colour with the city.
- **Check:** the states change at 25 / 50 / 75 / 100%; resident sorts don't change the player's accuracy; ≥ 72 fps with 8 residents.
- **What was done:**
  - `People/ResidentSpot.cs`: 24 spots in the scene (`Zone_*/ResidentSpots`), 6 per zone, at the ground-floor shop fronts that face the plaza. 2 per zone are helper spots. At runtime each spot snaps to the NavMesh (up to 3 m), so a resident never stands inside a wall. Balconies are left for the art pass.
  - `People/Resident.cs`: the state machine above. A resident only moves forward through the states.
    - Watching: the `head` bone turns toward the player (±70° sideways, −35° / +25° up and down). When the player goes farther around, the whole body turns.
    - Waving: procedural, on the `arm-right` bone (the pack has no wave clip).
    - Helping: the helper picks the nearest free item of its zone that it can reach on the NavMesh (not held, floating or reserved by another helper) and reserves it. It walks over, plays `pick-up`, carries the item in front of its chest, and drops it into the right bin with `RecyclingBin.ReceiveFromResident`. If the player grabs the item first, the helper picks another one. Items in the water or out of reach stay for the player.
    - Celebrating: `emote-yes`, then the helpers stroll within 6 m of their zone; the crowd cheers at its door now and then.
    - Gathering (Finale): everyone walks to a ring 4.5–7.5 m around `Plaza_Center` and cheers.
  - `People/ResidentManager.cs` (`--- Systems/Resident Manager`): on `GameStarted` it spawns `GameSettings.residents` residents, in turn over the four zones, from 14 Kenney models (the women, the men and the worker).
    - Menu options: None / 4 / 8 (`StartMenu.k_ResidentCounts`, default 4). 20 felt crowded in the playtest.
    - Helpers: 1 per zone (with 4 residents everyone helps; with 8, one per zone helps and the other watches).
    - Each model is scaled to 1.45–1.75 m. The Kenney models already face +Z, so `m_ModelYawOffset` is 0 (it was `m_ModelYaw` = 180 and they stood with their backs to the player; the field was renamed so the old value in the scene no longer applies).
    - They use `Art/Materials/Kenney/Kenney_MiniCharacters.mat` (City Lit with the Kenney colour map), so they are grey in a grey zone and in colour in a clean one.
    - Every resident has a NavMeshAgent that stays off until it has to walk.
  - `Editor/ResidentAnimatorBuilder.cs` builds `Resources/Residents/ResidentAnimator.controller` the first time the Editor loads it (or from *Arcane Restoration > Build Resident Animator*). It has a Locomotion blend (idle/walk by `Speed`) and the `PickUp` and `Cheer` triggers. It also turns on looping for idle, walk and sprint in `character-male-a.fbx`. The Kenney characters share the same bones, so one controller drives all of them.
  - Resident sorts: `RecyclingBin.ReceiveFromResident` sorts the item for its zone and counts it in `CityCleanlinessManager.residentSorts` ("The city helped" on the wrist menu), without touching the player's accuracy.
    - `WasteItem` gained `all`, `reservedBy` and `BeginCarry` / `EndCarry`.
    - `BinIntake` ignores carried items.
  - Messages:
    - "… is getting its colour back. People are peeking out." at 25% (with residents);
    - "The neighbours at … came out to help!" for the first helper;
    - at the finale they join the circle (Phase 5).
  - **Where to tune** (for whoever edits next):
    - number of residents: `k_ResidentCounts` in `UI/StartMenu.cs` and the clamp in `Core/GameSettings.cs`;
    - where they stand: move the `ResidentSpot` objects under `Zone_*/ResidentSpots` (green gizmo = helper spot);
    - models, height, walk speed, facing: `--- Systems/Resident Manager`;
    - state thresholds (25 / 50 / 75 / 100%) and wave distance: `Resident.TargetState()` and `k_WaveDistance` in `People/Resident.cs`.

### Phase 4: Tutorial (done)
- `Tutorial/TutorialSequence.cs` and `UI/TutorialPanel.cs`, in the central plaza with its own can and bins (not counted in any zone). The steps:
  1. Move.
  2. Turn.
  3. Point at the can and hold the trigger.
  4. Push and pull.
  5. Drop it in the yellow bin.
  6. A child resident appears and cheers: "People are watching you. Clean up the city!"
- A Skip button. With hints on, the correct bin pulses for the first sorts (`RecyclingBin.Tint`).
- **What was done:**
  - `GameFlow.StartRun()`: the Start button goes to `Tutorial` when the Tutorial setting is on, otherwise straight to `StartGame()`. Play again skips the tutorial.
  - `Tutorial/TutorialSequence.cs` (`--- Systems/Tutorial`) has two children: `Tutorial Can` and `Tutorial Ecoponto_Yellow`. They sit between the spawn and the plaza, outside every zone. Each step waits for the player:

    | # | Step (the text names the Quest input and the simulator key) | Done when |
    |---|---|---|
    | 1 | Walk: left thumbstick / `W A S D` | The player moved 2 m |
    | 2 | Turn: right thumbstick / mouse | The view turned 45° |
    | 3 | Point the wand at the can and hold the trigger / `T` | The can is lifted |
    | 4 | Push and pull: right thumbstick up and down / `I` `K` | The can moved 0.6 m closer or farther |
    | 5 | Drop it in the yellow bin | A correct sort. A wrong bin or a dropped can shows a hint |
    | 6 | A child (a small Kenney character) cheers next to the bin | 4 s |

    Then the can, bin and child vanish with sparkles and the game starts. `ResetRun()` clears the tutorial sort from the stats. With the tutorial off, the props are hidden.
  - `UI/TutorialPanel.cs` (`Prefabs/UI/TutorialPanel.prefab`, a copy of the start menu panel): "Step n of 6", the step text and **Skip**. It floats in front of the view and follows it lazily (`UI/FloatingPanel.cs`, shared with the summary).
  - `UI/SortHints.cs` (`--- Systems/Sort Hints`): with hints on, for the first 3 correct sorts, lifting an item makes the matching bins within 15 m pulse in their colour.
- **Check:** the tutorial can be finished and skipped, and it doesn't change zone progress.

### Phase 5: Circle finale and summary (done)
- No gesture: at 100% the city comes to the player. Residents, park children and pets form a circle around the plaza, face the player and celebrate. Then the stats and "The change starts with you" appear in front of the player.
- **What was done:**
  - `World/FinaleCircle.cs` (`--- Systems/Finale Circle`), on `Finale`:
    - it gives every resident, park child and pet an evenly spaced slot on a circle around `Plaza_Center`, with people and pets mixed. The radius grows with the crowd (1.6 m each, 5 to 9 m, outside the plinth), and each slot is snapped to the NavMesh;
    - everyone walks to their slot and keeps turning to face the player, wherever the player goes;
    - when everyone has arrived (or after 15 s) the circle celebrates (`FinaleCircle.celebrating`): residents and children cheer every 2–4 s, pets hop, sparkles go around the circle in the bin colours, the streets outside the zones get their colour (`CityColorMap.outsideColour`), with a sound and a haptic pulse;
    - the background music fades out while the finale music (`Resources/Music/FinaleMusic.ogg`, 46 s) fades in. It starts as soon as the city is clean, while everyone walks to the circle, and plays once. The fireworks go up at its second 17 (`Fireworks At` on `Finale Circle`). The file is **not in the repository** because the song is commercial; without it the finale just has no music;
    - `World/Fireworks.cs` adds confetti and fireworks above the roofs: an opening barrage, then a few rockets until the end;
    - 9 s after the fireworks start it switches to `Summary`. The circle stays and keeps cheering.
  - Changes to the actors: `Resident.GatherAt`, `Pet.GatherAt` and `ParkChildren.GatherAt` take the slot; rats, cockroaches and birds are already gone at 100%.
  - The feed says "Everyone is gathering in the plaza. Join them!" at the finale and "The change starts with you." at the summary.
  - `UI/SummaryPanel.cs` (`Prefabs/UI/SummaryPanel.prefab`), titled **"The change starts with you"**, floats in front of the player:
    - "The city is clean! Every item you sorted brought colour and people back.";
    - time, items sorted by you and by the neighbours, accuracy, graffiti washed (`CityCleanlinessManager.runDuration`, `graffitiWashed`);
    - one recycling fact for a category the player sorted;
    - **Play again** (`GameFlow.Restart`) and **Menu** (`GameFlow.BackToMenu`).

### Phase 6: New items and the pilhão (removed)
- Removed: the current trash is enough. No new items and no pilhão.

### Phase 7: Decorative dirt (done)
- `World/ZoneDirt.cs`: transparent ground quads with stain, leaf and dust textures. They fade with the zone's progress and are gone at 100%.
- Plain quads, not URP decal projectors, to stay cheap on the Quest.
- **What was done:**
  - A `Dirt` object in each `Zone_*`. At start it lays 14 patches (0.6–1.6 m) on the ground around the zone's trash spawn points, never on water, and joins them into one mesh, so a zone costs one draw call. The layout is the same every run.
  - The texture is a 2×2 atlas made in code (stain, dead leaves, dust, grime), so there are no image files. The material is `Art/Materials/ZoneDirt.mat` (URP Unlit, transparent).
  - The opacity follows `1 − zone progress` smoothly, and the mesh turns off at 100%.

### Taxi opening and world interface (done, to be tested)
- Answers the professor's comment that the buttons floated too much, and adds a small story: a taxi, a job in the newspaper, and the plaza.
- **What was done:**
  - `Intro/TaxiIntro.cs`, `UI/NewspaperMenu.cs`, `UI/HandTablet.cs`, `UI/ScreenFade.cs`, and the stand in `UI/SummaryPanel.cs`. Everything is built at runtime, so `CityPlaza.unity` did not change.
  - The taxi, newspaper, newspaper stand and tablet are our own models: `ArtSource/build_taxi_props.py` exports them to `Resources/Props`.
  - The taxi scene runs inside the `Menu` state. Play again goes straight to the plaza with the same difficulty; Menu goes back to the taxi.
- **Bugs fixed with it:**
  - Restart and Menu lost the graffiti, bus, rain, animals and park, because they were only installed once per launch (`Core/SceneInstallers.cs`);
  - seated residents (and the taxi driver) twisted their heads: they now look straight ahead;
  - the swing's legs leaned the wrong way (a V instead of an A);
  - the slide's ladder leaned away from the platform, and the market stalls' awnings and signs floated: both models were rebuilt;
  - residents walked through each other: wider agents, and reserved places at the market stalls;
  - graffiti is easier to wash: a wider and faster jet, and the last 15% comes off by itself;
  - `W A S D` did not work during the tutorial in the simulator.

### Phase 8: README, credits and video
- The frame rate on the Quest is fine, so no performance work is planned.
- Still to do:
  - confirm on the Quest that the sound is back (see [Where we are](#where-we-are));
  - the team names in [Team](#team);
  - the report and the video.
- Optional, if there is time: music and ambient sound that follow the cleanliness, and the lights, shop shutters and clearing sky of Phase 3.

---

## Playtest #1 notes and ideas

First test on a Quest 3. The core loop worked, but:

- **Turning was uncomfortable.** 45° snap turns felt abrupt, and turning stopped working while holding trash. *Fixed:* smooth turn, and turning while levitating (see [Navigation](#navigation)).
- **Too long, too much trash.** 47 items carried one by one got repetitive. *Fixed:* 24 items, 6 per zone.
- **Too simple, with no mechanics that stand out.**
- **No tutorial or guidance.** It wasn't clear what to do.

The ideas below came out of that playtest. They are not decided yet. The ones picked for the next phase are on the [Roadmap](#roadmap).

### Less repetition
- **Whirlwind as a batch collector:** the circle gesture pulls the small trash of an area into one pile, instead of only clearing dust.
- **Multi-item orbit:** lifted items orbit the wand. Over a bin, only the items of that bin's colour drop in, which turns carrying into a sorting decision.
- **Throwing into bins** with a little aim assist, faster and more fun than carrying every item.
- **Goal at ~80% per zone:** the remaining trash is cleaned by the finale's wave of light, so nobody hunts for the last cigarette butt.
- **Reveal pulse:** the wand sends a pulse that makes the remaining trash glow.

### New mechanics
- **Crush with two hands:** cardboard boxes and cans must be squeezed before they fit in the bin.
- **Mixed garbage bags:** pull a bag apart (two hands) or shake it to spill its items, then sort them.
- **Overflowing bins:** compact them with a downward slam gesture.
- **Combo / streak:** correct sorts in a row make the magic stronger (a bigger whirlwind).
- **Wind or pigeons** that scatter trash from a full bin, so the plaza feels alive.

### Progression and onboarding
- **One spell per zone:** start with telekinesis only; cleaning the first zone unlocks Whirlwind, the second unlocks Purify Water. This gives structure and teaches one thing at a time.
- **One-minute onboarding** in the central plaza: one can, one bin and a ghost wand that demonstrates the gesture over the player's hand.
- **Controller tooltips** ("Trigger: levitate") that fade after the first uses.
- **The correct bin pulses** while an item is held, only for the first few sorts, until the player knows the colours.
- **Wrist objective** ("Main Street 3/6") with an arrow to the next zone.
- **Guided zone order** instead of any order, each zone teaching a new spell.

---

## Stretch ideas

- **Whirlwind** (draw a circle with the wand) that gathers dust and small trash into a pile and clears smog, with a **mode selector** once there is more than one spell.
- **Purify Water** stream that washes graffiti and grime off walls.
- Short **recycling facts** on the item labels (e.g. "glass can be recycled endlessly").
- **Pollution sources** to shut off: a leaking pipe in the canal, a smoking chimney near the market.
- A **timed challenge mode** with a score.
- A **day/night cycle** linked to progress.
- **Magic flight** as an extra navigation mode.
- A **hand-tracking** variant of the gestures.

---

## Scope and risks

**One small, polished plaza beats a large, empty city.**

| Risk | Mitigation |
|---|---|
| Gestures with false positives or misses | Only check the gestures of the active mode, tune thresholds through playtests, give clear haptic and visual feedback |
| Telekinesis that feels floaty or hard to control | Spring/damper follow, push/pull on the thumbstick, a magnetic intake zone on the bins |
| Performance on the Quest | Low-poly assets, baked lighting, pooling, keep an eye on draw calls from the start |
| Inconsistent art style | Stick to stylized low-poly packs from a small number of authors |
| Scope creep | Finish the core loop (Phase 1) before adding content; everything else goes to stretch ideas |

---

## How to run and test

### Requirements
- Unity **6000.4.0f1** with the Android Build Support module.
- A Meta Quest 3 / 3S for testing on device. Headsets can be booked at the GIG: <https://s.up.pt/rucw> (mention you are an RVA student).

### In the Editor, without a headset
Open `Assets/_Project/Scenes/CityPlaza.unity` (the main scene, first in the build list) and press Play.

The project uses the **XR Interaction Simulator** (XR Interaction Toolkit sample), which is added automatically in Play mode.

- Enabled in `Assets/XRI/Settings/Resources/XRDeviceSimulatorSettings.asset`.
- **Initialize XR on Startup** is off for Windows/Standalone (Project Settings → XR Plug-in Management), so the Editor doesn't look for a headset. Turn it back on to test with a headset connected to the PC (Quest Link).

Controls:

| Action | Input |
|---|---|
| Move | `W` `A` `S` `D` |
| Down / up | `Q` / `E` |
| Look around | Hold the right mouse button + move the mouse |
| Other bindings (switch between headset and controllers, trigger, grip) | Shown in the on-screen panel |

### How to play in the simulator

1. Press Play and click inside the Game view. You are in the taxi: aim the right controller at a job ad in the newspaper and press the trigger (`T`). The settings are on the screen of the seat in front. After the ride (or **Skip ride**), the six tutorial steps come first if **Tutorial** is on (or press **Skip** on the tablet).
2. Look around with the **right mouse button** and walk with `W` `A` `S` `D`.
3. Aim the wand (right controller) at a piece of trash and **hold `T`** (trigger) to lift it. The tablet shows what it is and which bin it belongs in.
4. Push the item away or pull it closer with `I` / `K` (thumbstick y-axis). The thumbstick's x-axis keeps turning the player.
5. Bring it to the opening of the matching ecoponto: the bin swallows it and the zone gains colour. If the bin is wrong, it spits the item back and the right bin glows.

Hold `Shift` to use the left controller instead.

When every zone is clean, the residents, children and pets form a circle around the plaza and celebrate, and the newspaper stand appears in front of you. For a quick test of the finale, pick the **Easy** ad.

**Tablet:** it is on the left controller. Press `F1` to hold it in front of the view (and again to put it back), then click its buttons with the right controller's ray. On the Quest, the left controller's **Menu** button puts it away or takes it out.

### On the Quest
1. Switch the build profile to **Android**.
2. Make sure **OpenXR → Meta Quest** is enabled in XR Plug-in Management (Android tab).
3. Connect the headset over USB (developer mode on) and choose **Build And Run**.

---

## Credits

Third-party assets used in the project:

| Asset | Author | Link | License |
|---|---|---|---|
| City Kit (Commercial) | Kenney | <https://kenney.nl/assets/city-kit-commercial> | CC0 |
| City Kit (Roads) | Kenney | <https://kenney.nl/assets/city-kit-roads> | CC0 |
| City Kit (Suburban) | Kenney | <https://kenney.nl/assets/city-kit-suburban> | CC0 |
| Interface Sounds | Kenney | <https://kenney.nl/assets/interface-sounds> | CC0 |
| Impact Sounds | Kenney | <https://kenney.nl/assets/impact-sounds> | CC0 |
| Mini Characters | Kenney | <https://kenney.nl/assets/mini-characters> | CC0 |
| AI Navigation (`com.unity.ai.navigation`) | Unity | <https://docs.unity3d.com/Packages/com.unity.ai.navigation@2.0/manual/index.html> | Unity Companion License |

All other props are made by the team (see [Custom models](#custom-models)).

### Team

- António Pereira (202205501)
- Lucas Greco (202208296)
- Marko Zagar (202602898)

Course: **RVA (Virtual and Augmented Reality)**, Master at FEUP.
