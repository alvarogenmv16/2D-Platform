# SoulKnight

A 2D action platformer made with Unity. Fight your way from a tutorial cave through three worlds and four bosses, collecting souls and upgrades, unlocking achievements, and taking on New Game+ once the story is done.

## 🎮 The game

**Story mode**: Tutorial → Level 1 → Level 2 → Level 3 → the Temple, with a boss closing each world:

| World | Boss |
|---|---|
| Level 1 | **The Crimson Mourner**: flies, lands and attacks with a scythe or spikes from the floor |
| Level 2 | **Divine Guardian**: a giant eye; in two phases, the floor crumbles away beneath you halfway through |
| Level 3 / Temple | **Morthos**: a beast that sleeps until you get too close |
| Temple | **Warden of Lost Souls**: the final boss, with three phases |

Along the way:

- **Enemies**: walkers, flyers that dive at you, relics that drop from the ceiling or fire lasers, floating skulls and hounds that charge.
- **Puzzles** in Level 3: hidden key blocks, trapped fake keys, a flame-chalice sequence and walls that only a charging hound can break.
- **Companions** to talk to; gathering them all grants an upgrade.

## ⭐ Features

**Movement and combat**
- Run, variable-height jump, double jump and dash.
- Sword attack forward and upward.
- Healing: landing hits fills a power bar that can be spent to heal.
- Look down: hold down while standing still to pan the camera.
- Permanent damage, jump and dash upgrades.

**Progression**
- **Save points** (lamps): saving fully heals you and stores your progress (upgrades, souls, boss kills and puzzle state).
- **Checkpoints** in long platforming sections. They are not saves: they only set where you reappear after a hazard or a death.
- **Souls**: collectibles hidden in every world.

**Extras**
- **24 achievements**, with an on-screen pop-up, their own screen and a completion bar in the main menu.
- **New Game+**, unlocked after finishing the story: bosses have 1.5× health and enter a faster "frenzy" mid-fight.
- **Level select**, to replay Level 1, 2 or 3 on its own.
- **End-of-run statistics**: play time, deaths per level, the enemy that killed you most, and more.

**Quality of life**
- Pause menu (Esc / Options).
- Fullscreen or windowed mode, from the pause menu. The choice is remembered; Alt+Enter also works.
- Full keyboard and gamepad support. The menus can be navigated with either, and on-screen prompts show the buttons of the device in use.

## 🕹 Controls

| Action | Keyboard / mouse | Gamepad |
|---|---|---|
| Move | WASD / arrow keys | Left stick |
| Jump (press again in the air for a double jump) | Space | ✕ / A |
| Attack (hold up to attack upward) | Left click / Enter | □ / X |
| Dash | Right Shift | R1 / RB |
| Heal | H | ○ / B |
| Interact (save, talk, enter) | E | △ / Y |
| Look down | Hold S / ↓ while standing still | Right stick down |
| Pause | Esc | Options / Start |

## 🚀 Getting started

**Requirements**
- Unity **6000.5.5f1** (Unity 6). Other versions may need to re-import the project.
- Universal Render Pipeline (2D renderer), Cinemachine 3 and the Input System. All three are installed automatically from `Packages/manifest.json`.

**Run it in the Editor**
1. Clone the repository. Some audio files are stored with Git LFS, so run `git lfs install` before cloning, or `git lfs pull` afterwards.
2. Open the project folder from Unity Hub.
3. Open `Assets/Scenes/MainMenu.unity` and press Play.

Every gameplay scene also runs on its own: open it and press Play to test it directly.

**Build it**
- The scenes and their order are already set in *File → Build Profiles* (MainMenu first).
- A Windows build profile is included in `Assets/Settings/Build Profiles/`.

**Saved data**
- The game writes `save.json`, `runstats.json` and `achievements.json` to `Application.persistentDataPath`.
- On Windows that is `%USERPROFILE%\AppData\LocalLow\AG Games\SoulKnight`. Delete those files to start completely fresh.

**Editor tools** (Tools menu)
- *Tools → Achievements*: unlock all achievements (in Play Mode) or reset them.
- *Tools → New Game+*: force New Game+ on, to test a boss scene directly in NG+ difficulty.

## 🛠 Project structure

```
Assets/
├── Scenes/          MainMenu, Settings, Achievements, Tutorial, the levels and boss arenas
├── Scripts/
│   ├── Player/        movement, attack, health, healing power, death and respawn
│   ├── Enemy/         every enemy and boss AI, plus the shared enemy pieces
│   ├── Environment/   hazards, save points, checkpoints, doors, puzzles, exits
│   ├── Collectibles/  souls
│   ├── Companion/     NPC dialogue
│   ├── Achievements/  achievement rules, pop-up and screen
│   ├── Menu/          main, pause, new game and settings menus, scene fades
│   └── Common/        save system, run progress, statistics, display settings, New Game+
├── Prefabs/         player, enemies, bosses, save points, pickups...
├── Animations/      one folder per character
├── Sprites/  Tiles/  Music/
└── Resources/       achievement list and pause menu (loaded at runtime)
```

## 🧩 How it's built

- **Small components.** Each character is split into focused scripts: an AI that decides, plus movement, attack and health components that act. `EnemyHealth` is shared by every enemy and boss.
- **State machines.** Every enemy and boss AI is an explicit state machine (for example Idle → Alert → Chasing → Attacking), driven from `FixedUpdate`.
- **Animation-timed hits.** Damage is dealt by Animation Events on the exact frame of impact. Small "relay" components forward those events from the sprite object to the logic.
- **Persistent player across scenes.** Every scene contains its own player and UI, so it can be tested alone. On a scene change the existing player carries over and replaces the scene's local copy, and the UI re-binds to it.
- **Run state in static classes.** `GameProgress`, `SoulScore`, `LevelState` and `RunStats` hold the run's progress across scene loads. `SaveSystem` writes them to JSON.
- **Input System.** All input goes through the Input System. `InputSystem_Actions.cs` is generated by Unity, so don't edit it by hand.

## 💡 Commit conventions

* 🚀 `feat`: new features
* 🐛 `fix`: bug fixes
* ♻ `refactor`: code changes without behaviour changes
* 📚 `docs`: documentation
