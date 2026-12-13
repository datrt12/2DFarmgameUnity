using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.Cinemachine;
using Object=UnityEngine.Object;

[InitializeOnLoad]
public static class TownIntegrationChecks
{
    static IEnumerator<float> steps;
    static double next,deadline;
    static List<string> passed=new();
    static bool failing;
    static TownIntegrationChecks(){EditorApplication.playModeStateChanged+=Changed;}
    public static void Run()
    {
        Directory.CreateDirectory("Docs/Town");SessionState.SetBool("TownChecks",true);SessionState.SetBool("TownDirectChecks",false);
        EditorSceneManager.OpenScene("Assets/Vung1.unity");EditorApplication.isPlaying=true;
    }
    public static void RunDirect()
    {
        Directory.CreateDirectory("Docs/Town");SessionState.SetBool("TownChecks",true);SessionState.SetBool("TownDirectChecks",true);
        EditorSceneManager.OpenScene("Assets/Vung2.unity");EditorApplication.isPlaying=true;
    }
    static void Changed(PlayModeStateChange state)
    {
        if(state!=PlayModeStateChange.EnteredPlayMode||!SessionState.GetBool("TownChecks",false))return;
        Application.runInBackground=true;Application.logMessageReceived+=Log;
        passed.Clear();steps=SessionState.GetBool("TownDirectChecks",false)?CheckDirect():Check();next=EditorApplication.timeSinceStartup+1;deadline=next+180;
        EditorApplication.update+=Tick;
    }
    static void Log(string text,string stack,LogType type)
    {
        if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert)
        {failing=true;File.AppendAllText("Docs/Town/runtime-errors.txt",text+"\n"+stack+"\n");}
    }
    static void Tick()
    {
        if(EditorApplication.timeSinceStartup<next)return;
        try
        {
            if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Integration timeout");
            if(steps.MoveNext()){next=EditorApplication.timeSinceStartup+steps.Current;return;}
            Finish(failing?"FAIL: runtime errors logged":"PASS",failing?1:0);
        }
        catch(Exception e){Finish("FAIL: "+e,1);}
    }
    static void Finish(string result,int code)
    {
        EditorApplication.update-=Tick;SessionState.SetBool("TownChecks",false);
        File.WriteAllText(SessionState.GetBool("TownDirectChecks",false)?"Docs/Town/direct-start-results.txt":"Docs/Town/playmode-results.txt",result+"\n"+string.Join("\n",passed));
        Debug.Log("TOWN INTEGRATION "+result);EditorApplication.Exit(code);
    }
    static void Assert(bool ok,string label){if(!ok)throw new Exception(label);passed.Add(label);}
    static IEnumerator<float> CheckDirect()
    {
        while(GameObject.FindGameObjectWithTag("Player")==null || SceneManager.GetActiveScene().path!="Assets/Vung2.unity" || SceneTransition.IsTransitioning)yield return .1f;
        yield return .5f;
        var player=GameObject.FindGameObjectWithTag("Player");
        Assert(GameObject.FindGameObjectsWithTag("Player").Length==1,"Direct Vung2 Play bootstraps exactly one original Player");
        Assert(Object.FindObjectsByType<UIManager>(FindObjectsSortMode.None).Length==1,"Direct Vung2 Play retains original Canvas");
        Assert(player.GetComponent<PlayerMovement>().enabled,"Direct Vung2 Play enables movement");Safe(player,"Direct town start");
        Assert(Vector2.Distance(player.transform.position,new Vector2(0,-235))<.1f,"Direct Play resolves town named spawn");
        Assert(Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Count(a=>a.enabled)==1,"Exactly one active AudioListener");
    }
    public static void RunAuthoring()
    {
        Directory.CreateDirectory("Docs/Town");EditorSceneManager.OpenScene("Assets/Vung2.unity");
        var data=AssetDatabase.LoadAssetAtPath<TownDefinition>("Assets/Data/TownDefinition.asset");
        foreach(var record in data.houses)record.locked=false;EditorUtility.SetDirty(data);AssetDatabase.SaveAssets();TownBuilderEditor.Build();
        string Signature()=>string.Join("|",data.houses.Select(h=>h.houseID+h.houseType+h.exteriorPosition.ToString("F3")+string.Join(";",h.furnitureConfiguration.Select(f=>f.role+f.position.ToString("F3")+f.sprite.name))));
        string original=Signature();var h=data.houses[0];h.locked=true;
        var building=Object.FindObjectsByType<TownDoor>(FindObjectsSortMode.None).First(d=>d.houseID==h.houseID).transform.parent;
        var custom=new GameObject("Manual locked decoration");custom.transform.SetParent(building,false);building.position+=Vector3.right;
        new GameObject("Unmanaged town test object");
        EditorUtility.SetDirty(data);AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        TownBuilderEditor.Build();
        if(GameObject.Find("Manual locked decoration")==null||GameObject.Find("Unmanaged town test object")==null)throw new Exception("Locked or unmanaged object lost");
        data.houses[0].locked=false;EditorUtility.SetDirty(data);AssetDatabase.SaveAssets();
        Object.DestroyImmediate(GameObject.Find("Unmanaged town test object"));EditorSceneManager.SaveOpenScenes();TownBuilderEditor.Build();
        if(original!=Signature())throw new Exception("Fixed seed did not reproduce original data");
        File.WriteAllText("Docs/Town/authoring-results.txt","PASS\nLocked manually edited building preserved\nUnmanaged scene object preserved\nFixed seed reproduces all house positions and furniture configurations\n");
    }
    static void Capture(string path)
    {
        var camera=GameObject.FindGameObjectWithTag("Player").GetComponentInChildren<Camera>();
        var old=camera.targetTexture;var active=RenderTexture.active;
        var rt=RenderTexture.GetTemporary(1280,720,24);camera.targetTexture=rt;camera.Render();
        RenderTexture.active=rt;var image=new Texture2D(1280,720,TextureFormat.RGB24,false);
        image.ReadPixels(new Rect(0,0,1280,720),0,0);image.Apply();File.WriteAllBytes(path,image.EncodeToPNG());
        camera.targetTexture=old;RenderTexture.active=active;RenderTexture.ReleaseTemporary(rt);Object.Destroy(image);
    }
    static void Place(GameObject player,Vector3 p)
    {var delta=p-player.transform.position;player.transform.position=p;var rb=player.GetComponent<Rigidbody2D>();rb.position=p;rb.linearVelocity=Vector2.zero;Physics2D.SyncTransforms();foreach(var cam in Object.FindObjectsByType<CinemachineCamera>(FindObjectsSortMode.None)){cam.OnTargetObjectWarped(player.transform,delta);cam.PreviousStateIsValid=false;}player.GetComponentInChildren<CinemachineBrain>()?.ResetState();}
    static void Safe(GameObject player,string label)
    {
        var box=player.GetComponents<Collider2D>().First(c=>!c.isTrigger).bounds;
        var contacts=Physics2D.OverlapBoxAll(box.center,box.size*.85f,0).Where(c=>!c.isTrigger && c.transform.root!=player.transform.root).ToArray();
        Assert(contacts.Length==0,label+" safe spawn "+string.Join(",",contacts.Select(c=>c.name)));
    }
    static IEnumerator<float> Check()
    {
        var player=GameObject.FindGameObjectWithTag("Player");Assert(player!=null,"Farm Player exists");
        var inv=player.GetComponent<Inventory>();var money=player.GetComponent<PlayerCurrency>();
        var ui=Object.FindFirstObjectByType<UIManager>();var hotbar=Object.FindFirstObjectByType<HotbarUI>();
        var snapshot=JsonUtility.ToJson(inv);int cash=money.Money;hotbar.SelectSlot(2);
        int playerID=player.GetInstanceID(),uiID=ui.GetInstanceID();
        var interiorTimes=new List<double>();
        for(int trip=0;trip<3;trip++)
        {
            Place(player,new Vector3(32,-35));
            yield return .15f;
            while(SceneTransition.IsTransitioning)yield return .1f;
            yield return .5f;
            Assert(SceneManager.GetActiveScene().path=="Assets/Vung2.unity","Trip "+trip+" farm gate loads town");
            Assert(GameObject.FindGameObjectsWithTag("Player").Length==1,"One persistent Player in town");
            Assert(player.GetInstanceID()==playerID&&Object.FindFirstObjectByType<UIManager>().GetInstanceID()==uiID,"Player and Canvas identities retained");
            Assert(JsonUtility.ToJson(inv)==snapshot&&money.Money==cash&&hotbar.GetSelectedIndex()==2,"Inventory currency selected slot retained");
            Safe(player,"Town arrival");
            var town=Object.FindFirstObjectByType<TownRuntime>();
            Assert(town.townCamera.Follow==player.transform,"Town camera follows persistent Player");
            Assert(town.townCamera.GetComponent<CinemachineConfiner2D>().BoundingShape2D==town.exteriorBounds,"Town confiner updated");
            Assert(Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Count(a=>a.enabled)==1,"Single active audio listener in town");
            if(trip==0)
            {
                Assert(town.definition.houses.Count==100&&town.GetComponentsInChildren<TownDoor>().Length==100,"100 houses and matching exterior doors");
                string config=JsonUtility.ToJson(town.definition);
                foreach(var house in town.definition.houses)
                {
                    Place(player,house.entrancePosition);
                    var timer=System.Diagnostics.Stopwatch.StartNew();
                    Assert(town.Enter(house.houseID),"Enter "+house.houseID);
                    timer.Stop();interiorTimes.Add(timer.Elapsed.TotalMilliseconds);
                    yield return .025f;
                    Safe(player,"Interior "+house.houseID);
                    Assert(Vector2.Distance(player.transform.position,new Vector3(1024,0)+house.interiorSpawnPoint)<.1f,"Correct house spawn "+house.houseID);
                    Assert(town.townCamera.Follow==player.transform,"Interior camera target "+house.houseID);
                    if(house==town.definition.houses[0])Capture("Docs/Town/interior.png");
                    town.Exit();yield return .025f;
                    Assert(Vector2.Distance(player.transform.position,house.exitSpawnPoint)<.1f,"Exact return "+house.houseID);
                    Safe(player,"Exterior "+house.houseID);
                }
                Assert(JsonUtility.ToJson(town.definition)==config,"All 100 interior configurations unchanged after visits");
                var sample=town.definition.houses[12];Place(player,sample.exitSpawnPoint+new Vector3(0,-4));
                yield return .2f;Capture("Docs/Town/town-street.png");yield return .2f;
                int firstFrame=Time.frameCount;double started=Time.realtimeSinceStartupAsDouble;
                while(Time.frameCount-firstFrame<120)yield return 0;
                double fps=(Time.frameCount-firstFrame)/(Time.realtimeSinceStartupAsDouble-started);
                File.WriteAllText("Docs/Town/runtime-metrics.txt","GameObjects: "+Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Length+"\nColliders: "+Object.FindObjectsByType<Collider2D>(FindObjectsSortMode.None).Length+"\nAllocated bytes: "+UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()+"\nInterior creation average ms: "+interiorTimes.Average().ToString("F2")+"\nInterior creation maximum ms: "+interiorTimes.Max().ToString("F2")+"\nBatch Editor FPS (120 frames): "+fps.ToString("F1")+"\nBatch Editor measurement only; not a standalone target-hardware benchmark\n");
            }
            yield return 1.1f;
            Place(player,new Vector3(0,-246));yield return .15f;
            while(SceneTransition.IsTransitioning)yield return .1f;
            yield return .5f;
            Assert(SceneManager.GetActiveScene().path=="Assets/Vung1.unity","Trip "+trip+" town gate returns to farm");
            Assert(Vector2.Distance(player.transform.position,new Vector2(32,-31))<.3f,"Farm named return point");
            Assert(player.GetComponent<PlayerMovement>().enabled,"Movement restored");Safe(player,"Farm return");
            Assert(GameObject.FindGameObjectsWithTag("Player").Length==1,"One Player after farm return");
            Assert(JsonUtility.ToJson(inv)==snapshot&&money.Money==cash&&hotbar.GetSelectedIndex()==2,"Return retains player data");
            yield return 1.1f;
        }
    }
}

