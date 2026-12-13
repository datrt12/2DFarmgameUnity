// ============================================================================
// [CHỨC NĂNG]: AmbientWildlifeSpawner — Hệ thống Thế giới (Thời gian, Mùa, Rừng, Thị trấn, Scene)
// [MODULE]:    Assets/Script/Core/World/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Thế giới (Thời gian, Mùa, Rừng, Thị trấn, Scene) trong dự án FarmGame.
// ============================================================================
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>Scene-owned ambient encounters. Only explicitly configured outdoor maps opt in.</summary>
[DisallowMultipleComponent]
public sealed class AmbientWildlifeSpawner : MonoBehaviour
{
    public AmbientWildlifeSettings settings;
    private Camera viewCamera;
    private readonly List<AmbientWildlife> animals = new List<AmbientWildlife>();
    private readonly List<Tilemap> land = new List<Tilemap>();
    private readonly List<Tilemap> water = new List<Tilemap>();
    private readonly Collider2D[] overlaps = new Collider2D[32];
    private readonly RaycastHit2D[] hits = new RaycastHit2D[32];
    private ContactFilter2D filter;
    private float nextEncounter;
    public int AliveCount { get { animals.RemoveAll(a => a == null); return animals.Count; } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Register()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        var config = Resources.Load<AmbientWildlifeSettings>("AmbientWildlife");
        if (config == null || config.outdoorScenes == null || System.Array.IndexOf(config.outdoorScenes, scene.name) < 0) return;
        foreach (var root in scene.GetRootGameObjects())
            if (root.GetComponentInChildren<AmbientWildlifeSpawner>(true) != null) return;
        var go = new GameObject("Ambient Wildlife");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<AmbientWildlifeSpawner>().settings = config;
    }

    // [Khởi chạy] Đăng ký sự kiện và đồng bộ dữ liệu sau khi các đối tượng đã sẵn sàng
    private void Start()
    {
        viewCamera = Camera.main;
        filter = new ContactFilter2D { useTriggers = false };
        foreach (var map in FindObjectsByType<Tilemap>(FindObjectsSortMode.None))
        {
            if (map.gameObject.scene != gameObject.scene) continue;
            string label = map.name.ToLowerInvariant();
            if (label.Contains("water") || label.Contains("pond") || label.Contains("stream")) water.Add(map);
            else if (label == "background" || label == "ground" || label == "ground2" || label == "grass" || label == "connected streets") land.Add(map);
        }
        nextEncounter = Random.Range(1.5f, 3.5f);
    }

    // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
    private void Update()
    {
        if(GameplayEnvironment.IsIndoors){if(animals.Count>0)RefreshEnvironment();return;}
        if (settings == null || settings.species == null || Time.deltaTime <= 0) return;
        if (viewCamera == null) viewCamera = Camera.main;
        if (viewCamera == null || !viewCamera.orthographic) return;
        nextEncounter -= Time.deltaTime;
        if (nextEncounter > 0) return;
        nextEncounter = Random.Range(Mathf.Max(1, settings.encounterInterval.x), Mathf.Max(1, settings.encounterInterval.y));
        SpawnEncounter();
    }

    public Rect ViewRect(float padding = 0)
    {
        if (viewCamera == null) viewCamera = Camera.main;
        if (viewCamera == null) return new Rect();
        float halfHeight = viewCamera.orthographicSize;
        float halfWidth = halfHeight * viewCamera.aspect;
        Vector2 center = viewCamera.transform.position;
        return Rect.MinMaxRect(center.x - halfWidth - padding, center.y - halfHeight - padding,
            center.x + halfWidth + padding, center.y + halfHeight + padding);
    }

    public int SpawnEncounter()
    {
        if(GameplayEnvironment.IsIndoors)return 0;
        if (settings == null || settings.species == null || AliveCount >= settings.maxAnimals || ViewRect().width <= 0) return 0;
        int total = 0;
        foreach (var s in settings.species) if (Eligible(s)) total += Mathf.Max(1, s.weight);
        if (total == 0) return 0;
        int roll = Random.Range(0, total);
        AmbientWildlifeSpecies selected = null;
        foreach (var s in settings.species)
        {
            if (!Eligible(s)) continue;
            roll -= Mathf.Max(1, s.weight);
            if (roll < 0) { selected = s; break; }
        }
        int count = selected.motion == AmbientWildlifeMotion.Ground ? 1 : Random.Range(1, 4);
        int spawned = 0;
        Rect visible = ViewRect(.8f);
        bool fromLeft = Random.value < .5f;
        for (int i = 0; i < count && AliveCount < settings.maxAnimals && Eligible(selected); i++)
        {
            Vector2 start = default, heading = fromLeft ? Vector2.right : Vector2.left;
            bool found = selected.motion != AmbientWildlifeMotion.Ground;
            if (found)
            {
                start = new Vector2(fromLeft ? visible.xMin - 1 - i * .6f : visible.xMax + 1 + i * .6f,
                    Random.Range(visible.yMin + 1, visible.yMax - 1));
                heading.y = Random.Range(-.12f, .12f);
            }
            else
            {
                Rect outer = ViewRect(3);
                for (int attempt = 0; attempt < 40; attempt++)
                {
                    start = new Vector2(Random.Range(outer.xMin, outer.xMax), Random.Range(outer.yMin, outer.yMax));
                    if (visible.Contains(start) || !IsGroundSafe(start)) continue;
                    heading = (visible.center - start).normalized;
                    if (!CanTraverse(start, start + heading * 1.5f)) continue;
                    found = true;
                    break;
                }
            }
            if (!found) continue;
            var go = new GameObject(selected.animalName);
            go.transform.SetParent(transform, false);
            var animal = go.AddComponent<AmbientWildlife>();
            animal.Initialize(this, selected, start, heading, Random.Range(settings.lifetime.x, settings.lifetime.y));
            animals.Add(animal);
            spawned++;
        }
        return spawned;
    }

    private bool Eligible(AmbientWildlifeSpecies species)
    {
        if (species == null || species.movingFrames == null || species.movingFrames.Length == 0) return false;
        foreach (var frame in species.movingFrames) if (frame == null) return false;
        int count = 0;
        foreach (var animal in animals) if (animal != null && animal.Species == species) count++;
        return count < species.maxAlive;
    }

    public bool IsGroundSafe(Vector2 point)
    {
        if(GameplayEnvironment.IsIndoors)return false;
        bool onLand = false;
        foreach (var map in land) if (map != null && map.HasTile(map.WorldToCell(point))) { onLand = true; break; }
        if (!onLand) return false;
        foreach (var map in water) if (map != null && map.HasTile(map.WorldToCell(point))) return false;
        int count = Physics2D.OverlapCircle(point, .18f, filter, overlaps);
        if (count == overlaps.Length) return false;
        for (int i = 0; i < count; i++) if (IsObstacle(overlaps[i])) return false;
        return true;
    }

    public bool TryFindBirdLanding(Vector2 from, Vector2 heading, out Vector2 point)
    {
        point = default;
        Rect view = ViewRect(-1.2f);
        // A bird descends into the view, rather than reversing direction or landing
        // on a roof, water, wall or a point outside the actual map.
        float top = Mathf.Min(view.center.y, from.y - .75f);
        if (view.width <= 1 || top <= view.yMin) return false;
        for (int attempt = 0; attempt < 48; attempt++)
        {
            Vector2 candidate = new Vector2(Random.Range(view.xMin, view.xMax), Random.Range(view.yMin, top));
            if ((candidate.x - from.x) * Mathf.Sign(heading.x) < 1) continue;
            if (!IsGroundSafe(candidate) || !IsGroundSafe(candidate + Vector2.left * .25f) ||
                !IsGroundSafe(candidate + Vector2.right * .25f) ||
                !IsGroundSafe(candidate + Vector2.up * .25f) || !IsGroundSafe(candidate + Vector2.down * .25f)) continue;
            point = candidate;
            return true;
        }
        return false;
    }

    public bool CanTraverse(Vector2 from, Vector2 to)
    {
        float distance = Vector2.Distance(from, to);
        int samples = Mathf.Max(1, Mathf.CeilToInt(distance / .2f));
        for (int i = 0; i <= samples; i++) if (!IsGroundSafe(Vector2.Lerp(from, to, (float)i / samples))) return false;
        int count = Physics2D.CircleCast(from, .18f, to - from, filter, hits, distance);
        if (count == hits.Length) return false;
        for (int i = 0; i < count; i++) if (IsObstacle(hits[i].collider)) return false;
        return true;
    }

    private bool IsObstacle(Collider2D collider) => collider != null && !collider.isTrigger &&
        collider.gameObject.scene == gameObject.scene &&
        (collider.attachedRigidbody == null || collider.attachedRigidbody.bodyType == RigidbodyType2D.Static);

    public void RefreshEnvironment()
    {
        if(!GameplayEnvironment.IsIndoors)return;
        ClearAnimals();nextEncounter=Random.Range(1.5f,3.5f);
    }
    private void ClearAnimals()
    {
        foreach (var animal in animals) if (animal != null){animal.gameObject.SetActive(false);Destroy(animal.gameObject);}
        animals.Clear();
    }
    // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
    private void OnDisable()=>ClearAnimals();
}
