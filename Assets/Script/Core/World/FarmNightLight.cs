// ============================================================================
// [CHỨC NĂNG]: FarmNightLight — Hệ thống Thế giới (Thời gian, Mùa, Rừng, Thị trấn, Scene)
// [MODULE]:    Assets/Script/Core/World/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Thế giới (Thời gian, Mùa, Rừng, Thị trấn, Scene) trong dự án FarmGame.
// ============================================================================
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>A local warm light used by the pixel lighting pass. No bloom, blurred sprites or physics.</summary>
public sealed class FarmNightLight : MonoBehaviour
{
    private static readonly List<FarmNightLight> lights = new List<FarmNightLight>();
    public static IReadOnlyList<FarmNightLight> Active => lights;
    [Min(.1f)] public float radius = 1.6f;
    [Range(0, 1)] public float strength = 1;
    [ColorUsage(false, true)] public Color color = new Color(1.4f, 1.12f, .72f, 1);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetLights() => lights.Clear();
    // [Kích hoạt] Đăng ký lắng nghe sự kiện hệ thống
    private void OnEnable() { if (!lights.Contains(this)) lights.Add(this); }
    // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
    private void OnDisable() => lights.Remove(this);

    // The existing farmhouse has two actual window tiles. Anchors follow its transform,
    // so rebuilding or moving the house does not leave lights at old world coordinates.
    public static void AddFarmhouseWindows(Scene scene)
    {
        foreach (var root in scene.GetRootGameObjects())
            foreach (var child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child.name != "Farmhouse - front courtyard" || child.Find("Night window lights") != null) continue;
                var holder = new GameObject("Night window lights").transform;
                holder.SetParent(child, false);
                foreach (float x in new[] { 1.5f, 5.5f })
                {
                    var window = new GameObject("Warm window");
                    window.transform.SetParent(holder, false);
                    window.transform.localPosition = new Vector3(x, .5f, 0);
                    window.AddComponent<FarmNightLight>();
                }
            }
    }
}
