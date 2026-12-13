Font source: Assets/Font/m5x7.ttf
Shared TextMeshPro font: Assets/Resources/GameFont.asset
Legacy Unity UI and combat text also use the supplied m5x7 font.

All authored UI and runtime-created labels use Vietnamese without accents.
GameText.Format converts presentation strings while preserving TMP rich-text tags.
GameTextStyle applies the same presentation to scene/prefab labels and dynamic text.
GameFontBuilder updates fonts and display strings, preserving item IDs, object names and save keys.
The old FarmText asset remains a compatible alias for existing authoring tools.
Calendar baked English poster lettering is covered by a Vietnamese TMP caption.

Verification:
- 26/26 EditMode tests passed (Calendar, Trading, Dungeon).
- HUD, inventory, guide, NPC dialogue, trading, calendar, crop tooltip and mine UI reviewed in Play Mode.
- Font and language retained after entering Dungeon; all 32 pooled combat labels use m5x7.
- Crop tooltip checked at 960x540; other UI reviewed at 1280x720.
- Font glyph warnings and overflowing guide button labels corrected.
- 145 data asset IDs verified unchanged; existing player save and equipped watering can remain compatible.
- Final Unity Console had no errors or warnings.

Menu: FarmGame/UI/Apply m5x7 Vietnamese Font
Backups: Docs/FontUpgrade/Backup
Detailed checks: Docs/FontUpgrade/runtime-results.txt
