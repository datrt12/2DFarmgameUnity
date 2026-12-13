// ============================================================================
// [CHỨC NĂNG]: MainMenuBackgroundAnimator — Hệ thống Menu, Lưu/Tải, Cài đặt & Đa ngôn ngữ
// [MODULE]:    Assets/Script/Core/MenuSystem/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Menu, Lưu/Tải, Cài đặt & Đa ngôn ngữ trong dự án FarmGame.
// ============================================================================
using System;
using UnityEngine;

namespace FarmGame.MenuSystem
{
    [Serializable]
    public struct SpriteFrameLoop
    {
        public SpriteRenderer target;
        public Sprite[] frames;
        public float fps;
        public float phaseOffset;
    }

    [Serializable]
    public struct AnimatedRoamer
    {
        public SpriteRenderer renderer;
        public Sprite[] walkFrames;
        public Sprite[] eatFrames;
        public float minX;
        public float maxX;
        public float moveSpeed;
        public float walkFps;
        public float eatFps;
        public bool startFacingRight;
        public float phaseOffset;
    }

    [Serializable]
    public struct AnimatedFlyer
    {
        public SpriteRenderer renderer;
        public Sprite[] frames;
        public float fps;
        public float speedX;
        public float wrapX;
        public float bobAmplitude;
        public float bobFrequency;
        public float phaseOffset;
        public bool hoverInZone;
        public float zoneMinX;
        public float zoneMaxX;
    }

    [Serializable]
    public struct ChimneySmokePuff
    {
        public SpriteRenderer renderer;
        public Vector3 spawnLocalPos;
        public float riseHeight;
        public float driftX;
        public float lifetime;
        public float phaseOffset;
        public float startScale;
        public float endScale;
    }

    [Serializable]
    public struct FallingLeaf
    {
        public SpriteRenderer renderer;
        public Vector3 origin;
        public float fallDistance;
        public float swayAmp;
        public float speed;
        public float phaseOffset;
    }

    /// <summary>
    /// Animates the live 2D pixel-art farming diorama behind the Main Menu:
    /// spinning windmill, sparkling pond, roaming & grazing farm animals,
    /// gliding birds & fluttering butterflies, rising chimney smoke, falling leaves,
    /// drifting clouds, swaying crops/trees, and a gentle day -> sunset -> twilight sky cycle.
    /// Zero per-frame allocations.
    /// </summary>
    public sealed class MainMenuBackgroundAnimator : MonoBehaviour
    {
        [Header("Sky & Atmosphere Cycle")]
        public Camera menuCamera;
        public SpriteRenderer panoramaRenderer;
        public SpriteRenderer skyOverlay;
        public SpriteRenderer sunMoon;
        public SpriteRenderer[] starRenderers;
        public SpriteRenderer[] windowGlows;
        public SpriteRenderer[] lampGlows;
        public float cycleDurationSeconds = 90f;

        [Header("Drifting Clouds")]
        public Transform[] clouds;
        public float[] cloudSpeeds;
        public float cloudWrapX = 14f;

        [Header("Swaying Foliage & Crops")]
        public Transform[] swayTargets;
        private Vector3[] swayBasePos;
        private float[] swayPhase;

        [Header("Legacy Ambient Flyers")]
        public Transform[] ambientFlyers;
        private Vector3[] flyerBasePos;

        [Header("Sprite Frame Loops (Windmill, Pond)")]
        public SpriteFrameLoop[] frameLoops;

        [Header("Roaming Farm Animals")]
        public AnimatedRoamer[] roamers;
        private Vector3[] roamerBasePos;
        private float[] roamerX;
        private float[] roamerTargetX;
        private float[] roamerPauseTimer;
        private bool[] roamerGrazing;
        private bool[] roamerFacingRight;
        private uint[] roamerSeed;

        [Header("Animated Birds & Butterflies")]
        public AnimatedFlyer[] flyers;
        private Vector3[] animatedFlyerBasePos;
        private float[] animatedFlyerX;
        private bool[] animatedFlyerRight;

        [Header("Chimney Smoke & Falling Leaves")]
        public ChimneySmokePuff[] smokePuffs;
        public FallingLeaf[] fallingLeaves;

        private readonly Color skyDay = new(0.55f, 0.72f, 0.96f, 1f);
        private readonly Color skySunset = new(0.92f, 0.58f, 0.42f, 1f);
        private readonly Color skyNight = new(0.11f, 0.14f, 0.30f, 1f);

        private readonly Color panoDay = Color.white;
        private readonly Color panoSunset = new(1.00f, 0.80f, 0.66f, 1f);
        private readonly Color panoNight = new(0.48f, 0.54f, 0.78f, 1f);

        // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
        private void Awake()
        {
            InitSwayTargets();
            InitLegacyFlyers();
            InitRoamers();
            InitAnimatedFlyers();
        }

        private void InitSwayTargets()
        {
            if (swayTargets == null || swayTargets.Length == 0) return;
            swayBasePos = new Vector3[swayTargets.Length];
            swayPhase = new float[swayTargets.Length];
            for (int i = 0; i < swayTargets.Length; i++)
            {
                if (swayTargets[i] != null) swayBasePos[i] = swayTargets[i].localPosition;
                swayPhase[i] = i * 1.13f;
            }
        }

        private void InitLegacyFlyers()
        {
            if (ambientFlyers == null || ambientFlyers.Length == 0) return;
            flyerBasePos = new Vector3[ambientFlyers.Length];
            for (int i = 0; i < ambientFlyers.Length; i++)
            {
                if (ambientFlyers[i] != null) flyerBasePos[i] = ambientFlyers[i].localPosition;
            }
        }

        private void InitRoamers()
        {
            if (roamers == null || roamers.Length == 0) return;
            int n = roamers.Length;
            roamerBasePos = new Vector3[n];
            roamerX = new float[n];
            roamerTargetX = new float[n];
            roamerPauseTimer = new float[n];
            roamerGrazing = new bool[n];
            roamerFacingRight = new bool[n];
            roamerSeed = new uint[n];

            for (int i = 0; i < n; i++)
            {
                var r = roamers[i];
                if (r.renderer != null)
                {
                    roamerBasePos[i] = r.renderer.transform.localPosition;
                    roamerX[i] = roamerBasePos[i].x;
                }
                roamerFacingRight[i] = r.startFacingRight;
                roamerGrazing[i] = (i % 2 == 1);
                roamerPauseTimer[i] = 0.8f + (i * 0.65f);
                roamerSeed[i] = (uint)(0x9E3779B9u ^ (uint)(i * 7919 + 131));
                roamerTargetX[i] = PickNextRoamTarget(i, r.minX, r.maxX);
                if (r.renderer != null)
                    r.renderer.flipX = !roamerFacingRight[i];
            }
        }

        private void InitAnimatedFlyers()
        {
            if (flyers == null || flyers.Length == 0) return;
            int n = flyers.Length;
            animatedFlyerBasePos = new Vector3[n];
            animatedFlyerX = new float[n];
            animatedFlyerRight = new bool[n];

            for (int i = 0; i < n; i++)
            {
                var f = flyers[i];
                if (f.renderer != null)
                {
                    animatedFlyerBasePos[i] = f.renderer.transform.localPosition;
                    animatedFlyerX[i] = animatedFlyerBasePos[i].x;
                }
                animatedFlyerRight[i] = f.speedX >= 0f;
            }
        }

        private float NextRand01(int index)
        {
            uint x = roamerSeed[index];
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            roamerSeed[index] = x;
            return (x & 0x00FFFFFFu) / 16777215f;
        }

        private float PickNextRoamTarget(int index, float minX, float maxX)
        {
            float lo = Mathf.Min(minX, maxX);
            float hi = Mathf.Max(minX, maxX);
            if (hi - lo < 0.1f) return lo;
            float t = NextRand01(index);
            return Mathf.Lerp(lo, hi, t);
        }

        // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            float t = Time.unscaledTime;

            UpdateAtmosphere(t);
            UpdateClouds(dt);
            UpdateSwayTargets(t);
            UpdateLegacyFlyers(t);
            UpdateFrameLoops(t);
            UpdateRoamers(dt, t);
            UpdateAnimatedFlyers(dt, t);
            UpdateChimneySmoke(t);
            UpdateFallingLeaves(t);
        }

        private void UpdateAtmosphere(float t)
        {
            float cycle = (t / Mathf.Max(20f, cycleDurationSeconds)) % 1f;
            Color sky;
            Color panoTint;
            float nightFactor;
            float sunsetFactor;

            if (cycle < 0.52f)
            {
                sky = skyDay;
                panoTint = panoDay;
                nightFactor = 0f;
                sunsetFactor = 0f;
            }
            else if (cycle < 0.68f)
            {
                float p = Mathf.SmoothStep(0f, 1f, (cycle - 0.52f) / 0.16f);
                sky = Color.Lerp(skyDay, skySunset, p);
                panoTint = Color.Lerp(panoDay, panoSunset, p);
                nightFactor = p * 0.25f;
                sunsetFactor = p;
            }
            else if (cycle < 0.84f)
            {
                float p = Mathf.SmoothStep(0f, 1f, (cycle - 0.68f) / 0.16f);
                sky = Color.Lerp(skySunset, skyNight, p);
                panoTint = Color.Lerp(panoSunset, panoNight, p);
                nightFactor = Mathf.Lerp(0.25f, 1f, p);
                sunsetFactor = 1f - p;
            }
            else
            {
                float p = Mathf.SmoothStep(0f, 1f, (cycle - 0.84f) / 0.16f);
                sky = Color.Lerp(skyNight, skyDay, p);
                panoTint = Color.Lerp(panoNight, panoDay, p);
                nightFactor = 1f - p;
                sunsetFactor = 0f;
            }

            if (menuCamera != null) menuCamera.backgroundColor = sky;
            if (panoramaRenderer != null) panoramaRenderer.color = panoTint;
            if (skyOverlay != null)
            {
                skyOverlay.color = new Color(0.08f, 0.10f, 0.24f, nightFactor * 0.24f);
            }

            if (starRenderers != null)
            {
                for (int i = 0; i < starRenderers.Length; i++)
                {
                    if (starRenderers[i] == null) continue;
                    float twinkle = 0.55f + 0.45f * Mathf.Sin(t * (2f + (i % 4) * 0.55f) + i);
                    starRenderers[i].color = new Color(1f, 0.98f, 0.86f, nightFactor * twinkle);
                }
            }

            float warmGlowStrength = Mathf.Clamp01(0.15f + sunsetFactor * 0.40f + nightFactor * 0.73f);
            UpdateGlowArray(windowGlows, warmGlowStrength, t, 0f);
            UpdateGlowArray(lampGlows, warmGlowStrength, t, 1.7f);
        }

        private static void UpdateGlowArray(SpriteRenderer[] glows, float baseAlpha, float t, float seedOffset)
        {
            if (glows == null) return;
            for (int i = 0; i < glows.Length; i++)
            {
                var g = glows[i];
                if (g == null) continue;
                float flicker = 0.92f + 0.08f * Mathf.Sin(t * 3.1f + i * 1.3f + seedOffset);
                g.color = new Color(1f, 0.84f, 0.42f, baseAlpha * flicker);
            }
        }

        private void UpdateClouds(float dt)
        {
            if (clouds == null) return;
            for (int i = 0; i < clouds.Length; i++)
            {
                var c = clouds[i];
                if (c == null) continue;
                float spd = cloudSpeeds != null && i < cloudSpeeds.Length ? cloudSpeeds[i] : 0.25f;
                var pos = c.localPosition;
                pos.x += spd * dt;
                if (pos.x > cloudWrapX) pos.x = -cloudWrapX;
                else if (pos.x < -cloudWrapX) pos.x = cloudWrapX;
                c.localPosition = pos;
            }
        }

        private void UpdateSwayTargets(float t)
        {
            if (swayTargets == null || swayBasePos == null) return;
            for (int i = 0; i < swayTargets.Length; i++)
            {
                var tr = swayTargets[i];
                if (tr == null) continue;
                float angle = Mathf.Sin(t * 1.55f + swayPhase[i]) * 2.6f;
                tr.localEulerAngles = new Vector3(0f, 0f, angle);
            }
        }

        private void UpdateLegacyFlyers(float t)
        {
            if (ambientFlyers == null || flyerBasePos == null) return;
            for (int i = 0; i < ambientFlyers.Length; i++)
            {
                var tr = ambientFlyers[i];
                if (tr == null) continue;
                float x = Mathf.Repeat(flyerBasePos[i].x + t * (0.95f + i * 0.22f) + 14f, 28f) - 14f;
                float y = flyerBasePos[i].y + Mathf.Sin(t * (2.6f + i * 0.4f) + i) * 0.32f;
                tr.localPosition = new Vector3(x, y, flyerBasePos[i].z);
            }
        }

        private void UpdateFrameLoops(float t)
        {
            if (frameLoops == null) return;
            for (int i = 0; i < frameLoops.Length; i++)
            {
                var loop = frameLoops[i];
                if (loop.target == null || loop.frames == null || loop.frames.Length == 0) continue;
                float fps = loop.fps > 0.1f ? loop.fps : 6f;
                int idx = Mathf.FloorToInt((t + loop.phaseOffset) * fps) % loop.frames.Length;
                if (idx < 0) idx += loop.frames.Length;
                if (loop.frames[idx] != null) loop.target.sprite = loop.frames[idx];
            }
        }

        private void UpdateRoamers(float dt, float t)
        {
            if (roamers == null || roamerBasePos == null) return;
            for (int i = 0; i < roamers.Length; i++)
            {
                var r = roamers[i];
                if (r.renderer == null) continue;

                float yHop = 0f;
                if (roamerGrazing[i])
                {
                    roamerPauseTimer[i] -= dt;
                    Sprite[] eatSet = (r.eatFrames != null && r.eatFrames.Length > 0) ? r.eatFrames : r.walkFrames;
                    if (eatSet != null && eatSet.Length > 0)
                    {
                        float efps = r.eatFps > 0.1f ? r.eatFps : 2.5f;
                        int idx = Mathf.FloorToInt((t + r.phaseOffset) * efps) % eatSet.Length;
                        if (eatSet[idx] != null) r.renderer.sprite = eatSet[idx];
                    }

                    if (roamerPauseTimer[i] <= 0f)
                    {
                        roamerGrazing[i] = false;
                        roamerTargetX[i] = PickNextRoamTarget(i, r.minX, r.maxX);
                    }
                }
                else
                {
                    float delta = roamerTargetX[i] - roamerX[i];
                    float spd = r.moveSpeed > 0.05f ? r.moveSpeed : 0.55f;
                    if (Mathf.Abs(delta) <= spd * dt + 0.02f)
                    {
                        roamerX[i] = roamerTargetX[i];
                        roamerGrazing[i] = true;
                        roamerPauseTimer[i] = 2.2f + NextRand01(i) * 1.8f;
                    }
                    else
                    {
                        float dir = Mathf.Sign(delta);
                        roamerX[i] += dir * spd * dt;
                        roamerFacingRight[i] = dir > 0f;
                        r.renderer.flipX = !roamerFacingRight[i];

                        if (r.walkFrames != null && r.walkFrames.Length > 0)
                        {
                            float wfps = r.walkFps > 0.1f ? r.walkFps : 5.5f;
                            int idx = Mathf.FloorToInt((t + r.phaseOffset) * wfps) % r.walkFrames.Length;
                            if (r.walkFrames[idx] != null) r.renderer.sprite = r.walkFrames[idx];
                        }
                        yHop = Mathf.Abs(Mathf.Sin((t + r.phaseOffset) * 8f)) * 0.03f;
                    }
                }

                Vector3 baseP = roamerBasePos[i];
                r.renderer.transform.localPosition = new Vector3(roamerX[i], baseP.y + yHop, baseP.z);
            }
        }

        private void UpdateAnimatedFlyers(float dt, float t)
        {
            if (flyers == null || animatedFlyerBasePos == null) return;
            for (int i = 0; i < flyers.Length; i++)
            {
                var f = flyers[i];
                if (f.renderer == null) continue;

                if (f.frames != null && f.frames.Length > 0)
                {
                    float fps = f.fps > 0.1f ? f.fps : 7f;
                    int idx = Mathf.FloorToInt((t + f.phaseOffset) * fps) % f.frames.Length;
                    if (idx < 0) idx += f.frames.Length;
                    if (f.frames[idx] != null) f.renderer.sprite = f.frames[idx];
                }

                Vector3 baseP = animatedFlyerBasePos[i];
                float spd = Mathf.Abs(f.speedX) > 0.05f ? Mathf.Abs(f.speedX) : 1.0f;

                if (f.hoverInZone)
                {
                    float lo = Mathf.Min(f.zoneMinX, f.zoneMaxX);
                    float hi = Mathf.Max(f.zoneMinX, f.zoneMaxX);
                    float dir = animatedFlyerRight[i] ? 1f : -1f;
                    animatedFlyerX[i] += dir * spd * dt;
                    if (animatedFlyerX[i] >= hi)
                    {
                        animatedFlyerX[i] = hi;
                        animatedFlyerRight[i] = false;
                    }
                    else if (animatedFlyerX[i] <= lo)
                    {
                        animatedFlyerX[i] = lo;
                        animatedFlyerRight[i] = true;
                    }
                    f.renderer.flipX = !animatedFlyerRight[i];
                    float yWave = Mathf.Sin((t + f.phaseOffset) * f.bobFrequency) * f.bobAmplitude
                                + Mathf.Cos((t + f.phaseOffset) * f.bobFrequency * 1.7f) * (f.bobAmplitude * 0.35f);
                    f.renderer.transform.localPosition = new Vector3(animatedFlyerX[i], baseP.y + yWave, baseP.z);
                }
                else
                {
                    float wrap = f.wrapX > 1f ? f.wrapX : 13.5f;
                    float dir = f.speedX >= 0f ? 1f : -1f;
                    animatedFlyerX[i] += dir * spd * dt;
                    if (dir > 0f && animatedFlyerX[i] > wrap) animatedFlyerX[i] = -wrap;
                    else if (dir < 0f && animatedFlyerX[i] < -wrap) animatedFlyerX[i] = wrap;
                    f.renderer.flipX = dir < 0f;
                    float yWave = Mathf.Sin((t + f.phaseOffset) * f.bobFrequency) * f.bobAmplitude;
                    f.renderer.transform.localPosition = new Vector3(animatedFlyerX[i], baseP.y + yWave, baseP.z);
                }
            }
        }

        private void UpdateChimneySmoke(float t)
        {
            if (smokePuffs == null) return;
            for (int i = 0; i < smokePuffs.Length; i++)
            {
                var s = smokePuffs[i];
                if (s.renderer == null) continue;
                float life = s.lifetime > 0.2f ? s.lifetime : 3.6f;
                float p = Mathf.Repeat((t + s.phaseOffset) / life, 1f);
                float drift = s.driftX * p + Mathf.Sin(p * Mathf.PI * 2f + i) * 0.08f;
                float rise = s.riseHeight * p;
                s.renderer.transform.localPosition = s.spawnLocalPos + new Vector3(drift, rise, 0f);
                float sc = Mathf.Lerp(s.startScale, s.endScale, p);
                s.renderer.transform.localScale = new Vector3(sc, sc, 1f);
                float alpha = Mathf.Sin(p * Mathf.PI) * 0.72f;
                s.renderer.color = new Color(0.96f, 0.95f, 0.93f, alpha);
            }
        }

        private void UpdateFallingLeaves(float t)
        {
            if (fallingLeaves == null) return;
            for (int i = 0; i < fallingLeaves.Length; i++)
            {
                var leaf = fallingLeaves[i];
                if (leaf.renderer == null) continue;
                float dur = Mathf.Max(2f, leaf.fallDistance / Mathf.Max(0.1f, leaf.speed));
                float p = Mathf.Repeat((t + leaf.phaseOffset) / dur, 1f);
                float sway = Mathf.Sin((t + leaf.phaseOffset) * 2.1f) * leaf.swayAmp + p * 0.9f;
                float y = leaf.origin.y - p * leaf.fallDistance;
                leaf.renderer.transform.localPosition = new Vector3(leaf.origin.x + sway, y, leaf.origin.z);
                leaf.renderer.transform.localEulerAngles = new Vector3(0f, 0f, Mathf.Sin((t + leaf.phaseOffset) * 2.8f) * 32f);
                float alpha = Mathf.Sin(p * Mathf.PI) * 0.9f;
                leaf.renderer.color = new Color(1f, 1f, 1f, alpha);
            }
        }
    }
}
