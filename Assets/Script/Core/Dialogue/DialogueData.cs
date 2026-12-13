// ============================================================================
// [CHỨC NĂNG]: DialogueData — Hệ thống Hội thoại NPC
// [MODULE]:    Assets/Script/Core/Dialogue/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Hội thoại NPC trong dự án FarmGame.
// ============================================================================
using UnityEngine;

public enum DialogueChoiceAction { NextDialogue, OpenTrading, CloseDialogue }

[System.Serializable]
public class DialogueChoice
{
    public string choiceText;
    public DialogueChoiceAction action;

    [Tooltip("Index của câu thoại sẽ đi tới sau khi chọn.")]
    public int nextLineIndex;
}

[System.Serializable]
public class DialogueLine
{
    [TextArea(2, 5)]
    public string text;

    [Header("Choices")]
    public DialogueChoice[] choices;
}

[CreateAssetMenu(
    fileName = "NewDialogue",
    menuName = "Dialogue/Dialogue Data"
)]
public class DialogueData : ScriptableObject
{
    [Header("NPC Information")]
    public string npcName;
    public Sprite npcPortrait;

    [Header("Dialogue")]
    public DialogueLine[] lines;
}
