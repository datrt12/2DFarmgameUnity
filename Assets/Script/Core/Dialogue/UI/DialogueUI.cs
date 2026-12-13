// ============================================================================
// [CHỨC NĂNG]: DialogueUI — Hệ thống Hội thoại NPC
// [MODULE]:    Assets/Script/Core/Dialogue/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Hội thoại NPC trong dự án FarmGame.
// ============================================================================
using UnityEngine;

public class DialogueUI : MonoBehaviour
{
    public static DialogueUI Instance {get;private set;}
    private bool promptRequested;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatic()=>Instance=null;
    [Header("UI")]
    [SerializeField] private GameObject dialogueBox;
    [SerializeField] private GameObject choices;
    [SerializeField] private GameObject interactionPrompt;

    // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
    private void Awake()
    {
        if(Instance!=null&&Instance!=this){enabled=false;return;}Instance=this;
        CloseDialogue();
        HideInteractionPrompt();
    }

    public void OpenDialogue()
    {
        dialogueBox.SetActive(true);

        if (interactionPrompt != null)
            interactionPrompt.SetActive(false);
    }

    public void CloseDialogue()
    {
        dialogueBox.SetActive(false);

        if (choices != null)
            choices.SetActive(false);
    }

    public void ShowInteractionPrompt()
    {
        promptRequested=true;
        if (interactionPrompt != null)
            interactionPrompt.SetActive(true);
    }

    public void HideInteractionPrompt()
    {
        promptRequested=false;
        if (interactionPrompt != null)
            interactionPrompt.SetActive(false);
    }
    // [Cập nhật cuối khung] Đồng bộ hiển thị, camera hoặc vị trí sau Update
    void LateUpdate()
    {
        if(interactionPrompt==null)return;
        bool visible=promptRequested && !GameTestMenu.BlocksInput && !TradingUI.AnyOpen && !PlayerHUDController.ModalOpen && !CalendarUI.IsOpen && !FarmDungeon.DungeonPlayer.DungeonModalOpen && !dialogueBox.activeSelf;
        if(interactionPrompt.activeSelf!=visible)interactionPrompt.SetActive(visible);
    }
    // [Hủy đối tượng] Dọn dẹp tài nguyên và ngắt kết nối sự kiện
    void OnDestroy(){if(Instance==this)Instance=null;}
}
