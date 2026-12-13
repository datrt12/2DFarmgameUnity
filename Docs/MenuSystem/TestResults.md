# Complete Menu System — Test & Verification Results

> **Date:** `2026-12-01`
> **Unity Version:** `6000.3.24f1` (WindowsEditor / StandaloneWindows64)
> **Build Target Tested:** `StandaloneWindows64` (`Temp/MenuSystemStandaloneBuild/FarmGame.exe`)

---

## 1. Compile Test — PASSED

- **C# Compilation Errors:** `0`
- **C# Script Warnings (Menu System):** `0`
- **Missing Scripts / Missing References:** `0` across `Assets/Scenes/MainMenu.unity`, `Assets/Vung1.unity`, `Assets/Vung2.unity`, `Assets/Scenes/Dungeon.unity`, `Assets/Prefabs/Player.prefab`.
- **Idempotency Check:** Executed `Tools/Farm Game/Setup Complete Menu System` twice consecutively with `0` duplicate canvases, scenes, or managers.

---

## 2. Automated Subsystem Verification (`18/18 PASSED`, `0 FAILED`)

Source log: `Docs/MenuSystem/automated-verification.log`

| # | Test Case | Result | Evidence |
|---|---|---|---|
| 1 | Vietnamese TMP Font (`GameFontVI`) | **PASS** | All 49 tested Vietnamese diacritic characters (`ă â đ ê ô ơ ư Ă Â Đ Ê Ô Ơ Ư` + tones) present |
| 2 | `GameFlowConfig` loaded | **PASS** | Loaded from `Resources/MenuSystem/GameFlowConfig` |
| 3 | Cozy Harvest UI 9-slice sprites wired | **PASS** | Panel, inset, buttons, tabs, sliders, toggles, checkboxes, close wired |
| 4 | All 8 Cozy UI SFX clips wired | **PASS** | `ui_hover`, `ui_click`, `ui_open`, `ui_close`, `ui_confirm`, `ui_cancel`, `ui_save`, `ui_error` |
| 5 | Cozy Harvest cursors wired | **PASS** | `cursor_normal`, `cursor_hover`, `cursor_pressed` |
| 6 | `GameAudioMixer` exists | **PASS** | `Assets/Resources/MenuSystem/GameAudioMixer.mixer` |
| 7 | `AudioMixer` groups (`Master/Music/SFX/Ambient/UI`) | **PASS** | All 5 groups verified via `FindMatchingGroups` |
| 8 | `AudioMixer` exposed parameters | **PASS** | All 5 parameters (`MasterVolume`, `MusicVolume`, `SFXVolume`, `AmbientVolume`, `UIVolume`) verified via `GetFloat` |
| 9 | `CharacterAppearanceDatabase` ready | **PASS** | 24 skins, 32 hairstyles, 48 shirts, 37 hats, 20 accessories |
| 10 | `FarmerSpriteComposer` male 12-frame `32 PPU` atlas | **PASS** | 4 directions × 3 frames composed cleanly |
| 11 | `FarmerSpriteComposer` female randomized 12-frame atlas | **PASS** | Composed cleanly with zero exceptions |
| 12 | `LocalizationManager` VI ↔ EN switching | **PASS** | `VI='Bắt Đầu'`, `EN='Start'` |
| 13 | 3 independent Save Slots atomic write | **PASS** | Written in isolated `Temp/` test folder |
| 14 | Corrupt primary save `.bak` auto-recovery | **PASS** | Corrupted JSON primary auto-recovered valid checksummed `.bak` (`money=1000`) |
| 15 | Single-slot delete preserves sibling slots & transform/appearance | **PASS** | Deleted `slot_b`, verified `slot_c` intact with `hasAppearance=true`, `hasPlayerTransform=true` |
| 16 | Build Settings has `MainMenu.unity` at Index `0` | **PASS** | `[0]MainMenu.unity, [1]Vung1.unity, [2]Vung2.unity, [3]Dungeon.unity` |
| 17 | `Player.prefab` preserves `BoxCollider2D` & adds `CharacterAppearanceApplier` | **PASS** | Verified directly on prefab asset |
| 18 | Existing user save `farm-dungeon-v1.json` untouched | **PASS** | Original file preserved (`5,291 bytes`) |

---

## 3. Live Play Mode & Regression Verification (`13/13 PASSED`, `0 FAILED`)

Source log: `Docs/MenuSystem/playmode-verification.log`

| # | Live Play Mode Assertion | Result |
|---|---|---|
| 1 | `MainMenu` scene active at launch | **PASS** |
| 2 | `FarmGameTime` paused on `MainMenu` | **PASS** |
| 3 | `PlayerHUD` hidden on `MainMenu` | **PASS** |
| 4 | `StartBtn` opens Character Creation UI (`02_CharacterCreation.png`) | **PASS** |
| 5 | `LoadBtn` opens starry Save Slot list with non-destructive legacy slot (`03_LoadGame.png`) | **PASS** |
| 6 | `SettingsBtn` opens shared 4-tab Settings panel (`04_Settings.png`) | **PASS** |
| 7 | `Vung1.unity` gameplay loads with `DungeonPlayer.Ready == true` | **PASS** |
| 8 | Existing 20-slot Inventory capacity preserved (`slots=20`) | **PASS** |
| 9 | Custom Farmer appearance applied to gameplay `Player` & mirrored to HUD portrait | **PASS** |
| 10 | `Player` `BoxCollider2D` size preserved (`0.38 × 0.48`) | **PASS** |
| 11 | Pause Menu opens and freezes `Time.timeScale = 0` (`05_PauseMenu_Vung1.png`) | **PASS** |
| 12 | Pause Menu blocks `DungeonPlayer.ControlBlocked` | **PASS** |
| 13 | Resume restores `Time.timeScale = 1` and unblocks controls | **PASS** |

---

## 4. Windows Standalone Build Test — PASSED

Source log: `Docs/MenuSystem/standalone-build.log`

- **Command:** `Tools/Farm Game/Build Windows Standalone Test` (`BuildTarget.StandaloneWindows64`)
- **Result:** **`Succeeded`**
- **Errors:** **`0`**
- **Warnings:** `4` (pre-existing Unity package warnings: `com.unity.pipeline` no runtime config, `ProBuilder6` shader `pow` warning, and MCP WebSocket close during build; **0 warnings from Menu System scripts**)
- **Output:** `Temp/MenuSystemStandaloneBuild/FarmGame.exe` (`144.2 MB`, build time `66.3s`)

---

## 5. Issues Discovered & Fixed During QA

1. **`FarmInventoryPresentation.cs` duplicate `OnDestroy`:** Merged domain-reload reset cleanly while preserving the existing `OnDestroy` event cleanup.
2. **`FarmerSpriteComposer.ClearCache()` in Edit Mode:** Updated to use `DestroyImmediate` when `!Application.isPlaying` and `Destroy` in Play Mode.
3. **`GameAudioMixer.mixer` Unity 6.3 group/exposed parameter creation:** Authored complete 5-group (`Master`, `Music`, `SFX`, `Ambient`, `UI`) mixer with all 5 exposed attenuation parameters and verified via `AudioMixer.GetFloat`.
4. **Visual QA Polish from Real Screenshots:**
   - Fixed `VerticalLayoutGroup.childControlHeight` on `SettingsPanelUI`, `CharacterCreationUI`, `PauseMenuController`, `LoadGamePanelUI`, and `ConfirmationDialog` so separators (`4px`), preview stage (`410px`), audio slider rows, and selector controls render with crisp proportions and zero vertical overflow.
   - Improved text ink contrast on light-green `Accent` and coral `Danger` Cozy Harvest buttons, switched Load Game slot rows to solid cream parchment inset, and sized the Main Menu title plaque (`960px`) so `"THUNG LŨNG NÔNG TRẠI"` fits cleanly on a single line.

---

## 6. Known Limitations & Recommended Manual Hardware Checks

The following interactive hardware/visual checks cannot be fully automated in headless/Editor test scripts and should be verified directly by launching `Temp/MenuSystemStandaloneBuild/FarmGame.exe` on your monitor:
1. **Windows Display Modes & 15-Second Revert:** Switch between `Fullscreen`, `Windowed`, and `Borderless Fullscreen`, change resolution/refresh rate, and verify both `Keep Changes` and waiting 15 seconds for automatic `Revert`.
2. **Audio Listening Check:** Confirm smooth real-time volume scaling across `Master`, `Music`, `SFX`, `Ambient`, `UI` sliders and `Mute All` while hearing Menu BGM, UI clicks, and `Vung1` BGM.
3. **Full Interactive Gameplay Playthrough:** Create a new Farmer (try Vietnamese diacritics like `"Thảo Nguyên"`), verify 4-direction walk, Hoe/Water/Plant/Harvest, NPC Dialogue + Trading, `Vung1 ↔ Vung2 ↔ Dungeon.unity` transitions, `ESC` Pause → `Save Game` → `Save & Return to Main Menu` → `Load Game` back into the exact saved position and scene.
4. **Multi-Aspect Ratio Check:** Resize the Standalone window across `1280×720`, `1280×1024`, `1366×768`, `1600×900`, `1920×1080`, and Ultrawide to confirm comfortable readability on your display.
