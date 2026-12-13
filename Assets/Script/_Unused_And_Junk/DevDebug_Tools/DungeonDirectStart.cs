using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarmDungeon
{
    public sealed class DungeonDirectStart : MonoBehaviour
    {
        IEnumerator Start()
        {
            yield return SceneManager.LoadSceneAsync("Assets/Vung1.unity");yield return null;
            while(DungeonPlayer.Instance==null||!DungeonPlayer.Instance.Ready)yield return null;
            SceneTransition.Request(DungeonEntrance.ScenePath,"dungeon-entry",DungeonPlayer.Instance.GetComponent<PlayerMovement>());
            while(SceneTransition.IsTransitioning)yield return null;Destroy(gameObject);
        }
    }
}
