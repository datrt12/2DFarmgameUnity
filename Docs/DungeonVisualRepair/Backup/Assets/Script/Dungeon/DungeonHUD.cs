using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FarmDungeon
{
    /// <summary>Event-driven vitals; short coroutines animate only when a stat changes.</summary>
    public sealed class DungeonHUD : MonoBehaviour
    {
        public bool ModalOpen=>modal!=null&&modal.activeSelf||modalLock||death!=null&&death.activeSelf;
        public string HealthText=>hpLabel!=null?hpLabel.text:"";
        public string EnergyText=>energyLabel!=null?energyLabel.text:"";
        public float HealthFill=>healthFill!=null?healthFill.fillAmount:0;
        public float EnergyFill=>energyFill!=null?energyFill.fillAmount:0;
        DungeonPlayer player;Canvas canvas;Font font;Sprite fillSprite;
        RectTransform vitals,floorPanel;Image healthFill,energyFill,fade;
        Text hpLabel,energyLabel,floorLabel,hint,toast,weaponLabel;
        GameObject modal,death;RectTransform modalBody;UnityEngine.Object hintOwner;
        bool modalLock;float toastUntil;Coroutine hpTween,energyTween;bool lowHP;
        public void Bind(DungeonPlayer player)
        {
            this.player=player;font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            fillSprite=Sprite.Create(Texture2D.whiteTexture,new Rect(0,0,Texture2D.whiteTexture.width,Texture2D.whiteTexture.height),Vector2.one*.5f,1);
            canvas=gameObject.AddComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=95;
            var scaler=gameObject.AddComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1920,1080);scaler.matchWidthOrHeight=.5f;
            gameObject.AddComponent<GraphicRaycaster>();
            vitals=Panel("Health and Energy",transform,new Vector2(1,.5f),new Vector2(-94,-5),new Vector2(148,370),new Color(.18f,.10f,.09f,.95f));
            TextLabel("VITALS",vitals,new Vector2(0,166),new Vector2(144,24),17,new Color(1,.83f,.53f));
            healthFill=Bar(vitals,-33,new Color(.86f,.16f,.16f),out hpLabel,"HP");
            energyFill=Bar(vitals,33,new Color(.26f,.73f,.28f),out energyLabel,"EP");
            floorPanel=Panel("Dungeon floor",transform,new Vector2(0,1),new Vector2(190,-240),new Vector2(320,92),new Color(.14f,.1f,.16f,.92f));
            floorLabel=TextLabel("",floorPanel,new Vector2(0,12),new Vector2(300,66),21,new Color(1,.84f,.58f));
            weaponLabel=TextLabel("",transform,new Vector2(-290,-160),new Vector2(350,56),18,Color.white,new Vector2(1,1));
            hint=TextLabel("",transform,new Vector2(0,160),new Vector2(900,40),23,new Color(1,.91f,.68f),new Vector2(.5f,0));
            toast=TextLabel("",transform,new Vector2(0,230),new Vector2(1100,90),24,new Color(1,.85f,.3f),new Vector2(.5f,0));
            modal=Panel("Dungeon menu",transform,new Vector2(.5f,.5f),Vector2.zero,new Vector2(740,680),new Color(.16f,.10f,.15f,.99f)).gameObject;modalBody=modal.GetComponent<RectTransform>();modal.SetActive(false);
            death=Panel("Unconscious",transform,new Vector2(.5f,.5f),Vector2.zero,new Vector2(1920,1080),new Color(.06f,.02f,.04f,.94f)).gameObject;
            TextLabel("BAN DA BAT TINH\n\nNguoi dan da dua ban ve nong trai.\nTien do thang may duoc giu lai.\n\nReturning to safety...",death.transform,Vector2.zero,new Vector2(900,240),32,new Color(1,.81f,.65f));death.SetActive(false);
            var fadeObject=new GameObject("Travel fade",typeof(RectTransform),typeof(Image));fadeObject.transform.SetParent(transform,false);var fr=fadeObject.GetComponent<RectTransform>();fr.anchorMin=Vector2.zero;fr.anchorMax=Vector2.one;fr.offsetMin=fr.offsetMax=Vector2.zero;
            fade=fadeObject.GetComponent<Image>();fade.color=new Color(.025f,.015f,.035f,0);fade.raycastTarget=false;
            player.Stats.OnHealthChanged+=HealthChanged;player.Stats.OnEnergyChanged+=EnergyChanged;
            HealthChanged(player.Stats.Health,player.Stats.maxHealth);EnergyChanged(player.Stats.Energy,player.Stats.maxEnergy);
            SceneManager.sceneLoaded+=SceneLoaded;
        }
        Image Bar(Transform parent,float x,Color color,out Text label,string name)
        {
            var frame=Panel(name+" frame",parent,new Vector2(.5f,.5f),new Vector2(x,10),new Vector2(46,244),new Color(.82f,.59f,.30f));
            Panel("Dark inset",frame,Vector2.one*.5f,Vector2.zero,new Vector2(36,234),new Color(.12f,.07f,.07f));
            var bar=Panel(name+" fill",frame,Vector2.one*.5f,Vector2.zero,new Vector2(30,228),color).GetComponent<Image>();bar.sprite=fillSprite;bar.type=Image.Type.Filled;bar.fillMethod=Image.FillMethod.Vertical;bar.fillOrigin=0;
            TextLabel(name,frame,new Vector2(0,134),new Vector2(54,24),18,color);
            label=TextLabel("",parent,new Vector2(x,-143),new Vector2(68,45),16,Color.white);return bar;
        }
        RectTransform Panel(string name,Transform parent,Vector2 anchor,Vector2 position,Vector2 size,Color color)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(Image));go.transform.SetParent(parent,false);var r=go.GetComponent<RectTransform>();r.anchorMin=r.anchorMax=anchor;r.sizeDelta=size;r.anchoredPosition=position;
            var image=go.GetComponent<Image>();image.color=color;image.raycastTarget=false;return r;
        }
        Text TextLabel(string value,Transform parent,Vector2 position,Vector2 size,int fontSize,Color color,Vector2? anchor=null)
        {
            var go=new GameObject("Label",typeof(RectTransform),typeof(Text));go.transform.SetParent(parent,false);var r=go.GetComponent<RectTransform>();r.anchorMin=r.anchorMax=anchor??new Vector2(.5f,.5f);r.sizeDelta=size;r.anchoredPosition=position;
            var t=go.GetComponent<Text>();t.text=value;t.font=font;t.fontSize=fontSize;t.color=color;t.alignment=TextAnchor.MiddleCenter;t.raycastTarget=false;
            var shadow=go.AddComponent<Shadow>();shadow.effectColor=new Color(0,0,0,.8f);shadow.effectDistance=new Vector2(2,-2);return t;
        }
        void Button(string label,Vector2 position,Vector2 size,Action action)
        {
            var r=Panel(label,modalBody,Vector2.one*.5f,position,size,new Color(.45f,.28f,.22f));r.GetComponent<Image>().raycastTarget=true;
            var b=r.gameObject.AddComponent<Button>();b.onClick.AddListener(()=>action());TextLabel(label,r,Vector2.zero,size-Vector2.one*6,21,new Color(1,.90f,.70f));
        }
        void BeginMenu(string title)
        {
            foreach(Transform child in modalBody)Destroy(child.gameObject);
            modal.SetActive(true);TextLabel(title,modalBody,new Vector2(0,279),new Vector2(700,60),30,new Color(1,.80f,.47f));
            Button("DONG / CLOSE",new Vector2(0,-284),new Vector2(300,46),CloseModal);
        }
        public void ShowEntrance()
        {
            BeginMenu("THE DEEP MINE / HAM MO");
            TextLabel("100 tang - 4 muc do\nChuot trai / Space: chem   |   E: tuong tac\n1-6: chon do   |   R: an ca rot\nThang may mo khoa moi 5 tang",modalBody,new Vector2(0,153),new Vector2(670,150),23,Color.white);
            Button("BAT DAU TANG 1",new Vector2(0,30),new Vector2(510,52),()=>DungeonEntrance.Enter(1));
            if(player.Data.deepest>0)Button("TIEP TUC TANG "+player.Data.currentFloor,new Vector2(0,-42),new Vector2(510,52),()=>DungeonEntrance.Enter(player.Data.currentFloor));
            Button("THANG MAY / ELEVATOR",new Vector2(0,-114),new Vector2(510,52),()=>ShowElevator(true));
        }
        public void ShowElevator(bool entrance)
        {
            BeginMenu("THANG MAY / ELEVATOR");
            TextLabel("Chi cac tang da mo khoa moi co the chon",modalBody,new Vector2(0,220),new Vector2(690,36),21,Color.white);
            int index=0;
            for(int f=1;f<=100;f++)
            {
                if(!player.Data.CanElevate(f))continue;int target=f;
                var pos=new Vector2(-255+(index%5)*128,135-(index/5)*78);
                Button(f.ToString(),pos,new Vector2(108,52),()=>{if(entrance)DungeonEntrance.Enter(target);else DungeonManager.Instance.Elevate(target);});index++;
            }
        }
        public void ShowLadder()
        {
            BeginMenu("THANG LEN / LEAVE THE MINE");
            Button("VE NONG TRAI / EXIT",new Vector2(0,92),new Vector2(530,62),()=>DungeonManager.Instance.Exit());
            if(DungeonManager.Instance.Data.floor>1)Button("LEN TANG TRUOC / ASCEND",new Vector2(0,-2),new Vector2(530,62),()=>{CloseModal();DungeonManager.Instance.Ascend();});
        }
        public void ShowReward(string message,Sprite icon)
        {
            BeginMenu("KHO BAU / TREASURE FOUND");
            var r=Panel("Reward sword",modalBody,Vector2.one*.5f,new Vector2(0,148),new Vector2(110,110),Color.white);var i=r.GetComponent<Image>();i.sprite=icon;i.preserveAspect=true;
            TextLabel(message,modalBody,new Vector2(0,-12),new Vector2(670,220),30,new Color(1,.89f,.64f));
        }
        public void CloseModal(){modal.SetActive(false);}
        public void SetModalLock(bool locked)=>modalLock=locked;
        public void ShowDeath(bool show){death.SetActive(show);if(show)CloseModal();}
        public void Hint(string value,UnityEngine.Object owner){hintOwner=owner;hint.text=value;}
        public void ClearHint(UnityEngine.Object owner){if(hintOwner==owner){hint.text="";hintOwner=null;}}
        public void Toast(string message,float seconds=3){toast.text=message;toastUntil=Time.unscaledTime+seconds;}
        public void RefreshFloor()
        {
            if(floorPanel==null)return;var m=DungeonManager.Instance;floorPanel.gameObject.SetActive(m!=null&&m.Data!=null);
            if(m!=null&&m.Data!=null)floorLabel.text=$"TANG {m.Data.floor:00} / 100    {m.Balance.difficulty.ToString().Replace('_',' ')}\n{(m.Data.HasTreasure?"RED TREASURE SANCTUARY":"THE DEEP MINE")}";
        }
        public void RefreshWeapon(ItemData item)
        {if(weaponLabel==null)return;var sword=item as WeaponData;weaponLabel.text=sword!=null?$"{sword.itemName}\n{sword.damage} DMG | {sword.criticalChance:P0} CRIT | x2":"";}
        void HealthChanged(int current,int maximum)
        {hpLabel.text=current+"\n/ "+maximum;lowHP=current>0&&current<=maximum*.25f;if(!lowHP)healthFill.color=new Color(.86f,.16f,.16f);if(hpTween!=null)StopCoroutine(hpTween);hpTween=StartCoroutine(Tween(healthFill,current/(float)maximum));}
        void EnergyChanged(int current,int maximum)
        {energyLabel.text=current+"\n/ "+maximum;if(energyTween!=null)StopCoroutine(energyTween);energyTween=StartCoroutine(Tween(energyFill,current/(float)maximum));}
        IEnumerator Tween(Image bar,float target)
        {float start=bar.fillAmount;for(float t=0;t<.22f;t+=Time.unscaledDeltaTime){bar.fillAmount=Mathf.Lerp(start,target,t/.22f);yield return null;}bar.fillAmount=target;}
        public IEnumerator FadeTo(float alpha,float duration)
        {float start=fade.color.a;for(float t=0;t<duration;t+=Time.unscaledDeltaTime){var c=fade.color;c.a=Mathf.Lerp(start,alpha,t/duration);fade.color=c;yield return null;}var final=fade.color;final.a=alpha;fade.color=final;}
        void SceneLoaded(Scene s,LoadSceneMode m){CloseModal();hint.text="";hintOwner=null;var c=fade.color;c.a=0;fade.color=c;RefreshFloor();}
        void Update()
        {
            if(player==null)return;
            if(Time.unscaledTime>toastUntil)toast.text="";
            if(ModalOpen&&Keyboard.current!=null&&Keyboard.current.escapeKey.wasPressedThisFrame&&!modalLock)CloseModal();
            if(lowHP)healthFill.color=new Color(1,.12f+.12f*Mathf.Sin(Time.unscaledTime*6),.12f);
            bool visible=!player.ModalBlocked;
            if(vitals.gameObject.activeSelf!=visible)vitals.gameObject.SetActive(visible);
            if(weaponLabel.gameObject.activeSelf!=visible)weaponLabel.gameObject.SetActive(visible);
            bool showFloor=visible&&DungeonManager.Instance!=null&&DungeonManager.Instance.Data!=null;
            if(floorPanel.gameObject.activeSelf!=showFloor)floorPanel.gameObject.SetActive(showFloor);
        }
        void OnDestroy()
        {SceneManager.sceneLoaded-=SceneLoaded;if(fillSprite!=null)Destroy(fillSprite);if(player!=null&&player.Stats!=null){player.Stats.OnHealthChanged-=HealthChanged;player.Stats.OnEnergyChanged-=EnergyChanged;}}
    }
}
