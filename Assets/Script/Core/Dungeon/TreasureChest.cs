// ============================================================================
// [CHỨC NĂNG]: TreasureChest — Hệ thống Hầm ngục 100 Tầng & Chiến đấu
// [MODULE]:    Assets/Script/Core/Dungeon/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Hầm ngục 100 Tầng & Chiến đấu trong dự án FarmGame.
// ============================================================================
using System.Collections;
using UnityEngine;

namespace FarmDungeon
{
    [RequireComponent(typeof(SpriteRenderer),typeof(BoxCollider2D))]
    public sealed class TreasureChest : MonoBehaviour
    {
        public bool Opened {get;private set;}
        public int Floor {get;private set;}
        DungeonContent content;SpriteRenderer render;bool opening;
        public void Configure(DungeonContent content,int floor)
        {
            this.content=content;Floor=floor;render=GetComponent<SpriteRenderer>();render.sortingLayerName="NguoiChoi";render.sortingOrder=Mathf.RoundToInt(-transform.position.y*100);
            Opened=DungeonPlayer.Instance.Data.chests.Exists(c=>c.floor==floor&&c.claimed);
            render.sprite=content.chestFrames[Opened?content.chestFrames.Length-1:0];
            var collider=GetComponent<BoxCollider2D>();collider.size=new Vector2(.7f,.5f);collider.offset=new Vector2(0,-.15f);
        }
        public void Interact()
        {
            if(opening)return;var p=DungeonPlayer.Instance;
            if(Opened){p.HUD.Toast(FarmGame.MenuSystem.LocalizationManager.Get("dungeon.toast_chest_claimed"));return;}
            bool ok=p.ClaimChest(Floor,out string message);
            if(!ok){p.HUD.Toast(message,4);return;}
            Opened=true;StartCoroutine(Open(message));
        }
        IEnumerator Open(string message)
        {
            opening=true;var p=DungeonPlayer.Instance;p.HUD.SetModalLock(true);
            if(content.chestSound!=null)FarmGame.Audio.GameplaySFXManager.PlayClip(content.chestSound,0.65f,0.96f,1.04f,"chest_open",0.12f);
            foreach(var frame in content.chestFrames){render.sprite=frame;yield return new WaitForSecondsRealtime(.09f);}
            p.HUD.SetModalLock(false);p.HUD.ShowReward(message,content.Reward(Floor).icon);opening=false;
        }
        // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
        void OnDisable(){if(opening&&DungeonPlayer.Instance!=null)DungeonPlayer.Instance.HUD.SetModalLock(false);opening=false;}
    }
}
