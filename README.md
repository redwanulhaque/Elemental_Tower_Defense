# Elemental Tower Defense

An endless 3D tower defense game made in Unity 6. Place Fire, Water, Air and Earth elementals to pop waves of ghosts before they escape down the winding road.

## Gameplay

- Ghosts float along a fixed, winding road. Pop them before they reach the end.
- Every ghost that escapes costs lives (tougher ghosts cost more). You start with **20 lives**; lose them all and it's game over.
- The rounds never end. Every **2 rounds** the game steps up: a tougher ghost colour arrives, ghosts spawn closer together, and late in the game every ghost gains extra health and speed.
- Popping ghosts earns money to buy more elementals. You can have up to **20 elementals** on the map at once.
- Click a placed elemental to **sell** it for half of what it cost.

## The Elementals

| Elemental | Cost | Builds on | What it does |
|---|---|---|---|
| **Fire** | $300 | Lava ponds | Flings lava onto the road ahead of the ghosts (predicting where they'll be). Ghosts crossing the lava catch fire and take damage over time. |
| **Water** | $250 | Water ponds | Reaches the whole map. Ice shards freeze ghosts to half speed for a few seconds. No damage: it buys time for the others. |
| **Air** | $200 | Drifting clouds (one per cloud) | Rides a cloud. Every few seconds, lightning strikes every ghost on the map at once. |
| **Earth** | $350 | Ground, even on the road | Slow and heavy. Hurls boulders that smash every ghost in a small area. |

Hover over a tower in the shop to see its stats (damage, attack speed, range and more). The numbers come straight from the tower prefabs.

## Ghosts

Ten ghost types, each with its own health, speed, size, reward and lives cost:

| Ghost | Health | Speed | Lives lost on escape |
|---|---|---|---|
| Red | 1 | 1.65 | 1 |
| Blue | 2 | 1.98 | 2 |
| Green | 5 | 2.31 | 3 |
| Yellow | 9 | 2.64 | 4 |
| Purple | 15 | 2.97 | 5 |
| Orange | 24 | 3.10 | 6 |
| Pink | 35 | 3.20 | 7 |
| Cyan | 50 | 3.30 | 8 |
| White | 70 | 3.40 | 9 |
| Black | 120 | 2.70 | 12 |

## Controls

| Input | Action |
|---|---|
| Click a shop card, then click the map | Place an elemental (green ring = valid spot, red = blocked) |
| Shift + click | Place several in a row |
| Right-click / Esc | Cancel placing |
| Click a placed elemental | Show its range and the **Sell** button (or press S / Delete) |
| **START** button | Send the next wave |
| Left mouse drag | Turn and tilt the camera |
| Scroll wheel | Zoom |
| Compass button | Reset the camera |
| **?** button | Open the How to Play screen |
| P / Esc | Pause |
| Speed button | 1x / 2x / 3x / 4x game speed |

## Features

- **How to Play screen** shown when the game starts (and any time from the **?** button), explaining the goal, controls and each elemental.
- **Shop tooltips** with live tower stats.
- **Selling** towers for a 50% refund.
- **Game Over screen** with round reached, ghosts popped, elementals placed and your best round (saved between sessions).
- **Sound**: background music plus sound effects for every attack and for placing, selling, popping, losing lives, round start/clear, game over and UI clicks.
- **Custom 3D content**: the four elemental models with animations and effects (lava pools, burning, frost, lightning, boulder debris), ghost enemies, drifting clouds, lava and water ponds, a textured road, trees and stones.

## Getting Started

1. Install **Unity 6000.6.0f1** (Unity 6) through Unity Hub.
2. Clone this repository. Git LFS is used for images and sounds, so install [Git LFS](https://git-lfs.com) first:
   ```
   git lfs install
   git clone https://github.com/redwanulhaque/Elemental_Tower_Defense.git
   ```
3. In Unity Hub, choose **Add project from disk** and select the cloned folder. The first open takes a few minutes while Unity builds its Library folder.
4. Open `Assets/Scenes/SampleScene.unity` and press **Play**.

## Project Structure

```
Assets/
  Scenes/           Main game scene
  Scripts/          Game code
    Towers/         The four elementals, placement, selling, status effects (burn, slow)
      Projectiles/  Boulders, lava globs, ice shards, lightning
    UI/             HUD, shop, tooltips, How to Play, sell popup, pause, speed, game over
    Environment/    Clouds and lava ponds
  Editor/           Editor tools that build the elemental models, enemies and scene setup
  Towers/           Elemental prefabs, materials and effects
  Enemies/          Ghost models and materials
  Environment/      Cloud and pond assets
  MapMeshes/        Road, pond, stone and balloon meshes
  Textures/         Road and tree textures
  UI/Icons/         Shop, ghost and HUD icons
  Resources/        Music, sound effects and the help icon (loaded at runtime)
```

## Built With

- Unity 6 (6000.6.0f1), Universal Render Pipeline
- C#
