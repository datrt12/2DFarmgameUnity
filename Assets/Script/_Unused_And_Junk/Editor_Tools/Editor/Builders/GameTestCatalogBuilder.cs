using System.Linq;
using UnityEditor;
using UnityEngine;
using FarmDungeon;

/// <summary>Keeps the F1 catalog available in both the editor and player builds.</summary>
[InitializeOnLoad]
public sealed class GameTestCatalogBuilder : AssetPostprocessor
{
    static bool queued;
    static GameTestCatalogBuilder() => Schedule();

    static void Schedule()
    {
        if (queued) return;
        queued = true;
        EditorApplication.delayCall += Rebuild;
    }

    static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] previous)
    {
        if (imported.Concat(deleted).Concat(moved).Concat(previous)
            .Any(p => p.EndsWith(".asset", System.StringComparison.OrdinalIgnoreCase))) Schedule();
    }

    [MenuItem("FarmGame/Test Menu/Refresh item catalog")]
    public static void Rebuild()
    {
        queued = false;
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var items = AssetDatabase.FindAssets("t:ItemData")
            .Select(g => AssetDatabase.LoadAssetAtPath<ItemData>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(i => i != null).OrderBy(i => i.itemID, System.StringComparer.Ordinal).ToArray();
        const string path = "Assets/Resources/GameTestCatalog.asset";
        var catalog = AssetDatabase.LoadAssetAtPath<GameTestCatalog>(path);
        if (catalog == null)
        {
            catalog = ScriptableObject.CreateInstance<GameTestCatalog>();
            AssetDatabase.CreateAsset(catalog, path);
        }
        if (!catalog.items.SequenceEqual(items))
        {
            catalog.items = items;
            EditorUtility.SetDirty(catalog);
        }
        // The save loader must also be able to resolve every item granted by the menu.
        var dungeon = Resources.Load<DungeonContent>("DungeonContent");
        if (dungeon != null && !(dungeon.itemCatalog ?? System.Array.Empty<ItemData>()).SequenceEqual(items))
        {
            dungeon.itemCatalog = items;
            EditorUtility.SetDirty(dungeon);
        }
        AssetDatabase.SaveAssets();
    }
}
