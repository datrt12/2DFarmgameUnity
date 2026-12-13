using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

/// <summary>Renders the actual .anim clips into preview frames, restoring every scene pose afterward.</summary>
public static class PlayerFarmAnimationPreview
{
    [MenuItem("FarmGame/Player/Export Farming Preview Frames")]
    public static void Export()
    {
        if(EditorApplication.isPlaying)throw new InvalidOperationException("Use Edit Mode.");
        var player=GameObject.Find("Player");var held=player.GetComponent<PlayerHeldItem>();
        var transforms=player.GetComponentsInChildren<Transform>(true);
        var positions=transforms.Select(t=>t.localPosition).ToArray();var rotations=transforms.Select(t=>t.localRotation).ToArray();var scales=transforms.Select(t=>t.localScale).ToArray();var layers=transforms.Select(t=>t.gameObject.layer).ToArray();
        var renderers=player.GetComponentsInChildren<SpriteRenderer>(true);var sprites=renderers.Select(r=>r.sprite).ToArray();var enabled=renderers.Select(r=>r.enabled).ToArray();var orders=renderers.Select(r=>r.sortingOrder).ToArray();
        var host=new GameObject("Animation preview studio");host.layer=31;
        var cameraObject=new GameObject("Animation preview camera");var camera=cameraObject.AddComponent<Camera>();camera.orthographic=true;camera.orthographicSize=1.2f;camera.cullingMask=1<<31;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.71f,.77f,.52f);
        camera.transform.position=player.transform.position+new Vector3(0,-.28f,-10);
        var rt=new RenderTexture(256,256,24);camera.targetTexture=rt;var old=RenderTexture.active;
        var texture=new Texture2D(256,256,TextureFormat.RGB24,false);
        var square=AssetDatabase.LoadAssetAtPath<Sprite>("Packages/com.unity.2d.sprite/Editor/ObjectMenuCreation/DefaultAssets/Textures/v2/Square.png");
        var itemRenderer=new SerializedObject(held).FindProperty("heldItemRenderer").objectReferenceValue as SpriteRenderer;
        AnimationMode.StartAnimationMode();
        try
        {
            foreach(var t in transforms)t.gameObject.layer=31;
            string[] kinds={"Hoe","Plant","Harvest"},directions={"Down","Left","Right","Up"};
            Vector2[] faces={Vector2.down,Vector2.left,Vector2.right,Vector2.up};
            foreach(string kind in kinds)
            for(int direction=0;direction<4;direction++)
            {
                var clip=AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Animation/Player/Farming/"+kind+"_"+directions[direction]+".anim");
                var data=AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Data/Item/"+(kind=="Hoe"?"Hoe":kind=="Plant"?"CarrotSeed":"Carrot")+".asset");
                var face=faces[direction];var center=player.transform.position+(Vector3)(face*.9f);
                camera.transform.position=player.transform.position+(Vector3)(face*.4f)+new Vector3(0,-.03f,-10);
                foreach(Transform child in host.transform.Cast<Transform>().ToArray())Object.DestroyImmediate(child.gameObject);
                Color border=kind=="Hoe"?new Color(.8f,1f,.6f):kind=="Plant"?new Color(.55f,.85f,1f):new Color(1,.83f,.33f);
                Quad(host.transform,square,center,new Vector2(1,1),new Color(.65f,.46f,.29f),-1);
                Quad(host.transform,square,center+Vector3.up*.49f,new Vector2(1,.025f),border,5);
                Quad(host.transform,square,center+Vector3.down*.49f,new Vector2(1,.025f),border,5);
                Quad(host.transform,square,center+Vector3.left*.49f,new Vector2(.025f,1),border,5);
                Quad(host.transform,square,center+Vector3.right*.49f,new Vector2(.025f,1),border,5);
                string folder="Temp/PlayerFarming/Frames/"+kind+"_"+directions[direction];System.IO.Directory.CreateDirectory(folder);
                for(int frame=0;frame<14;frame++)
                {
                    float phase=Mathf.Min(frame/11f,1f),time=Mathf.Min(clip.length-.017f,clip.length*phase);
                    AnimationMode.BeginSampling();AnimationMode.SampleAnimationClip(player,clip,time);AnimationMode.EndSampling();
                    held.reachOffset.localPosition=Vector3.zero;
                    itemRenderer.sprite=data.icon;itemRenderer.enabled=kind=="Hoe"||(kind=="Plant"?phase<.53f:phase>=.53f);
                    itemRenderer.transform.localPosition=kind=="Hoe"?new Vector3(.22f,.20f,0):new Vector3(.02f,0,0);
                    itemRenderer.transform.localScale=Vector3.one*(kind=="Hoe"?.70f:.42f);itemRenderer.sortingOrder=face.y>0?-2:2;
                    held.grip.enabled=true;held.grip.sortingOrder=face.y>0?-1:3;
                    if(kind=="Hoe")
                    {
                        float weight=Mathf.Clamp01(1-Mathf.Abs(phase-.53f)/.22f);
                        held.reachOffset.localPosition=held.reachOffset.parent.InverseTransformVector(center-held.toolTip.position)*weight;
                    }
                    var shoulder=player.transform.position+new Vector3(face.x*.10f,-.04f,0);var end=held.toolPivot.position;var delta=end-shoulder;
                    held.actionArm.enabled=true;held.actionArm.sortingOrder=face.y>0?-1:1;held.actionArm.transform.position=(shoulder+end)*.5f;
                    held.actionArm.transform.localScale=new Vector3(delta.magnitude,.035f,1);held.actionArm.transform.rotation=Quaternion.Euler(0,0,Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg);
                    camera.Render();RenderTexture.active=rt;texture.ReadPixels(new Rect(0,0,256,256),0,0);texture.Apply();
                    System.IO.File.WriteAllBytes(folder+"/"+frame.ToString("D2")+".png",texture.EncodeToPNG());
                }
            }
        }
        finally
        {
            AnimationMode.StopAnimationMode();
            for(int i=0;i<transforms.Length;i++){transforms[i].localPosition=positions[i];transforms[i].localRotation=rotations[i];transforms[i].localScale=scales[i];transforms[i].gameObject.layer=layers[i];}
            for(int i=0;i<renderers.Length;i++){renderers[i].sprite=sprites[i];renderers[i].enabled=enabled[i];renderers[i].sortingOrder=orders[i];}
            RenderTexture.active=old;camera.targetTexture=null;Object.DestroyImmediate(host);Object.DestroyImmediate(cameraObject);Object.DestroyImmediate(rt);Object.DestroyImmediate(texture);
        }
        Debug.Log("Rendered 168 frames from the actual 12 farming animation clips.");
    }
    private static void Quad(Transform parent,Sprite sprite,Vector3 position,Vector2 size,Color color,int order)
    {
        var go=new GameObject("Preview ground");go.layer=31;go.transform.SetParent(parent,false);go.transform.position=position;go.transform.localScale=new Vector3(size.x,size.y,1);
        var r=go.AddComponent<SpriteRenderer>();r.sprite=sprite;r.color=color;r.sortingLayerName=order<0?"MatDat":"Cursor";r.sortingOrder=order;
    }
}
