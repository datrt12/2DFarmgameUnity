using UnityEngine;
using UnityEngine.InputSystem;

namespace FarmDungeon
{
    [DefaultExecutionOrder(-200)]
    public sealed class DungeonEntrance : MonoBehaviour
    {
        public const string ScenePath="Assets/Scenes/Dungeon.unity";
        DungeonPlayer player;
        void Update()
        {
            if(player==null)player=DungeonPlayer.Instance;
            if(player==null||!player.Ready)return;
            bool near=Vector2.Distance(transform.position,player.transform.position)<1.9f;
            if(near&&!DungeonPlayer.ControlBlocked)
            {
                player.HUD.Hint("[E] HAM MO / THE DEEP MINE - 100 TANG",this);
                if(Keyboard.current!=null&&Keyboard.current.eKey.wasPressedThisFrame)
                {DungeonInteraction.Consume();player.HUD.ShowEntrance();}
            }
            else player.HUD.ClearHint(this);
        }
        void OnDisable(){if(player!=null&&player.HUD!=null)player.HUD.ClearHint(this);}
        public static void Enter(int floor)
        {
            var p=DungeonPlayer.Instance;if(p==null||!p.Ready)return;
            if(floor<1||floor>100)return;
            if(floor!=p.Data.currentFloor&&!p.Data.CanElevate(floor))return;
            p.Data.currentFloor=floor;p.SaveNow();p.HUD.CloseModal();
            SceneTransition.Request(ScenePath,"dungeon-entry",p.GetComponent<PlayerMovement>());
        }
    }
}
