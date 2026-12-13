# First Gemini CLI Prompt — READ-ONLY Project Audit

You are taking over an existing Unity 6.3 graduation project. Read `GEMINI.md` and all handoff Markdown documents first.

Project path: `D:\Game Nong Trai\FarmGame`
Project type: 2D top-down pixel-art farming simulation.
Thesis: “Thiết kế và phát triển game xây dựng nông trại”.

## ABSOLUTE MODE: READ-ONLY
This first task is an audit only.

Do not:
- Modify, create, delete, rename, move or format any project files.
- Modify scenes, prefabs, ScriptableObjects, `.meta` files or ProjectSettings.
- Install packages or update Unity.
- Run destructive commands.
- Commit, push, reset or clean Git.
- Implement fixes or features.

You may inspect files and run non-destructive/read-only diagnostics. If a command may modify the project or machine, do not run it; explain why and ask first.

## Audit tasks
1. Confirm the actual Unity version from project files and available metadata.
2. Inspect Git branch, remote and working tree without changing them.
3. Map the complete top-level project structure, especially `Assets/`, `Packages/` and `ProjectSettings/`.
4. Identify all scenes and build-settings entries.
5. Inventory C# scripts and summarize each script's role.
6. Identify managers, singletons, events, ScriptableObjects and data models.
7. Map player movement, animation, input, collision and camera setup.
8. Map Tilemap, Rule Tile, farming, crop growth and harvest systems.
9. Map inventory, hotbar and item stacking.
10. Map NPC, interaction and dialogue systems.
11. Inspect any trading, dungeon, main-menu, settings, character-creation and save/load implementation.
12. Identify scene/prefab serialized references and fragile dependencies.
13. Inspect package manifest/lock file and relevant project settings.
14. Identify compile errors only if they can be checked without modifying project state. Do not launch an operation that rewrites generated project files without approval.
15. Compare findings against the handoff docs and list discrepancies.

## Required report
Return:
A. Executive summary.
B. Verified environment and Git state.
C. Scene list and scene flow.
D. System architecture and dependency map.
E. Script inventory grouped by subsystem.
F. Feature status table: verified implemented / partially implemented / absent / cannot determine.
G. Compile/build/test status, with evidence and limitations.
H. Potential regressions and high-risk files.
I. Discrepancies between actual project and handoff docs.
J. Recommended next three small tasks, with risks and exact file scope.
K. Manual checks the user must perform in Unity Editor.

For every important finding, include exact relative file paths and class/method names where possible.

Clearly label each statement:
- VERIFIED
- INFERRED
- HISTORICAL
- UNKNOWN

Do not make changes. Finish by asking the user which specific task to implement first.
