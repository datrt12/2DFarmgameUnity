# Project Architecture — Initial Handoff / Verification Required

## Important status
This document is an architecture map to guide the audit. It is NOT a claim that the repository currently follows a particular folder structure or design pattern. Gemini must inspect actual scripts, scenes, prefabs and serialized references before drawing a definitive architecture diagram.

## 1. Systems to locate and map

| System | Known historical context | What Gemini must verify |
|---|---|---|
| Bootstrap / Game flow | Main menu and gameplay flow desired | Entry scene, scene loading, initialization order |
| Player | Rigidbody2D, Animator, Input System reported | Player controller, input actions, movement, collision |
| Animation | Four-direction animation reported | Animator Controller, parameter names, transition logic |
| Camera | Cinemachine, PolygonCollider2D, Confiner2D reported | Camera object, package version, bounds and confiner setup |
| World / Tilemap | Tilemap and Rule Tile reported | Grid hierarchy, Tilemap layers, RuleTile assets, sorting |
| Farming | Tilling and watering reported | Soil state model, interaction flow, crop lifecycle |
| Crops | Crop drop/watering bugs previously mentioned | Growth stages, time system, harvest and drop handling |
| Inventory | 12 slots, 6 hotbar, stack 99 reported | Data model, UI binding, drag/drop, persistence |
| Dialogue | Dialogue choices reported | Dialogue data, UI, choice callbacks, NPC integration |
| NPC | NPC interaction reported | Interaction detection, schedules/state, dialogue linkage |
| Trading | Previously reported unfinished | Shop UI, currency, transaction validation |
| Dungeon | 100-floor design planned | Floor generation, progression, room data, enemy/reward systems |
| Save / Load | Desired menu functionality | Serialization format, versioning, file location, migration |
| Settings | Sound, display and language desired | Settings persistence, resolution list, localization architecture |
| Character creator | Desired using Farmer assets | Character data model, sprite layering, preview and persistence |
| Main menu | Cozy Harvest UI Pack selected | Scene/prefab structure, navigation, loading behavior |

## 2. Historical Player contract (verify before relying)
Previously mentioned:
- Rigidbody2D field/reference: `rb`.
- Animator parameters: `isWalking`, `InputX`, `InputY`, `LastInputX`, `LastInputY`.
- Input System used.

Do not rename these parameters or fields casually. Animator Controllers and serialized references may depend on exact identifiers.

## 3. Suggested dependency map to confirm
The following is a conceptual map, not an implementation mandate:

- Input layer → Player controller → Rigidbody2D / Animator.
- Player interaction → interactable world objects / NPCs.
- Farming interaction → soil state → crop state → harvest item.
- Item data → inventory model → inventory UI / hotbar UI.
- Dialogue data → dialogue controller/UI → NPC interaction.
- Game state/time → crop growth and other time-dependent systems.
- Save service → player/world/inventory/settings data.
- Main menu → New Game / Load Game / Settings.
- Character creator → character configuration → new-game data.
- Dungeon manager → floor/room progression and dungeon-specific state.

Gemini must discover the real dependency graph from code, scene references and prefab links.

## 4. Architecture audit checklist
For every major system, identify:
- Entry point and owning MonoBehaviour/service.
- Data model and where state is stored.
- Public API and callers.
- Scene/prefab dependencies.
- ScriptableObject/data asset dependencies.
- Event/delegate references.
- Update/FixedUpdate usage and performance concerns.
- Save/load participation.
- Error handling and null-reference risks.
- Whether the system is used by an active scene.

## 5. Unity serialization and asset integrity
Before any refactor:
- Search for script GUID references in scenes and prefabs.
- Preserve `.meta` files and GUIDs.
- Check serialized field names and types.
- Check Animator Controller parameters.
- Check Input Actions and bindings.
- Check tags, layers, sorting layers and physics settings.
- Check Tilemap and Rule Tile references.
- Check package manifest and lock file.
- Check build scenes and scene indices/references.

## 6. Required audit outputs
Gemini should produce:
1. A real folder and assembly overview.
2. A scene transition diagram.
3. A system dependency diagram.
4. A table mapping scripts to responsibilities.
5. A list of serialized references that could break during refactors.
6. A list of systems that are safe to extend versus systems requiring caution.
7. A list of unknowns requiring manual Unity Editor inspection.
