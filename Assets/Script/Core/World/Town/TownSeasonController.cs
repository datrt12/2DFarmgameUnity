// ============================================================================
// [CHỨC NĂNG]: TownSeasonController — Hệ thống Thế giới (Thời gian, Mùa, Rừng, Thị trấn, Scene)
// [MODULE]:    Assets/Script/Core/World/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Thế giới (Thời gian, Mùa, Rừng, Thị trấn, Scene) trong dự án FarmGame.
// ============================================================================
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>Event-driven scenery swaps. Never moves houses, colliders or doors.</summary>
public class TownSeasonController : MonoBehaviour
{
    public TownSeasonLibrary library;
    public Tilemap ground, paths, details;
    public List<TownSeasonBinding> bindings = new();
    public SeasonType AppliedSeason { get; private set; }
    private FarmGameTime clock;
    // [Kích hoạt] Đăng ký lắng nghe sự kiện hệ thống
    [SerializeField] private TileBase currentGround;
    void OnEnable(){Connect();}
    // [Khởi chạy] Đăng ký sự kiện và đồng bộ dữ liệu sau khi các đối tượng đã sẵn sàng
    void Start(){Connect();}
    void Connect()
    {
        if(clock==null && FarmGameTime.Instance!=null)
        {clock=FarmGameTime.Instance;clock.SeasonChanged+=ApplySeason;}
        if(library!=null)ApplySeason(clock!=null?clock.Season:SeasonType.Spring);
    }
    // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
    void OnDisable(){if(clock!=null)clock.SeasonChanged-=ApplySeason;clock=null;}
    public void ApplySeason(SeasonType season)
    {
        if(library==null)return;
        int index=(int)season;if(index<0||index>=4)return;
        foreach(var binding in bindings)
        {
            if(binding.target==null || binding.style<0 || binding.style>=library.styles.Count)continue;
            var sprites=library.styles[binding.style].sprites;
            if(sprites!=null && index<sprites.Length && sprites[index]!=null)
            {
                binding.target.sprite=sprites[index];
                if(binding.region.x>0&&binding.region.y>0)PixelArtGeometry.Fit(binding.target,binding.region,binding.feet);
            }
        }
        if(ground!=null)
        {
            var previous=currentGround!=null?currentGround:library.ground[0];
            var next=library.ground[index];
            if(previous!=next && previous!=null && next!=null)ground.SwapTile(previous,next);
            currentGround=next;ground.color=library.groundColors[index];
        }
        if(paths!=null)paths.color=library.roadColors[index];
        if(details!=null)details.GetComponent<TilemapRenderer>().enabled=season!=SeasonType.Winter;
        AppliedSeason=season;
    }
}
