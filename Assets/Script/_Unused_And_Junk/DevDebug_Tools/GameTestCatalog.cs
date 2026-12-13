using UnityEngine;

/// <summary>Build-visible item references maintained by GameTestCatalogBuilder.</summary>
public sealed class GameTestCatalog : ScriptableObject
{
    public ItemData[] items = System.Array.Empty<ItemData>();
}
