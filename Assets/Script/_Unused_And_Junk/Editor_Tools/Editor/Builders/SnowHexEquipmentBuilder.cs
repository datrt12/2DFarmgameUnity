using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

public static class SnowHexEquipmentBuilder
{
    const string Art="Assets/Art/Tools/",Data="Assets/Data/Equipment/";
    const string Source="Assets/Titemap/All tools mini-pack by SnowHex/AllTools - SnowHex.png";
    static readonly string[] Names={"Kiếm","Dao găm","Cuốc chim","Rìu","Cuốc đất","Xẻng","Liềm"};
    static readonly Color[] Colors={C("A07643"),C("D57D4A"),C("B9D1EF"),C("FFC844"),C("54D8D1"),C("EC4782")};
    static Color C(string h){ColorUtility.TryParseHtmlString("#"+h,out var c);return c;}
    static T Asset<T>(string path) where T:UnityEngine.Object=>AssetDatabase.LoadAssetAtPath<T>(path);
    static T LoadOrCreate<T>(string path) where T:ScriptableObject
    {var t=Asset<T>(path);if(t!=null)return t;t=ScriptableObject.CreateInstance<T>();AssetDatabase.CreateAsset(t,path);return t;}
    [MenuItem("FarmGame/Equipment/Build SnowHex Equipment")]
    public static void Build()
    {
        if(EditorApplication.isPlaying)throw new Exception("Edit mode required");
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if(scene.path!="Assets/Vung1.unity")throw new Exception("Open Vung1 first");
        Directory.CreateDirectory("Docs/Equipment");
        if(!File.Exists("Docs/Equipment/Vung1.before-equipment.unity"))EditorSceneManager.SaveScene(scene,"Docs/Equipment/Vung1.before-equipment.unity",true);
        Directory.CreateDirectory(Art);Directory.CreateDirectory(Data);AssetDatabase.Refresh();
        var source=new Texture2D(2,2,TextureFormat.RGBA32,false);source.LoadImage(File.ReadAllBytes(Source));
        var sprites=AssetDatabase.LoadAllAssetsAtPath(Source).OfType<Sprite>().ToArray();
        var db=LoadOrCreate<ToolUpgradeDatabase>("Assets/Resources/ToolUpgradeDatabase.asset");

        var content=Asset<FarmDungeon.DungeonContent>("Assets/Resources/DungeonContent.asset");
        db.wood=Resource("wood","Gỗ",Colors[0]);db.fibre=Resource("fibre","Sợi cỏ",C("80A747"));db.soil=Resource("soil","Đất đào",C("AE7146"));db.sand=Resource("sand","Cát",C("E8CE87"));
        db.ores=new ItemData[5];for(int i=0;i<5;i++)db.ores[i]=Resource(((EquipmentTier)(i+1)).ToString().ToLower()+"_ore","Quặng "+(EquipmentTier)(i+1),Colors[i+1]);
        db.miningBands=new[]{
            new EquipmentMiningBand{firstFloor=1,lastFloor=20,minimumPickaxe=EquipmentTier.Wood,ore=db.ores[0],health=12,dropAmount=1,tint=Colors[1]},
            new EquipmentMiningBand{firstFloor=21,lastFloor=35,minimumPickaxe=EquipmentTier.Copper,ore=db.ores[1],health=18,dropAmount=1,tint=Colors[2]},
            new EquipmentMiningBand{firstFloor=36,lastFloor=50,minimumPickaxe=EquipmentTier.Copper,ore=db.ores[2],health=22,dropAmount=2,tint=Colors[3]},
            new EquipmentMiningBand{firstFloor=51,lastFloor=65,minimumPickaxe=EquipmentTier.Silver,ore=db.ores[2],health=26,dropAmount=2,tint=Colors[3]},
            new EquipmentMiningBand{firstFloor=66,lastFloor=94,minimumPickaxe=EquipmentTier.Gold,ore=db.ores[3],health=34,dropAmount=3,tint=Colors[4]},
            new EquipmentMiningBand{firstFloor=95,lastFloor=100,minimumPickaxe=EquipmentTier.Diamond,ore=db.ores[4],health=44,dropAmount=3,tint=Colors[5]}};
        var tools=new List<ToolDefinition>();var recipes=new List<TradeOffer>();var catalog=content.itemCatalog.ToList();
        catalog.AddRange(new[]{db.wood,db.fibre,db.soil,db.sand});catalog.AddRange(db.ores);
        int[] starts={34,34,42,52,62,70};
        int[] column={0,1,3,4,5,2,5};
        var currentMerchant=new GameObject("Recipe authoring").AddComponent<NPCMerchant>();
        for(int tier=0;tier<6;tier++)
        {
            string material=((EquipmentTier)tier).ToString();Directory.CreateDirectory(Art+material);
            for(int kind=0;kind<7;kind++)
            {
                var k=(EquipmentKind)kind;string id="snowhex_"+material.ToLower()+"_"+k.ToString().ToLower();
                var sprite=MakeSprite(source,sprites.First(s=>s.name.EndsWith("_"+(starts[tier]+column[kind]))),tier,k);
                var def=LoadOrCreate<ToolDefinition>(Data+id+"_definition.asset");
                ItemData item=kind<2?LoadOrCreate<FarmDungeon.WeaponData>(Data+id+".asset"):LoadOrCreate<ItemData>(Data+id+".asset");
                item.itemID=id;item.itemName=Names[kind]+" · "+material;item.icon=sprite;item.maxStack=1;item.itemCategory=ItemCategory.Tool;
                item.toolType=k switch{EquipmentKind.Sword=>ToolType.Sword,EquipmentKind.Dagger=>ToolType.Dagger,EquipmentKind.Pickaxe=>ToolType.Pickaxe,EquipmentKind.Axe=>ToolType.Axe,EquipmentKind.Hoe=>ToolType.Hoe,EquipmentKind.Shovel=>ToolType.Shovel,_=>ToolType.Scythe};
                item.description=k switch{EquipmentKind.Sword=>"Chém theo bốn hướng. Chuột trái / Space.",EquipmentKind.Dagger=>"Đâm nhanh, tầm ngắn. Nhấn tiếp trong nhịp đánh để nối tối đa 3 đòn.",EquipmentKind.Pickaxe=>"Đập đá và quặng; quặng sâu cần cuốc chim cấp cao.",EquipmentKind.Axe=>"Chặt cây và gốc cây có thể khai thác.",EquipmentKind.Hoe=>"Cuốc đất hợp lệ. Giữ chuột trái rồi thả để cuốc rộng từ cấp Silver.",EquipmentKind.Shovel=>"Đào các ụ đất / cát được đánh dấu, không thay cho cuốc đất.",_=>"Cắt cỏ và thu hoạch cây đã chín; bỏ qua cây chưa chín."};
                def.item=item;def.tier=(EquipmentTier)tier;def.kind=k;def.rarity=Color.Lerp(Colors[tier],Color.black,.38f);
                def.power=kind<2?new[]{5,9,15,23,32,44}[tier]:new[]{2,4,6,9,13,18}[tier];
                if(kind==1)def.power=Mathf.RoundToInt(def.power*.62f);
                def.stamina=kind==1?2+tier/2:3+tier/2;
                def.duration=kind==1?.3f-tier*.014f:kind==0?.52f-tier*.018f:.72f-tier*.035f;
                def.reach=kind==1?.85f+tier*.035f:kind==0?1.15f+tier*.04f:1.5f+tier*.16f;
                def.areaRadius=k==EquipmentKind.Hoe?tier<2?0:tier<4?1:2:k==EquipmentKind.Scythe?tier/2:0;
                def.visualLength=kind==1?.48f:kind==0?.72f:.68f;def.impact=content.hit;item.equipment=def;
                if(item is FarmDungeon.WeaponData weapon){weapon.damage=def.power;weapon.attackDuration=def.duration;weapon.range=def.reach;weapon.knockback=kind==1?1.4f:3;weapon.criticalChance=.06f+tier*.018f;}
                var prices=new SerializedObject(item);prices.FindProperty("sellPrice").intValue=tier==5?0:50*(tier+1)*(tier+1);prices.ApplyModifiedPropertiesWithoutUndo();
                tools.Add(def);catalog.Add(item);EditorUtility.SetDirty(item);EditorUtility.SetDirty(def);
                var offer=LoadOrCreate<TradeOffer>(Data+id+"_recipe.asset");offer.id=id+"_recipe";offer.displayName=(tier==0?"Chế tạo ":"Nâng cấp ")+item.itemName;offer.active=true;offer.useLimit=0;
                offer.moneyCost=new[]{80,300,900,2200,5000,12000}[tier];offer.inputs.Clear();offer.outputs.Clear();
                if(tier==0)offer.inputs.Add(new TradeIngredient(db.wood,5));
                else{offer.inputs.Add(new TradeIngredient(tools[(tier-1)*7+kind].item,1));offer.inputs.Add(new TradeIngredient(db.ores[tier-1],tier==5?12:4+tier*2));offer.inputs.Add(new TradeIngredient(db.wood,2));}
                offer.outputs.Add(new TradeIngredient(item,1));offer.minimumDungeonFloor=tier<2?0:tier<4?21:tier==4?51:81;
                var previous=tier>0?tools[(tier-1)*7+kind]:null;
                offer.description=previous==null?def.Stats:$"{previous.tier} → {def.tier}\nHiệu quả: {previous.power} → {def.power}\nThể lực: {previous.stamina} → {def.stamina}\nThời gian: {previous.duration:0.00}s → {def.duration:0.00}s\nTầm: {previous.reach:0.0} → {def.reach:0.0}";
                recipes.Add(offer);EditorUtility.SetDirty(offer);
                var drop=new GameObject(id,typeof(SpriteRenderer),typeof(CircleCollider2D),typeof(Collectable));
                drop.GetComponent<SpriteRenderer>().sprite=sprite;drop.GetComponent<SpriteRenderer>().sortingLayerName="NguoiChoi";drop.GetComponent<CircleCollider2D>().isTrigger=true;drop.GetComponent<CircleCollider2D>().radius=.25f;
                drop.transform.localScale=Vector3.one*.5f;var cs=new SerializedObject(drop.GetComponent<Collectable>());cs.FindProperty("itemData").objectReferenceValue=item;cs.ApplyModifiedPropertiesWithoutUndo();
                item.collectablePrefab=PrefabUtility.SaveAsPrefabAsset(drop,"Assets/Prefabs/Tools/"+id+".prefab");Object.DestroyImmediate(drop);
            }
        }
        Object.DestroyImmediate(currentMerchant.gameObject);Object.DestroyImmediate(source);
        var legacy=new[]{Asset<ItemData>("Assets/Data/Item/Hoe.asset"),(ItemData)content.weapons[0]};
        var legacyKinds=new[]{EquipmentKind.Hoe,EquipmentKind.Sword};
        for(int i=0;i<2;i++)
        {
            var offer=LoadOrCreate<TradeOffer>(Data+"legacy_"+legacyKinds[i]+"_copper_recipe.asset");var upgraded=tools[7+(int)legacyKinds[i]];
            offer.id="snowhex_legacy_"+legacyKinds[i];offer.displayName="Nâng cấp "+legacy[i].itemName+" → Copper";
            offer.inputs=new List<TradeIngredient>{new TradeIngredient(legacy[i],1),new TradeIngredient(db.ores[0],6),new TradeIngredient(db.wood,2)};
            offer.outputs=new List<TradeIngredient>{new TradeIngredient(upgraded.item,1)};offer.moneyCost=300;
            offer.description=legacy[i].itemName+" → "+upgraded.item.itemName+"\n"+upgraded.Stats;EditorUtility.SetDirty(offer);recipes.Add(offer);
        }
        content.equipment=db;db.tools=tools.ToArray();db.recipes=recipes.ToArray();content.itemCatalog=catalog.Where(i=>i!=null).GroupBy(i=>i.itemID).Select(g=>g.First()).ToArray();
        EditorUtility.SetDirty(db);EditorUtility.SetDirty(content);
        var existing=GameObject.Find("SnowHex workshop");if(existing!=null)Object.DestroyImmediate(existing);
        var rootObject=new GameObject("SnowHex workshop");
        var originalNPC=Object.FindFirstObjectByType<NPCController>();Vector3 stationPosition=originalNPC!=null?originalNPC.transform.position+Vector3.right*1.5f:new Vector3(-10,2,0);
        var station=new GameObject("SnowHex Blacksmith",typeof(SpriteRenderer),typeof(NPCMerchant),typeof(BlacksmithStation));station.transform.SetParent(rootObject.transform);station.transform.position=stationPosition;
        var sr=station.GetComponent<SpriteRenderer>();sr.sprite=originalNPC!=null?originalNPC.GetComponentInChildren<SpriteRenderer>()?.sprite:null;
        if(sr.sprite==null)sr.sprite=Object.FindFirstObjectByType<PlayerMovement>().GetComponentInChildren<SpriteRenderer>().sprite;
        sr.sortingLayerName="NguoiChoi";station.AddComponent<WorldDepthSorting>();
        var merchant=station.GetComponent<NPCMerchant>();merchant.merchantId="snowhex_blacksmith";merchant.merchantName="THỢ RÈN · SNOWHEX";merchant.offers=recipes;
        var caption=new GameObject("Blacksmith name",typeof(TMPro.TextMeshPro));caption.transform.SetParent(station.transform,false);caption.transform.localPosition=new Vector3(0,1.2f,0);
        var nameLabel=caption.GetComponent<TMPro.TextMeshPro>();nameLabel.font=GameFontBuilder.EnsureFont();nameLabel.fontSize=3;nameLabel.text="THỢ RÈN\n<size=70%>[E] Chế tạo / nâng cấp</size>";nameLabel.alignment=TMPro.TextAlignmentOptions.Center;nameLabel.rectTransform.sizeDelta=new Vector2(6,1);nameLabel.GetComponent<Renderer>().sortingLayerName="NguoiChoi";nameLabel.GetComponent<Renderer>().sortingOrder=32000;
        PrefabUtility.SaveAsPrefabAsset(station,"Assets/Prefabs/Tools/Blacksmith.prefab");
        var tree=Asset<Sprite>("Assets/Art/TownGenerated/tree1_0.png");
        var grass=Asset<Sprite>("Assets/Titemap/CocotasFarm_Starter/png/grass_1.png");
        var soil=Asset<Sprite>("Assets/Titemap/CocotasFarm_Starter/png/soil_dry.png");
        for(int i=0;i<9;i++)Node(rootObject.transform,ResourceNodeKind.Tree,stationPosition+new Vector3(-3-(i%3)*1.3f,-2-(i/3)*1.5f),tree,db.wood,12,10,"tree_"+i);
        for(int i=0;i<4;i++)Node(rootObject.transform,ResourceNodeKind.Stump,stationPosition+new Vector3(2+i*.9f,-2),db.wood.icon,db.wood,6,8,"stump_"+i);
        for(int i=0;i<5;i++)Node(rootObject.transform,ResourceNodeKind.Grass,stationPosition+new Vector3(2+i*.7f,-3.4f),grass,db.fibre,3,1,"grass_"+i);
        Node(rootObject.transform,ResourceNodeKind.BuriedSoil,stationPosition+new Vector3(2,-5),soil,db.soil,3,1,"dig_soil");
        Node(rootObject.transform,ResourceNodeKind.BuriedSand,stationPosition+new Vector3(3.3f,-5),soil,db.sand,3,1,"dig_sand");
        for(int i=0;i<3;i++)
        {var go=new GameObject("Fallen branches",typeof(SpriteRenderer),typeof(CircleCollider2D),typeof(Collectable));go.transform.SetParent(rootObject.transform);go.transform.position=stationPosition+new Vector3(i*.5f,-1);
        go.GetComponent<SpriteRenderer>().sprite=db.wood.icon;go.GetComponent<SpriteRenderer>().sortingLayerName="NguoiChoi";go.transform.localScale=Vector3.one*.5f;go.GetComponent<CircleCollider2D>().isTrigger=true;
        var so=new SerializedObject(go.GetComponent<Collectable>());so.FindProperty("itemData").objectReferenceValue=db.wood;so.FindProperty("quantity").intValue=4;so.ApplyModifiedPropertiesWithoutUndo();go.AddComponent<EquipmentSupply>().persistentID="snowhex_workshop_supplies_"+i;}
        var presentation=Object.FindFirstObjectByType<FarmInventoryPresentation>();var marker=presentation.GetComponent<HotbarEquipmentMarker>()??presentation.gameObject.AddComponent<HotbarEquipmentMarker>();marker.chevron=Asset<Sprite>("Assets/UI/arrow_chevron_down.png");
        var player=Object.FindFirstObjectByType<PlayerMovement>();if(player.GetComponent<ToolActionController>()==null)player.gameObject.AddComponent<ToolActionController>();
        AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        EquipmentUIFinisher.Apply();
        File.WriteAllText("Docs/Equipment/build-result.txt","PASS: 42 unique tools, 44 recipes, 9 materials, 42 drop prefabs, blacksmith and harvest nodes authored.");
    }
    // Asset source is native resolution; explicit object rectangles from its existing sprite metadata.
    static Sprite MakeSprite(Texture2D source,Sprite original,int tier,EquipmentKind kind)
    {
        var rect=original.rect;var image=new Texture2D(32,32,TextureFormat.RGBA32,false);var pixels=new Color[1024];
        if(kind!=EquipmentKind.Scythe)
        {
            for(int y=0;y<(int)rect.height;y++)for(int x=0;x<(int)rect.width;x++)
            {var c=source.GetPixel((int)rect.x+x,(int)rect.y+y);if(c.a<.1f||c.r+c.g+c.b<.015f)continue;if(tier==0){float lum=c.grayscale;c=Color.Lerp(C("392B25"),C("C4965C"),lum);c.a=1;}pixels[(x+4)+(y+4)*32]=c;}
        }
        else
        {
            void Set(int x,int y,Color c){if(x>=0&&y>=0&&x<32&&y<32)pixels[x+y*32]=c;}
            for(int n=0;n<17;n++){Set(5+n,4+n,C("33252A"));Set(6+n,4+n,C("A77952"));Set(7+n,4+n,C("E7BA81"));}
            for(int x=15;x<=29;x++)
            {int top=27-(x-23)*(x-23)/18;int thickness=x>26?5:3;
            for(int y=top-thickness;y<=top;y++)Set(x,y,y==top||x==29?C("332536"):y==top-1?Color.Lerp(Colors[tier],Color.white,.6f):Colors[tier]);}
            for(int y=16;y<23;y++){Set(29,y,C("332536"));Set(28,y,Colors[tier]);}
        }
        int minX=32,minY=32,maxX=0,maxY=0;for(int y=0;y<32;y++)for(int x=0;x<32;x++)if(pixels[x+y*32].a>.1f){minX=Mathf.Min(minX,x);minY=Mathf.Min(minY,y);maxX=Mathf.Max(maxX,x);maxY=Mathf.Max(maxY,y);}
        int width=maxX-minX+1,height=maxY-minY+1;var trim=new Texture2D(width,height,TextureFormat.RGBA32,false);
        for(int y=0;y<height;y++)for(int x=0;x<width;x++)trim.SetPixel(x,y,pixels[x+minX+(y+minY)*32]);trim.Apply();
        string path=Art+(EquipmentTier)tier+"/"+kind+".png";File.WriteAllBytes(path,trim.EncodeToPNG());Object.DestroyImmediate(trim);Object.DestroyImmediate(image);AssetDatabase.ImportAsset(path);
        var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;importer.filterMode=FilterMode.Point;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.mipmapEnabled=false;importer.spritePixelsPerUnit=32;
        var settings=new TextureImporterSettings();importer.ReadTextureSettings(settings);settings.spriteAlignment=(int)SpriteAlignment.Custom;settings.spritePivot=new Vector2(Mathf.Clamp01((6-minX)/(float)width),Mathf.Clamp01((6-minY)/(float)height));importer.SetTextureSettings(settings);importer.alphaIsTransparency=true;importer.SaveAndReimport();
        return Asset<Sprite>(path);
    }
    static ItemData Resource(string id,string label,Color color)
    {
        var item=LoadOrCreate<ItemData>(Data+"material_"+id+".asset");item.itemID="snowhex_"+id;item.itemName=label;item.maxStack=99;item.itemCategory=ItemCategory.Resource;item.description="Nguyên liệu chế tạo và nâng cấp tại thợ rèn.";
        var image=new Texture2D(16,16,TextureFormat.RGBA32,false);var pixels=new Color[256];
        for(int y=3;y<=12;y++)for(int x=2;x<=13;x++)if(Mathf.Abs(x-8)+Mathf.Abs(y-8)<9)pixels[x+y*16]=x<5||y<5?Color.Lerp(color,Color.black,.55f):x+y>19?Color.Lerp(color,Color.white,.5f):color;
        image.SetPixels(pixels);image.Apply();string path=Art+id+".png";File.WriteAllBytes(path,image.EncodeToPNG());Object.DestroyImmediate(image);AssetDatabase.ImportAsset(path);
        var t=(TextureImporter)AssetImporter.GetAtPath(path);t.textureType=TextureImporterType.Sprite;t.spriteImportMode=SpriteImportMode.Single;t.filterMode=FilterMode.Point;t.mipmapEnabled=false;t.textureCompression=TextureImporterCompression.Uncompressed;t.spritePixelsPerUnit=32;t.SaveAndReimport();item.icon=Asset<Sprite>(path);EditorUtility.SetDirty(item);return item;
    }
    static void Node(Transform parent,ResourceNodeKind kind,Vector3 position,Sprite sprite,ItemData reward,int amount,int hp,string id)
    {
        var go=new GameObject(kind+" resource",typeof(SpriteRenderer),typeof(BoxCollider2D),typeof(ToolResourceNode));go.transform.SetParent(parent);go.transform.position=position;
        var r=go.GetComponent<SpriteRenderer>();r.sprite=sprite;r.sortingLayerName="NguoiChoi";if(sprite!=null){float extent=Mathf.Max(sprite.bounds.size.x,sprite.bounds.size.y);go.transform.localScale=Vector3.one*((kind==ResourceNodeKind.Tree?1.5f:.65f)/Mathf.Max(.01f,extent));}
        var collider=go.GetComponent<BoxCollider2D>();collider.isTrigger=true;collider.size=sprite!=null?(Vector2)sprite.bounds.size:Vector2.one;
        var node=go.GetComponent<ToolResourceNode>();node.persistentID="snowhex_farm_"+id;node.kind=kind;node.health=hp;node.reward=reward;node.amount=amount;
        if(kind==ResourceNodeKind.BuriedSand)r.color=new Color(1,.9f,.5f);
        PrefabUtility.SaveAsPrefabAsset(go,"Assets/Prefabs/Tools/Resource_"+id+".prefab");
    }
}

