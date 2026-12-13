// ============================================================================
// [CHỨC NĂNG]: NPCInteraction — Điều khiển & Tương tác NPC
// [MODULE]:    Assets/Script/Core/NPC/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Điều khiển & Tương tác NPC trong dự án FarmGame.
// ============================================================================
using UnityEngine;

public class NPCInteraction : MonoBehaviour
{
    [Header("Dialogue")]
    [SerializeField] private DialogueUI dialogueUI;
    [SerializeField] private DialogueManager dialogueManager;
    [SerializeField] private DialogueData dialogueData;

    // [Khởi chạy] Đăng ký sự kiện và đồng bộ dữ liệu sau khi các đối tượng đã sẵn sàng
    private void Start(){dialogueManager=DialogueManager.Instance??dialogueManager;dialogueUI=DialogueUI.Instance??dialogueUI;}

    private bool playerInRange;
    private bool dialogueOpen;

    public void StartInteraction()
    {
        if (GameTestMenu.BlocksInput || FarmDungeon.DungeonInteraction.Consumed || FarmDungeon.DungeonPlayer.DungeonModalOpen || (CalendarUI.IsOpen || TradingUI.AnyOpen || FarmGame.NPCShop.NPCShopState.AnyOpen) || !playerInRange)
            return;

        if (dialogueOpen)
            return;

        if (dialogueManager == null)
        {
            Debug.LogWarning(
                "Dialogue Manager chưa được gán!",
                this
            );
            return;
        }

        if (dialogueData == null)
        {
            Debug.LogWarning(
                "Dialogue Data chưa được gán!",
                this
            );
            return;
        }

        dialogueOpen = true;

        dialogueManager.StartDialogue(
            dialogueData,
            this
        );

        if (dialogueUI != null)
            dialogueUI.HideInteractionPrompt();
    }

    public void BeginTrading()
    {
        dialogueOpen=true;
        if(dialogueUI!=null)dialogueUI.HideInteractionPrompt();
    }
    public void EndInteraction()
    {
        dialogueOpen = false;

        if (dialogueUI != null && playerInRange)
            dialogueUI.ShowInteractionPrompt();
    }

    // [Va chạm Trigger] Xử lý khi nhân vật hoặc vật thể đi vào vùng tương tác
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player"))
            return;

        playerInRange = true;

        DialogueManager.SetNearbyNPC(this);

        if (!dialogueOpen && dialogueUI != null)
            dialogueUI.ShowInteractionPrompt();
    }

    // [Thoát Trigger] Xử lý khi nhân vật rời khỏi vùng tương tác
    private void OnTriggerExit2D(Collider2D other)
    {
        if (!other.CompareTag("Player"))
            return;

        playerInRange = false;

        DialogueManager.ClearNearbyNPC(this);

        if (dialogueUI != null)
            dialogueUI.HideInteractionPrompt();
    }
}
