// ============================================================================
// [CHỨC NĂNG]: Định vị Điểm xuất hiện (Spawn Point)
// [MODULE]:    Assets/Script/Core/World/
// [MÔ TẢ]:     Đặt nhân vật đúng tọa độ cổng/cửa sau khi Scene mới tải xong.
// ============================================================================
using UnityEngine;
using Unity.Cinemachine;
public class SceneSpawnManager : MonoBehaviour
{
    private static int placedScene = -1;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetPlacement(){placedScene=-1;}
    public static void ResetForMenu(){placedScene=-1;}
    [SerializeField] private Transform spawnPoint;
    public string spawnID;

    public static GameObject ResolvePlayer()
    {
        var persistent = PlayerPersistence.PersistentPlayer;
        if (persistent != null) return persistent;
        if (FarmDungeon.DungeonPlayer.Instance != null) return FarmDungeon.DungeonPlayer.Instance.gameObject;
        return GameObject.FindGameObjectWithTag("Player");
    }

    private void Awake()
    {
        var persistent = PlayerPersistence.PersistentPlayer;
        if (persistent != null)
            EnsureSinglePersistentCameraAndListener(persistent);
    }

    public static void EnsureSinglePersistentCameraAndListener(GameObject player)
    {
        if (player == null) return;
        var persistentCamera = player.GetComponentInChildren<Camera>(true);
        if (persistentCamera == null) return;

        persistentCamera.enabled = true;
        var persistentListener = persistentCamera.GetComponent<AudioListener>();
        if (persistentListener != null) persistentListener.enabled = true;

        foreach (var sceneCamera in FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (sceneCamera != persistentCamera && sceneCamera.CompareTag("MainCamera"))
            {
                sceneCamera.enabled = false;
                var listener = sceneCamera.GetComponent<AudioListener>();
                if (listener != null) listener.enabled = false;
            }
        }
    }

    public static void WarpPlayerToPoint(GameObject player, Vector3 targetPos, Vector2 facing)
    {
        if (player == null) return;
        Vector3 delta = targetPos - player.transform.position;
        player.transform.position = targetPos;
        var rb = player.GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.position = targetPos;
            rb.linearVelocity = Vector2.zero;
        }
        Physics2D.SyncTransforms();

        if (facing.sqrMagnitude > 0.01f)
            player.GetComponent<PlayerMovement>()?.Face(facing);

        EnsureSinglePersistentCameraAndListener(player);

        foreach (var cam in FindObjectsByType<CinemachineCamera>(FindObjectsSortMode.None))
        {
            cam.Follow = player.transform;
            cam.OnTargetObjectWarped(player.transform, delta);
            cam.PreviousStateIsValid = false;
            var confiner = cam.GetComponent<CinemachineConfiner2D>();
            if (confiner != null) confiner.InvalidateBoundingShapeCache();
        }

        var brain = player.GetComponentInChildren<CinemachineBrain>();
        if (brain != null) brain.ResetState();
        var persistentCamera = player.GetComponentInChildren<Camera>(true);
        if (persistentCamera != null)
            persistentCamera.transform.position = new Vector3(targetPos.x, targetPos.y, persistentCamera.transform.position.z);
    }

    // [Khởi chạy] Đăng ký sự kiện và đồng bộ dữ liệu sau khi các đối tượng đã sẵn sàng
    private void Start()
    {
        if (placedScene == gameObject.scene.handle) return;
        string pending = SceneTransition.PendingSpawnID;
        // Named return points must not replace a scene's normal new-game position.
        if (string.IsNullOrEmpty(pending) && !string.IsNullOrEmpty(spawnID)) return;
        if (!string.IsNullOrEmpty(pending) && pending != spawnID) return;
        if (spawnPoint == null) return;
        var player = ResolvePlayer();
        if (player == null) return;
        placedScene = gameObject.scene.handle;
        SceneTransition.ConsumeSpawn();
        WarpPlayerToPoint(player, spawnPoint.position, Vector2.down);
    }
    public void Configure(string id,Transform point){spawnID=id;spawnPoint=point;}
}
