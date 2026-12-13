# Development Status — Snapshot from Prior Conversations

## Status legend
- **Historically reported**: discussed as implemented or present at an earlier point; not re-tested in the current repository.
- **Planned / requested**: desired feature or design, not proof of implementation.
- **Known issue mentioned**: a bug or unfinished area was previously reported; current status unknown.
- **Unknown**: no reliable implementation status available.

Last context snapshot: 2026-12-01.

## 1. Historically reported as implemented or developed
| Feature | Historical information | Current verification |
|---|---|---|
| Player movement | Rigidbody2D and Input System | Required |
| Player animation | Four-direction; Animator parameters documented in context file | Required |
| Tilemap | Tilemap and Rule Tile workflow | Required |
| Camera | Cinemachine + PolygonCollider2D + Confiner2D | Required |
| Inventory | 12 slots, 6 hotbar slots, max stack 99 | Required |
| Inventory UI | Tab opens bag UI | Required |
| Farming | Tilling and watering were reported working at one stage | Required |
| Dialogue | Dialogue choices reported done | Required |
| NPC | NPC interactions discussed | Required |

## 2. Known issues previously mentioned
| Area | Issue previously discussed | Current status |
|---|---|---|
| Watering / crops | Watering and crop drop bugs were mentioned | Unknown; reproduce and inspect |
| Trading | Trading was reported not done | Unknown; inspect repository |
| Save/load | Main-menu load saved in-game data requested | Unknown; inspect implementation |
| Settings | Sound, resolution, display mode and language requested | Unknown; inspect implementation |

Do not assume these bugs still exist. Reproduce them in the current build before attempting fixes.

## 3. Planned or requested features
### Main menu — Cozy Harvest UI Pack
Asset root previously supplied:
`Assets/Titemap/Cozy-Harvest-UI`

Requested sections:
- New Game.
- Load Game.
- Settings.
- Sound controls.
- Resolution selection.
- Fullscreen, Windowed and Borderless modes.
- English and Vietnamese language.
- Character creator opened by New Game.

### Character creator
- Use assets under `Assets/Titemap/Farmer`.
- Stardew Valley-inspired character customization.
- Character visual scale must fit the existing world and sprite scale.
- Inspect sprite sheets, pivots, sorting, animation and existing player prefab before implementation.

### Dungeon
Historical plan:
- 100 floors.
- Floors 1–20 easy.
- Floors 21–50 hard.
- Floors 51–80 very hard.
- Floors 81–100 extreme.
- Red rooms at 25, 50, 75 and 100.
- Related asset directory previously referred to as `Assets/Titemap/Dugeon`.
- Down-arrow asset previously referred to as `Assets/UI/arrow_chevron_down.png`.

Confirm the design remains current before implementation.

## 4. Required current audit
Gemini must fill in:
- Unity editor version actually used by the project.
- Whether project opens without errors.
- Compile errors and warnings.
- Scenes and build settings.
- Scripts and responsibilities.
- Prefabs and missing references.
- Package versions.
- Save/load status and save compatibility.
- Git branch, uncommitted changes and remote.
- Reproducible gameplay bugs.
- Actual implementation status of each feature above.

## 5. Task priority proposal (not an approved roadmap)
1. Audit and backup current project.
2. Resolve any existing compile-blocking issues without broad refactoring.
3. Verify current player, inventory, farming and dialogue behavior.
4. Complete main menu using the selected Cozy Harvest UI assets.
5. Design and implement character creator.
6. Implement/verify save and load before relying on it for player progression.
7. Settings and localization.
8. Trading.
9. Dungeon implementation and balancing.

The user must approve the order and scope before work begins.
