// ============================================================================
// [CHỨC NĂNG]: Chuyển Scene & Đồng bộ Trạng thái
// [MODULE]:    Assets/Script/Core/World/
// [MÔ TẢ]:     Lưu trạng thái tạm thời và tải Scene đích bất đồng bộ khi đi qua cổng chuyển vùng.
// ============================================================================
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.Cinemachine;

public class SceneTransition : MonoBehaviour
{
    [SerializeField] private string targetScene;
    [SerializeField] private string targetSpawnID;
    private static bool busy;
    private static float blockedUntil;
    public static string PendingSpawnID { get; private set; }
    public static bool IsTransitioning => busy;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetState(){busy=false;blockedUntil=0;PendingSpawnID=null;}
    public static void ResetForMenu(){busy=false;blockedUntil=0;PendingSpawnID=null;}
    public void Configure(string scene,string spawn){targetScene=scene;targetSpawnID=spawn;}
    public static string ConsumeSpawn(){var id=PendingSpawnID;PendingSpawnID=null;return id;}
    // [Va chạm Trigger] Xử lý khi nhân vật hoặc vật thể đi vào vùng tương tác
    private void OnTriggerEnter2D(Collider2D other)
    {
        var movement=other.GetComponentInParent<PlayerMovement>();
        if(movement==null || busy || Time.unscaledTime<blockedUntil)return;
        if(string.IsNullOrEmpty(targetScene)||!Application.CanStreamedLevelBeLoaded(targetScene))
        {Debug.LogError("SceneTransition: destination absent from build settings: "+targetScene);return;}
        Request(targetScene,targetSpawnID,movement);
    }
    public static bool Request(string scene,string spawnID,PlayerMovement movement,bool skipSave=false)
    {
        if(busy||movement==null||!Application.CanStreamedLevelBeLoaded(scene))return false;
        if(!skipSave)FarmDungeon.DungeonPlayer.Instance?.BeforeTravel();
        busy=true;PendingSpawnID=spawnID;
        movement.enabled=false;var body=movement.GetComponent<Rigidbody2D>();if(body!=null)body.linearVelocity=Vector2.zero;
        movement.StartCoroutine(CompleteTravel(scene,movement));
        return true;
    }
    static IEnumerator CompleteTravel(string scene,PlayerMovement movement)
    {
        var operation=SceneManager.LoadSceneAsync(scene);  // Tải Scene mới bất đồng bộ tránh đứng hình
        if(operation==null){busy=false;if(movement!=null)movement.enabled=true;yield break;}
        while(!operation.isDone)yield return null;
        yield return null;
        if(movement!=null)movement.enabled=true;
        blockedUntil=Time.unscaledTime+1;busy=false;
    }
}
