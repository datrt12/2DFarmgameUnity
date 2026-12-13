// ============================================================================
// [CHỨC NĂNG]: FarmRainVisual — Hệ thống Canh tác Nông nghiệp
// [MODULE]:    Assets/Script/Core/Farming/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Canh tác Nông nghiệp trong dự án FarmGame.
// ============================================================================
using UnityEngine;

/// <summary>Reuses a fixed pool; tracks the active world camera, hides inside rooms.</summary>
public sealed class FarmRainVisual : MonoBehaviour
{
    public Sprite rain;
    public Sprite[] splashes;
    [Range(12,200)] public int count=90;
    SpriteRenderer[] drops;Vector2[] positions;float[] phase;
    FarmWeather weather;Transform pool;Camera worldCamera;
    // [Kích hoạt] Đăng ký lắng nghe sự kiện hệ thống
    void OnEnable()=>UnityEngine.SceneManagement.SceneManager.sceneLoaded+=SceneLoaded;
    // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
    void OnDisable()=>UnityEngine.SceneManagement.SceneManager.sceneLoaded-=SceneLoaded;
    void SceneLoaded(UnityEngine.SceneManagement.Scene s,UnityEngine.SceneManagement.LoadSceneMode mode)=>worldCamera=null;
    // [Khởi chạy] Đăng ký sự kiện và đồng bộ dữ liệu sau khi các đối tượng đã sẵn sàng
    void Start()
    {
        weather=GetComponent<FarmWeather>();pool=new GameObject("Rain sprite pool").transform;pool.SetParent(transform,false);
        drops=new SpriteRenderer[count];positions=new Vector2[count];phase=new float[count];
        for(int i=0;i<count;i++)
        {
            var go=new GameObject("Rain");go.transform.SetParent(pool,false);drops[i]=go.AddComponent<SpriteRenderer>();drops[i].sprite=rain;
            drops[i].sortingLayerName="Cursor";drops[i].sortingOrder=-5;drops[i].color=new Color(.72f,.87f,1,.55f);
            go.transform.localScale=Vector3.one*.23f;positions[i]=new Vector2(Random.value,Random.value);phase[i]=Random.value;
        }
    }
    // [Cập nhật cuối khung] Đồng bộ hiển thị, camera hoặc vị trí sau Update
    void LateUpdate()
    {
        if(pool==null)return;if(worldCamera==null)worldCamera=Camera.main;var camera=worldCamera;
        bool visible=weather!=null&&weather.IsRaining&&!GameplayEnvironment.IsIndoors&&camera!=null&&FarmDungeon.DungeonManager.Instance==null;
        if(pool.gameObject.activeSelf!=visible)pool.gameObject.SetActive(visible);if(!visible)return;
        for(int i=0;i<count;i++)
        {
            bool splash=i%5==0&&splashes!=null&&splashes.Length>0;
            if(splash)
            {
                phase[i]+=Time.deltaTime*1.5f;
                if(phase[i]>=1){phase[i]%=1;positions[i]=new Vector2(Random.value,Random.value);}
                drops[i].sprite=splashes[Mathf.Min(splashes.Length-1,(int)(phase[i]*splashes.Length))];drops[i].transform.localScale=Vector3.one*.4f;
            }
            else {positions[i].y-=Time.deltaTime*(.45f+phase[i]*.4f);if(positions[i].y<0){positions[i].y=1;positions[i].x=Random.value;}}
            var point=camera.ViewportToWorldPoint(new Vector3(positions[i].x,positions[i].y,-camera.transform.position.z));point.z=0;
            drops[i].transform.position=point;
        }
    }
}
