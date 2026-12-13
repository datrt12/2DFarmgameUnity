using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>Idempotent upgrade of the existing editable UI, preserving map and item references.</summary>
public static class Inventory20Upgrade
{
    [MenuItem("FarmGame/UI/Upgrade Inventory to 20 Slots")]
    public static void Upgrade()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Use Edit Mode.");
        UpgradePlayerPrefab();
        var scene = EditorSceneManager.OpenScene("Assets/Vung1.unity");
        var view = Object.FindFirstObjectByType<FarmInventoryPresentation>(FindObjectsInactive.Include);
        if (view == null || view.slots.Length == 0) throw new InvalidOperationException("Existing inventory view missing.");
        var slots = view.slots.ToList();
        var template = slots.Last();
        while (slots.Count < 20) slots.Add(Object.Instantiate(template, template.transform.parent));
        for (int i = 0; i < slots.Count; i++)
        {
            slots[i].name = "Bag slot " + (i + 1);
            slots[i].SlotIndex = i; slots[i].IsHotbar = false;
            Place((RectTransform)slots[i].transform, 28 + i % 5 * 110, 132 + i / 5 * 94, 84, 84);
            EditorUtility.SetDirty(slots[i]);
        }
        view.slots = slots.ToArray();
        var serialized = new SerializedObject(view.inventoryUI);
        var array = serialized.FindProperty("slots"); array.arraySize = slots.Count;
        for (int i = 0; i < slots.Count; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = slots[i];
        serialized.ApplyModifiedPropertiesWithoutUndo();
        var window = (RectTransform)template.transform.parent;
        window.sizeDelta = new Vector2(870, 644); window.anchoredPosition = Vector2.zero;
        Place(window.Find("Divider") as RectTransform, 601, 96, 2, 402);
        Place(window.Find("Quick access tip") as RectTransform, 28, 516, 548, 22);
        Place(window.Find("Pointer tip") as RectTransform, 28, 544, 548, 22);
        Place(window.Find("Footer") as RectTransform, 20, 596, 830, 32);
        Place(window.Find("Item details") as RectTransform, 620, 96, 222, 402);
        var details = window.Find("Item details");
        Place(details.Find("Description") as RectTransform, 16, 179, 190, 150);
        Place(details.Find("Quantity") as RectTransform, 16, 342, 190, 20);
        Place(details.Find("Sell price") as RectTransform, 16, 371, 190, 20);
        Text(window, "Capacity", "0 / 20 ô"); Text(details, "Quantity", "20 ô chứa đồ");
        Text(window, "Quick access tip", "Kéo thả để chuyển, đổi chỗ hoặc gộp vật phẩm");
        Text(window, "Pointer tip", "Chọn ô · Q: thả 1 · Ctrl + Q: thả cả chồng");
        var inv = new SerializedObject(view.inventory);
        inv.FindProperty("slotCount").intValue = Mathf.Max(20, inv.FindProperty("slotCount").intValue);
        inv.ApplyModifiedPropertiesWithoutUndo();
        if (view.inventory.GetComponent<DropItem>() == null) view.inventory.gameObject.AddComponent<DropItem>();
        UpgradeTrading();
        EditorUtility.SetDirty(view); EditorUtility.SetDirty(view.inventoryUI);
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("Inventory upgraded: 20 bag and trading slots; Q/Ctrl+Q drop controller attached.");
    }

    private static void UpgradePlayerPrefab()
    {
        var prefab = PrefabUtility.LoadPrefabContents("Assets/Prefabs/Player.prefab");
        try
        {
            var inventory = prefab.GetComponent<Inventory>();
            var so = new SerializedObject(inventory); so.FindProperty("slotCount").intValue = 20; so.ApplyModifiedPropertiesWithoutUndo();
            if (prefab.GetComponent<DropItem>() == null) prefab.AddComponent<DropItem>();
            PrefabUtility.SaveAsPrefabAsset(prefab, "Assets/Prefabs/Player.prefab");
        }
        finally { PrefabUtility.UnloadPrefabContents(prefab); }
    }

    private static void UpgradeTrading()
    {
        var trade = Object.FindFirstObjectByType<TradingUI>(FindObjectsInactive.Include);
        if (trade == null || trade.itemSlots == null || trade.itemSlots.Length == 0) return;
        var slots = trade.itemSlots.ToList();
        var template = slots.Last();
        while (slots.Count < 20) slots.Add(Object.Instantiate(template, template.transform.parent));
        trade.itemSlots = slots.ToArray();
        var grid = template.GetComponentInParent<GridLayoutGroup>(true);
        grid.constraintCount = 10;
        var rect = (RectTransform)grid.transform; rect.name = "Inventory 20 slots";
        Place(rect, 135, 640, 810, 160);
        var board = (RectTransform)rect.parent;
        board.sizeDelta = new Vector2(1080, 930);
        Place(trade.tooltipText.rectTransform, 35, 804, 1010, 42);
        trade.tooltipText.fontSize = 14;
        Place(trade.moneyText.rectTransform, 30, 858, 400, 40);
        Place((RectTransform)trade.closeButton.transform, 820, 858, 220, 44);
        EditorUtility.SetDirty(trade); EditorUtility.SetDirty(grid);
    }
    private static void Place(RectTransform rect, float x, float y, float w, float h)
    { if (rect == null) return; rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1); rect.anchoredPosition = new Vector2(x, -y); rect.sizeDelta = new Vector2(w, h); }
    private static void Text(Transform parent, string name, string value)
    { var child = parent.Find(name); if (child != null) { var text = child.GetComponent<TMP_Text>(); text.text = value; EditorUtility.SetDirty(text); } }
}
