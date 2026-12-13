using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
public static class EquipmentUIFinisher
{
    public static void Apply()
    {
        var ui=Object.FindFirstObjectByType<TradingUI>(FindObjectsInactive.Include);
        var canvas=ui.tradingWindow.GetComponentInParent<Canvas>().rootCanvas;
        if(canvas.GetComponent<PersistentTradingCanvas>()==null)canvas.gameObject.AddComponent<PersistentTradingCanvas>();
        var board=(RectTransform)ui.recipeText.transform.parent;
        var wood=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/FarmTheme/WalnutFrame.png");
        var paper=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/FarmTheme/ParchmentPanel.png");
        board.GetComponent<Image>().sprite=wood;board.GetComponent<Image>().type=Image.Type.Sliced;board.GetComponent<Image>().color=Color.white;
        if(board.Find("Equipment comparison parchment")==null)
        {
            var card=new GameObject("Equipment comparison parchment",typeof(RectTransform),typeof(Image));card.transform.SetParent(board,false);var image=card.GetComponent<Image>();image.sprite=paper;image.type=Image.Type.Sliced;image.raycastTarget=false;
            Set((RectTransform)card.transform,455,150,600,200);card.transform.SetSiblingIndex(4);
        }
        Set(ui.recipeText.rectTransform,469,160,574,180);ui.recipeText.fontSize=18;ui.recipeText.color=new Color(.27f,.17f,.1f);ui.recipeText.alignment=TextAlignmentOptions.TopLeft;ui.recipeText.textWrappingMode=TextWrappingModes.Normal;ui.recipeText.overflowMode=TextOverflowModes.Ellipsis;
        ((RectTransform)ui.inputContent).anchoredPosition=new Vector2(480,-365);((RectTransform)ui.outputContent).anchoredPosition=new Vector2(790,-365);
        foreach(var text in board.GetComponentsInChildren<TMP_Text>(true))if(text.name=="→")text.rectTransform.anchoredPosition=new Vector2(730,-375);
        ui.countText.rectTransform.anchoredPosition=new Vector2(610,-465);
        ((RectTransform)ui.minusButton.transform).anchoredPosition=new Vector2(535,-465);((RectTransform)ui.plusButton.transform).anchoredPosition=new Vector2(855,-465);
        ((RectTransform)ui.confirmButton.transform).anchoredPosition=new Vector2(580,-520);ui.statusText.rectTransform.anchoredPosition=new Vector2(455,-585);
        var slotParent=ui.itemSlots[0].transform.parent;
        ((RectTransform)slotParent).anchoredPosition=new Vector2(((RectTransform)slotParent).anchoredPosition.x,-690);
        foreach(var text in board.GetComponentsInChildren<TMP_Text>(true))if(text.text.StartsWith("TÚI ĐỒ •"))text.rectTransform.anchoredPosition=new Vector2(25,-644);
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
    }
    static void Set(RectTransform r,float x,float y,float w,float h){r.anchorMin=r.anchorMax=new Vector2(0,1);r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);}
}
