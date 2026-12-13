// ============================================================================
// [CHỨC NĂNG]: Vật phẩm Rơi Hoàn thành Hướng dẫn
// [MODULE]:    Assets/Script/Core/Tutorial/
// [MÔ TẢ]:     Hiển thị hào quang vàng, mũi tên nổi và xử lý nhặt vật phẩm để hoàn thành từng bước hướng dẫn.
// ============================================================================
using System;
using UnityEngine;

namespace FarmGame.Tutorial
{
    [RequireComponent(typeof(Collectable))]
    public sealed class TutorialStepPickup : MonoBehaviour
    {
        public TutorialStepType Step { get; private set; }
        public Collectable Collectable { get; private set; }
        public bool IsCollected { get; private set; }

        public event Action<TutorialStepType, TutorialStepPickup> OnStepPickupCollected;

        private SpriteRenderer haloRenderer;
        private TextMesh labelMesh;
        private Texture2D ringTex;
        private Sprite ringSprite;
        private float spawnTime;

        public static TutorialStepPickup Spawn(TutorialStepType step, ItemData item, int amount, Vector3 origin, Vector3 target, string labelText = null)
        {
            if (item == null) return null;
            var collectable = Collectable.SpawnDrop(item, Mathf.Max(1, amount), origin, target);
            if (collectable == null) return null;

            collectable.SetPickupDelay(0.35f);
            var trigger = collectable.GetComponent<CircleCollider2D>();
            if (trigger != null) trigger.radius = 0.55f;

            var comp = collectable.gameObject.AddComponent<TutorialStepPickup>();
            comp.Initialize(step, collectable, labelText ?? item.itemName);
            return comp;
        }

        private void Initialize(TutorialStepType step, Collectable collectable, string labelText)
        {
            Step = step;
            Collectable = collectable;
            spawnTime = Time.time;

            if (Collectable != null)
                Collectable.Collected += HandleCollectablePickedUp;

            // Extra generous trigger on a dedicated child so touching the halo completes cleanly
            var extraTrigger = new GameObject("PickupRadius");
            extraTrigger.transform.SetParent(transform, false);
            var col = extraTrigger.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.72f;

            // Ground golden halo ring
            CreateHaloRing();

            // Crisp floating world label above the item drop
            var labelGo = new GameObject("DropLabel");
            labelGo.transform.SetParent(transform, false);
            labelGo.transform.localPosition = new Vector3(0f, 0.72f, 0f);
            labelMesh = labelGo.AddComponent<TextMesh>();
            labelMesh.text = $"Nhặt: {labelText}";
            labelMesh.anchor = TextAnchor.MiddleCenter;
            labelMesh.alignment = TextAlignment.Center;
            labelMesh.fontSize = 42;
            labelMesh.characterSize = 0.055f;
            labelMesh.fontStyle = FontStyle.Bold;
            labelMesh.color = new Color(1f, 0.93f, 0.45f, 1f);
            var font = GameText.NativeFont;
            if (font != null)
            {
                labelMesh.font = font;
                var mr = labelMesh.GetComponent<MeshRenderer>();
                mr.sharedMaterial = font.material;
                mr.sortingLayerName = "NguoiChoi";
                mr.sortingOrder = 30010;
            }
        }

        private void CreateHaloRing()
        {
            const int size = 32;
            ringTex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            Vector2 center = new((size - 1) * 0.5f, (size - 1) * 0.5f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), center);
                    if (d >= 10.5f && d <= 13.8f)
                        ringTex.SetPixel(x, y, new Color(1f, 0.85f, 0.25f, 0.88f));
                    else if (d < 10.5f)
                        ringTex.SetPixel(x, y, new Color(1f, 0.90f, 0.35f, 0.16f));
                    else
                        ringTex.SetPixel(x, y, Color.clear);
                }
            }
            ringTex.Apply();
            ringSprite = Sprite.Create(ringTex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 24f);

            var haloGo = new GameObject("TutorialHalo");
            haloGo.transform.SetParent(transform, false);
            haloGo.transform.localPosition = new Vector3(0f, -0.08f, 0f);
            haloRenderer = haloGo.AddComponent<SpriteRenderer>();
            haloRenderer.sprite = ringSprite;
            haloRenderer.sortingLayerName = "MatDat";
            haloRenderer.sortingOrder = 5;
        }

        private void Update()
        {
            if (IsCollected) return;
            float t = Time.unscaledTime;
            if (haloRenderer != null)
            {
                float pulse = 0.92f + Mathf.Sin(t * 4.5f) * 0.14f;
                haloRenderer.transform.localScale = new Vector3(pulse, pulse * 0.72f, 1f);
            }
            if (labelMesh != null)
            {
                labelMesh.transform.localPosition = new Vector3(0f, 0.72f + Mathf.Sin(t * 3.8f) * 0.08f, 0f);
            }
        }

        private void OnTriggerEnter2D(Collider2D other) => CheckPlayerTouch(other);
        private void OnTriggerStay2D(Collider2D other) => CheckPlayerTouch(other);

        private void CheckPlayerTouch(Collider2D other)
        {
            if (IsCollected || Time.time < spawnTime + 0.35f) return;
            if (other == null || !other.CompareTag("Player")) return;

            var inv = other.GetComponentInParent<Inventory>();
            if (Collectable != null && inv != null && Collectable.TryCollect(inv))
                return;

            // Safety fallback: never softlock tutorial if inventory happened to be full
            if (Collectable == null || !Collectable.CanPickup) return;
            NotifyCollected();
            Destroy(gameObject);
        }

        private void HandleCollectablePickedUp() => NotifyCollected();

        public void NotifyCollected()
        {
            if (IsCollected) return;
            IsCollected = true;
            OnStepPickupCollected?.Invoke(Step, this);
        }

        private void OnDestroy()
        {
            if (Collectable != null) Collectable.Collected -= HandleCollectablePickedUp;
            if (ringSprite != null) Destroy(ringSprite);
            if (ringTex != null) Destroy(ringTex);
        }
    }
}
