// ============================================================================
// [CHỨC NĂNG]: IndoorEnvironmentArea — Hệ thống Thế giới (Thời gian, Mùa, Rừng, Thị trấn, Scene)
// [MODULE]:    Assets/Script/Core/World/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Thế giới (Thời gian, Mùa, Rừng, Thị trấn, Scene) trong dự án FarmGame.
// ============================================================================
using UnityEngine;

/// <summary>Opt-in for any other existing indoor map/room, with no reference to town code.</summary>
public class IndoorEnvironmentArea : MonoBehaviour
{
    private readonly System.Collections.Generic.HashSet<Collider2D> occupants=new();
    // [Va chạm Trigger] Xử lý khi nhân vật hoặc vật thể đi vào vùng tương tác
    void OnTriggerEnter2D(Collider2D other){if(other.GetComponentInParent<PlayerMovement>()!=null){occupants.Add(other);GameplayEnvironment.SetIndoor(this,true);}}
    // [Thoát Trigger] Xử lý khi nhân vật rời khỏi vùng tương tác
    void OnTriggerExit2D(Collider2D other){if(occupants.Remove(other)&&occupants.Count==0)GameplayEnvironment.SetIndoor(this,false);}
    // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
    void OnDisable(){occupants.Clear();GameplayEnvironment.SetIndoor(this,false);}
}
