# AI Coding Rules — Unity Farming Game

These rules apply to Gemini CLI and any other coding agent.

## A. Before editing
1. Read the root `GEMINI.md` and relevant project documentation.
2. Check `git status --short` and current branch.
3. Never discard or overwrite user changes.
4. Inspect the relevant scripts, scenes, prefabs, ScriptableObjects and assets.
5. Search for all callers and serialized references before changing an API or field.
6. State the exact intended behavior and acceptance criteria.
7. List exact files expected to change.
8. Ask for approval before modifying files.

## B. Change scope
- Make the smallest change that solves the requested problem.
- Do not refactor unrelated code.
- Do not rename scripts, classes, namespaces, serialized fields or Animator parameters without explicit approval.
- Do not move folders or assets.
- Do not edit `.meta` files manually unless there is a specific, approved reason.
- Do not replace an existing architecture with a new framework.
- Do not add packages, plugins or external dependencies without approval.
- Do not silently change project settings, input bindings, tags, layers, sorting layers or physics settings.

## C. Unity-specific safety
- Unity scenes and prefabs contain serialized references; preserve them.
- Keep GUIDs stable by preserving `.meta` files.
- Before changing MonoBehaviour script names/locations, inspect scene and prefab references.
- Before changing serialized fields, inspect Inspector usage and prefab overrides.
- Before changing Animator parameters, inspect all Animator Controllers and scripts that reference them.
- Before changing Input Actions, inspect action maps and all consumers.
- Preserve Tilemap, Rule Tile, sprite import settings, PPU, pivot, filtering, compression and sorting.
- Avoid expensive work in `Update`/`FixedUpdate`; cache references where appropriate.
- Match the project's existing architecture and conventions rather than imposing a new pattern.

## D. Data and save compatibility
- Never change save format casually.
- Before changing persistent data, document current format and identify existing save files.
- If a format change is required, propose versioning and migration/backup behavior.
- Do not delete or reset user save data during testing.
- Test loading both a new save and a copy of an older save where possible.

## E. Validation
After an approved change:
1. Review the diff.
2. Check for compile errors using the safest available project workflow.
3. Run relevant tests if present.
4. Provide a manual Unity Editor test checklist when automation is unavailable.
5. Do not claim a test passed unless it was actually run.
6. Report warnings, limitations and unverified behavior.
7. Provide rollback instructions.

## F. Git safety
- Inspect branch and working tree before operations.
- Do not run `git reset --hard`, `git clean -fd`, force push, or destructive checkout commands.
- Do not commit or push unless explicitly asked.
- Do not overwrite uncommitted user work.
- Prefer a dedicated branch or checkpoint commit for substantial approved features.
- Review `git diff` before accepting a change.

## G. Permission and shell safety
- Do not request or enable blanket “allow all” permissions.
- Explain commands that modify files, install packages, change settings or access external resources.
- Never run destructive commands without explicit confirmation.
- Use read-only commands during initial audit.
- When giving PowerShell instructions to the user, keep each command on a single line for reliable copy/paste.

## H. Response format for each task
Before implementation:
- Goal understood.
- Current implementation found.
- Proposed files to change.
- Risks/dependencies.
- Approval request.

After implementation:
- Summary of behavior.
- Files changed.
- Important implementation details.
- Validation performed and actual results.
- Remaining issues.
- How to test in Unity.
- Rollback approach.

## I. Do not invent project facts
Label every statement as one of:
- Verified from current repository/project.
- Inferred from code.
- Historical context.
- Proposed design.
- Unknown / needs user confirmation.
