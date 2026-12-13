using System;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

public static class TradingSceneBuilder
{
    static TMP_FontAsset font;
    static Sprite frame;
    [MenuItem("FarmGame/Trading/Configure current scene")]
    public static void Build()
    {
        if(Application.isPlaying)throw new InvalidOperationException("Edit Mode required");
        if(GameObject.Find("NPC Trading Canvas")!=null)throw new InvalidOperationException("Already configured; edit existing objects instead.");
        font=GameFontBuilder.EnsureFont();
        frame=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/FarmTheme/WalnutFrame.png");
        var root=new GameObject("NPC Trading Canvas",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
        var canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=110;canvas.pixelPerfect=true;
        var scaler=root.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1920,1080);scaler.matchWidthOrHeight=.5f;
        var trade=UnityEngine.Object.FindFirstObjectByType<TradingUI>(FindObjectsInactive.Include);
        if(trade==null)trade=root.AddComponent<TradingUI>();
        var legacyBackdrop=trade.GetComponent<Image>();
        if(legacyBackdrop!=null){legacyBackdrop.enabled=false;legacyBackdrop.raycastTarget=false;}
        trade.gameObject.SetActive(true);
        var overlay=TradingViewFactory.Rect("Trading window",root.transform);overlay.anchorMin=Vector2.zero;overlay.anchorMax=Vector2.one;overlay.offsetMin=overlay.offsetMax=Vector2.zero;
        overlay.gameObject.AddComponent<Image>().color=new Color(0,0,0,.6f);trade.tradingWindow=overlay.gameObject;
        var board=TradingViewFactory.Rect("Merchant board",overlay,0,0,1080,930);board.anchorMin=board.anchorMax=board.pivot=new Vector2(.5f,.5f);board.anchoredPosition=Vector2.zero;
        var panel=board.gameObject.AddComponent<Image>();panel.sprite=frame;panel.type=Image.Type.Sliced;panel.color=new Color(.34f,.27f,.18f);
        L(board,"GIAO DỊCH NPC",28,20,15,1040,45);trade.merchantText=L(board,"Thương nhân",23,20,60,1040,35);
        L(board,"DANH SÁCH GIAO DỊCH",20,25,108,420,34);L(board,"CÔNG THỨC ĐANG CHỌN",20,465,108,590,34);
        var viewport=TradingViewFactory.Rect("Offer viewport",board,28,154,410,395);viewport.gameObject.AddComponent<Image>().color=new Color(.12f,.10f,.08f);viewport.gameObject.AddComponent<RectMask2D>();
        var content=TradingViewFactory.Rect("Offers",viewport,8,5,394,390);content.anchorMin=new Vector2(0,1);content.anchorMax=new Vector2(1,1);content.sizeDelta=new Vector2(-16,0);
        var layout=content.gameObject.AddComponent<VerticalLayoutGroup>();layout.spacing=8;layout.childControlHeight=true;layout.childForceExpandHeight=false;layout.childControlWidth=true;
        var fitter=content.gameObject.AddComponent<ContentSizeFitter>();fitter.verticalFit=ContentSizeFitter.FitMode.PreferredSize;
        var scroll=viewport.gameObject.AddComponent<ScrollRect>();scroll.viewport=viewport;scroll.content=content;scroll.horizontal=false;scroll.scrollSensitivity=30;trade.offerContent=content;
        trade.recipeText=L(board,"",21,465,155,585,145);
        trade.inputContent=Row(board,"Virtual inputs",480,315);trade.outputContent=Row(board,"Outputs",790,315);
        L(board,"→",36,730,325,50,50);
        trade.minusButton=B(board,"−",535,412,70,42);trade.countText=L(board,"Số lần: 1",22,610,415,240,40);trade.plusButton=B(board,"+",860,412,70,42);
        trade.confirmButton=B(board,"TRAO ĐỔI",580,470,350,55);trade.statusText=L(board,"",18,455,535,600,50);
        L(board,"TÚI ĐỒ • kéo vật phẩm vào nguyên liệu để chọn",20,25,594,1030,32);
        var grid=TradingViewFactory.Rect("Inventory 20 slots",board,135,640,810,160);var gl=grid.gameObject.AddComponent<GridLayoutGroup>();gl.cellSize=new Vector2(72,72);gl.spacing=new Vector2(9,9);gl.constraint=GridLayoutGroup.Constraint.FixedColumnCount;gl.constraintCount=10;
        trade.font=font;trade.slotSprite=FarmInventoryUIDesigner.StarterSprite("hotbar_slot");trade.itemSlots=new TradingSlotUI[20];
        for(int i=0;i<20;i++)trade.itemSlots[i]=TradingViewFactory.Slot(grid,trade,font,trade.slotSprite);
        trade.moneyText=L(board,"Tiền",23,30,858,400,40);trade.closeButton=B(board,"ĐÓNG [Esc]",820,858,220,44);
        trade.tooltipText=L(board,"",14,35,804,1010,42);
        overlay.gameObject.SetActive(false);
        ConfigureDialogue(root.transform,trade);
        var es=UnityEngine.Object.FindFirstObjectByType<EventSystem>();if(es==null)es=new GameObject("EventSystem",typeof(EventSystem),typeof(InputSystemUIInputModule)).GetComponent<EventSystem>();
        if(es.GetComponent<InputSystemUIInputModule>()==null){var old=es.GetComponent<StandaloneInputModule>();if(old!=null)UnityEngine.Object.DestroyImmediate(old);es.gameObject.AddComponent<InputSystemUIInputModule>();}
        AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(root.scene);EditorSceneManager.SaveScene(root.scene);
        Debug.Log("Trading scene configured: real Canvas, NPC, dialogue references and five data offers.");
    }
    static void ConfigureDialogue(Transform parent,TradingUI trade)
    {
        var manager=UnityEngine.Object.FindFirstObjectByType<DialogueManager>(FindObjectsInactive.Include);
        if(manager==null)manager=parent.gameObject.AddComponent<DialogueManager>();
        var ui=UnityEngine.Object.FindFirstObjectByType<DialogueUI>(FindObjectsInactive.Include);
        if(ui==null)ui=parent.gameObject.AddComponent<DialogueUI>();
        var box=TradingViewFactory.Rect("Merchant dialogue",parent,0,0,960,300);box.anchorMin=box.anchorMax=box.pivot=new Vector2(.5f,.5f);box.anchoredPosition=new Vector2(0,-230);var image=box.gameObject.AddComponent<Image>();image.sprite=frame;image.type=Image.Type.Sliced;
        var name=L(box,"",24,20,15,920,35);var text=L(box,"",22,30,60,900,100);
        var choices=TradingViewFactory.Rect("Choices",box,30,175,900,100);
        var buttons=new[]{B(choices,"Giao dịch",0,0,430,46),B(choices,"Tạm biệt",450,0,430,46)};
        var next=B(box,"Tiếp tục",650,235,260,42);UnityEditor.Events.UnityEventTools.AddPersistentListener(next.onClick,manager.OnContinueButtonPressed);
        var prompt=L(parent,"[E] Nói chuyện",23,800,850,320,45);
        Set(manager,"dialogueBox",box.gameObject);Set(manager,"npcNameText",name);Set(manager,"dialogueText",text);Set(manager,"continueButton",next);Set(manager,"choicesPanel",choices.gameObject);
        var so=new SerializedObject(manager);var array=so.FindProperty("choiceButtons");array.arraySize=2;for(int i=0;i<2;i++)array.GetArrayElementAtIndex(i).objectReferenceValue=buttons[i];so.ApplyModifiedPropertiesWithoutUndo();
        Set(ui,"dialogueBox",box.gameObject);Set(ui,"choices",choices.gameObject);Set(ui,"interactionPrompt",prompt.gameObject);
        var npc=UnityEngine.Object.FindFirstObjectByType<NPCInteraction>();if(npc==null)throw new InvalidOperationException("No existing NPC");
        Set(npc,"dialogueUI",ui);Set(npc,"dialogueManager",manager);
        var merchant=npc.GetComponent<NPCMerchant>() ?? npc.gameObject.AddComponent<NPCMerchant>();merchant.merchantId="vung1-farmer";merchant.merchantName="Bác nông dân";
        if(!AssetDatabase.IsValidFolder("Assets/Data/Trading"))AssetDatabase.CreateFolder("Assets/Data","Trading");
        ItemData wheat=Item("Wheat"),carrot=Item("Carrot"),seed=Item("CarrotSeed"),hoe=Item("Hoe");
        merchant.offers=new List<TradeOffer>{Offer("wheat-sale","Bán lúa",wheat,10,0,null,0,25),Offer("seed-buy","Mua hạt giống",null,0,50,seed,1,0),Offer("carrot-sale","Bán cà rốt",carrot,5,0,null,0,15),Offer("barter","Đổi nông sản",wheat,10,0,carrot,5,0),Offer("tool-mixed","Đổi cuốc",carrot,3,100,hoe,1,0)};
        const string path="Assets/Data/Trading/FarmerDialogue.asset";
        var dialogue=AssetDatabase.LoadAssetAtPath<DialogueData>(path);
        if(dialogue==null){var prior=new SerializedObject(npc).FindProperty("dialogueData").objectReferenceValue as DialogueData;dialogue=prior==null?ScriptableObject.CreateInstance<DialogueData>():UnityEngine.Object.Instantiate(prior);dialogue.npcName=merchant.merchantName;
        if(dialogue.lines==null || dialogue.lines.Length==0)dialogue.lines=new[]{new DialogueLine{text="Chào cháu! Hôm nay cháu muốn đổi gì?"}};
        dialogue.lines[0].choices=new[]{new DialogueChoice{choiceText="Giao dịch",action=DialogueChoiceAction.OpenTrading},new DialogueChoice{choiceText="Tạm biệt",action=DialogueChoiceAction.CloseDialogue}};AssetDatabase.CreateAsset(dialogue,path);}
        Set(npc,"dialogueData",dialogue);box.gameObject.SetActive(false);prompt.gameObject.SetActive(false);
        EditorUtility.SetDirty(merchant);EditorUtility.SetDirty(trade);
    }
    static ItemData Item(string name)=>AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Data/Item/"+name+".asset");
    static TradeOffer Offer(string id,string name,ItemData input,int n,int cost,ItemData output,int m,int reward)
    {string path="Assets/Data/Trading/"+id+".asset";var o=AssetDatabase.LoadAssetAtPath<TradeOffer>(path);if(o!=null)return o;o=ScriptableObject.CreateInstance<TradeOffer>();o.id=id;o.displayName=name;o.moneyCost=cost;o.moneyReward=reward;if(input!=null)o.inputs.Add(new TradeIngredient(input,n));if(output!=null)o.outputs.Add(new TradeIngredient(output,m));AssetDatabase.CreateAsset(o,path);return o;}
    static void Set(UnityEngine.Object obj,string field,UnityEngine.Object value){var so=new SerializedObject(obj);so.FindProperty(field).objectReferenceValue=value;so.ApplyModifiedPropertiesWithoutUndo();}
    static TMP_Text L(Transform p,string t,int s,float x,float y,float w,float h)=>TradingViewFactory.Label(p,t,font,s,x,y,w,h);
    static Button B(Transform p,string t,float x,float y,float w,float h){var b=TradingViewFactory.Button(p,t,font,new Vector2(w,h));b.GetComponent<RectTransform>().anchoredPosition=new Vector2(x,-y);return b;}
    static Transform Row(Transform p,string name,float x,float y){var r=TradingViewFactory.Rect(name,p,x,y,225,80);var l=r.gameObject.AddComponent<HorizontalLayoutGroup>();l.spacing=6;l.childControlWidth=false;l.childControlHeight=false;l.childForceExpandWidth=false;l.childForceExpandHeight=false;return r;}
}
