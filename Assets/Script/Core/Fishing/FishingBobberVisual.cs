// ============================================================================
// [CHỨC NĂNG]: FishingBobberVisual — Hệ thống Câu cá Nhịp điệu
// [MODULE]:    Assets/Script/Core/Fishing/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Câu cá Nhịp điệu trong dự án FarmGame.
// ============================================================================
using UnityEngine;

namespace FarmGame.Fishing
{
    /// <summary>
    /// World-space fishing line, floating bobber with water ripples, "HIT!" indicator,
    /// and celebratory caught-fish jump arc from water back to the player.
    /// </summary>
    [DefaultExecutionOrder(260)]
    public sealed class FishingBobberVisual : MonoBehaviour
    {
        private Transform ownerTransform;
        private PlayerHeldItem ownerHeldItem;
        private Vector3 castStart;
        private Vector3 waterPoint;
        private Vector3 rodTipOffset;
        private float castElapsed;
        private float castDuration = 0.34f;
        private bool inWater;
        private bool biting;
        private float biteStartTime;
        private float bobPhase;

        private SpriteRenderer bobberSr;
        private SpriteRenderer rippleSr;
        private SpriteRenderer hitBannerSr;
        private LineRenderer line;
        private Material lineMaterial;

        public Vector3 BobberWorldPosition => bobberSr != null ? bobberSr.transform.position : waterPoint;

        public static FishingBobberVisual Spawn(
            Transform owner,
            Vector3 rodTipLocalOffset,
            Vector3 targetWaterWorld,
            FishingDatabase db)
        {
            var go = new GameObject("FishingBobberVisual");
            var vis = go.AddComponent<FishingBobberVisual>();
            vis.ownerTransform = owner;
            vis.ownerHeldItem = owner != null ? owner.GetComponent<PlayerHeldItem>() : null;
            vis.rodTipOffset = rodTipLocalOffset;
            vis.castStart = vis.GetRodTipWorld();
            vis.waterPoint = targetWaterWorld;
            vis.castElapsed = 0f;
            vis.inWater = false;
            vis.BuildChildren(db);
            return vis;
        }

        private void BuildChildren(FishingDatabase db)
        {
            // Curved fishing line from rod tip to bobber
            var lineGo = new GameObject("FishingLine");
            lineGo.transform.SetParent(transform, false);
            line = lineGo.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 10;
            line.startWidth = 0.032f;
            line.endWidth = 0.024f;
            line.sortingLayerName = "NguoiChoi";
            line.sortingOrder = 31000;
            line.startColor = new Color(0.95f, 0.96f, 0.98f, 0.85f);
            line.endColor = new Color(0.82f, 0.90f, 0.96f, 0.85f);
            var shader = Shader.Find("Sprites/Default");
            if (shader != null)
            {
                lineMaterial = new Material(shader);
                line.material = lineMaterial;
            }

            // Concentric water ripple ring under bobber
            var rippleGo = new GameObject("WaterRipple");
            rippleGo.transform.SetParent(transform, false);
            rippleGo.transform.position = waterPoint;
            rippleSr = rippleGo.AddComponent<SpriteRenderer>();
            rippleSr.sprite = CreateRingSprite();
            rippleSr.sortingLayerName = "NguoiChoi";
            rippleSr.sortingOrder = 30990;
            rippleSr.color = new Color(0.85f, 0.96f, 1f, 0f);

            // Bobber sprite
            var bobGo = new GameObject("Bobber");
            bobGo.transform.SetParent(transform, false);
            bobGo.transform.position = castStart;
            bobberSr = bobGo.AddComponent<SpriteRenderer>();
            bobberSr.sprite = db != null ? db.bobberSprite : null;
            bobberSr.sortingLayerName = "NguoiChoi";
            bobberSr.sortingOrder = 31010;
            bobGo.transform.localScale = Vector3.one * 0.42f;

            // Golden "HIT!" sprite (shown only during bite window)
            var hitGo = new GameObject("HitBanner");
            hitGo.transform.SetParent(transform, false);
            hitBannerSr = hitGo.AddComponent<SpriteRenderer>();
            hitBannerSr.sprite = db != null ? db.hitBannerSprite : null;
            hitBannerSr.sortingLayerName = "NguoiChoi";
            hitBannerSr.sortingOrder = 31900;
            hitGo.transform.localScale = Vector3.one * 0.52f;
            hitGo.SetActive(false);

            UpdateLine(castStart);
        }

        public bool IsInWater => inWater;

        public void SetBiting(bool active)
        {
            biting = active;
            biteStartTime = Time.time;
            if (hitBannerSr != null)
            {
                hitBannerSr.gameObject.SetActive(active && hitBannerSr.sprite != null);
                if (active && ownerTransform != null)
                    hitBannerSr.transform.position = ownerTransform.position + new Vector3(0f, 2.25f, 0f);
            }
            if (active)
                FarmActionFeedback.Emit(waterPoint, FarmActionKind.Water);
        }

        public void SetMinigameTension(bool active)
        {
            biting = false;
            if (hitBannerSr != null) hitBannerSr.gameObject.SetActive(false);
            if (active)
                FarmActionFeedback.Emit(waterPoint, FarmActionKind.Water);
        }

        public static void SpawnCaughtFishArc(Sprite fishSprite, Vector3 fromWater, Vector3 toPlayer)
        {
            if (fishSprite == null) return;
            var go = new GameObject("CaughtFishJumpArc");
            go.transform.position = fromWater;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = fishSprite;
            sr.sortingLayerName = "NguoiChoi";
            sr.sortingOrder = 31800;
            go.transform.localScale = Vector3.one * 0.72f;

            var arc = go.AddComponent<CaughtFishArcAnim>();
            arc.Init(fromWater, toPlayer + Vector3.up * 1.25f, 0.58f);
        }

        private Vector3 GetRodTipWorld()
        {
            if (ownerHeldItem != null) return ownerHeldItem.GetToolTipWorldPosition();
            return ownerTransform != null ? ownerTransform.position + rodTipOffset : waterPoint;
        }

        // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
        private void Update()
        {
            Vector3 rodPos = GetRodTipWorld();

            if (!inWater)
            {
                castElapsed += Time.deltaTime;
                float t = Mathf.Clamp01(castElapsed / castDuration);
                float arcHeight = Mathf.Sin(t * Mathf.PI) * 1.65f;
                Vector3 pos = Vector3.Lerp(rodPos, waterPoint, t) + Vector3.up * arcHeight;
                if (bobberSr != null) bobberSr.transform.position = pos;
                UpdateLine(pos);

                if (t >= 1f)
                {
                    inWater = true;
                    FarmActionFeedback.Emit(waterPoint, FarmActionKind.Water);
                }
                return;
            }

            bobPhase += Time.deltaTime;
            float bobOffset = biting
                ? -0.14f + Mathf.Sin((Time.time - biteStartTime) * 42f) * 0.06f
                : Mathf.Sin(bobPhase * 3.8f) * 0.045f;

            Vector3 bobPos = waterPoint + new Vector3(0f, bobOffset, 0f);
            if (bobberSr != null) bobberSr.transform.position = bobPos;
            UpdateLine(bobPos);

            if (rippleSr != null)
            {
                float cycle = (bobPhase * (biting ? 2.6f : 0.85f)) % 1f;
                float scale = Mathf.Lerp(0.35f, biting ? 1.55f : 1.05f, cycle);
                rippleSr.transform.position = waterPoint;
                rippleSr.transform.localScale = new Vector3(scale, scale * 0.55f, 1f);
                var c = rippleSr.color;
                c.a = (1f - cycle) * (biting ? 0.85f : 0.42f);
                rippleSr.color = c;
            }

            if (biting && hitBannerSr != null && hitBannerSr.gameObject.activeSelf && ownerTransform != null)
            {
                float dt = Time.time - biteStartTime;
                float pop = dt < 0.14f ? Mathf.Lerp(0.25f, 0.62f, dt / 0.14f) : 0.55f + Mathf.Sin(dt * 14f) * 0.04f;
                hitBannerSr.transform.position = ownerTransform.position + new Vector3(0f, 2.25f + Mathf.Sin(dt * 10f) * 0.06f, 0f);
                hitBannerSr.transform.localScale = Vector3.one * pop;
            }
        }

        // [Cập nhật cuối khung] Đồng bộ hiển thị, camera hoặc vị trí sau Update
        private void LateUpdate()
        {
            // Runs AFTER PlayerHeldItem.LateUpdate (order 100) so the line always starts at the exact live rod tip!
            Vector3 currentBobberPos = bobberSr != null ? bobberSr.transform.position : waterPoint;
            UpdateLine(currentBobberPos);
        }

        private void UpdateLine(Vector3 bobberPos)
        {
            if (line == null) return;
            Vector3 rodPos = GetRodTipWorld();
            int count = line.positionCount;
            float sag = inWater ? (biting ? 0.06f : 0.24f) : 0.12f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)(count - 1);
                Vector3 p = Vector3.Lerp(rodPos, bobberPos, t);
                p.y -= Mathf.Sin(t * Mathf.PI) * sag;
                line.SetPosition(i, p);
            }
        }

        // [Hủy đối tượng] Dọn dẹp tài nguyên và ngắt kết nối sự kiện
        private void OnDestroy()
        {
            if (lineMaterial != null) Destroy(lineMaterial);
        }

        private static Sprite cachedRingSprite;

        private static Sprite CreateRingSprite()
        {
            if (cachedRingSprite != null) return cachedRingSprite;
            const int size = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            float center = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                    bool onRing = d >= 11.5f && d <= 14.0f;
                    tex.SetPixel(x, y, onRing ? Color.white : Color.clear);
                }
            }
            tex.Apply();
            cachedRingSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 32f);
            return cachedRingSprite;
        }
    }

    internal sealed class CaughtFishArcAnim : MonoBehaviour
    {
        private Vector3 startPos;
        private Vector3 endPos;
        private float duration;
        private float elapsed;

        public void Init(Vector3 start, Vector3 end, float seconds)
        {
            startPos = start;
            endPos = end;
            duration = Mathf.Max(0.15f, seconds);
        }

        // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
        private void Update()
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            Vector3 p = Vector3.Lerp(startPos, endPos, t);
            p.y += Mathf.Sin(t * Mathf.PI) * 2.0f;
            transform.position = p;
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-35f, 360f, t));
            if (t >= 1f) Destroy(gameObject);
        }
    }
}
