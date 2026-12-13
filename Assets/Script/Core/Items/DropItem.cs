// ============================================================================
// [CHỨC NĂNG]: DropItem — Dữ liệu & Vật phẩm Thế giới
// [MODULE]:    Assets/Script/Core/Items/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Dữ liệu & Vật phẩm Thế giới trong dự án FarmGame.
// ============================================================================
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class DropItem : MonoBehaviour
{
    [SerializeField] private Inventory inventory;
    [SerializeField, Min(.2f)] private float dropDistance = 1f;
    private HotbarUI hotbar;
    private InventoryUI bag;
    private DialogueManager dialogue;
    private PlayerMovement movement;
    private PlayerFarmActions actions;
    private int selectedSlot = -1;
    private readonly RaycastHit2D[] hits = new RaycastHit2D[24];
    // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
    private void Awake() { inventory = GetComponent<Inventory>(); movement = GetComponent<PlayerMovement>(); actions = GetComponent<PlayerFarmActions>(); }
    // [Kích hoạt] Đăng ký lắng nghe sự kiện hệ thống
    private void OnEnable() => SceneManager.sceneLoaded += SceneLoaded;
    // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
    private void OnDisable() => SceneManager.sceneLoaded -= SceneLoaded;
    // [Khởi chạy] Đăng ký sự kiện và đồng bộ dữ liệu sau khi các đối tượng đã sẵn sàng
    private void Start() => Bind();
    private void SceneLoaded(Scene scene, LoadSceneMode mode) { InventorySlotUI.CancelDrag(); Bind(); }
    private void Bind() { hotbar = FindFirstObjectByType<HotbarUI>(); bag = FindFirstObjectByType<InventoryUI>(); dialogue = FindFirstObjectByType<DialogueManager>(); }
    // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
    private void Update()
    {
        var keys = Keyboard.current;
        if (keys != null && keys.qKey.wasPressedThisFrame)
            TryDropSelected(keys.leftCtrlKey.isPressed || keys.rightCtrlKey.isPressed);
    }
    public void SelectSlot(int index) => selectedSlot = index;
    public void DropSelectedItem() => TryDropSelected(false);
    public bool TryDropSelected(bool entireStack)
    {
        if (GetComponent<ToolActionController>()?.Busy==true || PlayerHUDController.ModalOpen || inventory == null || FarmDungeon.DungeonPlayer.DungeonModalOpen || Time.timeScale <= 0 || CalendarUI.IsOpen || TradingUI.AnyOpen || InventorySlotUI.IsDragging || (actions != null && actions.IsBusy)) return false;
        if (hotbar == null || bag == null || dialogue == null) Bind();
        if (dialogue != null && dialogue.IsDialogueOpen()) return false;
        var focused = EventSystem.current == null ? null : EventSystem.current.currentSelectedGameObject;
        if (focused != null && (focused.GetComponentInParent<TMP_InputField>() != null || focused.GetComponentInParent<InputField>() != null)) return false;
        int index = bag != null && bag.IsOpen ? bag.SelectedSlotIndex : hotbar != null ? hotbar.GetSelectedIndex() : selectedSlot;
        var slots = inventory.GetItems();
        if (index < 0 || index >= slots.Count || slots[index] == null || slots[index].item == null || slots[index].quantity <= 0) return false;
        Vector2 facing = movement == null ? Vector2.down : movement.Facing;
        Vector2 origin = transform.position;
        float distance = dropDistance;
        var filter = new ContactFilter2D { useTriggers = false };
        int count = Physics2D.CircleCast(origin, .16f, facing, filter, hits, distance);
        for (int i = 0; i < count; i++)
        {
            var hit = hits[i];
            if (hit.collider == null || hit.collider.transform.IsChildOf(transform)) continue;
            if (hit.collider.attachedRigidbody != null && hit.collider.attachedRigidbody.bodyType != RigidbodyType2D.Static) continue;
            distance = Mathf.Min(distance, Mathf.Max(0, hit.distance - .08f));
        }
        Vector3 position = origin + facing * distance; position.z = 0;
        return inventory.DropItem(index, entireStack ? slots[index].quantity : 1, position);
    }
}
