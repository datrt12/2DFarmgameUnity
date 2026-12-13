using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using FarmDungeon;
using Object=UnityEngine.Object;

/// <summary>Audited source-specific frames. Does not rebuild scenes, balance or original textures.</summary>
public static class DungeonVisualRepair
{
    const string Root="Assets/Art/DungeonGenerated/Repaired";
    const string Source="Assets/Titemap/Dugeon/";
    static readonly List<string> audit=new();
    [MenuItem("FarmGame/Dungeon/Repair Visual Assets")]
    public static void Apply()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Edit Mode required");
        Directory.CreateDirectory(Root);Directory.CreateDirectory(Root+"/Animation");
        var c=AssetDatabase.LoadAssetAtPath<DungeonContent>("Assets/Resources/DungeonContent.asset");
        // All five existing definitions retain their gameplay parameters and floor thresholds.
        SetFrames(c.enemies[0],"Big Slime..png",32,32,2,true);
        SetFrames(c.enemies[1],"Bat..png",16,28,4,false);
        SetFrames(c.enemies[2],"Bug..png",16,16,4,false);
        SetFrames(c.enemies[3],"Skeleton..png",16,32,4,false);
        SetFrames(c.enemies[4],"Shadow Brute..png",16,32,4,false);
        c.rock=Crop("Rock",Source+"Monsters/Rock Crab..png",0,12,16,18,24);
        c.ore=Crop("Ore",Source+"Monsters/Lava Crab..png",0,12,16,18,24);
        c.stone.icon=c.rock;EditorUtility.SetDirty(c.stone);
        c.stairs=Crop("DownStairs",Source+"mine..png",48,96,16,16,24);
        c.elevator=Crop("Elevator",Source+"mine..png",0,96,16,32,48);
        c.projectile=Crop("Fireball",Source+"Monsters/Fireball..png",0,0,8,8,16);
        c.entranceFrames=Entrance();c.entrance=c.entranceFrames[0];
        c.attackAnimations=Attacks();
        // Snapshot the complete supported frame set so future validation cannot accept fragments.
        EditorUtility.SetDirty(c);AssetDatabase.SaveAssets();
        var prefab=PrefabUtility.LoadPrefabContents("Assets/Prefabs/Dungeon/Enemy.prefab");
        try
        {
            var r=prefab.GetComponent<SpriteRenderer>();r.sprite=c.enemies[0].frames[0];r.color=Color.white;r.sortingLayerName="NguoiChoi";
            prefab.transform.localScale=Vector3.one;prefab.GetComponent<CircleCollider2D>().radius=.28f;
            PrefabUtility.SaveAsPrefabAsset(prefab,"Assets/Prefabs/Dungeon/Enemy.prefab");
        }
        finally{PrefabUtility.UnloadPrefabContents(prefab);}
        var scene=EditorSceneManager.GetActiveScene();
        if(scene.path!="Assets/Vung1.unity")scene=EditorSceneManager.OpenScene("Assets/Vung1.unity");
        var gate=GameObject.Find("Deep Mine Entrance");
        if(gate==null)throw new InvalidOperationException("Existing farm entrance missing");
        gate.transform.localScale=Vector3.one;
        var renderer=gate.GetComponent<SpriteRenderer>();renderer.sprite=c.entrance;renderer.color=Color.white;
        renderer.sortingLayerName="NguoiChoi";
        // Anchor to the doorway threshold; both interaction and return spawn keep their old world coordinates.
        renderer.sortingOrder=Mathf.RoundToInt(-gate.transform.position.y*100);
        var solid=gate.GetComponents<BoxCollider2D>();
        foreach(var b in solid)Object.DestroyImmediate(b);
        AddSolid(gate,new Vector2(-.64f,.65f),new Vector2(.22f,1.3f));
        AddSolid(gate,new Vector2(.64f,.65f),new Vector2(.22f,1.3f));
        AddSolid(gate,new Vector2(0,1.65f),new Vector2(1.45f,.3f));
        var rigid=gate.GetComponent<Rigidbody2D>();if(rigid==null)rigid=gate.AddComponent<Rigidbody2D>();rigid.bodyType=RigidbodyType2D.Static;
        PrefabUtility.SaveAsPrefabAssetAndConnect(gate,"Assets/Prefabs/Dungeon/Entrance.prefab",InteractionMode.AutomatedAction);
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Directory.CreateDirectory("Docs/DungeonVisualRepair");File.WriteAllLines("Docs/DungeonVisualRepair/slices.txt",audit);audit.Clear();
        Debug.Log("DUNGEON VISUAL REPAIR: five full enemy frame sets, ores, stairs, animated Door 12 entrance and four sword clips saved.");
    }
    static void AddSolid(GameObject g,Vector2 offset,Vector2 size){var b=g.AddComponent<BoxCollider2D>();b.offset=offset;b.size=size;}
    static void SetFrames(EnemyDefinition def,string file,int w,int h,int rows,bool single)
    {
        var frames=new List<Sprite>();
        for(int row=0;row<rows;row++)for(int f=0;f<4;f++)frames.Add(Crop(def.kind+"_"+row+"_"+f,Source+"Monsters/"+file,f*w,row*h,w,h,32));
        def.frames=frames.ToArray();def.framesPerDirection=single?frames.Count:4;def.singleDirection=single;
        // Source debris rows are not complete bodies. A continuous body fade is used for death instead.
        def.deathFrames=Array.Empty<Sprite>();
    }
    static Texture2D Read(string path){var t=new Texture2D(2,2,TextureFormat.RGBA32,false);t.LoadImage(File.ReadAllBytes(path));return t;}
    static Sprite Crop(string name,string source,int x,int y,int w,int h,float ppu)
    {
        var t=Read(source);
        try
        {
            if(x+w>t.width||y+h>t.height)throw new InvalidOperationException("Invalid source rect: "+source);
            var pixels=t.GetPixels(x,t.height-y-h,w,h);
            if(pixels.Count(p=>p.a>.1f)<20)throw new InvalidOperationException("Empty/fragment frame: "+name);
            audit.Add($"{name}: {source} top-left {x},{y} {w}x{h} PPU={ppu}");
            return Save(name,w,h,pixels,ppu);
        }
        finally{Object.DestroyImmediate(t);}
    }
    static Sprite Save(string name,int w,int h,Color[] pixels,float ppu)
    {
        var output=Root+"/"+name+".png";var t=new Texture2D(w,h,TextureFormat.RGBA32,false);
        t.SetPixels(pixels);t.Apply();File.WriteAllBytes(output,t.EncodeToPNG());Object.DestroyImmediate(t);AssetDatabase.ImportAsset(output);
        var i=(TextureImporter)AssetImporter.GetAtPath(output);i.textureType=TextureImporterType.Sprite;i.spriteImportMode=SpriteImportMode.Single;
        i.spritePixelsPerUnit=ppu;i.filterMode=FilterMode.Point;i.textureCompression=TextureImporterCompression.Uncompressed;i.mipmapEnabled=false;
        i.alphaIsTransparency=true;i.wrapMode=TextureWrapMode.Clamp;i.npotScale=TextureImporterNPOTScale.None;
        var settings=new TextureImporterSettings();i.ReadTextureSettings(settings);settings.spriteMeshType=SpriteMeshType.FullRect;
        settings.spriteAlignment=(int)SpriteAlignment.Custom;settings.spritePivot=name.StartsWith("Entrance_")?new Vector2(.5f,.08f):new Vector2(.5f,.35f);
        i.SetTextureSettings(settings);i.SaveAndReimport();return AssetDatabase.LoadAssetAtPath<Sprite>(output);
    }
    static Sprite[] Entrance()
    {
        var mine=Read(Source+"mine..png");var door=Read("Assets/Titemap/Pixel Art Door Pack/Door 12.png");
        var result=new Sprite[7];
        try
        {
            for(int frame=0;frame<7;frame++)
            {
                var pixels=mine.GetPixels(64,mine.height-64,48,64);
                ClearExterior(pixels,48,64);
                // Retain the mine roof and timber supports. Door Pack contains closed stills, so bake
                // seven pixel-snapped hinged projections of the actual two leaves, with a dark recess.
                for(int y=6;y<42;y++)for(int x=10;x<38;x++)pixels[x+y*48]=new Color(.045f,.033f,.038f,1);
                int half=Mathf.Max(1,Mathf.RoundToInt(11*Mathf.Cos(frame/6f*1.45f)));
                for(int y=0;y<32;y++)for(int x=0;x<half;x++)
                {
                    int sx=Mathf.Clamp(Mathf.FloorToInt(x/(float)half*(door.width/2)),0,door.width/2-1);
                    int sy=Mathf.Clamp(Mathf.FloorToInt(y/32f*door.height),0,door.height-1);
                    var a=door.GetPixel(sx,sy);var b=door.GetPixel(door.width-1-sx,sy);
                    pixels[13+x+(y+7)*48]=a;pixels[34-x+(y+7)*48]=b;
                }
                result[frame]=Save("Entrance_"+frame,48,64,pixels,32);
            }
        }
        finally{Object.DestroyImmediate(mine);Object.DestroyImmediate(door);}
        return result;
    }
    static void ClearExterior(Color[] pixels,int width,int height)
    {
        var queue=new Queue<int>();var visited=new HashSet<int>();
        for(int x=0;x<width;x++){queue.Enqueue(x);queue.Enqueue(x+(height-1)*width);}
        for(int y=0;y<height;y++){queue.Enqueue(y*width);queue.Enqueue(width-1+y*width);}
        while(queue.Count>0)
        {
            int at=queue.Dequeue();if(!visited.Add(at))continue;
            var p=pixels[at];if(p.a>.1f&&Mathf.Max(p.r,Mathf.Max(p.g,p.b))>.04f)continue;
            pixels[at]=Color.clear;int x=at%width,y=at/width;
            if(x>0)queue.Enqueue(at-1);if(x<width-1)queue.Enqueue(at+1);
            if(y>0)queue.Enqueue(at-width);if(y<height-1)queue.Enqueue(at+width);
        }
    }
    static AnimationClip[] Attacks()
    {
        var result=new AnimationClip[4];string[] names={"Up","Down","Left","Right"};float[] angles={90,-90,180,0};
        for(int i=0;i<4;i++)
        {
            string path=Root+"/Animation/Attack_"+names[i]+".anim";
            var clip=AssetDatabase.LoadAssetAtPath<AnimationClip>(path);if(clip==null){clip=new AnimationClip();AssetDatabase.CreateAsset(clip,path);}
            clip.frameRate=12;
            var curve=new AnimationCurve(new Keyframe(0,angles[i]-100),new Keyframe(.25f,angles[i]-120),new Keyframe(.48f,angles[i]),new Keyframe(.68f,angles[i]+100),new Keyframe(1,angles[i]+80));
            for(int k=0;k<curve.length;k++){AnimationUtility.SetKeyLeftTangentMode(curve,k,AnimationUtility.TangentMode.Linear);AnimationUtility.SetKeyRightTangentMode(curve,k,AnimationUtility.TangentMode.Linear);}
            clip.SetCurve("",typeof(Transform),"localEulerAnglesRaw.z",curve);EditorUtility.SetDirty(clip);result[i]=clip;
        }
        return result;
    }
}
