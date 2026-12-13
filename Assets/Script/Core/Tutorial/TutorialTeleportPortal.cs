// ============================================================================
// [CHỨC NĂNG]: Cổng Dịch chuyển Cổ đại Cuối Màn Hướng dẫn
// [MODULE]:    Assets/Script/Core/Tutorial/
// [MÔ TẢ]:     Cổng đá rêu phong pixel-art 16-PPU nhiều lớp kèm vòng xoáy năng lượng,
//              vòng rune dưới đất, đom đóm ma thuật và kích hoạt dịch chuyển sang Vung1.
// ============================================================================
using System;
using System.IO;
using FarmDungeon;
using FarmGame.Audio;
using FarmGame.MenuSystem;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarmGame.Tutorial
{
    public sealed class TutorialTeleportPortal : MonoBehaviour
    {
        private const int MaxMotes = 12;

        [Header("Portal Visual References (Auto-populated by Builder or Runtime)")]
        public Sprite archwaySprite;
        public Sprite vortexSprite;
        public Sprite runeRingSprite;
        public Sprite coreGlowSprite;
        public Sprite shadowSprite;
        public Sprite moteSprite;

        [Header("State")]
        [SerializeField] private bool unlocked;
        public bool IsUnlocked => unlocked;

        public event Action OnPortalEntered;

        private SpriteRenderer archwayRenderer;
        private SpriteRenderer vortexOuterRenderer;
        private SpriteRenderer vortexInnerRenderer;
        private SpriteRenderer coreGlowRenderer;
        private SpriteRenderer runeRingRenderer;
        private SpriteRenderer shadowRenderer;
        private TextMesh titleMesh;
        private TextMesh promptMesh;
        private BoxCollider2D portalTrigger;

        private readonly SpriteRenderer[] motes = new SpriteRenderer[MaxMotes];
        private readonly float[] motePhases = new float[MaxMotes];
        private readonly float[] moteSpeeds = new float[MaxMotes];
        private readonly float[] moteRadii = new float[MaxMotes];

        private Texture2D runtimeArchTex, runtimeVortexTex, runtimeRingTex, runtimeGlowTex, runtimeMoteTex, runtimeShadowTex;
        private Sprite runtimeMoteSprite, runtimeShadowSprite;
        private bool entered;
        private float lockedToastCooldown;

        private void Awake()
        {
            EnsureSpritesAndChildren();
            ApplyLockVisualState();
        }

        private void OnDestroy()
        {
            if (runtimeArchTex != null) Destroy(runtimeArchTex);
            if (runtimeVortexTex != null) Destroy(runtimeVortexTex);
            if (runtimeRingTex != null) Destroy(runtimeRingTex);
            if (runtimeGlowTex != null) Destroy(runtimeGlowTex);
            if (runtimeMoteTex != null) Destroy(runtimeMoteTex);
            if (runtimeShadowTex != null) Destroy(runtimeShadowTex);
            if (runtimeMoteSprite != null) Destroy(runtimeMoteSprite);
            if (runtimeShadowSprite != null) Destroy(runtimeShadowSprite);
        }

        public void SetUnlocked(bool isUnlocked)
        {
            unlocked = isUnlocked;
            if (!isUnlocked) entered = false;
            EnsureSpritesAndChildren();
            ApplyLockVisualState();
        }

        public void EnsureSpritesAndChildren()
        {
            if (archwaySprite == null)
            {
                runtimeArchTex = BuildArchwayTexture();
                archwaySprite = CreatePixelSprite(runtimeArchTex, new Vector2(0.5f, 0.14f), 16f);
            }
            if (vortexSprite == null)
            {
                runtimeVortexTex = BuildVortexTexture();
                vortexSprite = CreatePixelSprite(runtimeVortexTex, new Vector2(0.5f, 0.5f), 16f);
            }
            if (runeRingSprite == null)
            {
                runtimeRingTex = BuildRuneRingTexture();
                runeRingSprite = CreatePixelSprite(runtimeRingTex, new Vector2(0.5f, 0.5f), 16f);
            }
            if (coreGlowSprite == null)
            {
                runtimeGlowTex = BuildGlowTexture();
                coreGlowSprite = CreatePixelSprite(runtimeGlowTex, new Vector2(0.5f, 0.5f), 16f);
            }
            if (moteSprite == null)
            {
                runtimeMoteTex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
                for (int y = 0; y < 2; y++)
                    for (int x = 0; x < 2; x++)
                        runtimeMoteTex.SetPixel(x, y, Color.white);
                runtimeMoteTex.Apply();
                moteSprite = Sprite.Create(runtimeMoteTex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 16f);
            }
            if (shadowSprite == null)
            {
                runtimeShadowTex = BuildShadowTexture();
                shadowSprite = Sprite.Create(runtimeShadowTex, new Rect(0, 0, 44, 16), new Vector2(0.5f, 0.5f), 16f);
            }

            shadowRenderer = EnsureChildRenderer("PortalShadow", new Vector3(0f, -0.05f, 0f), "MatDat", 4, shadowSprite);
            runeRingRenderer = EnsureChildRenderer("PortalRuneCircle", new Vector3(0f, 0.05f, 0f), "MatDat", 5, runeRingSprite);
            vortexOuterRenderer = EnsureChildRenderer("PortalVortexOuter", new Vector3(0f, 1.18f, 0f), "NguoiChoi", -10, vortexSprite);
            vortexInnerRenderer = EnsureChildRenderer("PortalVortexInner", new Vector3(0f, 1.18f, 0f), "NguoiChoi", -9, vortexSprite);
            coreGlowRenderer = EnsureChildRenderer("PortalCoreGlow", new Vector3(0f, 1.18f, 0f), "NguoiChoi", -8, coreGlowSprite);
            archwayRenderer = EnsureChildRenderer("PortalArchway", Vector3.zero, "NguoiChoi", 0, archwaySprite);

            if (vortexOuterRenderer != null) vortexOuterRenderer.transform.localScale = new Vector3(0.98f, 1.32f, 1f);
            if (vortexInnerRenderer != null) vortexInnerRenderer.transform.localScale = new Vector3(0.76f, 1.04f, 1f);
            if (coreGlowRenderer != null) coreGlowRenderer.transform.localScale = new Vector3(1.02f, 1.30f, 1f);
            if (runeRingRenderer != null) runeRingRenderer.transform.localScale = new Vector3(1.26f, 0.50f, 1f);

            // World labels
            var font = Resources.Load<Font>("FarmPixel") ?? GameText.NativeFont;
            if (titleMesh == null)
            {
                var tGo = FindOrCreateChild("PortalTitle");
                tGo.transform.localPosition = new Vector3(0f, 4.10f, 0f);
                titleMesh = tGo.GetComponent<TextMesh>();
                if (titleMesh == null) titleMesh = tGo.AddComponent<TextMesh>();
                titleMesh.anchor = TextAnchor.MiddleCenter;
                titleMesh.alignment = TextAlignment.Center;
                titleMesh.fontSize = 44;
                titleMesh.characterSize = 0.06f;
                titleMesh.fontStyle = FontStyle.Bold;
                if (font != null)
                {
                    titleMesh.font = font;
                    var mr = titleMesh.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = font.material;
                    mr.sortingLayerName = "NguoiChoi";
                    mr.sortingOrder = 29600;
                }
            }

            if (promptMesh == null)
            {
                var pGo = FindOrCreateChild("PortalSubPrompt");
                pGo.transform.localPosition = new Vector3(0f, 3.68f, 0f);
                promptMesh = pGo.GetComponent<TextMesh>();
                if (promptMesh == null) promptMesh = pGo.AddComponent<TextMesh>();
                promptMesh.anchor = TextAnchor.MiddleCenter;
                promptMesh.alignment = TextAlignment.Center;
                promptMesh.fontSize = 36;
                promptMesh.characterSize = 0.052f;
                promptMesh.fontStyle = FontStyle.Bold;
                if (font != null)
                {
                    promptMesh.font = font;
                    var mr = promptMesh.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = font.material;
                    mr.sortingLayerName = "NguoiChoi";
                    mr.sortingOrder = 29600;
                }
            }

            // Floating magic firefly motes
            for (int i = 0; i < MaxMotes; i++)
            {
                if (motes[i] == null)
                {
                    var mGo = FindOrCreateChild($"PortalMote_{i}");
                    var sr = mGo.GetComponent<SpriteRenderer>();
                    if (sr == null) sr = mGo.AddComponent<SpriteRenderer>();
                    sr.sprite = moteSprite;
                    sr.sortingLayerName = "NguoiChoi";
                    sr.sortingOrder = 200;
                    motes[i] = sr;
                    motePhases[i] = i * (Mathf.PI * 2f / MaxMotes);
                    moteSpeeds[i] = 0.65f + (i % 4) * 0.22f;
                    moteRadii[i] = 0.75f + (i % 3) * 0.35f;
                }
            }

            portalTrigger = GetComponent<BoxCollider2D>();
            if (portalTrigger == null) portalTrigger = gameObject.AddComponent<BoxCollider2D>();
            portalTrigger.isTrigger = true;
            portalTrigger.offset = new Vector2(0f, 0.7f);
            portalTrigger.size = new Vector2(1.5f, 1.8f);
        }

        private void ApplyLockVisualState()
        {
            if (archwayRenderer != null)
            {
                archwayRenderer.sortingOrder = Mathf.RoundToInt(-transform.position.y * 100);
                archwayRenderer.color = unlocked ? Color.white : new Color(0.84f, 0.86f, 0.90f, 1f);
            }

            if (vortexOuterRenderer != null)
            {
                vortexOuterRenderer.sortingOrder = (archwayRenderer != null ? archwayRenderer.sortingOrder : 0) - 2;
                vortexOuterRenderer.color = unlocked
                    ? new Color(0.24f, 0.92f, 0.88f, 0.92f)
                    : new Color(0.35f, 0.38f, 0.58f, 0.45f);
            }

            if (vortexInnerRenderer != null)
            {
                vortexInnerRenderer.sortingOrder = (archwayRenderer != null ? archwayRenderer.sortingOrder : 0) - 1;
                vortexInnerRenderer.color = unlocked
                    ? new Color(0.68f, 1.00f, 0.56f, 0.90f)
                    : new Color(0.45f, 0.52f, 0.72f, 0.30f);
            }

            if (coreGlowRenderer != null)
            {
                coreGlowRenderer.sortingOrder = (archwayRenderer != null ? archwayRenderer.sortingOrder : 0) - 1;
                coreGlowRenderer.color = unlocked
                    ? new Color(1.00f, 0.95f, 0.58f, 0.85f)
                    : new Color(0.50f, 0.58f, 0.82f, 0.20f);
            }

            if (runeRingRenderer != null)
            {
                runeRingRenderer.color = unlocked
                    ? new Color(0.42f, 1.00f, 0.74f, 0.90f)
                    : new Color(0.48f, 0.54f, 0.72f, 0.42f);
            }

            if (titleMesh != null)
            {
                titleMesh.text = unlocked ? "CỔNG DỊCH CHUYỂN NÔNG TRẠI" : "CỔNG DỊCH CHUYỂN";
                titleMesh.color = unlocked ? new Color(1.00f, 0.94f, 0.52f, 1f) : new Color(0.85f, 0.90f, 0.98f, 0.92f);
            }

            if (promptMesh != null)
            {
                promptMesh.text = unlocked ? "Bước vào hoặc nhấn [E] để đến Nông trại!" : "(Hoàn thành 8 bước để mở cổng)";
                promptMesh.color = unlocked ? new Color(0.58f, 1.00f, 0.48f, 1f) : new Color(0.78f, 0.82f, 0.90f, 0.82f);
            }

            for (int i = 0; i < motes.Length; i++)
                if (motes[i] != null) motes[i].enabled = unlocked;
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            float t = Time.unscaledTime;

            if (vortexOuterRenderer != null)
            {
                float speed = unlocked ? 68f : 14f;
                vortexOuterRenderer.transform.localEulerAngles = new Vector3(0f, 0f, t * speed);
                float pulse = unlocked ? (0.96f + Mathf.Sin(t * 3.8f) * 0.06f) : (0.90f + Mathf.Sin(t * 1.5f) * 0.03f);
                vortexOuterRenderer.transform.localScale = new Vector3(pulse, pulse * 1.32f, 1f);
            }

            if (vortexInnerRenderer != null)
            {
                float speed = unlocked ? -105f : -22f;
                vortexInnerRenderer.transform.localEulerAngles = new Vector3(0f, 0f, t * speed);
                float pulse = unlocked ? (0.74f + Mathf.Cos(t * 4.6f) * 0.06f) : 0.70f;
                vortexInnerRenderer.transform.localScale = new Vector3(pulse, pulse * 1.32f, 1f);
            }

            if (coreGlowRenderer != null)
            {
                float glow = unlocked ? (0.68f + Mathf.Sin(t * 5.2f) * 0.25f) : (0.18f + Mathf.Sin(t * 2f) * 0.06f);
                var c = coreGlowRenderer.color;
                c.a = glow;
                coreGlowRenderer.color = c;
            }

            if (runeRingRenderer != null)
            {
                float rot = unlocked ? t * 24f : t * 5f;
                runeRingRenderer.transform.localEulerAngles = new Vector3(0f, 0f, rot);
            }

            if (unlocked && promptMesh != null)
            {
                promptMesh.transform.localPosition = new Vector3(0f, 3.68f + Mathf.Sin(t * 3.2f) * 0.05f, 0f);
            }

            for (int i = 0; i < motes.Length; i++)
            {
                var m = motes[i];
                if (m == null) continue;
                m.enabled = unlocked;
                if (!unlocked) continue;
                float phase = t * moteSpeeds[i] + motePhases[i];
                float life = Mathf.Repeat(phase * 0.25f, 1f);
                float x = Mathf.Sin(phase * 1.4f) * moteRadii[i];
                float y = 0.15f + life * 2.55f;
                m.transform.localPosition = new Vector3(x, y, 0f);
                float alpha = Mathf.Sin(life * Mathf.PI);
                m.color = (i % 3 == 0) ? new Color(1.00f, 0.92f, 0.42f, alpha)
                        : (i % 3 == 1) ? new Color(0.45f, 1.00f, 0.85f, alpha)
                                       : new Color(0.55f, 0.98f, 0.45f, alpha);
                float s = 0.7f + 0.5f * Mathf.Sin(phase * 3f);
                m.transform.localScale = Vector3.one * s;
            }

            // Allow pressing [E] near unlocked portal
            if (unlocked && !entered && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame &&
                !DungeonPlayer.ControlBlocked && DungeonPlayer.Instance != null)
            {
                if (Vector2.Distance(DungeonPlayer.Instance.transform.position, transform.position) <= 2.5f)
                    TriggerPortalEnter();
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other == null || !other.CompareTag("Player")) return;
            if (!unlocked)
            {
                if (Time.unscaledTime >= lockedToastCooldown)
                {
                    lockedToastCooldown = Time.unscaledTime + 2.5f;
                    DungeonPlayer.Instance?.HUD?.Toast("Hoàn thành đủ 8 bước hướng dẫn để kích hoạt Cổng Dịch Chuyển!");
                }
                return;
            }
            TriggerPortalEnter();
        }

        public void TriggerPortalEnter()
        {
            if (!unlocked || entered) return;
            entered = true;
            GameplaySFXManager.PlayPortalWarp();
            OnPortalEntered?.Invoke();
        }

        private GameObject FindOrCreateChild(string childName)
        {
            var found = transform.Find(childName);
            if (found != null) return found.gameObject;
            var go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            return go;
        }

        private SpriteRenderer EnsureChildRenderer(string childName, Vector3 localPos, string layer, int order, Sprite spr)
        {
            var go = FindOrCreateChild(childName);
            go.transform.localPosition = localPos;
            var sr = go.GetComponent<SpriteRenderer>();
            if (sr == null) sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = spr;
            sr.sortingLayerName = layer;
            sr.sortingOrder = order;
            return sr;
        }

        private static Sprite CreatePixelSprite(Texture2D tex, Vector2 pivot, float ppu) =>
            Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), pivot, ppu);

        // =====================================================================
        // HAND-CRAFTED 16-PPU PIXEL ART PORTAL TEXTURE GENERATORS
        // =====================================================================

        public static void GeneratePortalPngAssets(string folder)
        {
            Directory.CreateDirectory(folder);
            SaveTexPng(Path.Combine(folder, "PortalArchway.png"), BuildArchwayTexture());
            SaveTexPng(Path.Combine(folder, "PortalVortex.png"), BuildVortexTexture());
            SaveTexPng(Path.Combine(folder, "PortalRuneRing.png"), BuildRuneRingTexture());
            SaveTexPng(Path.Combine(folder, "PortalCoreGlow.png"), BuildGlowTexture());
            SaveTexPng(Path.Combine(folder, "PortalShadow.png"), BuildShadowTexture());

            var moteTex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            for (int y = 0; y < 2; y++)
                for (int x = 0; x < 2; x++)
                    moteTex.SetPixel(x, y, Color.white);
            moteTex.Apply();
            SaveTexPng(Path.Combine(folder, "PortalMote.png"), moteTex);
        }

        private static void SaveTexPng(string path, Texture2D tex)
        {
            File.WriteAllBytes(path, tex.EncodeToPNG());
            DestroyImmediate(tex);
        }

        private static Texture2D BuildArchwayTexture()
        {
            const int w = 48, h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    tex.SetPixel(x, y, Color.clear);

            Color outline = new(0.16f, 0.14f, 0.18f, 1f);
            Color stoneDark = new(0.34f, 0.36f, 0.42f, 1f);
            Color stoneMid = new(0.50f, 0.53f, 0.58f, 1f);
            Color stoneLight = new(0.68f, 0.71f, 0.74f, 1f);
            Color mossDark = new(0.22f, 0.46f, 0.20f, 1f);
            Color mossBright = new(0.40f, 0.70f, 0.28f, 1f);
            Color goldDark = new(0.76f, 0.52f, 0.14f, 1f);
            Color goldBright = new(0.98f, 0.84f, 0.32f, 1f);
            Color runeCyan = new(0.36f, 0.94f, 0.84f, 1f);

            // Stone step pedestal (y: 2..8, x: 4..43)
            for (int y = 2; y <= 8; y++)
            {
                for (int x = 4; x <= 43; x++)
                {
                    if (y == 2 || y == 8 || x == 4 || x == 43) tex.SetPixel(x, y, outline);
                    else if (y == 7) tex.SetPixel(x, y, stoneLight);
                    else if (y <= 4) tex.SetPixel(x, y, stoneDark);
                    else tex.SetPixel(x, y, (x % 9 == 0) ? stoneDark : stoneMid);
                }
            }

            // Left & right carved stone pillars (x: 6..13 and 34..41, y: 8..44)
            for (int y = 8; y <= 44; y++)
            {
                for (int side = 0; side < 2; side++)
                {
                    int x0 = side == 0 ? 6 : 34;
                    int x1 = side == 0 ? 13 : 41;
                    for (int x = x0; x <= x1; x++)
                    {
                        bool edge = x == x0 || x == x1;
                        bool blockSeam = y % 7 == 0;
                        if (edge) tex.SetPixel(x, y, outline);
                        else if (blockSeam) tex.SetPixel(x, y, stoneDark);
                        else if (x == x0 + 1) tex.SetPixel(x, y, stoneLight);
                        else if (x == x1 - 1) tex.SetPixel(x, y, stoneDark);
                        else tex.SetPixel(x, y, stoneMid);
                    }

                    // Glowing runes inlaid on pillars
                    int midX = (x0 + x1) / 2;
                    if (y == 16 || y == 17 || y == 24 || y == 25 || y == 32 || y == 33)
                    {
                        tex.SetPixel(midX, y, runeCyan);
                        tex.SetPixel(midX + 1, y, runeCyan);
                    }
                }
            }

            // Stone arch crown (elliptical outer radius 20, inner opening radius 11)
            float cx = 23.5f, cy = 42f;
            for (int y = 40; y <= 61; y++)
            {
                for (int x = 4; x <= 43; x++)
                {
                    float dx = x - cx;
                    float dy = (y - cy) * 1.15f;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    if (dist >= 11.2f && dist <= 19.8f)
                    {
                        if (dist <= 12.2f || dist >= 18.8f)
                            tex.SetPixel(x, y, outline);
                        else if (dist >= 16.8f)
                            tex.SetPixel(x, y, stoneLight);
                        else if (dist <= 13.8f)
                            tex.SetPixel(x, y, stoneDark);
                        else
                            tex.SetPixel(x, y, stoneMid);
                    }
                }
            }

            // Golden Sun Keystone at top center (x: 20..27, y: 53..61)
            for (int y = 53; y <= 61; y++)
            {
                for (int x = 20; x <= 27; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(23.5f, 57f));
                    if (d <= 4.1f)
                    {
                        if (d >= 3.2f) tex.SetPixel(x, y, outline);
                        else if (d <= 1.5f) tex.SetPixel(x, y, runeCyan);
                        else if (y >= 57) tex.SetPixel(x, y, goldBright);
                        else tex.SetPixel(x, y, goldDark);
                    }
                }
            }

            // Lush green moss & tiny spring blossoms on pillars and arch
            int[] mossPatches = { 7, 10, 8, 11, 7, 36, 9, 38, 35, 42, 36, 15, 39, 14, 15, 55, 16, 56, 31, 56, 32, 55 };
            for (int i = 0; i < mossPatches.Length; i += 2)
            {
                int mx = mossPatches[i];
                int my = mossPatches[i + 1];
                for (int oy = -1; oy <= 1; oy++)
                {
                    for (int ox = -1; ox <= 1; ox++)
                    {
                        int px = mx + ox, py = my + oy;
                        if (px >= 0 && px < w && py >= 0 && py < h && tex.GetPixel(px, py).a > 0f)
                            tex.SetPixel(px, py, (ox + oy) % 2 == 0 ? mossBright : mossDark);
                    }
                }
            }

            tex.Apply();
            return tex;
        }

        private static Texture2D BuildVortexTexture()
        {
            const int size = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            Vector2 c = new((size - 1) * 0.5f, (size - 1) * 0.5f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 d = new Vector2(x, y) - c;
                    float dist = d.magnitude;
                    if (dist > 14.5f) { tex.SetPixel(x, y, Color.clear); continue; }
                    float angle = Mathf.Atan2(d.y, d.x);
                    float spiral = Mathf.Sin(angle * 3f + dist * 0.85f);
                    float norm = 1f - (dist / 14.5f);
                    float alpha = Mathf.Clamp01(norm * (0.65f + 0.35f * spiral));
                    Color col = Color.Lerp(new Color(0.20f, 0.72f, 0.96f, alpha), new Color(0.85f, 1.00f, 0.75f, alpha), norm * 0.75f + (spiral > 0.3f ? 0.25f : 0f));
                    tex.SetPixel(x, y, col);
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D BuildRuneRingTexture()
        {
            const int size = 36;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            Vector2 c = new((size - 1) * 0.5f, (size - 1) * 0.5f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 d = new Vector2(x, y) - c;
                    float dist = d.magnitude;
                    float angle = Mathf.Atan2(d.y, d.x);
                    bool outerRing = dist >= 14.2f && dist <= 16.5f;
                    bool innerRing = dist >= 9.0f && dist <= 10.6f;
                    bool runeTick = dist > 10.6f && dist < 14.2f && Mathf.Abs(Mathf.Sin(angle * 4f)) > 0.92f;
                    if (outerRing || innerRing || runeTick)
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, outerRing ? 0.92f : 0.72f));
                    else if (dist < 9.0f)
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, 0.14f));
                    else
                        tex.SetPixel(x, y, Color.clear);
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D BuildGlowTexture()
        {
            const int size = 24;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            Vector2 c = new((size - 1) * 0.5f, (size - 1) * 0.5f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), c) / 11.5f;
                    float a = Mathf.Clamp01(1f - d * d);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * 0.85f));
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D BuildShadowTexture()
        {
            const int w = 44, h = 16;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = (x - (w - 1) * 0.5f) / (w * 0.48f);
                    float dy = (y - (h - 1) * 0.5f) / (h * 0.46f);
                    float r = dx * dx + dy * dy;
                    tex.SetPixel(x, y, r <= 1f ? new Color(0.05f, 0.08f, 0.04f, 0.42f * (1f - r * 0.6f)) : Color.clear);
                }
            }
            tex.Apply();
            return tex;
        }
    }
}
