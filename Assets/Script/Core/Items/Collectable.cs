// ============================================================================
// [CHỨC NĂNG]: Vật phẩm Rơi & Cơ chế Hút Nhặt
// [MODULE]:    Assets/Script/Core/Items/
// [MÔ TẢ]:     Tạo vật phẩm rơi trên bản đồ và tự động hút cộng vào túi đồ khi nhân vật lại gần.
// ============================================================================
using FarmGame.Audio;
using UnityEngine;

public class Collectable : MonoBehaviour
{
    [SerializeField] private ItemData itemData;
    [SerializeField] private int quantity = 1;
    private SpriteRenderer itemVisual;
    // Indicators only read the authored renderer; never replace or resize it.
    public SpriteRenderer VisualRenderer
    {
        get
        {
            if (itemVisual != null && itemVisual.enabled) return itemVisual;
            foreach (var renderer in GetComponentsInChildren<SpriteRenderer>())
                if (renderer.enabled && renderer.sprite != null && renderer.name != "Pickup chevron")
                { itemVisual = renderer; break; }
            return itemVisual;
        }
    }
    private bool collected, thrown;
    private float pickupAt, flightTime;
    private Vector3 launch, destination;
    private float nextPickupCheck;
    private Collider2D pickupTrigger;
    private readonly Collider2D[] overlapping = new Collider2D[16];
    public ItemData Item => itemData;
    public int Quantity => quantity;
    public bool CanPickup => !collected && Time.time >= pickupAt;
    public void SetPickupDelay(float seconds) => pickupAt = Time.time + Mathf.Max(0f, seconds);
    public event System.Action Collected;

    public static Collectable SpawnDrop(ItemData item, int amount, Vector3 origin, Vector3 target)
    {
        if (item == null || amount <= 0 || !Finite(origin) || !Finite(target)) return null;
        var go = new GameObject(item.name + " (Dropped)");
        go.transform.position = origin;
        var pickup = go.AddComponent<Collectable>();
        pickup.itemData = item; pickup.quantity = amount;
        pickup.launch = origin; pickup.destination = target;
        pickup.pickupAt = Time.time + 1.1f; pickup.thrown = true;
        var trigger = go.AddComponent<CircleCollider2D>();
        trigger.isTrigger = true; trigger.radius = .24f;
        pickup.pickupTrigger = trigger;
        var visual = new GameObject("Item sprite").AddComponent<SpriteRenderer>();
        visual.transform.SetParent(go.transform, false);
        visual.sprite = item.icon != null ? item.icon : FarmActionFeedback.ParticleSprite;
        visual.sortingLayerName = "NguoiChoi";
        pickup.itemVisual = visual;
        if (visual.sprite != null)
        {
            float extent = Mathf.Max(visual.sprite.bounds.size.x, visual.sprite.bounds.size.y);
            visual.transform.localScale = Vector3.one * (.38f / Mathf.Max(.01f, extent));
        }
        go.AddComponent<WorldDepthSorting>();
        return pickup;
    }

    // [Kích hoạt] Đăng ký lắng nghe sự kiện hệ thống
    private void OnEnable() { if (GetComponent<WorldItemIndicator>() == null) gameObject.AddComponent<WorldItemIndicator>(); }
    private static bool Finite(Vector3 p) => !float.IsNaN(p.x) && !float.IsNaN(p.y) && !float.IsNaN(p.z) &&
        !float.IsInfinity(p.x) && !float.IsInfinity(p.y) && !float.IsInfinity(p.z);
    // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
    private void Update()
    {
        if (!thrown) return;
        flightTime += Time.deltaTime;
        float t = Mathf.Clamp01(flightTime / .28f);
        transform.position = Vector3.Lerp(launch, destination, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * .28f);
        if (t >= 1) { transform.position = destination; thrown = false; }
    }
    public bool TryCollect(Inventory inventory)
    {
        if (inventory == null || !CanPickup || itemData == null || quantity <= 0) return false;
        collected = true;
        if (!inventory.AddItem(itemData, quantity)) { collected = false; return false; }
        GameplaySFXManager.PlayItemPickup();
        Collected?.Invoke();Destroy(gameObject); return true;
    }
    // [Va chạm Trigger] Xử lý khi nhân vật hoặc vật thể đi vào vùng tương tác
    private void OnTriggerEnter2D(Collider2D collision) => TryPickup(collision);
    private void OnTriggerStay2D(Collider2D collision) => TryPickup(collision);
    // [Cập nhật vật lý] Xử lý di chuyển và va chạm Rigidbody2D theo chu kỳ cố định
    private void FixedUpdate()
    {
        // Sleeping player bodies do not consistently receive Stay callbacks. Query
        // actual overlap after the delay too, so standing still can still pick up.
        if (!CanPickup || Time.time < nextPickupCheck) return;
        nextPickupCheck = Time.time + .15f;
        if (pickupTrigger == null) pickupTrigger = GetComponent<Collider2D>();
        if (pickupTrigger == null || !pickupTrigger.enabled) return;
        int count = pickupTrigger.Overlap(new ContactFilter2D { useTriggers = false }, overlapping);
        for (int i = 0; i < count && !collected; i++) TryPickup(overlapping[i]);
    }
    private void TryPickup(Collider2D collision)
    {
        if (!collision.CompareTag("Player")) return;
        TryCollect(collision.GetComponentInParent<Inventory>());
    }
}

