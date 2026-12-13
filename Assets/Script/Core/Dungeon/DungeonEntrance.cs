// ============================================================================
// [CHỨC NĂNG]: DungeonEntrance — Hệ thống Hầm ngục 100 Tầng & Chiến đấu
// [MODULE]:    Assets/Script/Core/Dungeon/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Hầm ngục 100 Tầng & Chiến đấu trong dự án FarmGame.
// ============================================================================
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarmDungeon
{
    [DefaultExecutionOrder(-200)]
    public sealed class DungeonEntrance : MonoBehaviour
    {
        public const string ScenePath="Assets/Scenes/Dungeon.unity";
        DungeonPlayer player;
        public bool Opening {get;private set;}
        public static bool IsOpening {get;private set;}
        // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]static void Reset()=>IsOpening=false;
        void Update()
        {
            if(player==null)player=DungeonPlayer.Instance;
            if(player==null||!player.Ready||Opening)return;
            bool near=Vector2.Distance(transform.position,player.transform.position)<1.9f;
            if(near&&!DungeonPlayer.ControlBlocked)
            {
                player.HUD.Hint(FarmGame.MenuSystem.LocalizationManager.Get("dungeon.hint_entrance"),this);
                if(Keyboard.current!=null&&Keyboard.current.eKey.wasPressedThisFrame)
                {DungeonInteraction.Consume();player.HUD.ShowEntrance();}
            }
            else player.HUD.ClearHint(this);
        }
        // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
        void OnDisable(){if(player!=null&&player.HUD!=null){player.HUD.ClearHint(this);if(Opening)player.HUD.SetModalLock(false);}Opening=false;IsOpening=false;}
        public static void Enter(int floor)
        {
            var p=DungeonPlayer.Instance;if(p==null||!p.Ready)return;
            if(floor<1||floor>100)return;
            if(floor!=p.Data.currentFloor&&!p.Data.CanElevate(floor))return;
            if(IsOpening||SceneTransition.IsTransitioning)return;
            var entrance=FindFirstObjectByType<DungeonEntrance>();
            if(entrance!=null){entrance.StartCoroutine(entrance.OpenAndEnter(floor));return;}
            CommitEntry(p,floor);
        }
        IEnumerator OpenAndEnter(int floor)
        {
            Opening=true;IsOpening=true;player=DungeonPlayer.Instance;
            player.HUD.CloseModal();player.HUD.SetModalLock(true);player.Combat.CancelAttack();
            var renderer=GetComponent<SpriteRenderer>();var frames=player.content.entranceFrames;
            if(renderer!=null&&frames!=null)foreach(var frame in frames)
            {if(frame!=null)renderer.sprite=frame;yield return new WaitForSecondsRealtime(.09f);}
            player.HUD.SetModalLock(false);CommitEntry(player,floor);
            // Keep the input lock until this scene is unloaded.
        }
        static void CommitEntry(DungeonPlayer p,int floor)
        {p.Data.currentFloor=floor;p.SaveNow();p.HUD.CloseModal();SceneTransition.Request(ScenePath,"dungeon-entry",p.GetComponent<PlayerMovement>());}
    }
}
