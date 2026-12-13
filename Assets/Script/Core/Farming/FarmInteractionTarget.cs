// ============================================================================
// [CHỨC NĂNG]: Xác định Ô Canh tác Mục tiêu
// [MODULE]:    Assets/Script/Core/Farming/
// [MÔ TẢ]:     Tính toán ô Tilemap dưới con trỏ chuột/hướng nhìn và phân loại hành động hợp lệ.
// ============================================================================
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

public enum FarmActionKind { None, Hoe, Plant, Harvest, Water, Refill, Fertilize }
public enum FarmingNotice { None, CannotHoe, CanFull, CanEmpty, WinterFrozen, WrongSeason, AlreadyFertilized, FertilizeNeedsTilled }

public struct FarmTarget
{
    public Vector3Int Cell;
    public Vector3 Center;
    public FarmActionKind Kind;
    public FarmingNotice Notice;
    public bool Visible, Valid;
    public string Hint;
    public CropData Crop;
    public CropPlant Plant;
}

/// <summary>The cursor and actual farming operation share this single set of rules.</summary>
[DefaultExecutionOrder(-100)]
public sealed class FarmInteractionTarget : MonoBehaviour
{
    public HotbarUI hotbar;
    public Inventory inventory;
    public FarmSoilManager soil;
    public FarmCropManager crops;
    public Tilemap ground;
    public CropData[] cropCatalog;
    public FarmTarget Current { get; private set; }
    public float Reach => hotbar?.GetSelectedItem()?.equipment?.kind==EquipmentKind.Hoe ? hotbar.GetSelectedItem().equipment.reach : soil == null ? 1.5f : soil.MaxHoeDistance;
    private Camera worldCamera;
    private InventoryUI inventoryUI;
    private TradingUI trading;
    private DialogueManager dialogue;
    private PlayerMovement cachedMovement;
    private WateringCanController cachedWateringCan;
    private readonly List<RaycastResult> uiHits = new List<RaycastResult>();
    private readonly List<RaycastHit2D> worldHits = new List<RaycastHit2D>(16);
    private PointerEventData pointer;
    private EventSystem pointerSystem;

    // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
    private void Awake() => BindScene();
    // [Khởi chạy] Đăng ký sự kiện và đồng bộ dữ liệu sau khi các đối tượng đã sẵn sàng
    private void Start() => BindScene();
    // [Kích hoạt] Đăng ký lắng nghe sự kiện hệ thống
    private void OnEnable() => SceneManager.sceneLoaded += SceneLoaded;
    // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
    private void OnDisable() { SceneManager.sceneLoaded -= SceneLoaded; Current = default; }
    private void SceneLoaded(Scene scene, LoadSceneMode mode)
    {
        GetComponent<PlayerFarmActions>()?.CancelAction();
        BindScene();
    }

    public void BindScene()
    {
        if (inventory == null) inventory = GetComponent<Inventory>();
        if (cachedMovement == null) cachedMovement = GetComponent<PlayerMovement>();
        if (cachedWateringCan == null) cachedWateringCan = GetComponent<WateringCanController>();
        if (hotbar == null) hotbar = FindFirstObjectByType<HotbarUI>();
        soil = FindFirstObjectByType<FarmSoilManager>();
        crops = FindFirstObjectByType<FarmCropManager>();
        ground = soil != null ? soil.FarmableTilemap : FindFirstObjectByType<WaterSourceDetector>()?.waterMap;
        worldCamera = GetComponentInChildren<Camera>() ?? Camera.main;
        inventoryUI = FindFirstObjectByType<InventoryUI>();
        trading = FindFirstObjectByType<TradingUI>(FindObjectsInactive.Include);
        dialogue = FindFirstObjectByType<DialogueManager>();
    }

    public bool InputBlocked
    {
        get
        {
            if (FarmDungeon.DungeonPlayer.MovementBlocked) return true;
            if (CalendarUI.IsOpen) return true;
            if (inventoryUI != null && inventoryUI.IsOpen) return true;
            if (trading != null && trading.IsOpen()) return true;
            if (FarmGame.NPCShop.NPCShopState.AnyOpen) return true;
            if (dialogue != null && dialogue.IsDialogueOpen()) return true;
            if (EventSystem.current == null || Mouse.current == null) return false;
            uiHits.Clear();
            if(pointer==null||pointerSystem!=EventSystem.current){pointerSystem=EventSystem.current;pointer=new PointerEventData(pointerSystem);}
            pointer.position=Mouse.current.position.ReadValue();
            EventSystem.current.RaycastAll(pointer, uiHits);
            return uiHits.Count > 0;
        }
    }

    // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
    private void Update()
    {
        // Scene bindings refresh on sceneLoaded; towns intentionally have no farming managers.
        if (ground == null || InputBlocked) { Current = default; return; }
        if(Mouse.current==null){var facing=cachedMovement!=null?cachedMovement.Facing:Vector2.down;Current=EvaluateCell(ground.WorldToCell(transform.position+(Vector3)facing*.9f));return;}
        if (worldCamera == null) worldCamera = Camera.main;
        if (worldCamera == null) { Current = default; return; }
        var ray = worldCamera.ScreenPointToRay(Mouse.current.position.ReadValue());
        var plane = new Plane(Vector3.forward, Vector3.zero);
        Current = plane.Raycast(ray, out float distance) ? EvaluateCell(ground.WorldToCell(ray.GetPoint(distance))) : default;
    }

    public FarmTarget EvaluateCell(Vector3Int cell, ItemData lockedItem = null, int lockedSlot = -1)
    {
        var target = new FarmTarget { Cell = cell, Hint = "" };
        if (ground == null || inventory == null || hotbar == null) return target;
        target.Center = ground.GetCellCenterWorld(cell);
        var selected = lockedItem != null ? lockedItem : hotbar.GetSelectedItem();
        var can = cachedWateringCan != null ? cachedWateringCan : (cachedWateringCan = GetComponent<WateringCanController>());
        var plant = crops!=null?crops.GetCrop(cell):null;
        target.Plant = plant;
        if(selected!=null&&selected.toolType==ToolType.WateringCan&&can!=null)
        {
            target.Kind=can.SourceAt(target.Center)!=null?FarmActionKind.Refill:FarmActionKind.Water;
            target.Hint=target.Kind==FarmActionKind.Refill?"LẤY NƯỚC · E / Chuột trái":"TƯỚI NƯỚC · E / Chuột trái";
        }
        else if (plant != null && plant.IsMature)
        {
            target.Kind = FarmActionKind.Harvest; target.Crop = plant.Data;
            target.Hint = "THU HOẠCH  ·  Chuột trái";
        }
        else if (selected != null && selected.IsFertilizer())
        {
            target.Kind = FarmActionKind.Fertilize;
            target.Hint = "BÓN PHÂN  ·  Chuột trái / E";
        }
        else if (selected != null && selected.itemCategory == ItemCategory.Tool && selected.toolType == ToolType.Hoe)
        {
            target.Kind = FarmActionKind.Hoe; target.Hint = "CUỐC ĐẤT  ·  Chuột trái";
        }
        else if (selected != null && selected.itemCategory == ItemCategory.Seed)
        {
            target.Kind = FarmActionKind.Plant; target.Hint = "GIEO HẠT  ·  Chuột trái";
            target.Crop = ResolveCropForSeed(selected);
        }
        else return target;

        target.Visible = true;
        if (Vector2.Distance(transform.position, target.Center) > Reach) return Invalid(target,"Quá xa · Hãy đến gần ô đất");
        if(target.Kind==FarmActionKind.Refill)
        {
            if(can.CurrentWater>=can.Capacity)return Invalid(target,"Bình tưới đã đầy",FarmingNotice.CanFull);
            if(!can.SourceAt(target.Center).CanRefill(transform.position,target.Center,Reach))return Invalid(target,"Không thể lấy nước qua vật cản");
            target.Valid=true;return target;
        }
        if(soil==null||crops==null)return Invalid(target,"Khu vực này không có đất canh tác");
        Physics2D.Linecast(transform.position,target.Center,ContactFilter2D.noFilter,worldHits);
        foreach (var hit in worldHits)
        {
            if (hit.collider == null || hit.collider.isTrigger || hit.transform.IsChildOf(transform) || hit.transform == transform) continue;
            return Invalid(target,"Có vật cản trước ô đất");
        }
        if (target.Kind == FarmActionKind.Harvest)
        {
            if (target.Crop.harvestItem == null) return Invalid(target,"Cây chưa có dữ liệu thu hoạch");
            if (!inventory.CanAddItem(target.Crop.harvestItem,target.Crop.harvestAmount)) return Invalid(target,"Túi đồ đầy · Cần chỗ cho nông sản");
        }
        else if(target.Kind==FarmActionKind.Water)
        {
            if(soil.IsFrozenWinterOutdoor(cell))return Invalid(target,"Đất mùa đông ngoài trời đang đóng băng!",FarmingNotice.WinterFrozen);
            if(!soil.IsTilled(cell))return Invalid(target,"Bạn cần cuốc đất trước khi tưới!");
            if(soil.IsWet(cell))return Invalid(target,"Đất đã được tưới");
            if(can.CurrentWater<=0)return Invalid(target,"🪣 Bình tưới đã hết nước! Hãy đến sông để lấy thêm.",FarmingNotice.CanEmpty);
        }
        else if (target.Kind == FarmActionKind.Fertilize)
        {
            if (soil.IsFrozenWinterOutdoor(cell))
                return Invalid(target, "Mùa đông không thể bón phân ngoài trời! Hãy vào Nhà kính.", FarmingNotice.WinterFrozen);
            if (!soil.IsTilled(cell))
                return Invalid(target, "Bạn cần cuốc đất trước khi bón phân!", FarmingNotice.FertilizeNeedsTilled);
            if (soil.IsFertilized(cell))
                return Invalid(target, "Ô đất này đã được bón phân rồi!", FarmingNotice.AlreadyFertilized);
            int slot = lockedSlot >= 0 ? lockedSlot : hotbar.GetSelectedIndex();
            var items = inventory.GetItems();
            if (slot >= items.Count || items[slot] == null || items[slot].item != selected || items[slot].quantity <= 0)
                return Invalid(target, "Không còn phân bón trong ô đã chọn");
        }
        else if (plant != null) return Invalid(target,"Cây đang lớn · Chờ cây chín");
        else if (target.Kind == FarmActionKind.Hoe && soil.IsFrozenWinterOutdoor(cell))
            return Invalid(target,"Mùa đông không thể cuốc đất ngoài trời! Hãy trồng trong Nhà kính.",FarmingNotice.WinterFrozen);
        else if (target.Kind == FarmActionKind.Hoe && soil.IsTilled(cell)) return Invalid(target,"Đất đã cuốc · Chọn hạt giống để gieo");
        else if(target.Kind==FarmActionKind.Hoe&&!soil.CanHoe(cell))return Invalid(target,"Không thể cuốc ô này");
        else if (target.Kind == FarmActionKind.Plant)
        {
            if (target.Crop == null) return Invalid(target,"Hạt giống chưa có dữ liệu cây trồng");
            if (!crops.CanPlantAt(cell, target.Crop, out var failReason))
            {
                return failReason switch
                {
                    PlantFailReason.WinterOutdoorBlocked => Invalid(target, "Mùa đông không thể trồng cây ngoài trời! Hãy vào Nhà kính.", FarmingNotice.WinterFrozen),
                    PlantFailReason.WrongSeason => Invalid(target, $"Cây này chỉ trồng vào mùa: {target.Crop.GetAllowedSeasonsLabel()} (hoặc trong Nhà kính).", FarmingNotice.WrongSeason),
                    PlantFailReason.NotTilled => Invalid(target, "Bạn cần cuốc đất trước khi gieo hạt!"),
                    PlantFailReason.Occupied => Invalid(target, "Ô này đã có cây."),
                    _ => Invalid(target, "Không thể gieo hạt tại ô này!")
                };
            }
            int slot = lockedSlot >= 0 ? lockedSlot : hotbar.GetSelectedIndex();
            var items = inventory.GetItems();
            if (slot >= items.Count || items[slot] == null || items[slot].item != selected || items[slot].quantity <= 0)
                return Invalid(target,"Không còn hạt giống trong ô đã chọn");
        }
        target.Valid = true;
        return target;
    }

    private CropData ResolveCropForSeed(ItemData seed)
    {
        if (seed == null) return null;
        if (cropCatalog != null)
            for (int i = 0; i < cropCatalog.Length; i++)
                if (cropCatalog[i] != null && cropCatalog[i].seedItem == seed) return cropCatalog[i];
        var contentCatalog = FarmDungeon.DungeonPlayer.Instance?.content?.cropCatalog;
        if (contentCatalog != null)
            for (int i = 0; i < contentCatalog.Length; i++)
                if (contentCatalog[i] != null && contentCatalog[i].seedItem == seed) return contentCatalog[i];
        return null;
    }

    private static FarmTarget Invalid(FarmTarget target,string reason,FarmingNotice notice=FarmingNotice.None)
    {
        target.Valid = false; target.Hint = reason;
        target.Notice=notice==FarmingNotice.None&&target.Kind==FarmActionKind.Hoe?FarmingNotice.CannotHoe:notice;
        return target;
    }
}

