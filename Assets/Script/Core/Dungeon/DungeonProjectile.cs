// ============================================================================
// [CHỨC NĂNG]: DungeonProjectile — Hệ thống Hầm ngục 100 Tầng & Chiến đấu
// [MODULE]:    Assets/Script/Core/Dungeon/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Hầm ngục 100 Tầng & Chiến đấu trong dự án FarmGame.
// ============================================================================
using UnityEngine;

namespace FarmDungeon
{
    public sealed class DungeonProjectile : MonoBehaviour
    {
        DungeonManager manager;Vector2 velocity;float expires;int damage;SpriteRenderer render;
        public void Fire(DungeonManager manager,Vector3 origin,Vector2 direction,int damage,Sprite sprite)
        {
            this.manager=manager;this.damage=damage;velocity=direction.normalized*5.2f;expires=Time.time+3;transform.position=origin;
            if(render==null)render=GetComponent<SpriteRenderer>();render.sprite=sprite;render.sortingLayerName="NguoiChoi";gameObject.SetActive(true);
        }
        // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
        void Update()
        {
            if(DungeonPlayer.ControlBlocked){expires+=Time.deltaTime;return;}
            Vector2 next=(Vector2)transform.position+velocity*Time.deltaTime;
            if(Time.time>=expires||!manager.CanOccupy(next,true)||!manager.ClearLine(transform.position,next,true)){gameObject.SetActive(false);return;}
            transform.position=next;render.sortingOrder=Mathf.RoundToInt(-next.y*100)+2;
            var player=DungeonPlayer.Instance;
            if(player!=null&&Vector2.Distance(next,player.transform.position)<.45f)
            {if(player.Stats.TakeDamage(damage))CombatEffects.Show(player.transform.position,damage,false);gameObject.SetActive(false);}
        }
    }
}
