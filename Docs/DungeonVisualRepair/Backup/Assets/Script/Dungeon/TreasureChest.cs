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
            if(Opened){p.HUD.Toast("Ruong da mo / Treasure claimed");return;}
            bool ok=p.ClaimChest(Floor,out string message);
            if(!ok){p.HUD.Toast(message,4);return;}
            Opened=true;StartCoroutine(Open(message));
        }
        IEnumerator Open(string message)
        {
            opening=true;var p=DungeonPlayer.Instance;p.HUD.SetModalLock(true);
            if(content.chestSound!=null)AudioSource.PlayClipAtPoint(content.chestSound,transform.position,.5f);
            foreach(var frame in content.chestFrames){render.sprite=frame;yield return new WaitForSecondsRealtime(.09f);}
            p.HUD.SetModalLock(false);p.HUD.ShowReward(message,content.Reward(Floor).icon);opening=false;
        }
        void OnDisable(){if(opening&&DungeonPlayer.Instance!=null)DungeonPlayer.Instance.HUD.SetModalLock(false);opening=false;}
    }
}
