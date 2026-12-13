// ============================================================================
// [CHỨC NĂNG]: ToolDefinition — Hệ thống Công cụ & Tài nguyên
// [MODULE]:    Assets/Script/Core/Equipment/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Công cụ & Tài nguyên trong dự án FarmGame.
// ============================================================================
using UnityEngine;

public enum EquipmentTier { Wood, Copper, Silver, Gold, Diamond, Crimson }
public enum EquipmentKind { Sword, Dagger, Pickaxe, Axe, Hoe, Shovel, Scythe }
[CreateAssetMenu(menuName="FarmGame/Equipment/Tool Definition")]
public sealed class ToolDefinition : ScriptableObject
{
    public ItemData item;
    public EquipmentKind kind;
    public EquipmentTier tier;
    [Min(1)] public int power=1, stamina=2;
    [Min(.15f)] public float duration=.72f;
    [Min(.3f)] public float reach=1.3f;
    [Range(0,2)] public int areaRadius;
    [Min(.1f)] public float visualLength=.68f;
    public Vector2 grip=new(.15f,.15f);
    public Color rarity=Color.white;
    public AudioClip impact;
    public string Stats => $"{tier} · {kind}\nHiệu quả / sát thương: {power}\nThao tác: {duration:0.00}s · Tầm: {reach:0.0}\nThể lực: {stamina} / lần";
    public string Tooltip => $"<color=#{ColorUtility.ToHtmlStringRGB(rarity)}><b>{item.itemName}</b></color>\n{Stats}\n{item.description}\nGiá bán: {item.SellPrice} xu";
}
