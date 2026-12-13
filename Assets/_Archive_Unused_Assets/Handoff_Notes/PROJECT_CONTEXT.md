# Project Context

## 1. Project purpose
Graduation project thesis: **“Thiết kế và phát triển game xây dựng nông trại”**.

The intended game is a 2D top-down pixel-art farming simulation inspired by Stardew Valley. It is an existing Unity project and must be continued incrementally, not rebuilt.

## 2. Development environment (historically reported)
- Unity 6.3.
- A previously reported editor installation: `D:\Unity\6000.3.24f1`.
- C#.
- Aseprite for pixel-art workflow.
- Windows 11 development machine.
- Local project: `D:\Game Nong Trai\FarmGame`.
- GitHub remote: `https://github.com/datrt12/2DFarmgameUnity.git`.
- Main branch: `main` (historical; verify current branch and remote).

Do not infer that every toolchain component is configured. Android SDK/NDK/OpenJDK paths were previously reported as unavailable under the newer Unity installation; Android build support should be checked only if mobile deployment becomes a requirement.

## 3. Game direction
- 2D top-down farming game.
- Pixel-art presentation.
- Farming, exploration, inventory, NPC interaction and dialogue.
- A dungeon/exploration feature has been planned.
- Stardew Valley is a gameplay/style reference, not a request to reproduce its code or copyrighted assets.

## 4. Historically reported gameplay and technical elements
The following have appeared in prior project discussions. Their current state must be verified in the repository and Unity Editor:
- Player movement using Rigidbody2D.
- Unity Input System.
- Animator-driven directional movement.
- Four-direction player animation.
- Tilemap and Rule Tile workflows.
- Farm soil tilling and watering.
- Crop growth/harvest/drop behavior (some bugs were previously mentioned).
- Inventory: 12 slots.
- Hotbar: 6 slots.
- Maximum item stack: 99.
- Tab key opens the bag UI.
- Dialogue with choices.
- NPC interactions.
- Cinemachine camera, PolygonCollider2D boundary and Confiner2D.
- Planned 100-floor dungeon.
- Trading system was previously reported as not yet implemented.
- Save/load was a desired main-menu feature; implementation status is unknown.

## 5. Player and animation details previously described
Previously reported components/fields:
- Rigidbody2D reference named `rb`.
- Animator parameters:
  - `isWalking`
  - `InputX`
  - `InputY`
  - `LastInputX`
  - `LastInputY`

These are historical identifiers only. Inspect actual Animator Controllers and scripts before using or changing them.

## 6. Main menu and UI direction
On 2026-11-30, the user selected the free asset pack **Cozy Harvest UI Pack** and wanted a farming-game start menu based on assets in:
`Assets/Titemap/Cozy-Harvest-UI`

Desired menu scope:
- New Game.
- Load Game using saved in-game data.
- Settings:
  - Sound.
  - Resolution.
  - Fullscreen / Windowed / Borderless modes.
  - English / Vietnamese language.
- New Game opens a character creator inspired by Stardew Valley.
- Character assets under `Assets/Titemap/Farmer`.
- Character visual scale must fit the existing game world and art style.

This is a requested design scope, not proof that it has been implemented.

## 7. Asset paths previously mentioned
Historical paths; verify exact spelling/case and current contents:
- `Assets/Titemap/Cozy-Harvest-UI`
- `Assets/Titemap/Farmer`
- `Assets/Titemap/CocotasFarm_Starter/atlas/tools_hoe_watering_can.png`
- `Assets/Titemap/CocotasFarm_Starter/atlas/tilled_dry.png`
- `Assets/Titemap/CocotasFarm_Starter/atlas/tilled_wet.png`
- `Assets/Titemap/Dugeon` (spelling was previously reported exactly this way; do not rename without checking references)
- `Assets/UI/arrow_chevron_down.png`

A rice tileset was previously described as 16x16 source tiles intended to display at 32x32 in one context. Verify Pixels Per Unit and tile settings before changing anything.

## 8. Dungeon plan (historical design)
A Stardew-like first dungeon was planned with 100 floors:
- Floors 1–20: easy.
- Floors 21–50: hard.
- Floors 51–80: very hard.
- Floors 81–100: extreme.
- Special red rooms at floors 25, 50, 75 and 100.

This is a design plan, not a verified implementation. Confirm whether the user still wants this exact progression before building it.

## 9. Development preferences and collaboration
- User prefers practical, incremental implementation.
- Explain changes clearly and avoid unnecessary architectural rewrites.
- User works with Unity, C#, PowerShell and Codex/Gemini CLI.
- When providing PowerShell commands to the user, provide each command as a SINGLE LINE, not a multiline script.
- Ask before introducing dependencies, packages, major architecture changes or destructive operations.
- User values preserving working code and avoiding AI-generated regressions.

## 10. Documentation discipline
Keep facts, plans and assumptions separate. Update this document only when the user confirms a lasting project decision or the repository provides clear evidence.
