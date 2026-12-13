using System;
using System.IO;
using FarmGame.HUD.Stardew;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace FarmGame.EditorTools
{
    /// <summary>
    /// Idempotent Unity Editor builder for the Stardew Valley In-Game HUD:
    /// - Extracts pixel-exact sprites & 9-slice wooden frames directly from Assets/Titemap/Stardew valley/LooseSprites/Cursors..png
    /// - Places Stardew Date/Time/Weather/Season + Currency HUD cleanly at TOP-LEFT (above the untouched Hotbar)
    /// - Keeps vertical Stardew Energy (E) & Dungeon Health (+) bars at BOTTOM-RIGHT
    /// - Removes the old left-side "Character information" panel from PlayerHUD.prefab (preserving all data/logic)
    /// - Keeps Minimap at TOP-RIGHT and upgrades its outer wooden frame & area scroll plaque to Stardew Valley style
    /// - NEVER modifies Inventory UI or Hotbar.
    /// </summary>
    public static class StardewHUDBuilder
    {
        private const string SourceCursorsPath = "Assets/Titemap/Stardew valley/LooseSprites/Cursors..png";
        private const string OutputArtFolder = "Assets/Art/StardewHUD";
        private const string PrefabsFolder = "Assets/Prefabs/HUD";
        private const string ResourcesHudFolder = "Assets/Resources/HUD";
        private const string SpriteCatalogPath = ResourcesHudFolder + "/StardewHUDSprites.asset";
        private const string RootPrefabPath = ResourcesHudFolder + "/StardewHUD.prefab";
        private const string PlayerHudPrefabPath = "Assets/Resources/PlayerHUD.prefab";

        private const int ClockPixelScale = 3; // 72x57 * 3 = 216x171 (fits cleanly above Hotbar at y=-194!)
        private const int VitalPixelScale = 4; // 12x56 * 4 = 48x224 at bottom-right

        [MenuItem("Tools/Farm Game/Build Stardew Valley HUD")]
        public static void BuildAll()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("[StardewHUDBuilder] Stop Play Mode before building HUD.");
                return;
            }

            if (!File.Exists(SourceCursorsPath))
            {
                Debug.LogError($"[StardewHUDBuilder] Source asset missing: {SourceCursorsPath}");
                return;
            }

            Directory.CreateDirectory(OutputArtFolder);
            Directory.CreateDirectory(PrefabsFolder);
            Directory.CreateDirectory(ResourcesHudFolder);

            ExtractAllStardewSprites();
            var catalog = BuildOrUpdateSpriteCatalog();
            BuildModularAndRootPrefabs(catalog);
            UpdatePlayerHudPrefabLayoutAndTheme(catalog);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[StardewHUDBuilder] Top-Left Stardew Date/Time/Gold HUD, Top-Right Stardew-framed Minimap, and Bottom-Right Vitals built successfully!");
        }

        private static void ExtractAllStardewSprites()
        {
            byte[] raw = File.ReadAllBytes(SourceCursorsPath);
            var srcTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!srcTex.LoadImage(raw))
            {
                UnityEngine.Object.DestroyImmediate(srcTex);
                throw new InvalidOperationException("Failed to load Cursors..png bytes");
            }

            try
            {
                // Exact top-down pixel coordinates verified directly from Cursors..png (704x2256)
                ExtractSprite(srcTex, "DayTimeMoneyBox", 333, 432, 72, 57);
                ExtractSprite(srcTex, "ClockHandArrow", 324, 477, 7, 19);
                ExtractSprite(srcTex, "QuestBadge", 383, 493, 11, 14);

                ExtractSprite(srcTex, "EnergyBarFrame", 256, 408, 12, 56);
                ExtractSprite(srcTex, "HealthBarFrame", 268, 408, 12, 56);

                // Weather row (12x8 icons at y=421)
                ExtractSprite(srcTex, "Weather_Sunny", 341, 421, 12, 8);
                ExtractSprite(srcTex, "Weather_SpringWind", 353, 421, 12, 8);
                ExtractSprite(srcTex, "Weather_Rainy", 365, 421, 12, 8);
                ExtractSprite(srcTex, "Weather_Storm", 377, 421, 12, 8);
                ExtractSprite(srcTex, "Weather_AutumnWind", 389, 421, 12, 8);
                ExtractSprite(srcTex, "Weather_Snow", 401, 421, 12, 8);

                // Season column (12x8 icons at x=406)
                ExtractSprite(srcTex, "Season_Spring", 406, 441, 12, 8);
                ExtractSprite(srcTex, "Season_Summer", 406, 449, 12, 8);
                ExtractSprite(srcTex, "Season_Autumn", 406, 457, 12, 8);
                ExtractSprite(srcTex, "Season_Winter", 406, 465, 12, 8);

                // Authentic Stardew 9-slice wooden & parchment decorative HUD frames (pixel-exact bounds)
                ExtractSprite(srcTex, "StardewWoodFrame", 384, 373, 18, 18);
                ExtractSprite(srcTex, "StardewParchmentFrame", 384, 396, 15, 15);
                ExtractSprite(srcTex, "StardewScrollPlaque", 325, 318, 25, 18);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(srcTex);
            }

            AssetDatabase.Refresh();

            foreach (string png in Directory.GetFiles(OutputArtFolder, "*.png"))
            {
                string assetPath = png.Replace('\\', '/');
                var imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (imp == null) continue;
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.spritePixelsPerUnit = 16f;
                imp.filterMode = FilterMode.Point;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.mipmapEnabled = false;
                imp.alphaIsTransparency = true;
                imp.wrapMode = TextureWrapMode.Clamp;

                if (assetPath.EndsWith("ClockHandArrow.png", StringComparison.OrdinalIgnoreCase))
                {
                    var settings = new TextureImporterSettings();
                    imp.ReadTextureSettings(settings);
                    settings.spriteAlignment = (int)SpriteAlignment.Custom;
                    settings.spritePivot = new Vector2(0.5f, 0.14f);
                    imp.SetTextureSettings(settings);
                }
                else if (assetPath.EndsWith("StardewWoodFrame.png", StringComparison.OrdinalIgnoreCase))
                {
                    imp.spriteBorder = new Vector4(4, 4, 5, 6);
                }
                else if (assetPath.EndsWith("StardewParchmentFrame.png", StringComparison.OrdinalIgnoreCase))
                {
                    imp.spriteBorder = new Vector4(5, 5, 5, 5);
                }
                else if (assetPath.EndsWith("StardewScrollPlaque.png", StringComparison.OrdinalIgnoreCase))
                {
                    imp.spriteBorder = new Vector4(6, 4, 6, 4);
                }

                imp.SaveAndReimport();
            }
        }

        private static void ExtractSprite(Texture2D src, string name, int topLeftX, int topLeftY, int width, int height)
        {
            int bottomUpY = src.height - topLeftY - height;
            Color[] pixels = src.GetPixels(topLeftX, bottomUpY, width, height);
            var dst = new Texture2D(width, height, TextureFormat.RGBA32, false);
            dst.SetPixels(pixels);
            dst.Apply();
            File.WriteAllBytes($"{OutputArtFolder}/{name}.png", dst.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(dst);
        }

        private static StardewHUDSprites BuildOrUpdateSpriteCatalog()
        {
            var cat = AssetDatabase.LoadAssetAtPath<StardewHUDSprites>(SpriteCatalogPath);
            if (cat == null)
            {
                cat = ScriptableObject.CreateInstance<StardewHUDSprites>();
                AssetDatabase.CreateAsset(cat, SpriteCatalogPath);
            }

            cat.dayTimeMoneyBox = LoadSprite("DayTimeMoneyBox");
            cat.clockHandArrow = LoadSprite("ClockHandArrow");
            cat.questBadge = LoadSprite("QuestBadge");
            cat.energyBarFrame = LoadSprite("EnergyBarFrame");
            cat.healthBarFrame = LoadSprite("HealthBarFrame");

            cat.weatherSunny = LoadSprite("Weather_Sunny");
            cat.weatherSpringWind = LoadSprite("Weather_SpringWind");
            cat.weatherRainy = LoadSprite("Weather_Rainy");
            cat.weatherStorm = LoadSprite("Weather_Storm");
            cat.weatherAutumnWind = LoadSprite("Weather_AutumnWind");
            cat.weatherSnow = LoadSprite("Weather_Snow");

            cat.seasonSpring = LoadSprite("Season_Spring");
            cat.seasonSummer = LoadSprite("Season_Summer");
            cat.seasonAutumn = LoadSprite("Season_Autumn");
            cat.seasonWinter = LoadSprite("Season_Winter");

            cat.woodFrame9Slice = LoadSprite("StardewWoodFrame");
            cat.parchmentFrame9Slice = LoadSprite("StardewParchmentFrame");
            cat.scrollPlaque9Slice = LoadSprite("StardewScrollPlaque");

            EditorUtility.SetDirty(cat);
            return cat;
        }

        private static Sprite LoadSprite(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{OutputArtFolder}/{name}.png");

        private static void BuildModularAndRootPrefabs(StardewHUDSprites catalog)
        {
            var font = Resources.Load<TMP_FontAsset>("GameFontVI") ?? Resources.Load<TMP_FontAsset>("GameFont");
            var whiteFill = AssetDatabase.LoadAssetAtPath<Sprite>("Packages/com.unity.2d.sprite/Editor/ObjectMenuCreation/DefaultAssets/Textures/v2/Square.png");

            // 1. Standalone modular prefabs
            var dtTemp = BuildDateTimeMoneyHierarchy(null, catalog, font);
            var dtPrefab = PrefabUtility.SaveAsPrefabAsset(dtTemp, $"{PrefabsFolder}/DateTimeHUD.prefab");
            UnityEngine.Object.DestroyImmediate(dtTemp);

            var curStandalone = new GameObject("CurrencyHUD", typeof(RectTransform), typeof(CurrencyHUD));
            var curSrt = curStandalone.GetComponent<RectTransform>();
            curSrt.sizeDelta = new Vector2(49 * ClockPixelScale, 8 * ClockPixelScale);
            var curStxt = CreatePixelText("GoldAmount", curSrt, font, "500", 20f, TextAlignmentOptions.MidlineRight, new Color(0.43f, 0.08f, 0.05f, 1f));
            StretchFull(curStxt.rectTransform);
            curStandalone.GetComponent<CurrencyHUD>().ConfigureReferences(curStxt);
            PrefabUtility.SaveAsPrefabAsset(curStandalone, $"{PrefabsFolder}/CurrencyHUD.prefab");
            UnityEngine.Object.DestroyImmediate(curStandalone);

            var energyTemp = BuildVitalBarObject("EnergyBarUI", VitalBarKind.Energy, catalog.energyBarFrame, whiteFill, font);
            var energyPrefab = PrefabUtility.SaveAsPrefabAsset(energyTemp, $"{PrefabsFolder}/EnergyBarUI.prefab");
            UnityEngine.Object.DestroyImmediate(energyTemp);

            var healthTemp = BuildVitalBarObject("HealthBarUI", VitalBarKind.Health, catalog.healthBarFrame, whiteFill, font);
            var healthPrefab = PrefabUtility.SaveAsPrefabAsset(healthTemp, $"{PrefabsFolder}/HealthBarUI.prefab");
            UnityEngine.Object.DestroyImmediate(healthTemp);

            // 2. Persistent Root StardewHUD.prefab (Canvas sortingOrder = 80, ScaleWithScreenSize 1920x1080)
            var root = new GameObject("StardewHUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(StardewHUDController));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 80;
            canvas.pixelPerfect = true;

            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            // TOP-LEFT: Stardew Date/Time/Weather/Season + Currency HUD (replaces removed Player Info panel, sits cleanly above Hotbar at y=-194)
            var dtInstance = (GameObject)PrefabUtility.InstantiatePrefab(dtPrefab, root.transform);
            dtInstance.name = "DateTimeAndCurrencyHUD";
            var dtRt = dtInstance.GetComponent<RectTransform>();
            dtRt.anchorMin = new Vector2(0f, 1f);
            dtRt.anchorMax = new Vector2(0f, 1f);
            dtRt.pivot = new Vector2(0f, 1f);
            dtRt.anchoredPosition = new Vector2(14f, -12f);

            // BOTTOM-RIGHT: Vertical Stardew Health (+, Dungeon only) & Energy (E, always visible)
            var vitalsGo = new GameObject("BottomRightVitals", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            vitalsGo.transform.SetParent(root.transform, false);
            var vrt = vitalsGo.GetComponent<RectTransform>();
            vrt.anchorMin = new Vector2(1f, 0f);
            vrt.anchorMax = new Vector2(1f, 0f);
            vrt.pivot = new Vector2(1f, 0f);
            vrt.anchoredPosition = new Vector2(-22f, 22f);
            vrt.sizeDelta = new Vector2(124f, 56 * VitalPixelScale);

            var hlg = vitalsGo.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 12f;
            hlg.childAlignment = TextAnchor.LowerRight;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            var healthInstance = (GameObject)PrefabUtility.InstantiatePrefab(healthPrefab, vitalsGo.transform);
            healthInstance.name = "HealthBarUI";
            healthInstance.SetActive(false);

            var energyInstance = (GameObject)PrefabUtility.InstantiatePrefab(energyPrefab, vitalsGo.transform);
            energyInstance.name = "EnergyBarUI";

            var ctrl = root.GetComponent<StardewHUDController>();
            ctrl.ConfigureReferences(
                canvas,
                dtInstance.GetComponent<DateTimeHUD>(),
                dtInstance.GetComponent<CurrencyHUD>(),
                energyInstance.GetComponent<VitalBarUI>(),
                healthInstance.GetComponent<VitalBarUI>());

            int uiLayer = LayerMask.NameToLayer("UI");
            foreach (var tr in root.GetComponentsInChildren<Transform>(true))
                tr.gameObject.layer = uiLayer;

            PrefabUtility.SaveAsPrefabAsset(root, RootPrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
        }

        private static GameObject BuildDateTimeMoneyHierarchy(Transform parent, StardewHUDSprites catalog, TMP_FontAsset font)
        {
            // Authentic Stardew Valley DayTimeMoneyBox at crisp 3x pixel scale (216 x 171) with organic silhouette drop shadow.
            // At y = -12, bottom edge sits at y = -183, leaving a clean 11px breathing gap above HotbarPanel (y = -194).
            var go = new GameObject("DateTimeHUD", typeof(RectTransform), typeof(Image), typeof(Button), typeof(DateTimeHUD), typeof(CurrencyHUD));
            if (parent != null) go.transform.SetParent(parent, false);

            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(72 * ClockPixelScale, 57 * ClockPixelScale); // 216 x 171

            var boxImg = go.GetComponent<Image>();
            boxImg.sprite = catalog.dayTimeMoneyBox;
            boxImg.color = Color.white;
            boxImg.raycastTarget = true;

            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0.08f, 0.04f, 0.02f, 0.72f);
            shadow.effectDistance = new Vector2(4f, -4f);

            var brt = rt;

            var btn = go.GetComponent<Button>();
            btn.targetGraphic = boxImg;
            btn.transition = Selectable.Transition.None;

            Color inkBrown = new(0.28f, 0.11f, 0.05f, 1f);
            Color goldCrimson = new(0.45f, 0.08f, 0.05f, 1f);

            // 1. Date label (relX 27..68, relY 5..12)
            var dateTxt = CreatePixelText("DateText", brt, font, "Mon. 1", 18f, TextAlignmentOptions.Center, inkBrown);
            dateTxt.fontStyle = FontStyles.Bold;
            PlaceTopLeft(dateTxt.rectTransform, 27 * ClockPixelScale, 5 * ClockPixelScale, 41 * ClockPixelScale, 8 * ClockPixelScale);

            // 2. Weather Icon (relX 29..41, relY 17..25)
            var weatherImg = CreateIcon("WeatherIcon", brt, catalog.weatherSunny, 29 * ClockPixelScale, 17 * ClockPixelScale, 12 * ClockPixelScale, 8 * ClockPixelScale);

            // 3. Season Icon (relX 53..65, relY 17..25)
            var seasonImg = CreateIcon("SeasonIcon", brt, catalog.seasonSpring, 53 * ClockPixelScale, 17 * ClockPixelScale, 12 * ClockPixelScale, 8 * ClockPixelScale);

            // 4. Time label (relX 27..68, relY 28..35)
            var timeTxt = CreatePixelText("TimeText", brt, font, "6:00 am", 18f, TextAlignmentOptions.Center, inkBrown);
            timeTxt.fontStyle = FontStyles.Bold;
            PlaceTopLeft(timeTxt.rectTransform, 27 * ClockPixelScale, 28 * ClockPixelScale, 41 * ClockPixelScale, 8 * ClockPixelScale);

            // 5. Rotating Clock Hand Arrow (dial pivot relX=22.5, relY=19.5)
            var handGo = new GameObject("ClockHand", typeof(RectTransform), typeof(Image));
            handGo.transform.SetParent(brt, false);
            var handRt = handGo.GetComponent<RectTransform>();
            handRt.anchorMin = new Vector2(0f, 1f);
            handRt.anchorMax = new Vector2(0f, 1f);
            handRt.pivot = new Vector2(0.5f, 0.14f);
            handRt.anchoredPosition = new Vector2(22.5f * ClockPixelScale, -19.5f * ClockPixelScale);
            handRt.sizeDelta = new Vector2(7 * ClockPixelScale, 19 * ClockPixelScale);
            var handImg = handGo.GetComponent<Image>();
            handImg.sprite = catalog.clockHandArrow;
            handImg.raycastTarget = false;

            // 6. Gold / Currency Digits inside hanging G box (relX 15..64, relY 46..54)
            var goldTxt = CreatePixelText("GoldAmountText", brt, font, "500", 19f, TextAlignmentOptions.MidlineRight, goldCrimson);
            goldTxt.fontStyle = FontStyles.Bold;
            goldTxt.characterSpacing = 4f;
            PlaceTopLeft(goldTxt.rectTransform, 15 * ClockPixelScale, 46 * ClockPixelScale, 49 * ClockPixelScale, 8 * ClockPixelScale);

            go.GetComponent<DateTimeHUD>().ConfigureReferences(catalog, dateTxt, timeTxt, weatherImg, seasonImg, handRt, btn);
            go.GetComponent<CurrencyHUD>().ConfigureReferences(goldTxt);
            return go;
        }

        /// <summary>
        /// Updates Assets/Resources/PlayerHUD.prefab directly:
        /// - Hides the legacy left-side "Character information" panel completely (zero leftover background/text)
        /// - Preserves Top-Right Minimap at its exact original position (-18, -18), scale (1,1,1), and mask
        /// - Enhances the Minimap rim warmth & adds a Stardew Valley rolled scroll plaque behind "Current area".
        /// </summary>
        private static void UpdatePlayerHudPrefabLayoutAndTheme(StardewHUDSprites catalog)
        {
            if (!File.Exists(PlayerHudPrefabPath)) return;
            var prefabRoot = PrefabUtility.LoadPrefabContents(PlayerHudPrefabPath);
            try
            {
                // 1. Deactivate old left-side Character Information panel completely
                var charInfo = prefabRoot.transform.Find("Character information");
                if (charInfo != null)
                {
                    charInfo.gameObject.SetActive(false);
                }

                // 2. Keep Minimap rim at Top-Right (-18, -18) and upgrade its outer frame & area banner to Stardew style
                var miniRim = prefabRoot.transform.Find("Minimap rim") as RectTransform;
                if (miniRim != null)
                {
                    miniRim.anchorMin = new Vector2(1f, 1f);
                    miniRim.anchorMax = new Vector2(1f, 1f);
                    miniRim.pivot = new Vector2(1f, 1f);
                    miniRim.anchoredPosition = new Vector2(-18f, -18f);
                    miniRim.localScale = Vector3.one;

                    var rimImg = miniRim.GetComponent<Image>();
                    if (rimImg != null)
                    {
                        // Warm golden-wood Stardew tint on outer circular rim
                        rimImg.color = new Color(1.00f, 0.88f, 0.64f, 1f);
                    }
                    if (miniRim.GetComponent<Shadow>() == null)
                    {
                        var sh = miniRim.gameObject.AddComponent<Shadow>();
                        sh.effectColor = new Color(0.08f, 0.04f, 0.02f, 0.65f);
                        sh.effectDistance = new Vector2(3f, -3f);
                    }

                    // Add Stardew rolled parchment scroll plaque behind "Current area" text
                    var areaLabelTr = miniRim.Find("Current area") as RectTransform;
                    if (areaLabelTr != null)
                    {
                        var plaqueTr = miniRim.Find("StardewAreaPlaque") as RectTransform;
                        if (plaqueTr == null)
                        {
                            var plaqueGo = new GameObject("StardewAreaPlaque", typeof(RectTransform), typeof(Image));
                            plaqueGo.transform.SetParent(miniRim, false);
                            plaqueGo.layer = LayerMask.NameToLayer("UI");
                            plaqueTr = plaqueGo.GetComponent<RectTransform>();
                        }

                        plaqueTr.anchorMin = new Vector2(0.5f, 0f);
                        plaqueTr.anchorMax = new Vector2(0.5f, 0f);
                        plaqueTr.pivot = new Vector2(0.5f, 1f);
                        plaqueTr.anchoredPosition = new Vector2(0f, -6f);
                        plaqueTr.sizeDelta = new Vector2(198f, 44f);

                        var plaqueImg = plaqueTr.GetComponent<Image>();
                        plaqueImg.sprite = catalog.woodFrame9Slice != null ? catalog.woodFrame9Slice : catalog.parchmentFrame9Slice;
                        plaqueImg.type = Image.Type.Sliced;
                        plaqueImg.pixelsPerUnitMultiplier = 3.125f; // exact 2x pixel scale (100/16 / 2)
                        plaqueImg.color = Color.white;
                        plaqueImg.raycastTarget = false;

                        if (plaqueTr.GetComponent<Shadow>() == null)
                        {
                            var psh = plaqueTr.gameObject.AddComponent<Shadow>();
                            psh.effectColor = new Color(0.08f, 0.04f, 0.02f, 0.60f);
                            psh.effectDistance = new Vector2(3f, -3f);
                        }

                        // Ensure Current area text renders cleanly centered inside the cream interior of StardewWoodFrame
                        plaqueTr.SetSiblingIndex(Mathf.Max(0, areaLabelTr.GetSiblingIndex()));
                        areaLabelTr.SetAsLastSibling();
                        areaLabelTr.anchorMin = new Vector2(0.5f, 0f);
                        areaLabelTr.anchorMax = new Vector2(0.5f, 0f);
                        areaLabelTr.pivot = new Vector2(0.5f, 1f);
                        areaLabelTr.anchoredPosition = new Vector2(0f, -14f);
                        areaLabelTr.sizeDelta = new Vector2(174f, 28f);

                        var tmp = areaLabelTr.GetComponent<TMP_Text>();
                        if (tmp != null)
                        {
                            var viFont = Resources.Load<TMP_FontAsset>("GameFontVI");
                            if (viFont != null) tmp.font = viFont;
                            tmp.color = new Color(0.28f, 0.11f, 0.05f, 1f);
                            tmp.fontSize = 17f;
                            tmp.fontStyle = FontStyles.Bold;
                            tmp.alignment = TextAlignmentOptions.Center;
                        }
                    }
                }

                PrefabUtility.SaveAsPrefabAsset(prefabRoot, PlayerHudPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefabRoot);
            }
        }

        private static GameObject BuildVitalBarObject(string name, VitalBarKind kind, Sprite frameSprite, Sprite fillSprite, TMP_FontAsset font)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(VitalBarUI));
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(12 * VitalPixelScale, 56 * VitalPixelScale); // 48 x 224

            var frameImg = go.GetComponent<Image>();
            frameImg.sprite = frameSprite;
            frameImg.raycastTarget = true;

            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0.08f, 0.04f, 0.02f, 0.60f);
            shadow.effectDistance = new Vector2(3f, -3f);

            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(rt, false);
            var frt = fillGo.GetComponent<RectTransform>();
            frt.anchorMin = new Vector2(0f, 0f);
            frt.anchorMax = new Vector2(0f, 0f);
            frt.pivot = new Vector2(0f, 0f);
            frt.anchoredPosition = new Vector2(3 * VitalPixelScale, 2 * VitalPixelScale);
            frt.sizeDelta = new Vector2(6 * VitalPixelScale, 41 * VitalPixelScale);

            var fillImg = fillGo.GetComponent<Image>();
            fillImg.sprite = fillSprite;
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Vertical;
            fillImg.fillOrigin = (int)Image.OriginVertical.Bottom;
            fillImg.fillAmount = 1f;
            fillImg.color = VitalBarUI.EvaluateStardewBarColor(1f);
            fillImg.raycastTarget = false;

            var readout = CreatePixelText("Readout", rt, font, kind == VitalBarKind.Health ? "100/100" : "270/270",
                22f, TextAlignmentOptions.MidlineRight, Color.white);
            readout.fontStyle = FontStyles.Bold;
            readout.outlineColor = new Color(0.10f, 0.05f, 0.03f, 0.95f);
            readout.outlineWidth = 0.25f;
            var rrt = readout.rectTransform;
            rrt.anchorMin = new Vector2(0f, 0f);
            rrt.anchorMax = new Vector2(0f, 0f);
            rrt.pivot = new Vector2(1f, 0.5f);
            rrt.anchoredPosition = new Vector2(-10f, kind == VitalBarKind.Health ? 128f : 72f);
            rrt.sizeDelta = new Vector2(160f, 34f);
            readout.gameObject.SetActive(false);

            go.GetComponent<VitalBarUI>().ConfigureReferences(kind, frameImg, fillImg, readout);
            return go;
        }

        private static Image CreateIcon(string name, Transform parent, Sprite sprite, float x, float yFromTop, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            PlaceTopLeft(go.GetComponent<RectTransform>(), x, yFromTop, w, h);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.raycastTarget = false;
            return img;
        }

        private static TextMeshProUGUI CreatePixelText(string name, Transform parent, TMP_FontAsset font, string text, float size, TextAlignmentOptions align, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.font = font;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.alignment = align;
            tmp.color = color;
            tmp.raycastTarget = false;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            return tmp;
        }

        private static void PlaceTopLeft(RectTransform rt, float x, float yFromTop, float w, float h)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -yFromTop);
            rt.sizeDelta = new Vector2(w, h);
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
