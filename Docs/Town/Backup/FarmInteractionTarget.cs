using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

public enum FarmActionKind { None, Hoe, Plant, Harvest }

public struct FarmTarget
{
    public Vector3Int Cell;
    public Vector3 Center;
    public FarmActionKind Kind;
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
    public float Reach => soil == null ? 1.5f : soil.MaxHoeDistance;
    private Camera worldCamera;
    private InventoryUI inventoryUI;
    private TradingUI trading;
    private DialogueManager dialogue;
    private readonly List<RaycastResult> uiHits = new List<RaycastResult>();

    private void Awake() => BindScene();
    private void OnEnable() => SceneManager.sceneLoaded += SceneLoaded;
    private void OnDisable() { SceneManager.sceneLoaded -= SceneLoaded; Current = default; }
    private void SceneLoaded(Scene scene, LoadSceneMode mode)
    {
        GetComponent<PlayerFarmActions>()?.CancelAction();
        BindScene();
    }

    public void BindScene()
    {
        if (inventory == null) inventory = GetComponent<Inventory>();
        if (hotbar == null) hotbar = FindFirstObjectByType<HotbarUI>();
        soil = FindFirstObjectByType<FarmSoilManager>();
        crops = FindFirstObjectByType<FarmCropManager>();
        ground = soil == null ? null : soil.FarmableTilemap;
        worldCamera = Camera.main;
        inventoryUI = FindFirstObjectByType<InventoryUI>();
        trading = FindFirstObjectByType<TradingUI>(FindObjectsInactive.Include);
        dialogue = FindFirstObjectByType<DialogueManager>();
    }

    public bool InputBlocked
    {
        get
        {
            if (CalendarUI.IsOpen) return true;
            if (inventoryUI != null && inventoryUI.IsOpen) return true;
            if (trading != null && trading.IsOpen()) return true;
            if (dialogue != null && dialogue.IsDialogueOpen()) return true;
            if (EventSystem.current == null || Mouse.current == null) return false;
            uiHits.Clear();
            var pointer = new PointerEventData(EventSystem.current) { position = Mouse.current.position.ReadValue() };
            EventSystem.current.RaycastAll(pointer, uiHits);
            return uiHits.Count > 0;
        }
    }

    private void Update()
    {
        if (soil == null || crops == null || ground == null) BindScene();
        if (ground == null || Mouse.current == null || InputBlocked) { Current = default; return; }
        if (worldCamera == null) worldCamera = Camera.main;
        if (worldCamera == null) { Current = default; return; }
        var ray = worldCamera.ScreenPointToRay(Mouse.current.position.ReadValue());
        var plane = new Plane(Vector3.forward, Vector3.zero);
        Current = plane.Raycast(ray, out float distance) ? EvaluateCell(ground.WorldToCell(ray.GetPoint(distance))) : default;
    }

    public FarmTarget EvaluateCell(Vector3Int cell, ItemData lockedItem = null, int lockedSlot = -1)
    {
        var target = new FarmTarget { Cell = cell, Hint = "" };
        if (ground == null || soil == null || crops == null || inventory == null || hotbar == null) return target;
        target.Center = ground.GetCellCenterWorld(cell);
        if (!ground.HasTile(cell)) return target;
        var selected = lockedItem != null ? lockedItem : hotbar.GetSelectedItem();
        var plant = crops.GetCrop(cell);
        target.Plant = plant;
        if (plant != null && plant.IsMature)
        {
            target.Kind = FarmActionKind.Harvest; target.Crop = plant.Data;
            target.Hint = "THU HOẠCH  ·  Chuột trái";
        }
        else if (selected != null && selected.itemCategory == ItemCategory.Tool && selected.toolType == ToolType.Hoe)
        {
            target.Kind = FarmActionKind.Hoe; target.Hint = "CUỐC ĐẤT  ·  Chuột trái";
        }
        else if (selected != null && selected.itemCategory == ItemCategory.Seed)
        {
            target.Kind = FarmActionKind.Plant; target.Hint = "GIEO HẠT  ·  Chuột trái";
            if (cropCatalog != null) foreach (var crop in cropCatalog)
                if (crop != null && crop.seedItem == selected) { target.Crop = crop; break; }
        }
        else return target;

        target.Visible = true;
        if (Vector2.Distance(transform.position, target.Center) > Reach) return Invalid(target,"Quá xa · Hãy đến gần ô đất");
        foreach (var hit in Physics2D.LinecastAll(transform.position,target.Center))
        {
            if (hit.collider == null || hit.collider.isTrigger || hit.transform.IsChildOf(transform) || hit.transform == transform) continue;
            return Invalid(target,"Có vật cản trước ô đất");
        }
        if (target.Kind == FarmActionKind.Harvest)
        {
            if (target.Crop.harvestItem == null) return Invalid(target,"Cây chưa có dữ liệu thu hoạch");
            if (!inventory.CanAddItem(target.Crop.harvestItem,target.Crop.harvestAmount)) return Invalid(target,"Túi đồ đầy · Cần chỗ cho nông sản");
        }
        else if (plant != null) return Invalid(target,"Cây đang lớn · Chờ cây chín");
        else if (target.Kind == FarmActionKind.Hoe && soil.IsTilled(cell)) return Invalid(target,"Đất đã cuốc · Chọn hạt giống để gieo");
        else if (target.Kind == FarmActionKind.Plant)
        {
            if (target.Crop == null) return Invalid(target,"Hạt giống chưa có dữ liệu cây trồng");
            if (!soil.IsTilled(cell)) return Invalid(target,"Cần cuốc đất trước khi gieo");
            int slot = lockedSlot >= 0 ? lockedSlot : hotbar.GetSelectedIndex();
            var items = inventory.GetItems();
            if (slot >= items.Count || items[slot] == null || items[slot].item != selected || items[slot].quantity <= 0)
                return Invalid(target,"Không còn hạt giống trong ô đã chọn");
        }
        target.Valid = true;
        return target;
    }

    private static FarmTarget Invalid(FarmTarget target,string reason)
    {
        target.Valid = false; target.Hint = reason; return target;
    }
}
