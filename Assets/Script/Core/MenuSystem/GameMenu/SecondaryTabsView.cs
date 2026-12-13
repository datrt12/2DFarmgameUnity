// ============================================================================
// [CHỨC NĂNG]: SecondaryTabsView — Hệ thống Menu, Lưu/Tải, Cài đặt & Đa ngôn ngữ
// [MODULE]:    Assets/Script/Core/MenuSystem/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Menu, Lưu/Tải, Cài đặt & Đa ngôn ngữ trong dự án FarmGame.
// ============================================================================
using System;
using System.Collections.Generic;
using FarmDungeon;
using FarmGame.Farmhouse;
using FarmGame.Skills;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using UnityEngine.UI;

namespace FarmGame.MenuSystem
{
    /// <summary>
    /// Houses the secondary tabs inside the unified Stardew Valley Game Menu frame:
    /// Tab 2: Social (honest status + discovered NPCs)
    /// Tab 3: Map (live RenderTexture minimap + Stardew world map backdrop + location info)
    /// Tab 4: Crafting (real Blacksmith/ToolUpgradeDatabase catalog + honest hand-crafting status)
    /// Tab 5: Collections & Farm Statistics (real persisted counters)
    /// Tab 6: Settings (Master/Music/SFX volume, Resolution, Fullscreen/Windowed/Borderless, Language VI/EN)
    /// Tab 7: Exit & Session Management (Resume, Save, Load, Return to Main Menu, Quit Game)
    /// </summary>
    public sealed class SecondaryTabsView : MonoBehaviour
    {
        private StardewMenuSprites sprites;
        private ConfirmationDialog dialog;
        private Action onResume;
        private Action onOpenLoadGame;
        private Action onSaveGame;
        private Action<bool> onReturnToMenu;
        private Action<bool> onQuitGame;

        public GameObject SocialPage { get; private set; }
        public GameObject MapPage { get; private set; }
        public GameObject CraftingPage { get; private set; }
        public GameObject CollectionsPage { get; private set; }
        public GameObject SettingsPage { get; private set; }
        public GameObject ExitPage { get; private set; }

        // Dynamic refresh targets
        private TextMeshProUGUI socialListText;
        private RectTransform liveMapFrame;
        private LayoutElement liveMapFrameLayout;
        private RawImage liveMapRaw;
        private RectTransform mapPlayerPin;
        private TextMeshProUGUI mapLocationText;
        private TextMeshProUGUI mapHintText;
        private Camera fullMapCamera;
        private RenderTexture fullMapRT;
        private TextMeshProUGUI craftingListText;
        private TextMeshProUGUI collectionsStatsText;
        private TextMeshProUGUI exitSessionText;
        private TextMeshProUGUI exitDungeonNote;

        // Embedded Settings controls
        private SettingsData draft;
        private bool suppressCallbacks;
        private Slider masterSlider, musicSlider, sfxSlider;
        private TextMeshProUGUI masterPct, musicPct, sfxPct;
        private Toggle muteToggle, vsyncToggle, tooltipsToggle;
        private readonly FullScreenMode[] displayModes = { FullScreenMode.ExclusiveFullScreen, FullScreenMode.Windowed, FullScreenMode.FullScreenWindow };
        private List<Vector2Int> supportedResolutions = new();
        private int selectedModeIdx, selectedResIdx;
        private TextMeshProUGUI modeValueText, resValueText;
        private Button langViBtn, langEnBtn;
        private Image langViFrame, langEnFrame;

        // Settings Sub-tabs (General vs Controls) + Keybindings
        private GameObject settingsGeneralSection;
        private GameObject settingsControlsSection;
        private Image settingsGeneralTabFrame;
        private Image settingsControlsTabFrame;
        private int settingsSubTab;
        private readonly Button[] keybindButtons = new Button[5];
        private readonly TextMeshProUGUI[] keybindLabels = new TextMeshProUGUI[5];
        private readonly Image[] keybindImages = new Image[5];
        private int capturingKeySlot = -1;

        public static SecondaryTabsView Create(Transform parent, StardewMenuSprites sprites, ConfirmationDialog sharedDialog,
            Action onResume, Action onSaveGame, Action onOpenLoadGame, Action<bool> onReturnToMenu, Action<bool> onQuitGame)
        {
            var go = new GameObject("SecondaryTabsView", typeof(RectTransform), typeof(SecondaryTabsView));
            go.transform.SetParent(parent, false);
            MenuThemeFactory.StretchFull(go.GetComponent<RectTransform>());
            var view = go.GetComponent<SecondaryTabsView>();
            view.sprites = sprites;
            view.dialog = sharedDialog;
            view.onResume = onResume;
            view.onSaveGame = onSaveGame;
            view.onOpenLoadGame = onOpenLoadGame;
            view.onReturnToMenu = onReturnToMenu;
            view.onQuitGame = onQuitGame;
            view.BuildAllPages();
            return view;
        }

        private void BuildAllPages()
        {
            var root = (RectTransform)transform;
            SocialPage = BuildSocialPage(root);
            MapPage = BuildMapPage(root);
            CraftingPage = BuildCraftingPage(root);
            CollectionsPage = BuildCollectionsPage(root);
            SettingsPage = BuildSettingsPage(root);
            ExitPage = BuildExitPage(root);
            HideAll();
        }

        public void HideAll()
        {
            CancelKeyCapture();
            SocialPage?.SetActive(false);
            MapPage?.SetActive(false);
            CraftingPage?.SetActive(false);
            CollectionsPage?.SetActive(false);
            SettingsPage?.SetActive(false);
            ExitPage?.SetActive(false);
        }

        // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
        private void OnDisable()
        {
            CancelKeyCapture();
        }

        // [Hủy đối tượng] Dọn dẹp tài nguyên và ngắt kết nối sự kiện
        private void OnDestroy()
        {
            if (fullMapRT != null)
            {
                fullMapRT.Release();
                Destroy(fullMapRT);
                fullMapRT = null;
            }
            if (fullMapCamera != null)
            {
                Destroy(fullMapCamera.gameObject);
                fullMapCamera = null;
            }
        }

        // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
        private void Update()
        {
            if (MapPage != null && MapPage.activeInHierarchy && mapPlayerPin != null && mapPlayerPin.gameObject.activeSelf)
            {
                float s = 1f + Mathf.Sin(Time.unscaledTime * 5f) * 0.14f;
                mapPlayerPin.localScale = new Vector3(s, s, 1f);
            }

            if (capturingKeySlot < 0) return;
            if (SettingsPage == null || !SettingsPage.activeInHierarchy)
            {
                CancelKeyCapture();
                return;
            }

            if (KeybindingUtils.TryCapturePressedKey(out var key, out bool cancelled))
            {
                if (draft != null)
                {
                    if (capturingKeySlot < 4)
                        draft.RebindManiaLane(capturingKeySlot, key);
                    else
                        draft.skillsMenuKey = KeybindingUtils.SerializeKey(key, KeybindingUtils.DefaultSkillsMenuKey);
                }
                CancelKeyCapture();
                UIAudioController.PlayConfirm();
                RefreshKeybindLabels();
            }
            else if (cancelled)
            {
                CancelKeyCapture();
                UIStateManager.ConsumeEscapeThisFrame();
                UIAudioController.PlayCancel();
                RefreshKeybindLabels();
            }
        }

        // =========================================================================
        // TAB 2: SOCIAL
        // =========================================================================
        private GameObject BuildSocialPage(Transform parent)
        {
            var page = CreatePageRoot("SocialPage", parent);
            var title = MenuThemeFactory.CreateText("Title", page, "Social", 30f, TextAlignmentOptions.Center, MenuThemeFactory.InkDark, "social.unavailable_title");
            title.fontStyle = FontStyles.Bold;
            title.gameObject.AddComponent<LayoutElement>().preferredHeight = 44f;

            var desc = MenuThemeFactory.CreateText("Desc", page, "", 20f, TextAlignmentOptions.Center, MenuThemeFactory.InkMuted, "social.unavailable_desc");
            desc.gameObject.AddComponent<LayoutElement>().preferredHeight = 64f;

            var inset = CreateStardewInset("NpcInset", page, 320f);
            socialListText = MenuThemeFactory.CreateText("NpcList", inset, "", 20f, TextAlignmentOptions.TopLeft, MenuThemeFactory.InkDark);
            MenuThemeFactory.StretchFull(socialListText.rectTransform, 20f, 16f);
            return page.gameObject;
        }

        public void RefreshSocial()
        {
            if (socialListText == null) return;
            var merchants = FindObjectsByType<NPCMerchant>(FindObjectsSortMode.None);
            var npcs = FindObjectsByType<NPCController>(FindObjectsSortMode.None);
            var lines = new List<string>();
            foreach (var m in merchants)
                if (m != null && !string.IsNullOrWhiteSpace(m.name))
                    lines.Add($"• {m.name}  ({m.offers?.Count ?? 0} trade offers)");
            foreach (var n in npcs)
                if (n != null && !lines.Exists(l => l.Contains(n.name)))
                    lines.Add($"• {n.name}");

            if (lines.Count == 0)
                lines.Add(LocalizationManager.CurrentLanguage == GameLanguage.English
                    ? "No townsfolk in the current area. Visit Town (Vung2) to meet merchants and the Blacksmith."
                    : "Chưa có cư dân nào tại khu vực hiện tại. Hãy ghé Thị Trấn (Vung2) để gặp thương nhân và Thợ Rèn.");

            socialListText.text = string.Join("\n", lines);
        }

        // =========================================================================
        // TAB 3: MAP (Single Full-World Live Overview Map)
        // =========================================================================
        private GameObject BuildMapPage(Transform parent)
        {
            var page = CreatePageRoot("MapPage", parent);
            var vlg = page.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(24, 24, 12, 12);
            vlg.spacing = 10f;

            mapLocationText = MenuThemeFactory.CreateText("MapLocation", page, "Map", 26f, TextAlignmentOptions.Center, MenuThemeFactory.InkDark);
            mapLocationText.fontStyle = FontStyles.Bold;
            mapLocationText.gameObject.AddComponent<LayoutElement>().preferredHeight = 36f;

            // Single large framed map showing 100% of the active world
            liveMapFrame = MenuThemeFactory.CreateUIObject("LiveMapFrame", page);
            liveMapFrameLayout = liveMapFrame.gameObject.AddComponent<LayoutElement>();
            liveMapFrameLayout.preferredWidth = 760f;
            liveMapFrameLayout.preferredHeight = 560f;
            var lfImg = liveMapFrame.gameObject.AddComponent<Image>();
            lfImg.sprite = sprites?.woodFrame9Slice;
            lfImg.type = lfImg.sprite != null && lfImg.sprite.border.sqrMagnitude > 0 ? Image.Type.Sliced : Image.Type.Simple;
            lfImg.pixelsPerUnitMultiplier = 2.5f;
            lfImg.color = lfImg.sprite != null ? Color.white : new Color(0.55f, 0.30f, 0.12f, 1f);

            var rawRt = MenuThemeFactory.CreateUIObject("LiveMapRaw", liveMapFrame);
            MenuThemeFactory.StretchFull(rawRt, 12f, 12f);
            liveMapRaw = rawRt.gameObject.AddComponent<RawImage>();
            liveMapRaw.raycastTarget = false;

            // Pulsing live Player Pin positioned at exact world-to-viewport coordinates
            mapPlayerPin = MenuThemeFactory.CreateUIObject("PlayerPin", rawRt);
            mapPlayerPin.anchorMin = mapPlayerPin.anchorMax = new Vector2(0.5f, 0.5f);
            mapPlayerPin.pivot = new Vector2(0.5f, 0.5f);
            mapPlayerPin.sizeDelta = new Vector2(18f, 18f);
            var pinOuter = mapPlayerPin.gameObject.AddComponent<Image>();
            pinOuter.color = new Color(0.18f, 0.08f, 0.02f, 1f);
            pinOuter.raycastTarget = false;

            var pinCore = MenuThemeFactory.CreateUIObject("PinCore", mapPlayerPin);
            MenuThemeFactory.StretchFull(pinCore, 3f, 3f);
            var coreImg = pinCore.gameObject.AddComponent<Image>();
            coreImg.color = new Color(1f, 0.88f, 0.18f, 1f);
            coreImg.raycastTarget = false;

            mapHintText = MenuThemeFactory.CreateText("MapHint", page, "", 17f, TextAlignmentOptions.Center, MenuThemeFactory.InkMuted);
            mapHintText.gameObject.AddComponent<LayoutElement>().preferredHeight = 28f;

            return page.gameObject;
        }

        public void RefreshMap()
        {
            var scene = SceneManager.GetActiveScene().name;
            bool isEn = LocalizationManager.CurrentLanguage == GameLanguage.English;

            string locName = scene switch
            {
                "Vung1" => LocalizationManager.Get("save.scene_vung1"),
                "Vung2" => LocalizationManager.Get("save.scene_vung2"),
                "Dungeon" => LocalizationManager.Get("save.scene_dungeon") +
                    (DungeonManager.Instance?.Data != null ? $" — Tầng {DungeonManager.Instance.Data.floor}" : ""),
                _ => scene
            };

            Vector3? overridePinPos = null;
            if (DungeonPlayer.Instance != null)
            {
                Vector3 pPos = DungeonPlayer.Instance.transform.position;
                bool inHouse = (FarmhouseController.Instance != null && FarmhouseController.Instance.IsPlayerInside) ||
                               (scene == "Vung1" && pPos.x > 150f && pPos.x < 260f);
                bool inGreenhouse = (GreenhouseController.Instance != null && GreenhouseController.Instance.IsPlayerInside) ||
                                    (scene == "Vung1" && pPos.x >= 260f);

                if (inHouse)
                {
                    locName += isEn ? " (Inside Farmhouse)" : " (Trong Nhà)";
                    overridePinPos = FarmhouseController.Instance != null && FarmhouseController.Instance.exteriorPorchSpawn != null
                        ? FarmhouseController.Instance.exteriorPorchSpawn.position
                        : new Vector3(11.5f, -6.5f, 0f);
                }
                else if (inGreenhouse)
                {
                    locName += isEn ? " (Inside Greenhouse)" : " (Trong Nhà Kính)";
                    overridePinPos = GreenhouseController.Instance != null
                        ? GreenhouseController.Instance.transform.position
                        : new Vector3(24.5f, -5.5f, 0f);
                }
            }

            if (mapLocationText != null)
                mapLocationText.text = LocalizationManager.Format("map.current_location", locName);

            if (mapHintText != null)
                mapHintText.text = isEn
                    ? "● Your current position  •  Full area overview"
                    : "● Vị trí hiện tại của bạn  •  Toàn bộ bản đồ khu vực";

            RenderFullWorldMap(scene, overridePinPos);
        }

        private Bounds ResolveWorldMapBounds(string sceneName)
        {
            if (sceneName == "Vung1")
            {
                Bounds? combined = null;
                foreach (var conf in FindObjectsByType<CinemachineConfiner2D>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (conf == null || conf.BoundingShape2D == null) continue;
                    var b = conf.BoundingShape2D.bounds;
                    if (b.center.x >= 100f || b.size.x < 4f || b.size.y < 4f) continue;
                    if (combined == null) combined = b;
                    else { var c = combined.Value; c.Encapsulate(b); combined = c; }
                }
                if (combined.HasValue) return combined.Value;

                foreach (var tm in FindObjectsByType<Tilemap>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    if (tm.name == "Background")
                    {
                        tm.CompressBounds();
                        var lb = tm.localBounds;
                        var min = tm.transform.TransformPoint(lb.min);
                        var max = tm.transform.TransformPoint(lb.max);
                        var b = new Bounds((min + max) * 0.5f, max - min);
                        if (b.size.x > 4f && b.size.y > 4f) return b;
                    }
                }
                return new Bounds(new Vector3(16f, -14f, 0f), new Vector3(64f, 52f, 0f));
            }

            if (sceneName.IndexOf("Vung2", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                var town = FindFirstObjectByType<TownRuntime>();
                if (town != null && town.exteriorBounds != null)
                    return town.exteriorBounds.bounds;

                Bounds? combined = null;
                foreach (var conf in FindObjectsByType<CinemachineConfiner2D>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (conf == null || conf.BoundingShape2D == null) continue;
                    var b = conf.BoundingShape2D.bounds;
                    if (b.center.x >= 500f || b.size.x < 4f || b.size.y < 4f) continue;
                    if (combined == null) combined = b;
                    else { var c = combined.Value; c.Encapsulate(b); combined = c; }
                }
                if (combined.HasValue) return combined.Value;
            }

            if (sceneName == "Dungeon" && DungeonManager.Instance != null && DungeonManager.Instance.cameraBounds != null)
                return DungeonManager.Instance.cameraBounds.bounds;

            // Generic fallback: encapsulate active Tilemaps near origin
            Bounds? generic = null;
            foreach (var tm in FindObjectsByType<Tilemap>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                tm.CompressBounds();
                if (tm.cellBounds.size.x <= 0 || tm.cellBounds.size.y <= 0) continue;
                var lb = tm.localBounds;
                var min = tm.transform.TransformPoint(lb.min);
                var max = tm.transform.TransformPoint(lb.max);
                if (min.x > 120f) continue;
                var b = new Bounds((min + max) * 0.5f, max - min);
                if (generic == null) generic = b;
                else { var c = generic.Value; c.Encapsulate(b); generic = c; }
            }
            if (generic.HasValue) return generic.Value;

            Vector3 fallbackCenter = DungeonPlayer.Instance != null ? DungeonPlayer.Instance.transform.position : Vector3.zero;
            return new Bounds(fallbackCenter, new Vector3(48f, 36f, 0f));
        }

        private void RenderFullWorldMap(string sceneName, Vector3? overridePinPos)
        {
            if (liveMapRaw == null) return;

            Bounds bounds = ResolveWorldMapBounds(sceneName);
            float worldW = Mathf.Max(8f, bounds.size.x);
            float worldH = Mathf.Max(8f, bounds.size.y);
            float aspect = Mathf.Clamp(worldW / worldH, 0.75f, 1.85f);

            const int rtH = 768;
            int rtW = Mathf.Clamp(Mathf.RoundToInt(rtH * aspect), 576, 1420);

            if (fullMapRT == null || fullMapRT.width != rtW || fullMapRT.height != rtH)
            {
                if (fullMapRT != null)
                {
                    fullMapRT.Release();
                    Destroy(fullMapRT);
                }
                fullMapRT = new RenderTexture(rtW, rtH, 24)
                {
                    filterMode = FilterMode.Point,
                    name = "GameMenuFullWorldMapRT"
                };
                fullMapRT.Create();
            }

            if (fullMapCamera == null)
            {
                var camGo = new GameObject("GameMenuFullMapCamera");
                camGo.transform.SetParent(transform, false);
                fullMapCamera = camGo.AddComponent<Camera>();
                fullMapCamera.enabled = false;
                fullMapCamera.orthographic = true;
                fullMapCamera.clearFlags = CameraClearFlags.SolidColor;
                fullMapCamera.cullingMask = ~(1 << LayerMask.NameToLayer("UI"));
            }

            fullMapCamera.backgroundColor = sceneName == "Dungeon"
                ? new Color(0.10f, 0.08f, 0.12f, 1f)
                : new Color(0.14f, 0.20f, 0.11f, 1f);
            fullMapCamera.targetTexture = fullMapRT;
            fullMapCamera.aspect = rtW / (float)rtH;
            fullMapCamera.orthographicSize = Mathf.Max(worldH * 0.5f, (worldW * 0.5f) / fullMapCamera.aspect);
            fullMapCamera.transform.SetPositionAndRotation(new Vector3(bounds.center.x, bounds.center.y, -50f), Quaternion.identity);
            fullMapCamera.Render();

            liveMapRaw.texture = fullMapRT;

            if (liveMapFrameLayout != null)
            {
                float maxH = 560f;
                float targetW = maxH * aspect;
                if (targetW > 980f)
                {
                    targetW = 980f;
                    maxH = targetW / aspect;
                }
                liveMapFrameLayout.preferredWidth = targetW;
                liveMapFrameLayout.preferredHeight = maxH;
            }

            if (mapPlayerPin != null)
            {
                if (DungeonPlayer.Instance != null)
                {
                    Vector3 pinWorld = overridePinPos ?? DungeonPlayer.Instance.transform.position;
                    Vector3 vp = fullMapCamera.WorldToViewportPoint(pinWorld);
                    float vx = Mathf.Clamp(vp.x, 0.02f, 0.98f);
                    float vy = Mathf.Clamp(vp.y, 0.02f, 0.98f);
                    mapPlayerPin.anchorMin = mapPlayerPin.anchorMax = new Vector2(vx, vy);
                    mapPlayerPin.anchoredPosition = Vector2.zero;
                    mapPlayerPin.gameObject.SetActive(true);
                }
                else
                {
                    mapPlayerPin.gameObject.SetActive(false);
                }
            }
        }

        // =========================================================================
        // TAB 4: CRAFTING
        // =========================================================================
        private GameObject BuildCraftingPage(Transform parent)
        {
            var page = CreatePageRoot("CraftingPage", parent);
            var title = MenuThemeFactory.CreateText("Title", page, "Crafting", 30f, TextAlignmentOptions.Center, MenuThemeFactory.InkDark, "crafting.title");
            title.fontStyle = FontStyles.Bold;
            title.gameObject.AddComponent<LayoutElement>().preferredHeight = 44f;

            var desc = MenuThemeFactory.CreateText("Desc", page, "", 19f, TextAlignmentOptions.Center, MenuThemeFactory.InkMuted, "crafting.unavailable_desc");
            desc.gameObject.AddComponent<LayoutElement>().preferredHeight = 62f;

            var inset = CreateStardewInset("CraftingInset", page, 320f);
            craftingListText = MenuThemeFactory.CreateText("RecipeList", inset, "", 19f, TextAlignmentOptions.TopLeft, MenuThemeFactory.InkDark);
            MenuThemeFactory.StretchFull(craftingListText.rectTransform, 20f, 16f);
            return page.gameObject;
        }

        public void RefreshCrafting()
        {
            if (craftingListText == null) return;
            var db = Resources.Load<ToolUpgradeDatabase>("ToolUpgradeDatabase");
            var lines = new List<string>();
            if (db != null && db.recipes != null && db.recipes.Length > 0)
            {
                int shown = 0;
                foreach (var r in db.recipes)
                {
                    if (r == null || r.outputs == null || r.outputs.Count == 0 || r.outputs[0]?.item == null) continue;
                    string outName = r.outputs[0].item.itemName;
                    string costStr = r.moneyCost > 0 ? $"{r.moneyCost:N0}G" : "";
                    lines.Add($"• {outName}   {(string.IsNullOrEmpty(costStr) ? "" : "— " + costStr)}");
                    if (++shown >= 10) break;
                }
            }
            if (lines.Count == 0)
                lines.Add(LocalizationManager.Get("crafting.unavailable_desc"));
            craftingListText.text = string.Join("\n", lines);
        }

        // =========================================================================
        // TAB 5: COLLECTIONS & STATISTICS
        // =========================================================================
        private GameObject BuildCollectionsPage(Transform parent)
        {
            var page = CreatePageRoot("CollectionsPage", parent);
            var title = MenuThemeFactory.CreateText("Title", page, "Collections", 30f, TextAlignmentOptions.Center, MenuThemeFactory.InkDark, "collections.title");
            title.fontStyle = FontStyles.Bold;
            title.gameObject.AddComponent<LayoutElement>().preferredHeight = 46f;

            var inset = CreateStardewInset("StatsInset", page, 370f);
            collectionsStatsText = MenuThemeFactory.CreateText("StatsText", inset, "", 23f, TextAlignmentOptions.TopLeft, MenuThemeFactory.InkDark);
            MenuThemeFactory.StretchFull(collectionsStatsText.rectTransform, 28f, 24f);
            return page.gameObject;
        }

        public void RefreshCollections()
        {
            if (collectionsStatsText == null) return;
            var mgr = SkillManager.EnsureInstance();
            var st = mgr.Statistics;
            int deepest = DungeonPlayer.Instance?.Data?.deepest ?? 0;

            var lines = new[]
            {
                LocalizationManager.Format("inv.farm_earnings", LocalizationManager.FormatMoney((int)Mathf.Clamp(st.totalFarmEarnings, 0, int.MaxValue))),
                LocalizationManager.Format("collections.crops_harvested", st.cropsHarvested),
                LocalizationManager.Format("collections.rocks_mined", st.rocksMined),
                LocalizationManager.Format("collections.ores_mined", st.oresMined),
                LocalizationManager.Format("collections.monsters_defeated", st.monstersDefeated),
                LocalizationManager.Format("collections.fish_caught", st.fishCaught),
                LocalizationManager.Format("collections.deepest_floor", deepest),
                LocalizationManager.Format("skill.total_levels", mgr.GetTotalSkillLevels())
            };
            collectionsStatsText.text = string.Join("\n\n", lines);
        }

        // =========================================================================
        // TAB 6: SETTINGS (Unified Audio, Display, Language, Gameplay & Controls)
        // =========================================================================
        private GameObject BuildSettingsPage(Transform parent)
        {
            var page = CreatePageRoot("SettingsPage", parent);
            var vlg = page.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(28, 28, 10, 10);
            vlg.spacing = 10f;

            // Header + 2 Sub-tabs (General | Controls)
            var headerRow = MenuThemeFactory.CreateUIObject("SettingsSubTabsRow", page);
            headerRow.gameObject.AddComponent<LayoutElement>().preferredHeight = 52f;
            var hh = headerRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            hh.spacing = 18f;
            hh.childAlignment = TextAnchor.MiddleCenter;
            hh.childControlWidth = false;
            hh.childControlHeight = true;

            var genBtn = MenuThemeFactory.CreateButton("SubTabGeneral", headerRow, "settings.tab_general", "Cài Đặt Chung", () => SelectSettingsSubTab(0), CozyButtonStyle.Wood, 23f, new Vector2(280f, 48f));
            settingsGeneralTabFrame = CreateSelectionHighlight(genBtn.transform);

            var ctrlBtn = MenuThemeFactory.CreateButton("SubTabControls", headerRow, "settings.tab_controls", "Phím Tắt", () => SelectSettingsSubTab(1), CozyButtonStyle.Wood, 23f, new Vector2(280f, 48f));
            settingsControlsTabFrame = CreateSelectionHighlight(ctrlBtn.transform);

            // --- Sub-tab 0: General (Audio, Display, Toggles, Language) ---
            var generalRt = MenuThemeFactory.CreateUIObject("GeneralSection", page);
            var genLe = generalRt.gameObject.AddComponent<LayoutElement>();
            genLe.preferredHeight = 520f;
            genLe.flexibleHeight = 1f;
            var gv = generalRt.gameObject.AddComponent<VerticalLayoutGroup>();
            gv.spacing = 11f;
            gv.childAlignment = TextAnchor.UpperCenter;
            gv.childControlWidth = true;
            gv.childControlHeight = true;
            gv.childForceExpandWidth = true;
            gv.childForceExpandHeight = false;

            // Audio Sliders
            (masterSlider, masterPct) = AddCompactSlider(generalRt, "settings.master_vol", v => { if (suppressCallbacks) return; draft.masterVolume = v; PreviewAudio(); });
            (musicSlider, musicPct) = AddCompactSlider(generalRt, "settings.music_vol", v => { if (suppressCallbacks) return; draft.musicVolume = v; PreviewAudio(); });
            (sfxSlider, sfxPct) = AddCompactSlider(generalRt, "settings.sfx_vol", v => { if (suppressCallbacks) return; draft.sfxVolume = v; PreviewAudio(); });

            // Display Mode & Resolution
            modeValueText = AddCompactSelector(generalRt, "settings.display_mode", () => CycleDisplayMode(-1), () => CycleDisplayMode(1));
            resValueText = AddCompactSelector(generalRt, "settings.resolution", () => CycleResolution(-1), () => CycleResolution(1));

            // Toggles Row (Mute, VSync, Tooltips)
            var togglesRow = MenuThemeFactory.CreateUIObject("TogglesRow", generalRt);
            togglesRow.gameObject.AddComponent<LayoutElement>().preferredHeight = 50f;
            var th = togglesRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            th.spacing = 28f;
            th.childAlignment = TextAnchor.MiddleCenter;
            th.childControlWidth = false;
            th.childControlHeight = false;

            muteToggle = AddInlineToggle(togglesRow, "settings.mute_all", v => { if (suppressCallbacks) return; draft.muteAll = v; PreviewAudio(); });
            vsyncToggle = AddInlineToggle(togglesRow, "settings.vsync", v => { if (suppressCallbacks) return; draft.vSync = v; });
            tooltipsToggle = AddInlineToggle(togglesRow, "settings.show_tooltips", v => { if (suppressCallbacks) return; draft.showTooltips = v; });

            // Language Row (Vietnamese / English)
            var langRow = MenuThemeFactory.CreateUIObject("LangRow", generalRt);
            langRow.gameObject.AddComponent<LayoutElement>().preferredHeight = 58f;
            var lh = langRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            lh.spacing = 20f;
            lh.childAlignment = TextAnchor.MiddleCenter;
            lh.childControlWidth = false;
            lh.childControlHeight = true;

            var langLbl = MenuThemeFactory.CreateText("LangLbl", langRow, "Language", 23f, TextAlignmentOptions.MidlineLeft, MenuThemeFactory.InkDark, "settings.tab_language");
            langLbl.fontStyle = FontStyles.Bold;
            langLbl.rectTransform.sizeDelta = new Vector2(160f, 52f);

            langViBtn = MenuThemeFactory.CreateButton("LangVi", langRow, "settings.lang_vi", "Tiếng Việt", () => SelectLanguage("vi"), CozyButtonStyle.Wood, 24f, new Vector2(230f, 52f));
            langViFrame = CreateSelectionHighlight(langViBtn.transform);

            langEnBtn = MenuThemeFactory.CreateButton("LangEn", langRow, "settings.lang_en", "English", () => SelectLanguage("en"), CozyButtonStyle.Wood, 24f, new Vector2(230f, 52f));
            langEnFrame = CreateSelectionHighlight(langEnBtn.transform);

            settingsGeneralSection = generalRt.gameObject;

            // --- Sub-tab 1: Controls / Keybindings (4K Mania Fishing + Skills Menu) ---
            var controlsRt = MenuThemeFactory.CreateUIObject("ControlsSection", page);
            var ctrlLe = controlsRt.gameObject.AddComponent<LayoutElement>();
            ctrlLe.preferredHeight = 520f;
            ctrlLe.flexibleHeight = 1f;
            var cv = controlsRt.gameObject.AddComponent<VerticalLayoutGroup>();
            cv.padding = new RectOffset(24, 24, 6, 6);
            cv.spacing = 10f;
            cv.childAlignment = TextAnchor.UpperCenter;
            cv.childControlWidth = true;
            cv.childControlHeight = true;
            cv.childForceExpandWidth = true;
            cv.childForceExpandHeight = false;

            var fishHdr = MenuThemeFactory.CreateText("FishingKeysHdr", controlsRt, "Minigame Câu Cá 4K (osu!mania)", 25f, TextAlignmentOptions.MidlineLeft, MenuThemeFactory.InkDark, "settings.controls_fishing_header");
            fishHdr.fontStyle = FontStyles.Bold;
            fishHdr.gameObject.AddComponent<LayoutElement>().preferredHeight = 36f;

            string[] laneLocKeys = { "settings.controls_lane_0", "settings.controls_lane_1", "settings.controls_lane_2", "settings.controls_lane_3" };
            for (int i = 0; i < 4; i++)
                AddCompactKeybindRow(controlsRt, i, laneLocKeys[i]);

            MenuThemeFactory.CreateSeparator(controlsRt, 2f);

            var uiHdr = MenuThemeFactory.CreateText("UiKeysHdr", controlsRt, "Phím Tắt Giao Diện", 25f, TextAlignmentOptions.MidlineLeft, MenuThemeFactory.InkDark, "settings.controls_ui_header");
            uiHdr.fontStyle = FontStyles.Bold;
            uiHdr.gameObject.AddComponent<LayoutElement>().preferredHeight = 36f;

            AddCompactKeybindRow(controlsRt, 4, "settings.controls_skills");

            var ctrlBottom = MenuThemeFactory.CreateUIObject("ControlsHintRow", controlsRt);
            ctrlBottom.gameObject.AddComponent<LayoutElement>().preferredHeight = 46f;
            var cbh = ctrlBottom.gameObject.AddComponent<HorizontalLayoutGroup>();
            cbh.spacing = 16f;
            cbh.childAlignment = TextAnchor.MiddleCenter;
            cbh.childControlWidth = false;
            cbh.childControlHeight = true;

            var hintTxt = MenuThemeFactory.CreateText("ControlsHint", ctrlBottom, "", 18f, TextAlignmentOptions.MidlineLeft, MenuThemeFactory.InkMuted, "settings.controls_hint");
            hintTxt.rectTransform.sizeDelta = new Vector2(680f, 44f);

            MenuThemeFactory.CreateButton("ResetKeysBtn", ctrlBottom, "settings.controls_reset_keys", "Mặc Định Phím", () =>
            {
                CancelKeyCapture();
                draft?.ResetKeybindingsToDefault();
                RefreshKeybindLabels();
                UIAudioController.PlayClick();
            }, CozyButtonStyle.Wood, 20f, new Vector2(210f, 44f));

            settingsControlsSection = controlsRt.gameObject;

            // Footer Buttons (Reset / Apply)
            var footRow = MenuThemeFactory.CreateUIObject("SettingsFooter", page);
            footRow.gameObject.AddComponent<LayoutElement>().preferredHeight = 60f;
            var fh = footRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            fh.spacing = 26f;
            fh.childAlignment = TextAnchor.MiddleCenter;
            fh.childControlWidth = false;
            fh.childControlHeight = true;

            MenuThemeFactory.CreateButton("ResetSettingsBtn", footRow, "common.reset_default", "Reset", HandleResetSettings, CozyButtonStyle.Danger, 22f, new Vector2(280f, 52f));
            MenuThemeFactory.CreateButton("ApplySettingsBtn", footRow, "common.apply", "Apply", HandleApplySettings, CozyButtonStyle.Accent, 24f, new Vector2(250f, 52f));

            SelectSettingsSubTab(0);
            return page.gameObject;
        }

        private void AddCompactKeybindRow(Transform parent, int slotIndex, string locKey)
        {
            var row = MenuThemeFactory.CreateUIObject($"KeyRow_{slotIndex}", parent);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 46f;
            var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 18f;
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = false;
            h.childControlHeight = true;

            var lbl = MenuThemeFactory.CreateText("Lbl", row, "", 22f, TextAlignmentOptions.MidlineLeft, MenuThemeFactory.InkDark, locKey);
            lbl.rectTransform.sizeDelta = new Vector2(460f, 44f);

            int slot = slotIndex;
            var btn = MenuThemeFactory.CreateButton($"KeyBtn_{slotIndex}", row, null, "D", () => BeginKeyCapture(slot), CozyButtonStyle.Wood, 22f, new Vector2(260f, 44f));
            keybindButtons[slotIndex] = btn;
            keybindLabels[slotIndex] = btn.GetComponentInChildren<TextMeshProUGUI>(true);
            keybindImages[slotIndex] = btn.GetComponent<Image>();
        }

        private void SelectSettingsSubTab(int subTab)
        {
            CancelKeyCapture();
            settingsSubTab = Mathf.Clamp(subTab, 0, 1);
            if (settingsGeneralSection != null) settingsGeneralSection.SetActive(settingsSubTab == 0);
            if (settingsControlsSection != null) settingsControlsSection.SetActive(settingsSubTab == 1);
            if (settingsGeneralTabFrame != null) settingsGeneralTabFrame.enabled = settingsSubTab == 0;
            if (settingsControlsTabFrame != null) settingsControlsTabFrame.enabled = settingsSubTab == 1;
            if (settingsSubTab == 1) RefreshKeybindLabels();
        }

        private void BeginKeyCapture(int slotIndex)
        {
            if (capturingKeySlot == slotIndex)
            {
                CancelKeyCapture();
                RefreshKeybindLabels();
                return;
            }
            capturingKeySlot = slotIndex;
            KeybindingUtils.IsCapturing = true;
            UIAudioController.PlayClick();
            RefreshKeybindLabels();
        }

        private void CancelKeyCapture()
        {
            if (capturingKeySlot >= 0)
            {
                capturingKeySlot = -1;
                KeybindingUtils.IsCapturing = false;
            }
        }

        private void RefreshKeybindLabels()
        {
            if (draft == null) return;
            for (int i = 0; i < keybindLabels.Length; i++)
            {
                var lbl = keybindLabels[i];
                if (lbl == null) continue;
                bool capturing = capturingKeySlot == i;
                if (capturing)
                {
                    lbl.text = LocalizationManager.Get("settings.controls_press_key");
                }
                else
                {
                    var key = i < 4
                        ? KeybindingUtils.ParseKey(draft.GetManiaKeyName(i), KeybindingUtils.DefaultManiaKeys[i])
                        : KeybindingUtils.ParseKey(draft.skillsMenuKey, KeybindingUtils.DefaultSkillsMenuKey);
                    lbl.text = $"[ {KeybindingUtils.FormatKeyLabel(key)} ]";
                }
                if (keybindImages[i] != null)
                    keybindImages[i].color = capturing ? new Color(1f, 0.85f, 0.35f, 1f) : Color.white;
            }
        }

        public void RefreshSettings()
        {
            var mgr = SettingsManager.EnsureInstance();
            draft = mgr.Current.Clone();
            supportedResolutions = SettingsManager.GetSupportedResolutions();

            suppressCallbacks = true;
            masterSlider.value = draft.masterVolume; masterPct.text = $"{Mathf.RoundToInt(draft.masterVolume * 100f)}%";
            musicSlider.value = draft.musicVolume; musicPct.text = $"{Mathf.RoundToInt(draft.musicVolume * 100f)}%";
            sfxSlider.value = draft.sfxVolume; sfxPct.text = $"{Mathf.RoundToInt(draft.sfxVolume * 100f)}%";
            muteToggle.isOn = draft.muteAll;
            vsyncToggle.isOn = draft.vSync;
            tooltipsToggle.isOn = draft.showTooltips;

            selectedModeIdx = Array.IndexOf(displayModes, (FullScreenMode)draft.fullScreenMode);
            if (selectedModeIdx < 0) selectedModeIdx = 2;
            selectedResIdx = supportedResolutions.FindIndex(r => r.x == draft.resolutionWidth && r.y == draft.resolutionHeight);
            if (selectedResIdx < 0) selectedResIdx = Mathf.Max(0, supportedResolutions.Count - 1);

            suppressCallbacks = false;
            RefreshSettingsLabels();
            RefreshKeybindLabels();
        }

        public void RevertUnsavedSettingsPreview()
        {
            CancelKeyCapture();
            var mgr = SettingsManager.Instance;
            if (mgr == null) return;
            mgr.ApplyAudio();
            mgr.ApplyLanguage();
            mgr.ApplyGameplay();
        }

        private void RefreshSettingsLabels()
        {
            if (draft == null) return;
            if (modeValueText != null)
            {
                modeValueText.text = (FullScreenMode)draft.fullScreenMode switch
                {
                    FullScreenMode.ExclusiveFullScreen => LocalizationManager.Get("settings.mode_fullscreen"),
                    FullScreenMode.Windowed => LocalizationManager.Get("settings.mode_windowed"),
                    _ => LocalizationManager.Get("settings.mode_borderless")
                };
            }
            if (resValueText != null && supportedResolutions.Count > 0)
            {
                var r = supportedResolutions[Mathf.Clamp(selectedResIdx, 0, supportedResolutions.Count - 1)];
                resValueText.text = $"{r.x} × {r.y}";
            }
            bool isVi = draft.languageCode != "en";
            if (langViFrame != null) langViFrame.enabled = isVi;
            if (langEnFrame != null) langEnFrame.enabled = !isVi;
        }

        private void CycleDisplayMode(int delta)
        {
            selectedModeIdx = (selectedModeIdx + delta + displayModes.Length) % displayModes.Length;
            draft.fullScreenMode = (int)displayModes[selectedModeIdx];
            RefreshSettingsLabels();
        }

        private void CycleResolution(int delta)
        {
            if (supportedResolutions.Count == 0) return;
            selectedResIdx = (selectedResIdx + delta + supportedResolutions.Count) % supportedResolutions.Count;
            var r = supportedResolutions[selectedResIdx];
            draft.resolutionWidth = r.x;
            draft.resolutionHeight = r.y;
            RefreshSettingsLabels();
        }

        private void SelectLanguage(string code)
        {
            draft.languageCode = code;
            LocalizationManager.SetLanguageByCode(code, notify: true);
            RefreshSettingsLabels();
        }

        private void PreviewAudio()
        {
            var mgr = SettingsManager.EnsureInstance();
            var c = mgr.Current;
            float pm = c.masterVolume, pmu = c.musicVolume, ps = c.sfxVolume;
            bool pmt = c.muteAll;
            c.masterVolume = draft.masterVolume;
            c.musicVolume = draft.musicVolume;
            c.sfxVolume = draft.sfxVolume;
            c.muteAll = draft.muteAll;
            mgr.ApplyAudio();
            c.masterVolume = pm; c.musicVolume = pmu; c.sfxVolume = ps; c.muteAll = pmt;
        }

        private void HandleApplySettings()
        {
            var mgr = SettingsManager.EnsureInstance();
            var prev = mgr.Current.Clone();
            bool displayChanged = prev.resolutionWidth != draft.resolutionWidth
                                  || prev.resolutionHeight != draft.resolutionHeight
                                  || prev.fullScreenMode != draft.fullScreenMode;

            DisplaySnapshot rollback = mgr.CaptureCurrentDisplaySnapshot();
            var c = mgr.Current;
            c.masterVolume = draft.masterVolume;
            c.musicVolume = draft.musicVolume;
            c.sfxVolume = draft.sfxVolume;
            c.muteAll = draft.muteAll;
            c.fullScreenMode = draft.fullScreenMode;
            c.resolutionWidth = draft.resolutionWidth;
            c.resolutionHeight = draft.resolutionHeight;
            c.vSync = draft.vSync;
            c.languageCode = draft.languageCode;
            c.showTooltips = draft.showTooltips;
            c.maniaKey0 = draft.maniaKey0;
            c.maniaKey1 = draft.maniaKey1;
            c.maniaKey2 = draft.maniaKey2;
            c.maniaKey3 = draft.maniaKey3;
            c.skillsMenuKey = draft.skillsMenuKey;
            mgr.ApplyAll(applyDisplay: true);

            if (displayChanged && dialog != null)
            {
                dialog.ShowCountdown(
                    LocalizationManager.Get("settings.revert_title"),
                    secs => LocalizationManager.Format("settings.revert_message", secs),
                    15f,
                    LocalizationManager.Get("settings.keep_changes"),
                    LocalizationManager.Get("settings.revert_now"),
                    onKeep: () => mgr.SaveToDisk(),
                    onRevert: () =>
                    {
                        mgr.ApplyDisplaySnapshot(rollback);
                        RefreshSettings();
                        mgr.SaveToDisk();
                    });
            }
            else
            {
                mgr.SaveToDisk();
                UIAudioController.PlayConfirm();
            }
        }

        private void HandleResetSettings()
        {
            var mgr = SettingsManager.EnsureInstance();
            mgr.ResetToDefaults();
            RefreshSettings();
            UIAudioController.PlayConfirm();
        }

        // =========================================================================
        // TAB 7: EXIT & PAUSE ACTIONS (Centered, cleanly contained inside frame!)
        // =========================================================================
        private GameObject BuildExitPage(Transform parent)
        {
            var page = CreatePageRoot("ExitPage", parent);
            var vlg = page.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(24, 24, 14, 14);
            vlg.spacing = 11f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = false;
            vlg.childForceExpandWidth = false;

            var title = MenuThemeFactory.CreateText("ExitTitle", page, "Game Menu", 36f, TextAlignmentOptions.Center, MenuThemeFactory.InkDark, "pause.title");
            title.fontStyle = FontStyles.Bold;
            title.rectTransform.sizeDelta = new Vector2(680f, 48f);

            exitSessionText = MenuThemeFactory.CreateText("SessionInfo", page, "", 22f, TextAlignmentOptions.Center, MenuThemeFactory.InkMuted);
            exitSessionText.rectTransform.sizeDelta = new Vector2(720f, 32f);

            exitDungeonNote = MenuThemeFactory.CreateText("DungeonNote", page, "", 19f, TextAlignmentOptions.Center, new Color(0.55f, 0.28f, 0.10f, 1f), "pause.dungeon_checkpoint_note");
            exitDungeonNote.rectTransform.sizeDelta = new Vector2(720f, 26f);

            AddExitButton(page, "ResumeBtn", "pause.resume", "Resume Game", () => onResume?.Invoke(), CozyButtonStyle.Accent);
            AddExitButton(page, "SaveBtn", "pause.save", "Save Game", () => onSaveGame?.Invoke(), CozyButtonStyle.Wood);
            AddExitButton(page, "LoadBtn", "pause.load", "Load Game", () => onOpenLoadGame?.Invoke(), CozyButtonStyle.Wood);
            AddExitButton(page, "SaveToMenuBtn", "pause.save_to_menu", "Save & Return to Main Menu", () => onReturnToMenu?.Invoke(true), CozyButtonStyle.Wood);
            AddExitButton(page, "MenuNoSaveBtn", "pause.menu_no_save", "Return to Main Menu Without Saving", () => onReturnToMenu?.Invoke(false), CozyButtonStyle.Wood);
            AddExitButton(page, "SaveQuitBtn", "pause.save_and_quit", "Save & Quit Game", () => onQuitGame?.Invoke(true), CozyButtonStyle.Danger);
            AddExitButton(page, "QuitNoSaveBtn", "pause.quit_no_save", "Quit Without Saving", () => onQuitGame?.Invoke(false), CozyButtonStyle.Danger);

            return page.gameObject;
        }

        public void RefreshExit()
        {
            var sgm = SaveGameManager.EnsureInstance();
            var meta = sgm.ActiveMetadata;
            string pName = meta != null && !string.IsNullOrWhiteSpace(meta.playerName) ? meta.playerName : LocalizationManager.Get("load.legacy_player");
            string fName = meta != null && !string.IsNullOrWhiteSpace(meta.farmName) ? meta.farmName : LocalizationManager.Get("load.legacy_farm");
            string time = LocalizationManager.FormatPlayTime(sgm.ActiveSessionPlaySeconds);
            if (exitSessionText != null) exitSessionText.text = $"{pName}  •  {fName}  •  {time}";
            if (exitDungeonNote != null) exitDungeonNote.gameObject.SetActive(DungeonManager.Instance != null);
        }

        // =========================================================================
        // UI HELPERS
        // =========================================================================
        private static RectTransform CreatePageRoot(string name, Transform parent)
        {
            var rt = MenuThemeFactory.StretchFull(MenuThemeFactory.CreateUIObject(name, parent), 16f, 10f);
            var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = 10f;
            v.childAlignment = TextAnchor.UpperCenter;
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            return rt;
        }

        private RectTransform CreateStardewInset(string name, Transform parent, float height)
        {
            var rt = MenuThemeFactory.CreateUIObject(name, parent);
            rt.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprites?.menuInset9Slice;
            img.type = img.sprite != null && img.sprite.border.sqrMagnitude > 0 ? Image.Type.Sliced : Image.Type.Simple;
            img.pixelsPerUnitMultiplier = 2.0f;
            img.color = img.sprite != null ? Color.white : new Color(0.96f, 0.88f, 0.72f, 1f);
            return rt;
        }

        private static void AddExitButton(Transform parent, string name, string key, string fallback, Action onClick, CozyButtonStyle style)
        {
            var btn = MenuThemeFactory.CreateButton(name, parent, key, fallback, onClick, style, 24f, new Vector2(620f, 56f));
            var le = btn.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = 620f;
            le.preferredHeight = 56f;
        }

        private static (Slider, TextMeshProUGUI) AddCompactSlider(Transform parent, string key, Action<float> onChanged)
        {
            var row = MenuThemeFactory.CreateUIObject("Row_" + key, parent);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 48f;
            var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 18f;
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = false;
            h.childControlHeight = true;

            var lbl = MenuThemeFactory.CreateText("Lbl", row, "", 23f, TextAlignmentOptions.MidlineLeft, MenuThemeFactory.InkDark, key);
            lbl.rectTransform.sizeDelta = new Vector2(290f, 44f);

            var pct = MenuThemeFactory.CreateText("Pct", row, "100%", 23f, TextAlignmentOptions.MidlineRight, MenuThemeFactory.InkDark);
            pct.fontStyle = FontStyles.Bold;
            pct.rectTransform.sizeDelta = new Vector2(80f, 44f);

            var slider = MenuThemeFactory.CreateCozySlider("Slider", row, 0f, 1f, 1f, v =>
            {
                pct.text = $"{Mathf.RoundToInt(v * 100f)}%";
                onChanged?.Invoke(v);
            });
            slider.GetComponent<RectTransform>().sizeDelta = new Vector2(430f, 36f);
            pct.transform.SetAsLastSibling();
            return (slider, pct);
        }

        private static TextMeshProUGUI AddCompactSelector(Transform parent, string key, Action onPrev, Action onNext)
        {
            var row = MenuThemeFactory.CreateUIObject("Row_" + key, parent);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 50f;
            var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 12f;
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = false;
            h.childControlHeight = true;

            var lbl = MenuThemeFactory.CreateText("Lbl", row, "", 23f, TextAlignmentOptions.MidlineLeft, MenuThemeFactory.InkDark, key);
            lbl.rectTransform.sizeDelta = new Vector2(290f, 46f);

            MenuThemeFactory.CreateButton("Prev", row, null, "<", onPrev, CozyButtonStyle.Wood, 24f, new Vector2(54f, 46f));
            var box = MenuThemeFactory.CreateInset("ValBox", row, new Color(0.99f, 0.95f, 0.86f, 1f));
            box.rectTransform.sizeDelta = new Vector2(390f, 46f);
            var val = MenuThemeFactory.CreateText("Val", box.rectTransform, "", 22f, TextAlignmentOptions.Center, MenuThemeFactory.InkDark);
            val.fontStyle = FontStyles.Bold;
            val.textWrappingMode = TextWrappingModes.NoWrap;
            MenuThemeFactory.StretchFull(val.rectTransform, 6f, 2f);
            MenuThemeFactory.CreateButton("Next", row, null, ">", onNext, CozyButtonStyle.Wood, 24f, new Vector2(54f, 46f));
            return val;
        }

        private static Toggle AddInlineToggle(Transform parent, string key, Action<bool> onChanged)
        {
            var wrap = MenuThemeFactory.CreateUIObject("Toggle_" + key, parent);
            wrap.sizeDelta = new Vector2(280f, 46f);
            var h = wrap.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 10f;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = false;
            h.childControlHeight = false;

            var toggle = MenuThemeFactory.CreateCozyToggle("Chk", wrap, false, onChanged, useCheckbox: true);
            var lbl = MenuThemeFactory.CreateText("Lbl", wrap, "", 19f, TextAlignmentOptions.MidlineLeft, MenuThemeFactory.InkDark, key);
            lbl.rectTransform.sizeDelta = new Vector2(224f, 42f);
            return toggle;
        }

        private Image CreateSelectionHighlight(Transform parent)
        {
            var rt = MenuThemeFactory.StretchFull(MenuThemeFactory.CreateUIObject("SelFrame", parent), -3f, -3f);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprites?.itemSlotSelected;
            img.color = img.sprite != null ? Color.white : new Color(0.92f, 0.22f, 0.16f, 1f);
            img.raycastTarget = false;
            return img;
        }
    }
}
