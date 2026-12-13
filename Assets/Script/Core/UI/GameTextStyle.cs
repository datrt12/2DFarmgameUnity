// ============================================================================
// [CHỨC NĂNG]: GameTextStyle — Thành phần Giao diện Dùng chung
// [MODULE]:    Assets/Script/Core/UI/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Thành phần Giao diện Dùng chung trong dự án FarmGame.
// ============================================================================
using TMPro;
using UnityEngine;

/// <summary>Applies the same font and presentation language to authored and dynamically-created labels.</summary>
[ExecuteAlways,DefaultExecutionOrder(-2000),DisallowMultipleComponent]
public sealed class GameTextStyle:MonoBehaviour
{
    UnityEngine.UI.Text legacy;
    TMP_Text tmp;
    string previous;
    // [Kích hoạt] Đăng ký lắng nghe sự kiện hệ thống
    void OnEnable()
    {
        var text=tmp=GetComponent<TMP_Text>();
        if(text!=null)
        {
            if(text.overflowMode==TextOverflowModes.Ellipsis)text.overflowMode=TextOverflowModes.Truncate;
            GameText.ApplyFont(text);
            text.textPreprocessor=GameText.Processor;
        }
        legacy=GetComponent<UnityEngine.UI.Text>();
        if(legacy!=null){if(GameText.NativeFont!=null)legacy.font=GameText.NativeFont;Refresh();}
        FarmGame.MenuSystem.LocalizationManager.OnLanguageChanged+=HandleLanguageChanged;
    }
    // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
    void OnDisable()
    {
        FarmGame.MenuSystem.LocalizationManager.OnLanguageChanged-=HandleLanguageChanged;
    }
    void HandleLanguageChanged(FarmGame.MenuSystem.GameLanguage _)
    {
        if(tmp!=null){tmp.SetAllDirty();tmp.ForceMeshUpdate();}
        if(legacy!=null)Refresh();
    }
    // [Cập nhật cuối khung] Đồng bộ hiển thị, camera hoặc vị trí sau Update
    void LateUpdate()
    {
        if(tmp!=null)GameText.ApplyFont(tmp);
        if(legacy!=null)
        {
            if(GameText.NativeFont!=null&&legacy.font!=GameText.NativeFont)legacy.font=GameText.NativeFont;
            if(legacy.text!=previous)Refresh();
        }
    }
    void Refresh(){previous=GameText.Format(legacy.text);if(legacy.text!=previous)legacy.text=previous;}
}
