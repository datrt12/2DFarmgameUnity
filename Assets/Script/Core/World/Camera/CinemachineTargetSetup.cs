// ============================================================================
// [CHỨC NĂNG]: CinemachineTargetSetup — Hệ thống Thế giới (Thời gian, Mùa, Rừng, Thị trấn, Scene)
// [MODULE]:    Assets/Script/Core/World/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Thế giới (Thời gian, Mùa, Rừng, Thị trấn, Scene) trong dự án FarmGame.
// ============================================================================
using UnityEngine;
using Unity.Cinemachine;

public class CinemachineTargetSetup : MonoBehaviour
{
    private CinemachineCamera cinemachineCamera;

    // [Khởi chạy] Đăng ký sự kiện và đồng bộ dữ liệu sau khi các đối tượng đã sẵn sàng
    private void Start()
    {
        // Lấy Cinemachine Camera trên chính GameObject này
        cinemachineCamera =
            GetComponent<CinemachineCamera>();

        if (cinemachineCamera == null)
        {
            Debug.LogError(
                "CinemachineTargetSetup: " +
                "Không tìm thấy CinemachineCamera!"
            );

            return;
        }

        // Tìm Player persistent
        GameObject player = SceneSpawnManager.ResolvePlayer();

        if (player == null)
        {
            Debug.LogError(
                "CinemachineTargetSetup: " +
                "Không tìm thấy Player!"
            );

            return;
        }

        // Gán Player làm mục tiêu bám theo của Cinemachine
        cinemachineCamera.Follow = player.transform;
    }
}
