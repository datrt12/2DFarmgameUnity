// ============================================================================
// [CHỨC NĂNG]: ForestTreeEffects — Hệ thống Thế giới (Thời gian, Mùa, Rừng, Thị trấn, Scene)
// [MODULE]:    Assets/Script/Core/World/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Thế giới (Thời gian, Mùa, Rừng, Thị trấn, Scene) trong dự án FarmGame.
// ============================================================================
using System;
using FarmGame.Audio;
using UnityEngine;

/// <summary>
/// Fluttering Stardew-style leaf particle spawned when chopping or felling a forest tree.
/// </summary>
public sealed class ForestTreeLeafParticle : MonoBehaviour
{
    private SpriteRenderer visual;
    private Vector3 velocity;
    private float swayPhase;
    private float swayFreq;
    private float swayAmp;
    private float spinSpeed;
    private float lifetime;
    private float elapsed;

    public static void SpawnBurst(Vector3 origin, Sprite leafA, Sprite leafB, int count, float spreadRadius = 0.9f)
    {
        if (leafA == null && leafB == null) return;
        for (int i = 0; i < count; i++)
        {
            Sprite sprite = i % 2 == 0 ? leafA : leafB;
            if (sprite == null) sprite = leafA != null ? leafA : leafB;
            if (sprite == null) continue;

            var go = new GameObject("ForestLeafParticle");
            Vector2 jitter = UnityEngine.Random.insideUnitCircle * spreadRadius;
            go.transform.position = origin + new Vector3(jitter.x, jitter.y, 0f);
            go.transform.localScale = Vector3.one * UnityEngine.Random.Range(0.85f, 1.15f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingLayerName = "NguoiChoi";
            sr.sortingOrder = 31500;

            var p = go.AddComponent<ForestTreeLeafParticle>();
            p.visual = sr;
            p.velocity = new Vector3(UnityEngine.Random.Range(-0.85f, 0.85f), UnityEngine.Random.Range(0.35f, 1.15f), 0f);
            p.swayPhase = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            p.swayFreq = UnityEngine.Random.Range(4.5f, 7.5f);
            p.swayAmp = UnityEngine.Random.Range(0.45f, 0.95f);
            p.spinSpeed = UnityEngine.Random.Range(-180f, 180f);
            p.lifetime = UnityEngine.Random.Range(0.85f, 1.45f);
        }
    }

    // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
    private void Update()
    {
        elapsed += Time.deltaTime;
        if (elapsed >= lifetime)
        {
            Destroy(gameObject);
            return;
        }

        // Gentle falling gravity with horizontal air sway
        velocity.y = Mathf.Max(velocity.y - Time.deltaTime * 2.1f, -0.85f);
        velocity.x = Mathf.Lerp(velocity.x, 0f, Time.deltaTime * 1.4f);
        float sway = Mathf.Sin(swayPhase + elapsed * swayFreq) * swayAmp;
        transform.position += new Vector3(velocity.x + sway, velocity.y, 0f) * Time.deltaTime;
        transform.Rotate(0f, 0f, spinSpeed * Time.deltaTime);

        if (visual != null)
        {
            float remain = lifetime - elapsed;
            var c = visual.color;
            c.a = Mathf.Clamp01(remain / 0.35f);
            visual.color = c;
        }
    }
}

/// <summary>
/// Detached falling canopy animation played when a mature forest tree is chopped down.
/// Pivots smoothly from the stump cut line to ±90°, sheds leaves, triggers loot + impact burst
/// when hitting the ground, then fades out cleanly while the stump remains in place.
/// </summary>
public sealed class ForestTreeFallingCanopy : MonoBehaviour
{
    private const float FallDuration = 0.82f;
    private const float BounceDuration = 0.14f;
    private const float FadeDuration = 0.34f;

    private SpriteRenderer visual;
    private Sprite leafA;
    private Sprite leafB;
    private float fallSign; // -1 = fall right (-90 deg), +1 = fall left (+90 deg)
    private float elapsed;
    private bool impacted;
    private float nextLeafTime;
    private Action<Vector3> onGroundImpact;
    private AudioClip impactClip;

    public static ForestTreeFallingCanopy Spawn(
        Vector3 pivotWorldPos,
        Vector3 worldScale,
        Sprite canopySprite,
        Sprite leafA,
        Sprite leafB,
        float fallSign,
        AudioClip impactClip,
        Action<Vector3> onGroundImpact)
    {
        if (canopySprite == null)
        {
            onGroundImpact?.Invoke(pivotWorldPos + new Vector3(fallSign < 0f ? 1.8f : -1.8f, 0f, 0f));
            return null;
        }

        var go = new GameObject("FallingTreeCanopy");
        go.transform.position = pivotWorldPos;
        go.transform.localScale = worldScale;

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = canopySprite;
        sr.sortingLayerName = "NguoiChoi";
        sr.sortingOrder = Mathf.Clamp(Mathf.RoundToInt(-pivotWorldPos.y * 100f) + 60, -32000, 32000);

        var anim = go.AddComponent<ForestTreeFallingCanopy>();
        anim.visual = sr;
        anim.leafA = leafA;
        anim.leafB = leafB;
        anim.fallSign = fallSign >= 0f ? 1f : -1f;
        anim.impactClip = impactClip;
        anim.onGroundImpact = onGroundImpact;
        anim.nextLeafTime = 0.10f;
        return anim;
    }

    private Vector3 EstimateLandingCenter()
    {
        // Canopy height is ~4.5 world units; center of fallen canopy lies ~2.2 units to the fall side
        float dirX = fallSign < 0f ? 1f : -1f;
        return transform.position + new Vector3(dirX * 2.1f, -0.25f, 0f);
    }

    // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
    private void Update()
    {
        elapsed += Time.deltaTime;

        if (elapsed < FallDuration)
        {
            float t = elapsed / FallDuration;
            // Stardew-like accelerating gravity curve (slow lean at start, fast slam at end)
            float eased = t * t * t * 0.65f + t * t * 0.35f;
            float angle = fallSign * 90f * eased;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);

            if (elapsed >= nextLeafTime)
            {
                nextLeafTime = elapsed + 0.14f;
                Vector3 canopyMid = transform.position + transform.up * 2.2f;
                ForestTreeLeafParticle.SpawnBurst(canopyMid, leafA, leafB, 2, 0.7f);
            }
            return;
        }

        if (!impacted)
        {
            impacted = true;
            transform.rotation = Quaternion.Euler(0f, 0f, fallSign * 90f);

            Vector3 landing = EstimateLandingCenter();
            ForestTreeLeafParticle.SpawnBurst(landing, leafA, leafB, 10, 1.15f);
            FarmActionFeedback.EmitTool(landing, EquipmentKind.Axe);
            FarmActionFeedback.EmitTool(transform.position, EquipmentKind.Axe);

            if (impactClip != null)
                GameplaySFXManager.PlayClip(impactClip, 0.72f, 0.93f, 1.03f, "tree_fall", 0.15f);
            else
                GameplaySFXManager.PlayTreeFall();

            var cb = onGroundImpact;
            onGroundImpact = null;
            cb?.Invoke(landing);
        }

        float afterImpact = elapsed - FallDuration;
        if (afterImpact < BounceDuration)
        {
            float bt = afterImpact / BounceDuration;
            float bounce = Mathf.Sin(bt * Mathf.PI) * 4.5f;
            transform.rotation = Quaternion.Euler(0f, 0f, fallSign * (90f - bounce));
            return;
        }

        transform.rotation = Quaternion.Euler(0f, 0f, fallSign * 90f);
        float fadeT = (afterImpact - BounceDuration) / FadeDuration;
        if (fadeT >= 1f)
        {
            Destroy(gameObject);
            return;
        }

        if (visual != null)
        {
            var c = visual.color;
            c.a = Mathf.Clamp01(1f - fadeT);
            visual.color = c;
        }
    }

    // [Hủy đối tượng] Dọn dẹp tài nguyên và ngắt kết nối sự kiện
    private void OnDestroy()
    {
        // Safety fallback: if destroyed before impact while scene is still live, still invoke drop callback
        if (!impacted && onGroundImpact != null && gameObject.scene.isLoaded)
        {
            var cb = onGroundImpact;
            onGroundImpact = null;
            cb.Invoke(EstimateLandingCenter());
        }
    }
}
