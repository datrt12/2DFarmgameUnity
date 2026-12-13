// ============================================================================
// [CHỨC NĂNG]: Minigame Câu cá Nhịp điệu 4 Làn (Osu!mania)
// [MODULE]:    Assets/Script/Core/Fishing/
// [MÔ TẢ]:     Chạy biểu đồ nốt nhạc 4 làn D–F–J–K, chấm điểm độ chính xác, combo và bắt Rương báu.
// ============================================================================
using System;
using System.Collections.Generic;
using FarmGame.MenuSystem;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FarmGame.Fishing
{
    public readonly struct FishingMinigameResult
    {
        public readonly bool Caught;
        public readonly bool Perfect;
        public readonly bool TreasureCaptured;

        public FishingMinigameResult(bool caught, bool perfect, bool treasureCaptured)
        {
            Caught = caught;
            Perfect = perfect;
            TreasureCaptured = treasureCaptured;
        }
    }

    public enum ManiaJudgement
    {
        None = 0,
        Max = 1,
        Hit300 = 2,
        Hit200 = 3,
        Hit100 = 4,
        Hit50 = 5,
        Miss = 6
    }

    /// <summary>
    /// Osu!mania 4K (D / F / J / K) Fishing Minigame Engine & UI:
    /// - Uses extracted VASD 4K skin (purple D/K outer, silver F/J inner, yellow LN head + sliced gray body, circular receptors, score digits, judgement pills)
    /// - Slices random 15-20s high-energy beatmap segments (around PreviewTime / active phrases) with 1.8s lead-in prep time
    /// - Synchronizes notes via AudioSettings.dspTime with soft-hitnormal hitsound feedback
    /// - Side panels show hooked fish tier, song info, accuracy, Treasure Chest gauge, and vertical Catch Progress bar
    /// - Preserves Cast Charge Bar and Result Plaque for PlayerFishingController
    /// </summary>
    public sealed class FishingMinigameUI : MonoBehaviour
    {
        private const int LaneCount = 4;
        private const float LeadInSeconds = 1.8f;
        private const float StageWidth = 312f;
        private const float StageHeight = 540f;
        private const float LaneWidth = 72f;
        private const float LaneSpacing = 4f;
        private const float NoteDiameter = 64f;
        private const float ReceptorYFromBottom = 74f;
        private const int NotePoolSize = 96;

        private static readonly string[] LaneKeyLabels = { "D", "F", "J", "K" };

        private sealed class ActiveNote
        {
            public int lane;
            public float timeSec;
            public float endTimeSec;
            public bool isHold;
            public bool headJudged;
            public bool holding;
            public bool completed;
            public bool missed;
        }

        private sealed class NoteVisualSlot
        {
            public RectTransform root;
            public RectTransform bodyRect;
            public Image bodyImage;
            public RectTransform headRect;
            public Image headImage;
        }

        private Canvas canvas;
        private RectTransform rootRect;

        // Audio
        private AudioSource musicSource;
        private AudioSource sfxSource;

        // Minigame Panel
        private RectTransform minigameRoot;
        private RectTransform playfieldRect;
        private RectTransform noteLayerRect;
        private readonly Image[] receptorImages = new Image[LaneCount];
        private readonly RectTransform[] receptorRects = new RectTransform[LaneCount];
        private readonly TMP_Text[] receptorKeyTexts = new TMP_Text[LaneCount];
        private readonly Image[] laneBeamImages = new Image[LaneCount];
        private readonly float[] receptorPulse = new float[LaneCount];
        private readonly bool[] laneHeldState = new bool[LaneCount];
        private readonly Key[] laneKeys = { Key.D, Key.F, Key.J, Key.K };
        private TMP_Text bottomHintText;

        // Pooled Note Visuals
        private readonly List<NoteVisualSlot> notePool = new(NotePoolSize);

        // Combo Digits & Judgement
        private RectTransform comboContainer;
        private readonly Image[] comboDigitImages = new Image[4];
        private TMP_Text comboFallbackText;
        private float comboPopTimer;

        private RectTransform judgeRoot;
        private Image judgeSpriteImage;
        private TMP_Text judgeLabelText;
        private float judgeAnimTimer;

        private RectTransform bannerRoot;
        private TMP_Text bannerText;

        // Left Info Card (Fish + Song + Accuracy + Treasure)
        private Image leftFishIconImage;
        private TMP_Text leftFishTierText;
        private TMP_Text leftSongTitleText;
        private TMP_Text leftSongDiffText;
        private TMP_Text leftAccuracyText;
        private TMP_Text leftSpeedText;
        private RectTransform leftTreasureRoot;
        private Image leftTreasureIcon;
        private Image leftTreasureFill;
        private TMP_Text leftTreasureLabel;

        // Right Vertical Catch Progress Bar
        private RectTransform progressFillRect;
        private Image progressFillImage;
        private RectTransform progressFishMarkerRect;
        private Image progressFishMarkerImage;
        private TMP_Text progressPercentText;

        // Cast Power Bar (kept compatible with PlayerFishingController)
        private RectTransform chargeRoot;
        private Image chargeFillImage;
        private TMP_Text chargeLabel;

        // Result / Toast Plaque (kept compatible with PlayerFishingController)
        private RectTransform resultRoot;
        private Image resultIconImage;
        private TMP_Text resultTitleText;
        private TMP_Text resultDetailText;
        private float resultHideAt;

        // Active minigame state
        public bool IsRunning { get; private set; }
        public float Progress { get; private set; }
        public int Combo { get; private set; }
        public int MaxCombo { get; private set; }
        public int HitCount { get; private set; }
        public int MissCount { get; private set; }
        public float Accuracy { get; private set; } = 1f;
        public bool HasTreasure { get; private set; }
        public float TreasureProgress { get; private set; }
        public bool TreasureCaptured { get; private set; }
        public ManiaChartEntry CurrentChart { get; private set; }
        public float SegmentStartSec { get; private set; }
        public float SegmentEndSec { get; private set; }
        public float CurrentSongTime { get; private set; }
        public int ActiveNoteCount => activeNotes.Count;
        public bool IsMusicPlaying => musicSource != null && musicSource.isPlaying;
        public AudioClip ActiveMusicClip => musicSource != null ? musicSource.clip : null;
        public float ScrollSpeed { get; set; } = 680f; // pixels/sec on 540px playfield (~0.68s approach)

        private FishingDatabase activeDb;
        private FishingManiaDatabase maniaDb;
        private FishEntry activeFish;
        private Action<FishingMinigameResult> onCompleted;
        private readonly List<ActiveNote> activeNotes = new();

        private float speedMultiplier = 1f;
        private float hitWindowScale = 1f;
        private float missDrainPerNote = 0.05f;
        private float baseGainPerNote = 0.025f;
        private float accuracyWeightSum;
        private int totalJudgedEvents;

        private bool audioStarted;
        private bool audioSyncedWithDsp;
        private double dspEpoch;
        private double smoothSongTime;
        private double lastDspTime;
        private double unscaledSinceDspTick;
        private float musicTargetVolume = 0.55f;
        private bool manualStepMode;

        // Cached UI text states to prevent per-frame TMP mesh rebuilds
        private int lastShownAccTenths = -1;
        private int lastShownProgressPct = -1;
        private int lastShownCombo = -1;
        private int lastShownPrepTenths = int.MinValue;

        // Pre-allocated input buffers
        private readonly bool[] stepPressedBuf = new bool[LaneCount];
        private readonly bool[] stepHeldBuf = new bool[LaneCount];

        public void Initialize(FishingDatabase db)
        {
            activeDb = db;
            maniaDb = db != null && db.maniaDatabase != null
                ? db.maniaDatabase
                : FishingManiaDatabase.LoadDefault();

            EnsureAudioSources();

            if (canvas != null)
            {
                ApplySprites();
                RefreshKeybindings();
                return;
            }

            var go = new GameObject("FishingMinigameCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(transform, false);
            canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 220;

            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;

            rootRect = go.GetComponent<RectTransform>();

            BuildManiaPanel();
            BuildChargeBar();
            BuildResultPlaque();

            ApplySprites();
            RefreshKeybindings();
            HideMinigame();
            HideChargeBar();
            if (resultRoot != null) resultRoot.gameObject.SetActive(false);
        }

        // [Kích hoạt] Đăng ký lắng nghe sự kiện hệ thống
        private void OnEnable()
        {
            SettingsManager.OnSettingsApplied += HandleSettingsApplied;
        }

        // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
        private void OnDisable()
        {
            SettingsManager.OnSettingsApplied -= HandleSettingsApplied;
        }

        private void HandleSettingsApplied(SettingsData _)
        {
            RefreshKeybindings();
            EnsureAudioSources();
        }

        public void RefreshKeybindings()
        {
            for (int i = 0; i < LaneCount; i++)
            {
                laneKeys[i] = SettingsManager.GetManiaKey(i);
                if (receptorKeyTexts[i] != null)
                    receptorKeyTexts[i].text = KeybindingUtils.FormatKeyLabel(laneKeys[i]);
            }

            if (bottomHintText != null)
            {
                string k0 = KeybindingUtils.FormatKeyLabel(laneKeys[0]);
                string k1 = KeybindingUtils.FormatKeyLabel(laneKeys[1]);
                string k2 = KeybindingUtils.FormatKeyLabel(laneKeys[2]);
                string k3 = KeybindingUtils.FormatKeyLabel(laneKeys[3]);
                bottomHintText.text = $"Bấm [{k0}] [{k1}] [{k2}] [{k3}] đúng nhịp  •  [ - / + ] Tốc độ  •  [ESC] Hủy";
            }
        }

        public Key GetBoundLaneKey(int lane) => laneKeys[Mathf.Clamp(lane, 0, LaneCount - 1)];

        private void EnsureAudioSources()
        {
            var sm = Application.isPlaying
                ? FarmGame.MenuSystem.SettingsManager.EnsureInstance()
                : FarmGame.MenuSystem.SettingsManager.Instance;
            if (musicSource == null)
            {
                var mGo = new GameObject("FishingManiaMusic");
                mGo.transform.SetParent(transform, false);
                musicSource = mGo.AddComponent<AudioSource>();
                musicSource.playOnAwake = false;
                musicSource.loop = false;
                musicSource.spatialBlend = 0f;
                musicSource.priority = 0;
                musicSource.volume = 0f;
            }
            if (musicSource.outputAudioMixerGroup == null && sm != null)
                musicSource.outputAudioMixerGroup = sm.FindMixerGroup("Music");

            if (sfxSource == null)
            {
                var sGo = new GameObject("FishingManiaSFX");
                sGo.transform.SetParent(transform, false);
                sfxSource = sGo.AddComponent<AudioSource>();
                sfxSource.playOnAwake = false;
                sfxSource.loop = false;
                sfxSource.spatialBlend = 0f;
                sfxSource.priority = 16;
                sfxSource.volume = 1f;
            }
            if (sfxSource.outputAudioMixerGroup == null && sm != null)
                sfxSource.outputAudioMixerGroup = sm.FindMixerGroup("SFX");
        }

        private void BuildManiaPanel()
        {
            // Container holding [Left Info Card] [Center 4K Stage] [Right Progress Bar]
            minigameRoot = CreateRect("ManiaMinigameRoot", rootRect, new Vector2(640f, 592f));
            minigameRoot.anchorMin = minigameRoot.anchorMax = new Vector2(0.5f, 0.5f);
            minigameRoot.anchoredPosition = new Vector2(0f, 16f);

            // ------------------------------------------------------------------
            // 1. CENTER 4K PLAYFIELD
            // ------------------------------------------------------------------
            var stageBorder = CreateImage("StageBorder", minigameRoot, new Vector2(StageWidth + 8f, StageHeight + 8f), new Color(0.72f, 0.78f, 0.92f, 0.30f));
            stageBorder.rectTransform.anchoredPosition = new Vector2(36f, 12f);

            var stageBg = CreateImage("StageBg", stageBorder.rectTransform, new Vector2(StageWidth, StageHeight), new Color(0.03f, 0.04f, 0.07f, 0.90f));
            playfieldRect = stageBg.rectTransform;

            // Subtle lane backgrounds & dividers + press beams
            float totalLanesW = LaneCount * LaneWidth + (LaneCount - 1) * LaneSpacing;
            float startX = -totalLanesW * 0.5f + LaneWidth * 0.5f;

            for (int i = 0; i < LaneCount; i++)
            {
                float lx = startX + i * (LaneWidth + LaneSpacing);
                Color laneTint = (i == 0 || i == 3)
                    ? new Color(0.11f, 0.05f, 0.16f, 0.28f)
                    : new Color(0.08f, 0.09f, 0.12f, 0.24f);
                var laneBg = CreateImage($"LaneBg_{i}", playfieldRect, new Vector2(LaneWidth, StageHeight), laneTint);
                laneBg.rectTransform.anchoredPosition = new Vector2(lx, 0f);

                // Vertical press light beam
                Color beamCol = (i == 0 || i == 3)
                    ? new Color(0.68f, 0.34f, 1f, 0f)
                    : new Color(0.86f, 0.90f, 1f, 0f);
                var beam = CreateImage($"LaneBeam_{i}", playfieldRect, new Vector2(LaneWidth - 4f, StageHeight * 0.65f), beamCol);
                beam.rectTransform.anchorMin = beam.rectTransform.anchorMax = new Vector2(0.5f, 0f);
                beam.rectTransform.pivot = new Vector2(0.5f, 0f);
                beam.rectTransform.anchoredPosition = new Vector2(lx, ReceptorYFromBottom);
                laneBeamImages[i] = beam;

                if (i < LaneCount - 1)
                {
                    var div = CreateImage($"LaneDiv_{i}", playfieldRect, new Vector2(1.5f, StageHeight), new Color(1f, 1f, 1f, 0.08f));
                    div.rectTransform.anchoredPosition = new Vector2(lx + (LaneWidth + LaneSpacing) * 0.5f, 0f);
                }
            }

            // Subtle horizontal hit-line guide across receptor center
            var hitLine = CreateImage("HitLine", playfieldRect, new Vector2(StageWidth - 8f, 2f), new Color(1f, 1f, 1f, 0.18f));
            hitLine.rectTransform.anchorMin = hitLine.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            hitLine.rectTransform.anchoredPosition = new Vector2(0f, ReceptorYFromBottom);

            // 4 Circular Receptors (KeysUnderNotes = 1, drawn beneath notes)
            for (int i = 0; i < LaneCount; i++)
            {
                float lx = startX + i * (LaneWidth + LaneSpacing);
                var recImg = CreateImage($"Receptor_{LaneKeyLabels[i]}", playfieldRect, new Vector2(NoteDiameter + 4f, NoteDiameter + 4f), Color.white);
                var rt = recImg.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
                rt.anchoredPosition = new Vector2(lx, ReceptorYFromBottom);
                recImg.preserveAspect = true;
                receptorImages[i] = recImg;
                receptorRects[i] = rt;

                // Subtle D F J K key label centered inside receptor
                var keyLbl = CreateLabel(rt, new Vector2(54f, 36f), 20f, new Color(1f, 1f, 1f, 0.58f));
                keyLbl.fontStyle = FontStyles.Bold;
                keyLbl.text = LaneKeyLabels[i];
                receptorKeyTexts[i] = keyLbl;
            }

            // Clipped Note Layer on its own nested Canvas so high-FPS note scrolling never rebuilds static UI/text!
            var noteLayerGo = new GameObject("NoteLayer", typeof(RectTransform), typeof(Canvas), typeof(RectMask2D));
            noteLayerGo.transform.SetParent(playfieldRect, false);
            var noteCanvas = noteLayerGo.GetComponent<Canvas>();
            noteCanvas.overrideSorting = false;
            noteLayerRect = noteLayerGo.GetComponent<RectTransform>();
            noteLayerRect.anchorMin = Vector2.zero;
            noteLayerRect.anchorMax = Vector2.one;
            noteLayerRect.offsetMin = Vector2.zero;
            noteLayerRect.offsetMax = Vector2.zero;

            // Pre-allocate Note Visual Pool (0 GC during play)
            notePool.Clear();
            for (int i = 0; i < NotePoolSize; i++)
            {
                var slotRoot = CreateRect($"Note_{i}", noteLayerRect, new Vector2(NoteDiameter, NoteDiameter));
                slotRoot.anchorMin = slotRoot.anchorMax = new Vector2(0.5f, 0f);

                // LN Body behind Head
                var bodyImg = CreateImage("Body", slotRoot, new Vector2(NoteDiameter * 0.86f, 0f), Color.white);
                bodyImg.rectTransform.anchorMin = bodyImg.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                bodyImg.rectTransform.pivot = new Vector2(0.5f, 0f);
                bodyImg.rectTransform.anchoredPosition = Vector2.zero;
                bodyImg.type = Image.Type.Sliced;

                // Note Head circle
                var headImg = CreateImage("Head", slotRoot, new Vector2(NoteDiameter, NoteDiameter), Color.white);
                headImg.rectTransform.anchorMin = headImg.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                headImg.rectTransform.anchoredPosition = Vector2.zero;
                headImg.preserveAspect = true;

                slotRoot.gameObject.SetActive(false);
                notePool.Add(new NoteVisualSlot
                {
                    root = slotRoot,
                    bodyRect = bodyImg.rectTransform,
                    bodyImage = bodyImg,
                    headRect = headImg.rectTransform,
                    headImage = headImg
                });
            }

            // Combo Counter (sprite digits from VASD score-0@2x..9@2x)
            comboContainer = CreateRect("ComboCounter", playfieldRect, new Vector2(180f, 52f));
            comboContainer.anchorMin = comboContainer.anchorMax = new Vector2(0.5f, 0.62f);
            comboContainer.anchoredPosition = Vector2.zero;

            for (int i = 0; i < comboDigitImages.Length; i++)
            {
                var dImg = CreateImage($"Digit_{i}", comboContainer, new Vector2(30f, 44f), Color.white);
                dImg.preserveAspect = true;
                dImg.gameObject.SetActive(false);
                comboDigitImages[i] = dImg;
            }

            comboFallbackText = CreateLabel(comboContainer, new Vector2(160f, 48f), 34f, Color.white);
            comboFallbackText.fontStyle = FontStyles.Bold;
            comboFallbackText.gameObject.SetActive(false);

            // Judgement Display (VASD skin glow pill + crisp judgement text)
            judgeRoot = CreateRect("JudgementDisplay", playfieldRect, new Vector2(220f, 64f));
            judgeRoot.anchorMin = judgeRoot.anchorMax = new Vector2(0.5f, 0.44f);
            judgeRoot.anchoredPosition = Vector2.zero;

            judgeSpriteImage = CreateImage("JudgeSprite", judgeRoot, new Vector2(110f, 38f), Color.white);
            judgeSpriteImage.rectTransform.anchoredPosition = new Vector2(0f, -14f);
            judgeSpriteImage.preserveAspect = true;

            judgeLabelText = CreateLabel(judgeRoot, new Vector2(210f, 34f), 26f, Color.white);
            judgeLabelText.fontStyle = FontStyles.Bold;
            judgeLabelText.rectTransform.anchoredPosition = new Vector2(0f, 10f);
            judgeRoot.gameObject.SetActive(false);

            // Lead-in Prep Banner
            bannerRoot = CreateRect("PrepBanner", playfieldRect, new Vector2(260f, 44f));
            bannerRoot.anchorMin = bannerRoot.anchorMax = new Vector2(0.5f, 0.56f);
            CreateImage("Bg", bannerRoot, new Vector2(260f, 44f), new Color(0.05f, 0.07f, 0.12f, 0.85f));
            bannerText = CreateLabel(bannerRoot, new Vector2(250f, 36f), 20f, new Color(1f, 0.92f, 0.55f));
            bannerText.fontStyle = FontStyles.Bold;
            bannerRoot.gameObject.SetActive(false);

            // ------------------------------------------------------------------
            // 2. LEFT INFO CARD (minimalist dark frame replacing Murder Drones)
            // ------------------------------------------------------------------
            var leftCard = CreateImage("LeftInfoCard", minigameRoot, new Vector2(182f, 420f), new Color(0.05f, 0.06f, 0.10f, 0.88f));
            leftCard.rectTransform.anchoredPosition = new Vector2(-222f, 12f);

            var leftAccent = CreateImage("TopAccent", leftCard.rectTransform, new Vector2(182f, 4f), new Color(0.62f, 0.34f, 0.96f, 0.92f));
            leftAccent.rectTransform.anchorMin = leftAccent.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            leftAccent.rectTransform.anchoredPosition = new Vector2(0f, -2f);

            // Fish Icon & Tier
            var fishSlot = CreateImage("FishBadgeBg", leftCard.rectTransform, new Vector2(64f, 64f), new Color(0.12f, 0.16f, 0.24f, 0.95f));
            fishSlot.rectTransform.anchoredPosition = new Vector2(0f, 152f);
            leftFishIconImage = CreateImage("FishIcon", fishSlot.rectTransform, new Vector2(46f, 46f), Color.white);
            leftFishIconImage.preserveAspect = true;

            leftFishTierText = CreateLabel(leftCard.rectTransform, new Vector2(166f, 38f), 14f, new Color(0.95f, 0.90f, 0.68f));
            leftFishTierText.fontStyle = FontStyles.Bold;
            leftFishTierText.rectTransform.anchoredPosition = new Vector2(0f, 94f);

            // Divider
            var div1 = CreateImage("Div1", leftCard.rectTransform, new Vector2(150f, 1.5f), new Color(1f, 1f, 1f, 0.12f));
            div1.rectTransform.anchoredPosition = new Vector2(0f, 64f);

            // Song Title & Diff
            var songHeader = CreateLabel(leftCard.rectTransform, new Vector2(162f, 18f), 11f, new Color(0.65f, 0.72f, 0.85f));
            songHeader.text = "NHẠC ĐANG CHƠI";
            songHeader.rectTransform.anchoredPosition = new Vector2(0f, 46f);

            leftSongTitleText = CreateLabel(leftCard.rectTransform, new Vector2(164f, 40f), 13f, Color.white);
            leftSongTitleText.fontStyle = FontStyles.Bold;
            leftSongTitleText.textWrappingMode = TextWrappingModes.Normal;
            leftSongTitleText.overflowMode = TextOverflowModes.Ellipsis;
            leftSongTitleText.rectTransform.anchoredPosition = new Vector2(0f, 14f);

            leftSongDiffText = CreateLabel(leftCard.rectTransform, new Vector2(164f, 22f), 11.5f, new Color(0.74f, 0.86f, 1f));
            leftSongDiffText.overflowMode = TextOverflowModes.Ellipsis;
            leftSongDiffText.rectTransform.anchoredPosition = new Vector2(0f, -18f);

            var div2 = CreateImage("Div2", leftCard.rectTransform, new Vector2(150f, 1.5f), new Color(1f, 1f, 1f, 0.12f));
            div2.rectTransform.anchoredPosition = new Vector2(0f, -38f);

            // Accuracy & Scroll Speed
            leftAccuracyText = CreateLabel(leftCard.rectTransform, new Vector2(164f, 32f), 18f, new Color(0.45f, 0.96f, 0.68f));
            leftAccuracyText.fontStyle = FontStyles.Bold;
            leftAccuracyText.rectTransform.anchoredPosition = new Vector2(0f, -64f);
            leftAccuracyText.text = "100.0%";

            leftSpeedText = CreateLabel(leftCard.rectTransform, new Vector2(164f, 22f), 11.5f, new Color(0.75f, 0.80f, 0.88f));
            leftSpeedText.rectTransform.anchoredPosition = new Vector2(0f, -92f);

            // Optional Treasure Gauge inside Left Card
            leftTreasureRoot = CreateRect("TreasureBox", leftCard.rectTransform, new Vector2(162f, 76f));
            leftTreasureRoot.anchoredPosition = new Vector2(0f, -152f);
            CreateImage("Bg", leftTreasureRoot, new Vector2(162f, 76f), new Color(0.18f, 0.14f, 0.05f, 0.85f));
            leftTreasureIcon = CreateImage("Icon", leftTreasureRoot, new Vector2(30f, 34f), Color.white);
            leftTreasureIcon.preserveAspect = true;
            leftTreasureIcon.rectTransform.anchoredPosition = new Vector2(-54f, 6f);
            leftTreasureLabel = CreateLabel(leftTreasureRoot, new Vector2(106f, 24f), 12f, new Color(1f, 0.88f, 0.42f));
            leftTreasureLabel.fontStyle = FontStyles.Bold;
            leftTreasureLabel.alignment = TextAlignmentOptions.MidlineLeft;
            leftTreasureLabel.rectTransform.anchoredPosition = new Vector2(20f, 10f);
            leftTreasureLabel.text = "Rương báu";

            var tTrack = CreateImage("Track", leftTreasureRoot, new Vector2(142f, 10f), new Color(0.08f, 0.06f, 0.03f, 0.95f));
            tTrack.rectTransform.anchoredPosition = new Vector2(0f, -20f);
            leftTreasureFill = CreateImage("Fill", tTrack.rectTransform, Vector2.zero, new Color(1f, 0.82f, 0.20f, 1f));
            leftTreasureFill.rectTransform.anchorMin = Vector2.zero;
            leftTreasureFill.rectTransform.anchorMax = new Vector2(0f, 1f);
            leftTreasureFill.rectTransform.offsetMin = Vector2.zero;
            leftTreasureFill.rectTransform.offsetMax = Vector2.zero;
            leftTreasureRoot.gameObject.SetActive(false);

            // ------------------------------------------------------------------
            // 3. RIGHT VERTICAL CATCH PROGRESS BAR (minimalist fishing gauge)
            // ------------------------------------------------------------------
            var rightCard = CreateImage("CatchProgressCard", minigameRoot, new Vector2(56f, 490f), new Color(0.05f, 0.06f, 0.10f, 0.90f));
            rightCard.rectTransform.anchoredPosition = new Vector2(236f, 12f);

            var progTrack = CreateImage("Track", rightCard.rectTransform, new Vector2(24f, 416f), new Color(0.12f, 0.14f, 0.20f, 1f));
            progTrack.rectTransform.anchoredPosition = new Vector2(0f, 12f);

            progressFillImage = CreateImage("Fill", progTrack.rectTransform, Vector2.zero, new Color(0.28f, 0.90f, 0.34f, 1f));
            progressFillRect = progressFillImage.rectTransform;
            progressFillRect.anchorMin = Vector2.zero;
            progressFillRect.anchorMax = new Vector2(1f, 0.36f);
            progressFillRect.offsetMin = Vector2.zero;
            progressFillRect.offsetMax = Vector2.zero;

            // Mini fish marker riding the top edge of Catch Progress bar
            progressFishMarkerImage = CreateImage("FishMarker", progTrack.rectTransform, new Vector2(34f, 34f), Color.white);
            progressFishMarkerImage.preserveAspect = true;
            progressFishMarkerRect = progressFishMarkerImage.rectTransform;
            progressFishMarkerRect.anchorMin = progressFishMarkerRect.anchorMax = new Vector2(0.5f, 0.36f);
            progressFishMarkerRect.anchoredPosition = Vector2.zero;

            progressPercentText = CreateLabel(rightCard.rectTransform, new Vector2(52f, 24f), 12f, Color.white);
            progressPercentText.fontStyle = FontStyles.Bold;
            progressPercentText.rectTransform.anchoredPosition = new Vector2(0f, -218f);
            progressPercentText.text = "36%";

            // ------------------------------------------------------------------
            // 4. BOTTOM CONTROL HINT STRIP
            // ------------------------------------------------------------------
            var hintBg = CreateImage("HintBg", minigameRoot, new Vector2(490f, 28f), new Color(0.05f, 0.06f, 0.10f, 0.86f));
            hintBg.rectTransform.anchoredPosition = new Vector2(16f, -276f);
            bottomHintText = CreateLabel(hintBg.rectTransform, new Vector2(478f, 24f), 12.5f, new Color(0.90f, 0.93f, 0.98f));
            bottomHintText.text = "Bấm [D] [F] [J] [K] đúng nhịp  •  [ - / + ] Tốc độ  •  [ESC] Hủy";
        }

        private void BuildChargeBar()
        {
            chargeRoot = CreateRect("CastChargeBar", rootRect, new Vector2(180f, 40f));
            chargeRoot.anchorMin = chargeRoot.anchorMax = new Vector2(0.5f, 0.5f);
            chargeRoot.anchoredPosition = new Vector2(0f, 92f);

            CreateImage("Bg", chargeRoot, new Vector2(180f, 40f), new Color(0.12f, 0.08f, 0.05f, 0.88f));
            chargeLabel = CreateLabel(chargeRoot, new Vector2(170f, 18f), 12f, new Color(1f, 0.94f, 0.72f));
            chargeLabel.rectTransform.anchoredPosition = new Vector2(0f, 9f);
            chargeLabel.text = "LỰC QUĂNG CẦN";

            var track = CreateImage("Track", chargeRoot, new Vector2(158f, 10f), new Color(0.22f, 0.16f, 0.12f, 1f));
            track.rectTransform.anchoredPosition = new Vector2(0f, -9f);

            chargeFillImage = CreateImage("Fill", track.rectTransform, Vector2.zero, new Color(0.32f, 0.88f, 0.35f, 1f));
            chargeFillImage.rectTransform.anchorMin = Vector2.zero;
            chargeFillImage.rectTransform.anchorMax = new Vector2(0f, 1f);
            chargeFillImage.rectTransform.offsetMin = Vector2.zero;
            chargeFillImage.rectTransform.offsetMax = Vector2.zero;
        }

        private void BuildResultPlaque()
        {
            resultRoot = CreateRect("FishingResultPlaque", rootRect, new Vector2(410f, 78f));
            resultRoot.anchorMin = resultRoot.anchorMax = new Vector2(0.5f, 0f);
            resultRoot.anchoredPosition = new Vector2(0f, 134f);

            CreateImage("Border", resultRoot, new Vector2(410f, 78f), new Color(0.36f, 0.22f, 0.10f, 0.96f));
            CreateImage("Inner", resultRoot, new Vector2(400f, 68f), new Color(0.95f, 0.87f, 0.70f, 0.98f));

            var iconSlot = CreateImage("IconSlot", resultRoot, new Vector2(52f, 52f), new Color(0.76f, 0.64f, 0.45f, 0.65f));
            iconSlot.rectTransform.anchoredPosition = new Vector2(-164f, 0f);

            resultIconImage = CreateImage("FishSprite", iconSlot.rectTransform, new Vector2(44f, 44f), Color.white);
            resultIconImage.preserveAspect = true;

            resultTitleText = CreateLabel(resultRoot, new Vector2(318f, 28f), 17f, new Color(0.22f, 0.12f, 0.05f));
            resultTitleText.alignment = TextAlignmentOptions.MidlineLeft;
            resultTitleText.fontStyle = FontStyles.Bold;
            resultTitleText.rectTransform.anchoredPosition = new Vector2(28f, 13f);

            resultDetailText = CreateLabel(resultRoot, new Vector2(318f, 26f), 13.5f, new Color(0.35f, 0.22f, 0.10f));
            resultDetailText.alignment = TextAlignmentOptions.MidlineLeft;
            resultDetailText.rectTransform.anchoredPosition = new Vector2(28f, -14f);
        }

        private void ApplySprites()
        {
            for (int i = 0; i < LaneCount; i++)
            {
                if (receptorImages[i] != null && maniaDb != null && maniaDb.receptorIdle != null)
                    receptorImages[i].sprite = maniaDb.receptorIdle;
            }

            if (leftTreasureIcon != null && activeDb != null && activeDb.treasureChestSprite != null)
                leftTreasureIcon.sprite = activeDb.treasureChestSprite;

            for (int i = 0; i < notePool.Count; i++)
            {
                if (maniaDb != null && maniaDb.noteHoldBody != null)
                    notePool[i].bodyImage.sprite = maniaDb.noteHoldBody;
            }
        }

        public void ShowChargeBar(float normalizedPower)
        {
            if (chargeRoot == null) return;
            chargeRoot.gameObject.SetActive(true);
            float p = Mathf.Clamp01(normalizedPower);
            if (chargeFillImage != null)
            {
                chargeFillImage.rectTransform.anchorMax = new Vector2(p, 1f);
                chargeFillImage.color = Color.Lerp(new Color(0.95f, 0.78f, 0.22f), new Color(0.25f, 0.92f, 0.36f), p);
            }
        }

        public void HideChargeBar()
        {
            if (chargeRoot != null) chargeRoot.gameObject.SetActive(false);
        }

        public void ShowResultPlaque(Sprite icon, string title, string detail, float duration = 3.2f)
        {
            if (resultRoot == null) return;
            resultRoot.gameObject.SetActive(true);
            if (resultIconImage != null)
            {
                resultIconImage.sprite = icon;
                resultIconImage.enabled = icon != null;
            }
            if (resultTitleText != null) resultTitleText.text = title ?? "";
            if (resultDetailText != null) resultDetailText.text = detail ?? "";
            resultHideAt = Time.unscaledTime + Mathf.Max(0.8f, duration);
        }

        public void StartMinigame(
            FishingDatabase db,
            FishEntry fish,
            int fishingLevel,
            float fishingSpeedMult,
            bool spawnTreasure,
            Action<FishingMinigameResult> completedCallback)
        {
            StartMinigameInternal(db, fish, fishingLevel, fishingSpeedMult, spawnTreasure, completedCallback, null, null);
        }

        /// <summary>Deterministic overload used by automated EditMode/PlayMode verification tests.</summary>
        public void StartMinigameDeterministic(
            FishingDatabase db,
            FishEntry fish,
            int fishingLevel,
            float fishingSpeedMult,
            bool spawnTreasure,
            Action<FishingMinigameResult> completedCallback,
            int chartSeed,
            int segmentSeed)
        {
            StartMinigameInternal(db, fish, fishingLevel, fishingSpeedMult, spawnTreasure, completedCallback, chartSeed, segmentSeed);
        }

        private void StartMinigameInternal(
            FishingDatabase db,
            FishEntry fish,
            int fishingLevel,
            float fishingSpeedMult,
            bool spawnTreasure,
            Action<FishingMinigameResult> completedCallback,
            int? chartSeed,
            int? segmentSeed)
        {
            Initialize(db);
            activeFish = fish;
            onCompleted = completedCallback;
            speedMultiplier = Mathf.Max(0.5f, fishingSpeedMult);
            manualStepMode = chartSeed.HasValue;

            // Fishing Level makes hit windows slightly kinder (1.0 -> 1.18) and softens miss penalty
            hitWindowScale = Mathf.Clamp(1f + fishingLevel * 0.018f, 1f, 1.18f);  // Mở rộng cửa sổ bấm chuẩn theo cấp kỹ năng Fishing
            float levelDrainMult = Mathf.Clamp(1f - fishingLevel * 0.022f, 0.78f, 1f);

            // Pick matching beatmap chart & slice a random 15-20s high-energy segment
            CurrentChart = maniaDb != null ? maniaDb.PickChartForFish(fish, chartSeed) : null;  // Chọn bản nhạc Osu!mania 4K có độ khó tương ứng loài cá
            float diffNorm = fish != null ? Mathf.Clamp01((fish.difficulty - 10f) / 85f) : 0.3f;
            float desiredLen = segmentSeed.HasValue
                ? Mathf.Lerp(15.5f, 19.5f, diffNorm)
                : UnityEngine.Random.Range(Mathf.Lerp(15f, 17f, diffNorm), Mathf.Lerp(17.5f, 20f, diffNorm));

            activeNotes.Clear();
            if (CurrentChart != null && CurrentChart.SelectExcitingSegment(desiredLen, out float sStart, out float sEnd, out var segNotes, segmentSeed))
            {
                SegmentStartSec = sStart;
                SegmentEndSec = sEnd;
                for (int i = 0; i < segNotes.Count; i++)
                {
                    var n = segNotes[i];
                    activeNotes.Add(new ActiveNote
                    {
                        lane = n.lane,
                        timeSec = n.timeSec,
                        endTimeSec = n.endTimeSec,
                        isHold = n.IsHold
                    });
                }
            }
            else
            {
                // Safety procedural fallback so minigame can NEVER fail even if beatmap DB is empty
                SegmentStartSec = 0f;
                SegmentEndSec = 16f;
                float step = Mathf.Lerp(0.45f, 0.16f, diffNorm);
                int lane = 0;
                for (float t = 0.2f; t < SegmentEndSec - 0.3f; t += step)
                {
                    activeNotes.Add(new ActiveNote { lane = lane, timeSec = t, endTimeSec = t, isHold = false });
                    lane = (lane + 1) & 3;
                }
            }

            // Dynamically calibrate catch gain & miss drain to segment note count
            int noteTotal = Mathf.Max(12, activeNotes.Count);
            baseGainPerNote = Mathf.Clamp((0.80f / noteTotal) * speedMultiplier, 0.0075f, 0.055f);
            missDrainPerNote = Mathf.Clamp(0.58f / Mathf.Sqrt(noteTotal), 0.022f, 0.072f)
                               * Mathf.Lerp(0.85f, 1.20f, diffNorm)
                               * levelDrainMult;

            // Reset gameplay counters
            Progress = 0.36f;
            Combo = 0;
            MaxCombo = 0;
            HitCount = 0;
            MissCount = 0;
            Accuracy = 1f;
            accuracyWeightSum = 0f;
            totalJudgedEvents = 0;

            HasTreasure = spawnTreasure;
            TreasureProgress = 0f;
            TreasureCaptured = false;

            for (int i = 0; i < LaneCount; i++)
            {
                laneHeldState[i] = false;
                receptorPulse[i] = 0f;
            }

            // Start 1.8s before SegmentStartSec so player clearly sees incoming notes before note #1
            smoothSongTime = SegmentStartSec - LeadInSeconds;
            CurrentSongTime = (float)smoothSongTime;
            audioStarted = false;
            audioSyncedWithDsp = false;
            lastDspTime = AudioSettings.dspTime;
            unscaledSinceDspTick = 0.0;
            dspEpoch = lastDspTime - smoothSongTime;
            lastShownAccTenths = -1;
            lastShownProgressPct = -1;
            lastShownCombo = -1;
            lastShownPrepTenths = int.MinValue;

            RefreshKeybindings();
            StartBeatmapAudio();
            RefreshSidePanelHeader();

            if (judgeRoot != null) judgeRoot.gameObject.SetActive(false);
            if (bannerRoot != null)
            {
                bannerRoot.gameObject.SetActive(true);
                bannerText.text = $"CHUẨN BỊ  ({KeybindingUtils.FormatKeyLabel(laneKeys[0])} {KeybindingUtils.FormatKeyLabel(laneKeys[1])} {KeybindingUtils.FormatKeyLabel(laneKeys[2])} {KeybindingUtils.FormatKeyLabel(laneKeys[3])})";
            }

            IsRunning = true;
            if (minigameRoot != null) minigameRoot.gameObject.SetActive(true);
            SyncVisuals(0f);
        }

        private void StartBeatmapAudio()
        {
            EnsureAudioSources();
            if (musicSource == null) return;
            musicSource.Stop();

            if (CurrentChart == null || CurrentChart.audioClip == null || manualStepMode)
                return;

            var clip = CurrentChart.audioClip;
            if (clip.loadState == AudioDataLoadState.Unloaded)
                clip.LoadAudioData();

            musicSource.clip = clip;
            musicSource.mute = false;

            // Play from (SegmentStartSec - 1.8s) with smooth fade-in so player hears the beat during prep!
            if (CurrentSongTime >= 0f && clip.length > 0.1f)
            {
                float startPos = Mathf.Clamp(CurrentSongTime, 0f, Mathf.Max(0f, clip.length - 0.5f));
                musicSource.volume = 0f;
                musicSource.time = startPos;
                lastDspTime = AudioSettings.dspTime;
                unscaledSinceDspTick = 0.0;
                dspEpoch = lastDspTime - smoothSongTime;
                musicSource.Play();
                if (startPos > 0.05f && Mathf.Abs(musicSource.time - startPos) > 0.25f)
                    musicSource.time = startPos;
                audioStarted = true;
                audioSyncedWithDsp = true;
            }
            else if (CurrentSongTime < 0f)
            {
                // Schedule playback to begin right at song time 0.0
                double delay = -smoothSongTime;
                musicSource.time = 0f;
                musicSource.volume = musicTargetVolume;
                lastDspTime = AudioSettings.dspTime;
                unscaledSinceDspTick = 0.0;
                dspEpoch = lastDspTime + delay;
                musicSource.PlayScheduled(dspEpoch);
                audioStarted = true;
                audioSyncedWithDsp = true;
            }
        }

        private void RefreshSidePanelHeader()
        {
            Sprite fIcon = activeFish != null && activeFish.IsRareOrLegendary && activeDb != null && activeDb.rareFishIcon != null
                ? activeDb.rareFishIcon
                : (activeDb != null ? activeDb.fishIcon : null);

            if (leftFishIconImage != null)
            {
                leftFishIconImage.sprite = fIcon;
                leftFishIconImage.enabled = fIcon != null;
            }
            if (progressFishMarkerImage != null)
            {
                progressFishMarkerImage.sprite = fIcon;
                progressFishMarkerImage.enabled = fIcon != null;
            }
            if (leftFishTierText != null)
            {
                string rarityStr = activeFish != null ? activeFish.GetRarityLabel() : "Cá";
                int diff = activeFish != null ? activeFish.difficulty : 30;
                leftFishTierText.text = $"{rarityStr}\nĐộ khó: {diff}";
            }
            if (leftSongTitleText != null)
                leftSongTitleText.text = CurrentChart != null ? CurrentChart.title : "Nhịp câu cá 4K";
            if (leftSongDiffText != null)
            {
                if (CurrentChart != null)
                {
                    string modeTag = CurrentChart.isNativeMania4K ? "4K" : "4K*";
                    leftSongDiffText.text = $"[{CurrentChart.difficultyName}] ({modeTag} • {CurrentChart.averageNps:0.0} NPS)";
                }
                else
                {
                    leftSongDiffText.text = "4K Rhythm";
                }
            }
            if (leftTreasureRoot != null)
            {
                leftTreasureRoot.gameObject.SetActive(HasTreasure);
                if (leftTreasureLabel != null) leftTreasureLabel.text = "Rương báu";
            }
            UpdateSpeedLabel();
        }

        private void UpdateSpeedLabel()
        {
            if (leftSpeedText != null)
                leftSpeedText.text = $"Tốc độ rơi: {Mathf.RoundToInt(ScrollSpeed / 30f)}";
        }

        public void HideMinigame()
        {
            IsRunning = false;
            activeFish = null;
            onCompleted = null;
            activeNotes.Clear();

            if (musicSource != null && musicSource.isPlaying)
                musicSource.Stop();

            for (int i = 0; i < notePool.Count; i++)
                if (notePool[i].root != null)
                    notePool[i].root.gameObject.SetActive(false);

            if (minigameRoot != null)
                minigameRoot.gameObject.SetActive(false);
        }

        /// <summary>Switches between live DSP audio sync and deterministic fixed-dt stepping for automated tests.</summary>
        public void SetManualStepMode(bool enabled) => manualStepMode = enabled;

        /// <summary>
        /// Helper for automated verification tests: fills pressed/held lane arrays for any notes
        /// currently within the hit window so tests can deterministically play 4K like a human player.
        /// </summary>
        public void GetLanesToHitNow(float hitMarginSec, bool[] outPressed, bool[] outHeld)
        {
            for (int l = 0; l < LaneCount; l++)
            {
                if (outPressed != null && l < outPressed.Length) outPressed[l] = false;
                if (outHeld != null && l < outHeld.Length) outHeld[l] = false;
            }

            for (int i = 0; i < activeNotes.Count; i++)
            {
                var n = activeNotes[i];
                if (n.completed || n.missed) continue;

                if (!n.headJudged)
                {
                    if (Mathf.Abs(n.timeSec - CurrentSongTime) <= hitMarginSec)
                    {
                        if (outPressed != null) outPressed[n.lane] = true;
                        if (outHeld != null) outHeld[n.lane] = true;
                    }
                }
                else if (n.holding)
                {
                    if (CurrentSongTime < n.endTimeSec - 0.01f)
                    {
                        if (outHeld != null) outHeld[n.lane] = true;
                    }
                }
            }
        }

        /// <summary>
        /// Steps the 4K rhythm simulation deterministically for one tick (called both in Update and automated tests).
        /// </summary>
        public void StepSimulation(float dt, bool[] lanePressed = null, bool[] laneHeld = null)
        {
            if (!IsRunning || dt <= 0f) return;

            // Advance song clock smoothly at full display FPS while staying phase-locked to hardware AudioSettings.dspTime!
            // (Raw AudioSettings.dspTime only ticks every 1024-2048 audio samples = 21-46ms (~23-43Hz), which causes 30fps-like stutter if used directly.)
            if (audioSyncedWithDsp && audioStarted && !manualStepMode)
            {
                double dspNow = AudioSettings.dspTime;
                if (dspNow > lastDspTime + 0.000001)
                {
                    lastDspTime = dspNow;
                    unscaledSinceDspTick = 0.0;
                }
                else
                {
                    unscaledSinceDspTick += dt;
                }

                double targetSongTime = (lastDspTime + Math.Min(unscaledSinceDspTick, 0.06)) - dspEpoch;
                double predicted = smoothSongTime + dt;
                double drift = targetSongTime - predicted;
                if (Math.Abs(drift) > 0.085)
                {
                    // Large lag spike / window drag: snap back in sync immediately
                    smoothSongTime = targetSongTime;
                }
                else
                {
                    // Smooth monotonic per-frame progression + gentle PLL drift correction (< 1ms lock)
                    double step = Math.Max(0.0, dt + drift * Math.Min(1.0, dt * 6.0));
                    smoothSongTime += step;
                }
                CurrentSongTime = (float)smoothSongTime;
            }
            else
            {
                smoothSongTime += dt;
                CurrentSongTime = (float)smoothSongTime;
            }

            // Smooth fade-in / fade-out of beatmap audio
            if (musicSource != null && musicSource.isPlaying)
            {
                float elapsedSinceLead = CurrentSongTime - (SegmentStartSec - LeadInSeconds);
                float remain = (SegmentEndSec + 0.35f) - CurrentSongTime;
                float fadeIn = Mathf.Clamp01(elapsedSinceLead / 0.55f);
                float fadeOut = Mathf.Clamp01(remain / 0.45f);
                musicSource.volume = musicTargetVolume * Mathf.Min(fadeIn, fadeOut);
            }

            // Prep banner countdown (only update TMP text when 0.1s digit changes)
            if (bannerRoot != null)
            {
                float untilStart = SegmentStartSec - CurrentSongTime;
                if (untilStart > 0.25f)
                {
                    if (!bannerRoot.gameObject.activeSelf) bannerRoot.gameObject.SetActive(true);
                    int tenths = Mathf.CeilToInt(untilStart * 10f);
                    if (tenths != lastShownPrepTenths)
                    {
                        lastShownPrepTenths = tenths;
                        bannerText.text = $"CHUẨN BỊ...  {tenths * 0.1f:0.0}s";
                    }
                }
                else if (untilStart > -0.35f)
                {
                    if (!bannerRoot.gameObject.activeSelf) bannerRoot.gameObject.SetActive(true);
                    if (lastShownPrepTenths != -1)
                    {
                        lastShownPrepTenths = -1;
                        bannerText.text = "BẮT ĐẦU!";
                    }
                }
                else
                {
                    if (bannerRoot.gameObject.activeSelf) bannerRoot.gameObject.SetActive(false);
                }
            }

            // 1. Process Lane Inputs (D / F / J / K)
            for (int lane = 0; lane < LaneCount; lane++)
            {
                bool pressed = lanePressed != null && lane < lanePressed.Length && lanePressed[lane];
                bool held = laneHeld != null && lane < laneHeld.Length && laneHeld[lane];
                bool wasHeld = laneHeldState[lane];
                laneHeldState[lane] = held || pressed;

                if (pressed)
                {
                    receptorPulse[lane] = 1f;
                    HandleLanePress(lane);
                }

                if (wasHeld && !laneHeldState[lane])
                {
                    HandleLaneRelease(lane);
                }
            }

            // 2. Auto-complete held LNs reaching tail & auto-miss notes past miss window
            float missWindow = 0.175f * hitWindowScale;
            bool anyRemaining = false;

            for (int i = 0; i < activeNotes.Count; i++)
            {
                var n = activeNotes[i];
                if (n.completed || n.missed) continue;

                if (!n.headJudged)
                {
                    if (CurrentSongTime - n.timeSec > missWindow)
                    {
                        n.missed = true;
                        n.completed = true;
                        ApplyJudgement(ManiaJudgement.Miss, n.lane, playHitsound: false);
                        continue;
                    }
                    anyRemaining = true;
                }
                else if (n.holding)
                {
                    // Auto-complete LN cleanly if player holds through tail
                    if (CurrentSongTime >= n.endTimeSec - 0.02f)
                    {
                        n.holding = false;
                        n.completed = true;
                        ApplyJudgement(ManiaJudgement.Max, n.lane, playHitsound: false);
                        continue;
                    }
                    anyRemaining = true;
                }
            }

            SyncVisuals(dt);

            // 3. Check Win / Fail Conditions
            if (Progress >= 1f)
            {
                FinishMinigame(caught: true);
            }
            else if (Progress <= 0f)
            {
                FinishMinigame(caught: false);
            }
            else if (!anyRemaining && CurrentSongTime >= SegmentEndSec - 0.1f)
            {
                FinishMinigame(caught: Progress >= 0.42f);
            }
            else if (CurrentSongTime >= SegmentEndSec + 0.55f)
            {
                FinishMinigame(caught: Progress >= 0.42f);
            }
        }

        private void HandleLanePress(int lane)
        {
            float maxWindow = 0.175f * hitWindowScale;
            ActiveNote best = null;
            float bestTime = float.MaxValue;

            // Always judge the earliest unjudged note in this lane within the hit window (standard osu!mania rule)
            for (int i = 0; i < activeNotes.Count; i++)
            {
                var n = activeNotes[i];
                if (n.lane != lane || n.headJudged || n.completed || n.missed) continue;

                float absDelta = Mathf.Abs(CurrentSongTime - n.timeSec);
                if (absDelta <= maxWindow && n.timeSec < bestTime)
                {
                    bestTime = n.timeSec;
                    best = n;
                }
            }

            // Always play subtle key-tap feedback on press if user tapped a note (or soft tap)
            if (best == null)
            {
                PlayHitsound(0.22f);
                return;
            }

            float hitDelta = Mathf.Abs(CurrentSongTime - best.timeSec);
            ManiaJudgement j = EvaluateTiming(hitDelta);
            best.headJudged = true;

            if (j == ManiaJudgement.Miss)
            {
                best.missed = true;
                best.completed = true;
                ApplyJudgement(ManiaJudgement.Miss, lane, playHitsound: false);
                return;
            }

            if (best.isHold)
            {
                best.holding = true;
            }
            else
            {
                best.completed = true;
            }

            ApplyJudgement(j, lane, playHitsound: true);
        }

        private void HandleLaneRelease(int lane)
        {
            for (int i = 0; i < activeNotes.Count; i++)
            {
                var n = activeNotes[i];
                if (n.lane != lane || !n.holding || n.completed) continue;

                float absDelta = Mathf.Abs(CurrentSongTime - n.endTimeSec);
                n.holding = false;
                n.completed = true;

                if (absDelta <= 0.185f * hitWindowScale)
                {
                    var tailJudge = EvaluateTiming(absDelta * 0.85f);
                    if (tailJudge == ManiaJudgement.Miss) tailJudge = ManiaJudgement.Hit100;
                    ApplyJudgement(tailJudge, lane, playHitsound: false);
                }
                else
                {
                    n.missed = true;
                    ApplyJudgement(ManiaJudgement.Miss, lane, playHitsound: false);
                }
            }
        }

        private ManiaJudgement EvaluateTiming(float absDeltaSec)
        {
            if (absDeltaSec <= 0.034f * hitWindowScale) return ManiaJudgement.Max;
            if (absDeltaSec <= 0.066f * hitWindowScale) return ManiaJudgement.Hit300;
            if (absDeltaSec <= 0.102f * hitWindowScale) return ManiaJudgement.Hit200;
            if (absDeltaSec <= 0.136f * hitWindowScale) return ManiaJudgement.Hit100;
            if (absDeltaSec <= 0.168f * hitWindowScale) return ManiaJudgement.Hit50;
            return ManiaJudgement.Miss;
        }

        private void ApplyJudgement(ManiaJudgement j, int lane, bool playHitsound)
        {
            totalJudgedEvents++;
            float accWeight = 0f;

            switch (j)
            {
                case ManiaJudgement.Max:
                    HitCount++;
                    Combo++;
                    accWeight = 1.0f;
                    Progress += baseGainPerNote * 1.18f;
                    AdvanceTreasure(1.15f);
                    break;
                case ManiaJudgement.Hit300:
                    HitCount++;
                    Combo++;
                    accWeight = 1.0f;
                    Progress += baseGainPerNote * 1.00f;
                    AdvanceTreasure(1.00f);
                    break;
                case ManiaJudgement.Hit200:
                    HitCount++;
                    Combo++;
                    accWeight = 0.67f;
                    Progress += baseGainPerNote * 0.72f;
                    AdvanceTreasure(0.70f);
                    break;
                case ManiaJudgement.Hit100:
                    HitCount++;
                    Combo++;
                    accWeight = 0.34f;
                    Progress += baseGainPerNote * 0.35f;
                    AdvanceTreasure(0.30f);
                    break;
                case ManiaJudgement.Hit50:
                    HitCount++;
                    Combo++;
                    accWeight = 0.17f;
                    Progress += baseGainPerNote * 0.12f;
                    break;
                case ManiaJudgement.Miss:
                    MissCount++;
                    Combo = 0;
                    accWeight = 0f;
                    Progress -= missDrainPerNote;
                    if (HasTreasure && !TreasureCaptured)
                        TreasureProgress = Mathf.Max(0f, TreasureProgress - 0.05f);
                    PlayMissSound();
                    break;
            }

            if (Combo > MaxCombo) MaxCombo = Combo;
            if (Combo > 0) comboPopTimer = 0.12f;

            accuracyWeightSum += accWeight;
            Accuracy = totalJudgedEvents > 0 ? accuracyWeightSum / totalJudgedEvents : 1f;
            Progress = Mathf.Clamp01(Progress);

            if (playHitsound)
                PlayHitsound(0.45f);

            ShowJudgementVisual(j);
        }

        private void AdvanceTreasure(float mult)
        {
            if (!HasTreasure || TreasureCaptured) return;
            float step = Mathf.Clamp(1.55f / Mathf.Max(14, activeNotes.Count), 0.014f, 0.09f) * mult;
            TreasureProgress = Mathf.Clamp01(TreasureProgress + step);
            if (TreasureProgress >= 1f)
            {
                TreasureCaptured = true;
                if (leftTreasureLabel != null)
                    leftTreasureLabel.text = "ĐÃ MỞ RƯƠNG!";
            }
        }

        private void ShowJudgementVisual(ManiaJudgement j)
        {
            if (judgeRoot == null) return;
            judgeRoot.gameObject.SetActive(true);
            judgeAnimTimer = 0.42f;

            Sprite sp = null;
            string label = "";
            Color col = Color.white;

            switch (j)
            {
                case ManiaJudgement.Max:
                    sp = maniaDb != null ? maniaDb.judge300g : null;
                    label = "MAX";
                    col = new Color(0.55f, 0.94f, 1f, 1f);
                    break;
                case ManiaJudgement.Hit300:
                    sp = maniaDb != null ? maniaDb.judge300 : null;
                    label = "300";
                    col = new Color(1f, 0.88f, 0.28f, 1f);
                    break;
                case ManiaJudgement.Hit200:
                    sp = maniaDb != null ? maniaDb.judge200 : null;
                    label = "200";
                    col = new Color(0.36f, 0.92f, 0.48f, 1f);
                    break;
                case ManiaJudgement.Hit100:
                    sp = maniaDb != null ? maniaDb.judge100 : null;
                    label = "100";
                    col = new Color(0.77f, 0.48f, 1f, 1f);
                    break;
                case ManiaJudgement.Hit50:
                    sp = maniaDb != null ? maniaDb.judge50 : null;
                    label = "50";
                    col = new Color(1f, 0.50f, 0.32f, 1f);
                    break;
                case ManiaJudgement.Miss:
                    sp = maniaDb != null ? maniaDb.judgeMiss : null;
                    label = "MISS";
                    col = new Color(1f, 0.24f, 0.24f, 1f);
                    break;
            }

            if (judgeLabelText != null)
            {
                judgeLabelText.text = label;
                judgeLabelText.color = col;
                // When showing VASD's bold red MISS sprite, hide duplicate text or pair neatly above
                judgeLabelText.gameObject.SetActive(j != ManiaJudgement.Miss || sp == null);
            }

            if (judgeSpriteImage != null)
            {
                judgeSpriteImage.sprite = sp;
                judgeSpriteImage.enabled = sp != null;
                judgeSpriteImage.rectTransform.sizeDelta = j == ManiaJudgement.Miss
                    ? new Vector2(138f, 48f)
                    : new Vector2(56f, 24f);
                judgeSpriteImage.rectTransform.anchoredPosition = j == ManiaJudgement.Miss
                    ? Vector2.zero
                    : new Vector2(0f, -16f);
            }
        }

        private void PlayHitsound(float vol)
        {
            if (manualStepMode || sfxSource == null || maniaDb == null || maniaDb.hitNormalClip == null) return;
            sfxSource.PlayOneShot(maniaDb.hitNormalClip, vol);
        }

        private void PlayMissSound()
        {
            if (manualStepMode || sfxSource == null || maniaDb == null || maniaDb.missClip == null) return;
            sfxSource.PlayOneShot(maniaDb.missClip, 0.16f);
        }

        private void FinishMinigame(bool caught)
        {
            bool perfect = caught && MissCount == 0 && Accuracy >= 0.92f;
            var cb = onCompleted;
            var res = new FishingMinigameResult(caught, perfect, caught && TreasureCaptured);
            HideMinigame();
            cb?.Invoke(res);
        }

        // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
        private void Update()
        {
            if (resultRoot != null && resultRoot.gameObject.activeSelf && Time.unscaledTime >= resultHideAt)
                resultRoot.gameObject.SetActive(false);

            if (!IsRunning) return;

            var kb = Keyboard.current;
            if (kb != null)
            {
                // Live scroll speed adjust (- / + or [ / ])
                if (kb.minusKey.wasPressedThisFrame || kb.leftBracketKey.wasPressedThisFrame)
                {
                    ScrollSpeed = Mathf.Clamp(ScrollSpeed - 60f, 360f, 1200f);
                    UpdateSpeedLabel();
                }
                else if (kb.equalsKey.wasPressedThisFrame || kb.rightBracketKey.wasPressedThisFrame)
                {
                    ScrollSpeed = Mathf.Clamp(ScrollSpeed + 60f, 360f, 1200f);
                    UpdateSpeedLabel();
                }

                for (int i = 0; i < LaneCount; i++)
                {
                    stepPressedBuf[i] = KeybindingUtils.IsKeyPressedThisFrame(kb, laneKeys[i]);
                    stepHeldBuf[i] = KeybindingUtils.IsKeyHeld(kb, laneKeys[i]);
                }
            }
            else
            {
                for (int i = 0; i < LaneCount; i++)
                {
                    stepPressedBuf[i] = false;
                    stepHeldBuf[i] = false;
                }
            }

            // Use unscaledDeltaTime so rhythm visuals run at true native display frame rate
            StepSimulation(Mathf.Min(Time.unscaledDeltaTime, 0.05f), stepPressedBuf, stepHeldBuf);
        }

        private void SyncVisuals(float dt)
        {
            // 1. Receptors & Press Beams (only dirty sprites/colors when changed)
            for (int i = 0; i < LaneCount; i++)
            {
                receptorPulse[i] = Mathf.Max(0f, receptorPulse[i] - dt * 8f);
                bool held = laneHeldState[i];

                if (receptorImages[i] != null && maniaDb != null)
                {
                    var desiredSprite = held && maniaDb.receptorPressed != null
                        ? maniaDb.receptorPressed
                        : maniaDb.receptorIdle;
                    if (receptorImages[i].sprite != desiredSprite)
                        receptorImages[i].sprite = desiredSprite;
                }

                if (receptorRects[i] != null)
                {
                    float s = held ? 0.96f : (1f + receptorPulse[i] * 0.06f);
                    if (Mathf.Abs(receptorRects[i].localScale.x - s) > 0.0005f)
                        receptorRects[i].localScale = new Vector3(s, s, 1f);
                }

                if (receptorKeyTexts[i] != null)
                {
                    float targetAlpha = held ? 0.96f : 0.54f;
                    var tc = receptorKeyTexts[i].color;
                    if (Mathf.Abs(tc.a - targetAlpha) > 0.01f)
                    {
                        tc.a = targetAlpha;
                        receptorKeyTexts[i].color = tc;
                    }
                }

                if (laneBeamImages[i] != null)
                {
                    var c = laneBeamImages[i].color;
                    float targetA = held ? 0.24f : 0f;
                    float nextA = Mathf.MoveTowards(c.a, targetA, dt * 3.5f);
                    if (Mathf.Abs(nextA - c.a) > 0.0005f)
                    {
                        c.a = nextA;
                        laneBeamImages[i].color = c;
                    }
                }
            }

            // 2. Render Visible Notes from Object Pool (sub-pixel double precision!)
            float totalLanesW = LaneCount * LaneWidth + (LaneCount - 1) * LaneSpacing;
            float startX = -totalLanesW * 0.5f + LaneWidth * 0.5f;
            float visibleTopY = StageHeight + NoteDiameter;
            float visibleBotY = -NoteDiameter;
            double now = smoothSongTime;

            int poolIdx = 0;
            for (int i = 0; i < activeNotes.Count && poolIdx < notePool.Count; i++)
            {
                var n = activeNotes[i];
                if (n.completed && !n.missed) continue;
                if (n.missed && now - n.endTimeSec > 0.20) continue;

                float headY = ReceptorYFromBottom + (float)((n.timeSec - now) * ScrollSpeed);
                float tailY = n.isHold
                    ? ReceptorYFromBottom + (float)((n.endTimeSec - now) * ScrollSpeed)
                    : headY;

                // While actively holding LN, clamp head at receptor so tail smoothly reels into the ring
                float drawHeadY = n.holding ? ReceptorYFromBottom : headY;

                if (drawHeadY > visibleTopY || tailY < visibleBotY)
                    continue;

                var slot = notePool[poolIdx++];
                if (!slot.root.gameObject.activeSelf)
                    slot.root.gameObject.SetActive(true);
                float lx = startX + n.lane * (LaneWidth + LaneSpacing);
                slot.root.anchoredPosition = new Vector2(lx, drawHeadY);

                float alpha = n.missed ? 0.32f : 1f;

                // Head sprite: yellow LN head (5.png) for Hold Notes; symmetric purple (11.png) D/K & silver (11s.png) F/J for Tap Notes
                Sprite headSprite = n.isHold
                    ? (maniaDb != null ? maniaDb.noteHoldHead : null)
                    : ((n.lane == 0 || n.lane == 3)
                        ? (maniaDb != null ? maniaDb.noteOuter : null)
                        : (maniaDb != null ? maniaDb.noteInner : null));

                if (slot.headImage.sprite != headSprite)
                    slot.headImage.sprite = headSprite;

                Color desiredHeadCol = headSprite != null
                    ? new Color(1f, 1f, 1f, alpha)
                    : ((n.lane == 0 || n.lane == 3)
                        ? new Color(0.62f, 0.20f, 1f, alpha)
                        : new Color(0.78f, 0.80f, 0.85f, alpha));
                if (slot.headImage.color != desiredHeadCol)
                    slot.headImage.color = desiredHeadCol;

                if (n.isHold)
                {
                    float bodyLen = Mathf.Max(0f, tailY - drawHeadY);
                    bool showBody = bodyLen > 2f;
                    if (slot.bodyImage.gameObject.activeSelf != showBody)
                        slot.bodyImage.gameObject.SetActive(showBody);
                    if (showBody)
                    {
                        slot.bodyRect.sizeDelta = new Vector2(NoteDiameter * 0.86f, bodyLen + NoteDiameter * 0.32f);
                        Color desiredBodyCol = new Color(1f, 1f, 1f, n.missed ? 0.28f : 0.90f);
                        if (slot.bodyImage.color != desiredBodyCol)
                            slot.bodyImage.color = desiredBodyCol;
                    }
                }
                else
                {
                    if (slot.bodyImage.gameObject.activeSelf)
                        slot.bodyImage.gameObject.SetActive(false);
                }
            }

            // Deactivate remaining unused pool slots
            for (int i = poolIdx; i < notePool.Count; i++)
                if (notePool[i].root.gameObject.activeSelf)
                    notePool[i].root.gameObject.SetActive(false);

            // 3. Combo Digits
            SyncComboVisual(dt);

            // 4. Judgement Pop Animation
            if (judgeRoot != null && judgeRoot.gameObject.activeSelf)
            {
                judgeAnimTimer -= dt;
                if (judgeAnimTimer <= 0f)
                {
                    judgeRoot.gameObject.SetActive(false);
                }
                else
                {
                    float t = Mathf.Clamp01(judgeAnimTimer / 0.42f);
                    float pop = t > 0.82f ? Mathf.Lerp(1f, 1.18f, (t - 0.82f) / 0.18f) : 1f;
                    judgeRoot.localScale = new Vector3(pop, pop, 1f);
                }
            }

            // 5. Left Accuracy & Treasure Gauge (update text only when tenths actually change)
            int accTenths = Mathf.RoundToInt(Accuracy * 1000f);
            if (leftAccuracyText != null && accTenths != lastShownAccTenths)
            {
                lastShownAccTenths = accTenths;
                leftAccuracyText.text = $"{accTenths * 0.1f:0.0}%";
            }

            if (HasTreasure && leftTreasureFill != null)
                leftTreasureFill.rectTransform.anchorMax = new Vector2(TreasureProgress, 1f);

            // 6. Right Vertical Catch Progress Bar
            if (progressFillRect != null && progressFillImage != null)
            {
                progressFillRect.anchorMax = new Vector2(1f, Progress);
                progressFillImage.color = Progress < 0.35f
                    ? Color.Lerp(new Color(0.92f, 0.22f, 0.16f), new Color(0.98f, 0.72f, 0.18f), Progress / 0.35f)
                    : Color.Lerp(new Color(0.98f, 0.72f, 0.18f), new Color(0.22f, 0.92f, 0.38f), (Progress - 0.35f) / 0.65f);
            }

            if (progressFishMarkerRect != null)
            {
                progressFishMarkerRect.anchorMin = progressFishMarkerRect.anchorMax = new Vector2(0.5f, Progress);
                progressFishMarkerRect.anchoredPosition = Vector2.zero;
            }

            int progPct = Mathf.RoundToInt(Progress * 100f);
            if (progressPercentText != null && progPct != lastShownProgressPct)
            {
                lastShownProgressPct = progPct;
                progressPercentText.text = $"{progPct}%";
            }
        }

        private void SyncComboVisual(float dt)
        {
            if (comboContainer == null) return;
            comboPopTimer = Mathf.Max(0f, comboPopTimer - dt);

            if (Combo <= 0)
            {
                if (comboContainer.gameObject.activeSelf) comboContainer.gameObject.SetActive(false);
                lastShownCombo = 0;
                return;
            }

            if (!comboContainer.gameObject.activeSelf) comboContainer.gameObject.SetActive(true);
            float pop = 1f + (comboPopTimer / 0.12f) * 0.16f;
            if (Mathf.Abs(comboContainer.localScale.x - pop) > 0.0005f)
                comboContainer.localScale = new Vector3(pop, pop, 1f);

            if (Combo == lastShownCombo) return;
            lastShownCombo = Combo;

            bool hasDigitSprites = maniaDb != null && maniaDb.comboDigits != null &&
                                   maniaDb.comboDigits.Length == 10 && maniaDb.comboDigits[0] != null;

            string s = Combo.ToString();
            if (hasDigitSprites && s.Length <= comboDigitImages.Length)
            {
                comboFallbackText.gameObject.SetActive(false);
                const float digitStep = 28f;
                float startX = -((s.Length - 1) * digitStep) * 0.5f;
                for (int i = 0; i < comboDigitImages.Length; i++)
                {
                    if (i < s.Length)
                    {
                        int d = s[i] - '0';
                        comboDigitImages[i].sprite = maniaDb.comboDigits[Mathf.Clamp(d, 0, 9)];
                        comboDigitImages[i].rectTransform.anchoredPosition = new Vector2(startX + i * digitStep, 0f);
                        comboDigitImages[i].gameObject.SetActive(true);
                    }
                    else
                    {
                        comboDigitImages[i].gameObject.SetActive(false);
                    }
                }
            }
            else
            {
                for (int i = 0; i < comboDigitImages.Length; i++)
                    comboDigitImages[i].gameObject.SetActive(false);
                comboFallbackText.gameObject.SetActive(true);
                comboFallbackText.text = s;
            }
        }

        private static RectTransform CreateRect(string name, Transform parent, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = size;
            return rt;
        }

        private static Image CreateImage(string name, Transform parent, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private static TMP_Text CreateLabel(Transform parent, Vector2 size, float fontSize, Color color)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<TextMeshProUGUI>();
            t.rectTransform.sizeDelta = size;
            t.fontSize = fontSize;
            t.color = color;
            t.alignment = TextAlignmentOptions.Center;
            t.raycastTarget = false;
            GameText.Apply(t);
            return t;
        }
    }
}
