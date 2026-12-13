using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>Native Unity clips and rig, reusing the existing player art without changing its identity.</summary>
public static class PlayerFarmAnimatorBuilder
{
    private const string Folder="Assets/Animation/Player/Farming";
    private static readonly string[] Directions={"Down","Left","Right","Up"};
    private static readonly Vector2[] Faces={Vector2.down,Vector2.left,Vector2.right,Vector2.up};
    private const string Body="Visual/Body",Pivot="Visual/ToolReach/ToolPivot";
    private static Sprite[] idle,walk;

    [MenuItem("FarmGame/Player/Build Farming Animator and Tools")]
    public static void Build()
    {
        if(EditorApplication.isPlaying)throw new InvalidOperationException("Use Edit Mode.");
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if(scene.path!="Assets/Vung1.unity")throw new InvalidOperationException("Open Vung1.");
        System.IO.Directory.CreateDirectory("Temp/PlayerFarming");
        if(!System.IO.File.Exists("Temp/PlayerFarming/Vung1.before-actions.unity"))EditorSceneManager.SaveScene(scene,"Temp/PlayerFarming/Vung1.before-actions.unity",true);
        System.IO.Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
        idle=Sprites("Assets/Sprite/male_01_hat_idle_32x32.png");walk=Sprites("Assets/Sprite/male_01_hat_walk_32x32_3frames.png");
        var motions=new Dictionary<string,Motion[]>();
        foreach(string kind in new[]{"Idle","Walk","Hoe","Plant","Harvest"})
        {
            motions[kind]=new Motion[4];
            for(int dir=0;dir<4;dir++)motions[kind][dir]=Clip(kind,dir);
        }
        string controllerPath=Folder+"/PlayerFarm.controller";
        var controller=AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
        if(controller==null)controller=AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
        // Rebuild states in place, keeping the controller GUID stable.
        foreach(var layer in controller.layers)Object.DestroyImmediate(layer.stateMachine,true);
        controller.layers=Array.Empty<AnimatorControllerLayer>();controller.parameters=Array.Empty<AnimatorControllerParameter>();
        controller.AddLayer("Locomotion and Farming");
        controller.AddParameter("isWalking",AnimatorControllerParameterType.Bool);
        foreach(string name in new[]{"InputX","InputY","LastInputX","LastInputY"})controller.AddParameter(name,AnimatorControllerParameterType.Float);
        foreach(string name in new[]{"Hoe","Plant","Harvest"})controller.AddParameter(name,AnimatorControllerParameterType.Trigger);
        var parameters=controller.parameters;foreach(var p in parameters)if(p.name=="LastInputY")p.defaultFloat=-1;controller.parameters=parameters;
        var machine=controller.layers[0].stateMachine;
        var states=new Dictionary<string,AnimatorState>();
        int index=0;
        foreach(var pair in motions)
        {
            var tree=new BlendTree {name=pair.Key+" - Four Directions",blendType=BlendTreeType.SimpleDirectional2D,blendParameter="LastInputX",blendParameterY="LastInputY",useAutomaticThresholds=false};
            AssetDatabase.AddObjectToAsset(tree,controller);
            for(int i=0;i<4;i++)tree.AddChild(pair.Value[i],Faces[i]);
            var state=machine.AddState(pair.Key,new Vector3(pair.Key=="Idle"?270:pair.Key=="Walk"?540:270+(index-2)*240,pair.Key=="Idle"||pair.Key=="Walk"?30:210));
            state.motion=tree;state.writeDefaultValues=false;states[pair.Key]=state;index++;
        }
        machine.defaultState=states["Idle"];
        var moving=states["Idle"].AddTransition(states["Walk"]);moving.hasExitTime=false;moving.duration=.04f;moving.AddCondition(AnimatorConditionMode.If,0,"isWalking");
        var stopping=states["Walk"].AddTransition(states["Idle"]);stopping.hasExitTime=false;stopping.duration=.04f;stopping.AddCondition(AnimatorConditionMode.IfNot,0,"isWalking");
        foreach(string kind in new[]{"Hoe","Plant","Harvest"})
        {
            var enter=machine.AddAnyStateTransition(states[kind]);enter.hasExitTime=false;enter.duration=.015f;enter.hasFixedDuration=true;enter.canTransitionToSelf=false;
            enter.AddCondition(AnimatorConditionMode.If,0,kind);
            var exit=states[kind].AddTransition(states["Idle"]);exit.hasExitTime=true;exit.exitTime=1;exit.duration=0;
        }
        var carrot=AssetDatabase.LoadAssetAtPath<CropData>("Assets/Data/Crop/CarrotCrop.asset");
        carrot.cropName="Cà rốt";EditorUtility.SetDirty(carrot);
        var beet=AssetDatabase.LoadAssetAtPath<CropData>("Assets/Data/Crop/beetrootCrop.asset");
        beet.seedItem=AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Data/Item/BeetrootSeed.asset");beet.cropName="Củ dền";
        beet.seedItem.itemID="beetrootseed";EditorUtility.SetDirty(beet.seedItem);EditorUtility.SetDirty(beet);
        var catalog=new[]{carrot,beet};
        var player=GameObject.Find("Player");
        var prefab=PrefabUtility.LoadPrefabContents("Assets/Prefabs/Player.prefab");
        try{Configure(prefab,controller,catalog,null);PrefabUtility.SaveAsPrefabAsset(prefab,"Assets/Prefabs/Player.prefab");}
        finally{PrefabUtility.UnloadPrefabContents(prefab);}
        // Update the prefab first: otherwise a newly added scene rig and inherited prefab rig coexist.
        RemoveDuplicates<PlayerFarmActions>(player);
        RemoveDuplicates<FarmInteractionTarget>(player);
        var visuals=player.transform.Cast<Transform>().Where(t=>t.name=="Visual").ToArray();
        var inherited=visuals.FirstOrDefault(t=>PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject)!=null)??visuals.FirstOrDefault();
        foreach(var visual in visuals)if(visual!=inherited)Object.DestroyImmediate(visual.gameObject);
        Configure(player,controller,catalog,FindHotbar());
        ConfigureCursor(player.GetComponent<FarmInteractionTarget>());
        EditorUtility.SetDirty(controller);AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        Debug.Log("Player farming ready: 20 clips, five directional Animator states, target cursor and directional tool rig.");
    }

    private static HotbarUI FindHotbar()=>Object.FindObjectsByType<HotbarUI>(FindObjectsInactive.Include,FindObjectsSortMode.None).FirstOrDefault(h=>h.name=="HotbarController");
    private static void RemoveDuplicates<T>(GameObject player) where T:Component
    {
        var all=player.GetComponents<T>();
        var inherited=all.FirstOrDefault(c=>PrefabUtility.GetCorrespondingObjectFromSource(c)!=null)??all.FirstOrDefault();
        foreach(var component in all)if(component!=inherited)Object.DestroyImmediate(component);
    }
    private static void Configure(GameObject player,AnimatorController controller,CropData[] catalog,HotbarUI hotbar)
    {
        if(player.GetComponent<WorldDepthSorting>()==null)player.AddComponent<WorldDepthSorting>();
        var original=player.GetComponent<SpriteRenderer>();
        var visual=Child(player.transform,"Visual");var body=Child(visual,"Body");
        var bodyRenderer=body.GetComponent<SpriteRenderer>();if(bodyRenderer==null)bodyRenderer=body.gameObject.AddComponent<SpriteRenderer>();
        bodyRenderer.sprite=idle[0];bodyRenderer.sharedMaterial=original.sharedMaterial;bodyRenderer.sortingLayerName="NguoiChoi";bodyRenderer.sortingOrder=0;bodyRenderer.enabled=true;original.enabled=false;
        var reach=Child(visual,"ToolReach");var pivot=Child(reach,"ToolPivot");
        var oldHand=player.transform.Find("Hand");if(oldHand!=null)oldHand.SetParent(pivot,false);
        var hand=Child(pivot,"Hand");var handRenderer=hand.GetComponent<SpriteRenderer>();if(handRenderer==null)handRenderer=hand.gameObject.AddComponent<SpriteRenderer>();
        handRenderer.sortingLayerName="NguoiChoi";handRenderer.sortingOrder=2;handRenderer.enabled=false;handRenderer.sprite=null;
        var square=AssetDatabase.LoadAssetAtPath<Sprite>("Packages/com.unity.2d.sprite/Editor/ObjectMenuCreation/DefaultAssets/Textures/v2/Square.png");
        var grip=Child(pivot,"Grip");grip.localScale=new Vector3(.05f,.05f,1);var gripRenderer=grip.GetComponent<SpriteRenderer>();if(gripRenderer==null)gripRenderer=grip.gameObject.AddComponent<SpriteRenderer>();
        gripRenderer.sprite=square;gripRenderer.color=new Color(.87f,.65f,.39f);gripRenderer.sortingLayerName="NguoiChoi";gripRenderer.enabled=false;
        var arm=Child(visual,"ActionArm");var armRenderer=arm.GetComponent<SpriteRenderer>();if(armRenderer==null)armRenderer=arm.gameObject.AddComponent<SpriteRenderer>();
        armRenderer.sprite=square;armRenderer.color=new Color(.79f,.53f,.29f);armRenderer.sortingLayerName="NguoiChoi";armRenderer.enabled=false;
        var tip=Child(hand,"ToolTip");tip.localPosition=new Vector3(.40f,.36f,0);
        var held=player.GetComponent<PlayerHeldItem>();held.toolPivot=pivot;held.reachOffset=reach;held.toolTip=tip;held.grip=gripRenderer;held.actionArm=armRenderer;
        var so=new SerializedObject(held);so.FindProperty("heldItemRenderer").objectReferenceValue=handRenderer;so.FindProperty("hotbarUI").objectReferenceValue=hotbar;so.ApplyModifiedPropertiesWithoutUndo();
        var target=player.GetComponent<FarmInteractionTarget>();if(target==null)target=player.AddComponent<FarmInteractionTarget>();
        target.inventory=player.GetComponent<Inventory>();target.hotbar=hotbar;target.cropCatalog=catalog;
        var actions=player.GetComponent<PlayerFarmActions>();if(actions==null)actions=player.AddComponent<PlayerFarmActions>();actions.feedbackParticle=square;
        var animator=player.GetComponent<Animator>();animator.runtimeAnimatorController=controller;animator.applyRootMotion=false;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
        EditorUtility.SetDirty(held);EditorUtility.SetDirty(target);EditorUtility.SetDirty(actions);EditorUtility.SetDirty(animator);
    }

    private static void ConfigureCursor(FarmInteractionTarget target)
    {
        const string path=Folder+"/TargetCell.png";
        if(AssetDatabase.LoadAssetAtPath<Sprite>(path)==null)
        {
            var tex=new Texture2D(32,32,TextureFormat.RGBA32,false);var colors=new Color[1024];
            for(int y=0;y<32;y++)for(int x=0;x<32;x++)
            {
                int distance=Mathf.Min(x,y,31-x,31-y);bool corner=(x<9||x>22)&&(y<9||y>22);
                colors[y*32+x]=distance<2&&corner?Color.white:distance==2&&corner?new Color(0,0,0,.6f):distance==0?new Color(1,1,1,.45f):new Color(1,1,1,.10f);
            }
            tex.SetPixels(colors);tex.Apply();System.IO.File.WriteAllBytes(path,tex.EncodeToPNG());Object.DestroyImmediate(tex);AssetDatabase.ImportAsset(path);
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.textureType=TextureImporterType.Sprite;importer.spritePixelsPerUnit=32;importer.filterMode=FilterMode.Point;
            importer.textureCompression=TextureImporterCompression.Uncompressed;importer.mipmapEnabled=false;importer.SaveAndReimport();
        }
        var tile=AssetDatabase.LoadAssetAtPath<Tile>(Folder+"/TargetCell.asset");if(tile==null){tile=ScriptableObject.CreateInstance<Tile>();AssetDatabase.CreateAsset(tile,Folder+"/TargetCell.asset");}
        tile.sprite=AssetDatabase.LoadAssetAtPath<Sprite>(path);tile.colliderType=Tile.ColliderType.None;tile.flags=TileFlags.None;EditorUtility.SetDirty(tile);
        var map=GameObject.Find("FarmCursor").GetComponent<Tilemap>();map.ClearAllTiles();map.transform.position=Vector3.zero;
        var renderer=map.GetComponent<TilemapRenderer>();renderer.sortingLayerName="Cursor";renderer.sortingOrder=10;
        var cursor=Object.FindFirstObjectByType<FarmCursor>();cursor.targeting=target;cursor.cursorTilemap=map;cursor.cursorTile=tile;
        var hud=Object.FindFirstObjectByType<FarmInventoryPresentation>();
        if(hud!=null)
        {
            var previousHint=hud.safeArea.Find("Farm action hint");
            if(previousHint!=null)Object.DestroyImmediate(previousHint.gameObject);
        }
        EditorUtility.SetDirty(cursor);
    }

    private static Transform Child(Transform parent,string name)
    {
        var child=parent.Find(name);if(child!=null)return child;
        var go=parent is RectTransform?new GameObject(name,typeof(RectTransform)):new GameObject(name);
        go.transform.SetParent(parent,false);return go.transform;
    }
    private static Sprite[] Sprites(string path)=>AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().OrderBy(s=>int.Parse(s.name.Substring(s.name.LastIndexOf('_')+1))).ToArray();
    private static AnimationClip Clip(string kind,int direction)
    {
        string path=Folder+"/"+kind+"_"+Directions[direction]+".anim";
        var clip=AssetDatabase.LoadAssetAtPath<AnimationClip>(path);if(clip==null){clip=new AnimationClip();AssetDatabase.CreateAsset(clip,path);}
        clip.ClearCurves();clip.name=kind+"_"+Directions[direction];clip.frameRate=60;
        bool action=kind!="Idle"&&kind!="Walk";
        float length=kind=="Idle"?.6f:kind=="Walk"?.48f:kind=="Hoe"?PlayerFarmActions.HoeDuration:kind=="Plant"?PlayerFarmActions.PlantDuration:PlayerFarmActions.HarvestDuration;
        var times=new[]{0f,.18f,.38f,.53f,.72f,1f};var face=Faces[direction];
        var frames=new ObjectReferenceKeyframe[times.Length];
        for(int i=0;i<times.Length;i++)frames[i]=new ObjectReferenceKeyframe{time=times[i]*length,value=kind=="Walk"?walk[direction*3+(i%3)]:action&&i>0&&i<5?walk[direction*3+(i==2||i==3?1:0)]:idle[direction]};
        AnimationUtility.SetObjectReferenceCurve(clip,EditorCurveBinding.PPtrCurve(Body,typeof(SpriteRenderer),"m_Sprite"),frames);
        float[] x=new float[6],y=new float[6],sx=Enumerable.Repeat(1f,6).ToArray(),sy=Enumerable.Repeat(1f,6).ToArray(),angle=new float[6];
        if(action)
        {
            y=kind=="Hoe"?new[]{0,.02f,.06f,-.07f,-.02f,0}:kind=="Plant"?new[]{0,-.02f,-.06f,-.09f,-.05f,0}:new[]{0,-.02f,-.07f,-.08f,.08f,0};
            sy=kind=="Hoe"?new[]{1,1.02f,1.05f,.86f,.97f,1}:kind=="Plant"?new[]{1,.96f,.82f,.76f,.85f,1}:new[]{1,.94f,.80f,.78f,1.08f,1};
            for(int i=0;i<6;i++){x[i]=face.x*(i==3?.07f:i==2?-.02f:0);sx[i]=1+(1-sy[i])*.25f;angle[i]=face.x*(i==2?-8:i==3?12:i==4?4:0);}
        }
        TransformCurves(clip,Body,length,times,x,y,sx,sy,angle);
        float rest=face.x<0?110:face.y>0?35:-65;
        float[] tx=Enumerable.Repeat(face.y>0?.13f:face.y<0?.14f:face.x*.17f,6).ToArray();
        float[] ty=Enumerable.Repeat(face.y>0?.10f:face.y<0?-.13f:-.08f,6).ToArray();
        float[] rotation=Enumerable.Repeat(rest,6).ToArray();
        if(action)
        {
            for(int i=0;i<6;i++)
            {
                float reach=i==3?.30f:i==2?.12f:i==4?.18f:0;
                tx[i]+=face.x*reach;ty[i]+=face.y*reach;
            }
            if(kind=="Hoe") rotation=direction==0?new[]{-65f,40,100,-135,-115,-65}:direction==1?new[]{110f,-20,-40,135,150,110}:direction==2?new[]{-65f,80,110,-45,-65,-65}:new[]{35f,-90,-100,45,30,35};
            else
            {
                rotation=new[]{0f,-10f*face.x,-20f*face.x,0f,10f*face.x,0f};
                ty[2]-=.12f;ty[3]-=.18f;
                if(kind=="Harvest"){ty[4]=.32f;tx[4]=face.x*.12f;}
            }
        }
        TransformCurves(clip,Pivot,length,times,tx,ty,Enumerable.Repeat(1f,6).ToArray(),Enumerable.Repeat(1f,6).ToArray(),rotation);
        AnimationUtility.SetAnimationEvents(clip,action?new[]{new AnimationEvent{time=length*.53f,functionName="ApplyFarmAction"}}:Array.Empty<AnimationEvent>());
        var settings=AnimationUtility.GetAnimationClipSettings(clip);settings.loopTime=!action;AnimationUtility.SetAnimationClipSettings(clip,settings);EditorUtility.SetDirty(clip);return clip;
    }
    private static void TransformCurves(AnimationClip clip,string path,float duration,float[] times,float[] x,float[] y,float[] sx,float[] sy,float[] rotation)
    {
        Curve(clip,path,"m_LocalPosition.x",duration,times,x);Curve(clip,path,"m_LocalPosition.y",duration,times,y);Curve(clip,path,"m_LocalPosition.z",duration,times,new float[6]);
        Curve(clip,path,"m_LocalScale.x",duration,times,sx);Curve(clip,path,"m_LocalScale.y",duration,times,sy);Curve(clip,path,"m_LocalScale.z",duration,times,Enumerable.Repeat(1f,6).ToArray());
        Curve(clip,path,"localEulerAnglesRaw.z",duration,times,rotation);
    }
    private static void Curve(AnimationClip clip,string path,string property,float duration,float[] times,float[] values)
    {
        var keys=times.Select((t,i)=>new Keyframe(t*duration,values[i])).ToArray();var curve=new AnimationCurve(keys);
        for(int i=0;i<keys.Length;i++){AnimationUtility.SetKeyLeftTangentMode(curve,i,AnimationUtility.TangentMode.Linear);AnimationUtility.SetKeyRightTangentMode(curve,i,AnimationUtility.TangentMode.Linear);}
        AnimationUtility.SetEditorCurve(clip,EditorCurveBinding.FloatCurve(path,typeof(Transform),property),curve);
    }
}
