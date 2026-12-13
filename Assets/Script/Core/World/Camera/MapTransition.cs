// ============================================================================
// [CHỨC NĂNG]: Chuyển vùng Camera Cinemachine
// [MODULE]:    Assets/Script/Core/World/
// [MÔ TẢ]:     Thay đổi ưu tiên CinemachineCamera khi nhân vật đi qua Collider ranh giới khu vực.
// ============================================================================
using System.Collections.Generic;
using UnityEngine;
using Unity.Cinemachine;

/// <summary>Activate the region camera while the player occupies this trigger.</summary>
public class MapTransition : MonoBehaviour
{
    public CinemachineCamera roomCamera;
    private readonly HashSet<Collider2D> occupants = new HashSet<Collider2D>();

    // [Va chạm Trigger] Xử lý khi nhân vật hoặc vật thể đi vào vùng tương tác
    private void OnTriggerEnter2D(Collider2D other) => TrackPlayer(other);

    // Also handles enabling a region around an existing persistent player.
    private void OnTriggerStay2D(Collider2D other) => TrackPlayer(other);

    private void TrackPlayer(Collider2D other)
    {
        if (!other.CompareTag("Player") || other.isTrigger || roomCamera == null)
            return;
        var house = FarmGame.Farmhouse.FarmhouseController.Instance;
        if (house != null && (house.IsPlayerInside || house.IsTransitioningDoor))
            return;
        if (occupants.Add(other) || roomCamera.Priority.Value != 20)
            roomCamera.Priority = 20;
    }

    // [Thoát Trigger] Xử lý khi nhân vật rời khỏi vùng tương tác
    private void OnTriggerExit2D(Collider2D other)
    {
        if (occupants.Remove(other) && occupants.Count == 0 && roomCamera != null)
        {
            var house = FarmGame.Farmhouse.FarmhouseController.Instance;
            if (house != null && (house.IsPlayerInside || house.IsTransitioningDoor))
                return;
            roomCamera.Priority = 0;
        }
    }

    // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
    private void OnDisable()
    {
        occupants.Clear();
        if (roomCamera != null)
            roomCamera.Priority = 0;
    }
}
