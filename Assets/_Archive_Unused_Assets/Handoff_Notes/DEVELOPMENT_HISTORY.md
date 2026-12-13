# Development History — Reconstructed from Available Conversation Context

This is a reconstruction of important project decisions mentioned in prior conversations, not a complete export of every chat message or every code revision. Dates are approximate where noted.

## Project foundation
- Thesis title: “Thiết kế và phát triển game xây dựng nông trại”.
- Project developed in Unity 6.3 using C# and Aseprite.
- Chosen direction: 2D top-down pixel-art farming simulation inspired by Stardew Valley.
- Local project path: `D:\Game Nong Trai\FarmGame`.
- GitHub remote changed/confirmed in prior context as `https://github.com/datrt12/2DFarmgameUnity.git`; main branch push was reported successful.
- User wanted project context preserved to support thesis/report work.

## World and player development
- Rice tileset work was discussed, with source tiles described as 16x16 and intended display size 32x32 in one context. Verify PPU and import settings.
- Tilemap and Rule Tile Map Generator workflow discussed.
- Player used Input System, Rigidbody2D (`rb`) and Animator.
- Animator parameter names previously supplied: `isWalking`, `InputX`, `InputY`, `LastInputX`, `LastInputY`.
- Four-direction animation was discussed.
- Cinemachine camera with MapTrans/PolygonCollider2D/Confiner2D setup was discussed.

## Farming and inventory
- Tilling was reported working.
- Watering and crop drop behavior had bugs discussed.
- Inventory was described as 12 slots plus 6 hotbar slots.
- Tab opened bag UI.
- Maximum stack size was 99.

## Dialogue and NPC
- Dialogue choice functionality was reported completed.
- NPC interaction systems were part of the project.

## Dungeon design
A first Stardew-like dungeon was planned:
- 100 floors total.
- 20 easy, 30 hard, 30 very hard, 20 extreme.
- Red rooms at floors 25, 50, 75 and 100.
- Asset folder was referred to as `Assets/Titemap/Dugeon`.
- UI arrow asset: `Assets/UI/arrow_chevron_down.png`.

## Main menu decision — 2026-11-30
- User selected the first recommended free pack: **Cozy Harvest UI Pack**.
- Asset location supplied: `Assets/Titemap/Cozy-Harvest-UI`.
- Requested menu features:
  - Settings for sound, resolution, Fullscreen/Windowed/Borderless and English/Vietnamese.
  - Load saved in-game data.
  - New Game with Stardew Valley-inspired character creator.
  - Character assets from `Assets/Titemap/Farmer`.
  - Character model scale should fit the existing game.

## Collaboration preferences
- User prefers PowerShell commands as single lines, not multiline scripts.
- User is concerned about AI agents changing too much code and wants safe, incremental changes.
- Explain which files will change and why before making modifications.
- Preserve existing implementation unless a change is explicitly requested.

## Important caveat
The conversation context available for this handoff does not contain the complete source code, every historical prompt, all Unity screenshots, or every intermediate decision. Treat this as a useful project history, not an authoritative source-control changelog. Use Git history and the current project to reconstruct exact implementation chronology where needed.
