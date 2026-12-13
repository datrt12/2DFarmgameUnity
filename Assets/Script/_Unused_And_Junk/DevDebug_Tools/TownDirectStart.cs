using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
/// <summary>Direct town Play uses the existing farm bootstrap to create the original player and UI.</summary>
public class TownDirectStart : MonoBehaviour
{
    public static void EnsurePlayer()
    {
        if(GameObject.FindGameObjectWithTag("Player")!=null)return;
        var host=new GameObject("Town direct-start bootstrap");
        DontDestroyOnLoad(host);host.AddComponent<TownDirectStart>();
    }
    IEnumerator Start()
    {
        yield return SceneManager.LoadSceneAsync("Assets/Vung1.unity");
        yield return null;
        var p=FindFirstObjectByType<PlayerMovement>();
        if(!SceneTransition.Request("Assets/Vung2.unity","town-entry",p))Debug.LogError("Cannot bootstrap town player");
        while(SceneTransition.IsTransitioning)yield return null;
        Destroy(gameObject);
    }
}
