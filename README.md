# 🦇 MOURNEVEIL

### THE ETERNAL REIGN

**Blood remembers what time forgets.**

*A gothic vampire incremental horror game about rebuilding a fallen dynasty — and deciding what it should become.*

**Unity 6 · C# · 2D · Incremental Horror · Stealth · PC (planned)**

**Development status:** Pre-alpha — playable prototypes  
**Latest documented milestone:** v1.9.3 — The Watchful Hunter  
**Active gameplay development branch:** [`feature/park-first-hunt`](https://github.com/kuzzmicz/mourneveil-theeternalreign/tree/feature/park-first-hunt)

---

## 🩸 About the Game

You awaken in an ancient crypt, weakened by a long slumber, with no memory of who you are. Five blood vials wait beside your coffin. Beyond the door stands someone who remembers what happened before you fell asleep.

You are **Lucien Mourneveil**, a surviving heir of a vampire dynasty destroyed by hunters. With the help of your old friend **Rowen**, you begin uncovering your past and rebuilding your bloodline.

Hunt to survive. Gather Blood, recruit vampires, and build a network of servants. Decide whether to feed, spare your victims, erase their memories, or turn them into vampires. Witnesses raise Suspicion, cruelty threatens Humanity, and transformation consumes Soul Integrity.

**Will you restore your family's ideals — or become the monster others expect you to be?**

> Mourneveil is an actively developed pre-alpha project. Its playable systems are available as Unity Editor prototypes, not as a finished game or stable public release. Mechanics and balance are subject to change.

## 🎮 Core Gameplay

1. **Awaken** — recover fragments of memory, drink the blood vials, and meet Rowen.
2. **Hunt** — explore the moonlit park, approach potential targets, and choose between stealth and speed.
3. **Avoid detection** — account for NPC vision, hearing, awareness, witnesses, and hunter behaviour.
4. **Make decisions** — feed, erase memories, drain, attempt transformation, or let a target go.
5. **Rebuild the dynasty** — recruit vampires, assign roles, and develop passive resource production.
6. **Manage consequences** — balance Blood, Humanity, Soul Integrity, and Suspicion.

## 🛠️ Current Development Status

### Crypt & Narrative Prologue — v1.8.2

- [x] Initial incremental Blood economy, upgrades, and passive production.
- [x] Basic save/load and early crypt horror-event prototype.
- [x] Interactive blood vials with visual state changes, memory sequences, and hunger effects.
- [x] Door-knocking sequence, character portraits, and interactive dialogue.
- [x] Dialogue progression and transition into the first hunt.

### Park & Hunting Systems

- [x] Keyboard movement, running, sneaking, and proximity-based hunting.
- [x] NPC attributes, awareness, wandering, fleeing, and confrontation.
- [x] Replacement of fleeing NPCs after a delay.
- [x] Confrontation choices: **Overpower, Intimidate, Mesmerize, Back Off**.
- [x] Hunting outcome panels and integration of the four core resources.
- [x] Vampire transformation attempts and servant recruitment.

### NPC Perception — v1.9.2: Eyes in the Dark

- [x] Directional vision using vector dot products and a field-of-view check.
- [x] Separate sound detection and movement-dependent detectability.
- [x] Awareness accumulation and decay.

### Hunter AI — v1.9.3: The Watchful Hunter

- [x] State-driven hunter behaviour with a dedicated Search state.
- [x] Memory of the player's last known position.
- [x] Movement toward the last known position and arrival handling.
- [x] Witness reports with a limited lifetime.

### Dynasty & Incremental Progression

- [x] Individual vampire servants with attributes and assignable roles.
- [x] Dynasty-management interface and role assignment costs.
- [x] Passive Blood production and upgradeable supply routes.
- [x] Prototype persistence for park progression and recruited servants.
- [x] Developer tools for testing and resetting prototype progress.

### Art & Animation

- [x] Gothic crypt and moonlit park backgrounds, plus character portraits.
- [x] Retro pixel-art park characters with 96 × 144 px animation frames.
- [x] Walking, running, and sneaking animations for Lucien.
- [x] Walking and fleeing animations for NPCs.
- [x] Visual feedback for awareness and confrontation.

> Checked items describe prototype-level implementations, not production-ready or fully balanced systems. The latest gameplay changes are documented for the active development branch.

## 🧠 Technical Highlights

| System | Implementation approach |
|---|---|
| NPC perception | Directional field of view, vector dot products, separate sound detection |
| Awareness | Detection accumulation and decay influenced by player movement |
| Hunter AI | Finite-state machine (FSM), last-known-position memory, search behaviour |
| Witness system | Time-limited reports that provide information to the hunter |
| Player interaction | Proximity-based encounters and context-dependent choices |
| Incremental economy | Passive generation, upgrades, servant roles, and resource trade-offs |
| Persistence | Prototype save/load and developer reset tools |
| Animation | Runtime-controlled, frame-based 2D sprites |

The AI systems currently use rule-based behaviour rather than machine learning. The park is implemented as a Canvas-based gameplay prototype, allowing rapid iteration on mechanics before further architectural and visual refinement.

## 👑 The Vampire Dynasty

Recruited vampires retain individual attributes and can be assigned different roles:

| Role | Prototype function |
|---|---|
| **Hunter** | Generates Blood passively; effectiveness depends on relevant attributes. |
| **Spy** | Helps reduce Suspicion over time. |
| **Scholar** | Supports Blood production and transformation chances. |
| **Guardian** | Helps limit Suspicion generated by dangerous actions. |

Role changes consume resources. Choosing whom to turn and how to assign servants is intended to become a central strategic decision.

*The Hunter servant role is distinct from the hostile hunter NPC in the park.*

## 🕯️ Art Direction

Mourneveil combines gothic architecture, crimson stained glass, candlelit crypts, moonlit parks, dark burgundy palettes, and aristocratic motifs.

- **Narrative scenes:** atmospheric illustrated backgrounds and character portraits.
- **Park gameplay:** readable, low-detail retro pixel-art characters with 96 × 144 px animation frames.
- **Interface:** functional prototype UI evolving toward a coherent gothic visual identity.

## 🎮 Park Controls

| Input | Action |
|---|---|
| `W` `A` `S` `D` / arrow keys | Move |
| `Shift` + movement | Run |
| `Ctrl` + movement | Sneak |
| `E` near an NPC | Begin an encounter |
| Mouse | Select targets, choose actions, and manage the dynasty |

Controls may change during development.

## ⚙️ Tech Stack

| Area | Technology |
|---|---|
| Engine | Unity 6 (2D) |
| Language | C# |
| Interface | Unity UI (Canvas), TextMeshPro |
| Game logic | State-driven NPC behaviour and resource progression systems |
| Animation | Frame-based pixel-art sprites |
| Version control | Git & GitHub |
| Target platform | PC (planned) |

## 📁 Repository Structure

```text
Assets/
  Art/
    ParkAnimations/   Character animation frames
  Scenes/             Unity scenes
  Scripts/
    Park/             Park gameplay, NPC AI, UI, and animations
Packages/             Unity dependencies
ProjectSettings/      Unity project configuration
Docs/                 Project documentation
```

Unity-generated folders such as `Library/`, `Temp/`, `Logs/`, and `Obj/` are excluded from Git.

## ▶️ Opening the Project

1. Install the Unity version specified in [ProjectSettings/ProjectVersion.txt](ProjectSettings/ProjectVersion.txt) using Unity Hub.
2. Clone the repository:

   ```bash
   git clone https://github.com/kuzzmicz/mourneveil-theeternalreign.git
   cd mourneveil-theeternalreign
   ```

3. To explore the latest park development, switch to the feature branch:

   ```bash
   git switch feature/park-first-hunt
   ```

4. Add the project from disk in Unity Hub and allow Unity to import the assets and packages.
5. Open the appropriate prototype scene in `Assets/Scenes/` and enter Play Mode.

> `main` and the active feature branch may contain different development milestones. This repository is a development workspace, not a packaged game.

## 🗺️ Roadmap

- [ ] Refine prologue presentation, audio, readability, and accessibility.
- [ ] Improve park visuals, animations, stealth feedback, and interface consistency.
- [ ] Expand hunter AI, NPC interactions, and enemy encounters beyond the current prototype.
- [ ] Develop servant progression, distinct talents, and strategic resource management.
- [ ] Implement soul-based rebirth / prestige and persistent unlocks.
- [ ] Introduce estate restoration, new locations, and deeper narrative branches.
- [ ] Balance the economy, refine persistence, and prepare a tested, downloadable demo.

## 👥 Team

Mourneveil is an independent two-person passion project combining game programming, systems design, gothic storytelling, and visual development.

This repository documents our experiments, technical decisions, and progress as we develop the game.

## 📜 Copyright & Third-Party Assets

**Copyright © 2026 the respective Mourneveil contributors. All rights reserved.**

This public repository is available for viewing and project/portfolio visibility. No general open-source license is granted for original code, art, audio, writing, or other content unless explicitly stated in a specific file. Please contact the relevant rights holders before reusing or redistributing those materials.

Third-party packages and assets remain subject to their respective terms and licenses. Prototype assets should be reviewed for appropriate usage and attribution before any public release.

---

*The dynasty is gone. Its legacy is not.* 🦇


*The dynasty is gone. Its legacy is not.* 🦇

</div>
