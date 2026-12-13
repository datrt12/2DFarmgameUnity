// ============================================================================
// [CHỨC NĂNG]: FarmStartingCrops — Hệ thống Canh tác Nông nghiệp
// [MODULE]:    Assets/Script/Core/Farming/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Canh tác Nông nghiệp trong dự án FarmGame.
// ============================================================================
using UnityEngine;

/// <summary>Turns the scene's preview garden into ordinary, harvestable crops on entering Play Mode.</summary>
public sealed class FarmStartingCrops : MonoBehaviour
{
    public CropData crop;
    public FarmSoilManager soil;
    public FarmCropManager crops;
    public GameObject editorPreview;
    public Vector3Int[] cells;

    // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
    private void Awake()
    {
        if (editorPreview != null)
            editorPreview.SetActive(false);
    }

    // [Khởi chạy] Đăng ký sự kiện và đồng bộ dữ liệu sau khi các đối tượng đã sẵn sàng
    private void Start()
    {
        if (crop == null || soil == null || crops == null || cells == null)
            return;
        if (FarmGameTime.Instance != null && FarmGameTime.Instance.Season == SeasonType.Winter)
            return;

        foreach (var cell in cells)
        {
            if (crops.HasCrop(cell))
                continue;
            if (soil.IsTilled(cell) || soil.TryHoe(cell))
            {
                if (crops.CanPlantAt(cell, crop))
                {
                    crops.TryPlant(cell, crop);
                    soil.TryWater(cell);
                }
            }
        }
    }
}
