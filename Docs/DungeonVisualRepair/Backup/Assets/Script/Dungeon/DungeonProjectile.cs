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
