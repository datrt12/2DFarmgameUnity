// ============================================================================
// [CHỨC NĂNG]: CombatEffects — Hệ thống Hầm ngục 100 Tầng & Chiến đấu
// [MODULE]:    Assets/Script/Core/Dungeon/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Hầm ngục 100 Tầng & Chiến đấu trong dự án FarmGame.
// ============================================================================
using UnityEngine;

namespace FarmDungeon
{
    public sealed class CombatEffects : MonoBehaviour
    {
        static CombatEffects instance;
        sealed class Entry {public TextMesh text;public Transform spark;public SpriteRenderer renderer;public Vector3 origin;public float until;public bool critical;}
        readonly Entry[] pool=new Entry[32];int next;
        Texture2D pixel;Sprite pixelSprite;
        // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]static void ResetStatics()=>instance=null;
        void Awake()
        {
            instance=this;pixel=new Texture2D(1,1);pixel.SetPixel(0,0,Color.white);pixel.Apply();pixel.filterMode=FilterMode.Point;
            pixelSprite=Sprite.Create(pixel,new Rect(0,0,1,1),Vector2.one*.5f,1);
            var font = GameText.NativeFont;
            for(int i=0;i<pool.Length;i++)
            {
                var tm=new GameObject("Pooled damage "+i).AddComponent<TextMesh>();tm.transform.SetParent(transform);tm.anchor=TextAnchor.MiddleCenter;tm.alignment=TextAlignment.Center;tm.fontSize=48;tm.characterSize=.065f;tm.fontStyle=FontStyle.Bold;
                var render=tm.GetComponent<MeshRenderer>();render.sortingLayerName="NguoiChoi";render.sortingOrder=32000;
                tm.font = font;
                render.sharedMaterial = font.material;
                var spark=new GameObject("Impact pixel").AddComponent<SpriteRenderer>();spark.transform.SetParent(tm.transform);spark.sprite=pixelSprite;spark.sortingLayerName="NguoiChoi";spark.sortingOrder=31999;
                pool[i]=new Entry{text=tm,spark=spark.transform,renderer=spark};tm.gameObject.SetActive(false);
            }
        }
        public static void Show(Vector3 p,int damage,bool critical)
        {
            if(instance==null){var go=new GameObject("Combat feedback pool");DontDestroyOnLoad(go);instance=go.AddComponent<CombatEffects>();}
            var e=instance.pool[instance.next++%instance.pool.Length];e.origin=p+Vector3.up*.55f;e.until=Time.time+.75f;e.critical=critical;
            e.text.text=damage+(critical?"!":"");e.text.color=critical?new Color(1,.76f,.13f):Color.white;e.text.characterSize=(critical?.085f:.065f)*1.5f;
            e.text.transform.position=e.origin;e.text.gameObject.SetActive(true);
        }
        // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
        void Update()
        {
            foreach(var e in pool)
            {
                if(!e.text.gameObject.activeSelf)continue;
                float t=1-(e.until-Time.time)/.75f;if(t>=1){e.text.gameObject.SetActive(false);continue;}
                e.text.transform.position=e.origin+Vector3.up*t*.7f;
                var c=e.text.color;c.a=Mathf.Clamp01((1-t)*3);e.text.color=c;
                e.renderer.enabled=t<.18f;e.renderer.color=e.critical?Color.yellow:Color.white;e.spark.localPosition=new Vector3(0,-.5f,0);e.spark.localRotation=Quaternion.Euler(0,0,45);e.spark.localScale=new Vector3(.10f+t,.06f,1);
            }
        }
        // [Hủy đối tượng] Dọn dẹp tài nguyên và ngắt kết nối sự kiện
        void OnDestroy(){if(pixelSprite!=null)Destroy(pixelSprite);if(pixel!=null)Destroy(pixel);if(instance==this)instance=null;}
    }
}
