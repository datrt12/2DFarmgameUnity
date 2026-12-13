// ============================================================================
// [CHỨC NĂNG]: FarmActionFeedback — Hệ thống Canh tác Nông nghiệp
// [MODULE]:    Assets/Script/Core/Farming/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Canh tác Nông nghiệp trong dự án FarmGame.
// ============================================================================
using UnityEngine;

/// <summary>Brief pixel-sized impact particles for farming, chopping, mining, watering, and grass cutting.</summary>
public sealed class FarmActionFeedback : MonoBehaviour
{
    private Vector3 velocity;
    private float remaining;
    private SpriteRenderer visual;
    public static Sprite ParticleSprite;

    public static void Emit(Vector3 position, FarmActionKind kind)
    {
        Color color = kind switch
        {
            FarmActionKind.Hoe => new Color(.68f, .43f, .22f),
            FarmActionKind.Plant => new Color(.63f, .78f, .32f),
            FarmActionKind.Fertilize => new Color(.52f, .92f, .36f),
            FarmActionKind.Water or FarmActionKind.Refill => new Color(.30f, .74f, 1f),
            _ => new Color(1f, .85f, .35f)
        };
        float scale = kind == FarmActionKind.Hoe ? .045f : .038f;
        int count = (kind == FarmActionKind.Water || kind == FarmActionKind.Fertilize) ? 8 : 6;
        SpawnBurst(position, color, scale, count);
    }

    public static void EmitTool(Vector3 position, EquipmentKind kind)
    {
        Color color = kind switch
        {
            EquipmentKind.Axe => new Color(.72f, .47f, .24f),      // Wood chips
            EquipmentKind.Pickaxe => new Color(.88f, .86f, .78f),  // Stone / ore sparks
            EquipmentKind.Scythe => new Color(.45f, .82f, .34f),   // Cut grass blades
            EquipmentKind.Shovel => new Color(.68f, .48f, .28f),   // Dug soil
            _ => new Color(.68f, .43f, .22f)
        };
        SpawnBurst(position, color, .042f, 7);
    }

    private static void SpawnBurst(Vector3 position, Color color, float scale, int count)
    {
        if (ParticleSprite == null) return;
        for (int i = 0; i < count; i++)
        {
            var go = new GameObject("Farm action particle");
            go.transform.position = position + new Vector3(0f, -.1f, 0f);
            go.transform.localScale = Vector3.one * scale;
            var effect = go.AddComponent<FarmActionFeedback>();
            effect.visual = go.AddComponent<SpriteRenderer>();
            effect.visual.sprite = ParticleSprite;
            effect.visual.sortingLayerName = "Cursor";
            effect.visual.sortingOrder = 12;
            effect.visual.color = color;
            float angle = Mathf.PI * (i / (float)Mathf.Max(1, count - 1));
            effect.velocity = new Vector3(Mathf.Cos(angle) * .75f, Mathf.Sin(angle) * .95f + .22f, 0f);
            effect.remaining = .32f;
        }
    }

    // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
    private void Update()
    {
        remaining -= Time.deltaTime;
        if (remaining <= 0f) { Destroy(gameObject); return; }
        velocity += Vector3.down * (Time.deltaTime * 3f);
        transform.position += velocity * Time.deltaTime;
        var color = visual.color;
        color.a = Mathf.Clamp01(remaining / .15f);
        visual.color = color;
    }
}
