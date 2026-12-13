using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using FarmDungeon;

[InitializeOnLoad]
public static class DungeonChecks
{
    static DungeonChecks(){EditorApplication.playModeStateChanged+=StateChanged;}
    static void StateChanged(PlayModeStateChange state)
    {
        if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("DungeonIsolatedTests",false))
        {
            DungeonSaveStore.PathOverride=Path.GetFullPath("Temp/DungeonTests/"+Guid.NewGuid().ToString("N")+".json");
            Application.runInBackground=true;
        }
    }
    [MenuItem("FarmGame/Dungeon/Run EditMode Validation")]
    public static string RunEditMode()
    {
        var passed=new List<string>();void Check(bool value,string name){if(!value)throw new Exception(name);passed.Add(name);}
        var c=AssetDatabase.LoadAssetAtPath<DungeonContent>("Assets/Resources/DungeonContent.asset");
        Check(c!=null&&c.weapons.Length==20&&c.enemies.Length==5,"Authored content: 20 weapons, 5 enemy families");
        int previous=0;
        for(int f=1;f<=100;f++)
        {
            var balance=c.difficulty.Evaluate(f);
            var expected=f<=20?DungeonDifficulty.EASY:f<=50?DungeonDifficulty.HARD:f<=80?DungeonDifficulty.VERY_HARD:DungeonDifficulty.NIGHTMARE;
            Check(balance.difficulty==expected,"Difficulty band floor "+f);
            Check(balance.health>=previous,"Monotonic health floor "+f);previous=balance.health;
        }
        int maps=0;
        for(int seed=0;seed<30;seed++)for(int f=1;f<=100;f++)
        {
            var d=DungeonGenerator.Generate(f,seed*7919+17,c.difficulty.Evaluate(f).count);var reached=DungeonGenerator.Reachable(d,d.spawn);
            if(!reached.Contains(d.exit)||!d.Walkable(d.spawn)||!d.Walkable(d.exit))throw new Exception($"Invalid route {f}/{seed}");
            if(d.HasTreasure!=(f%25==0)||d.ChestCount!=(f%25==0?1:0)||d.HasTreasure&&!reached.Contains(d.chest))throw new Exception($"Treasure invalid {f}/{seed}");
            foreach(var e in d.enemySpawns)if(!reached.Contains(e)||(e-d.spawn).sqrMagnitude<=36)throw new Exception("Unsafe enemy spawn");
            for(int y=0;y<DungeonFloorData.Height;y++)for(int x=0;x<DungeonFloorData.Width;x++)if(d.Walkable(new Vector2Int(x,y))&&!reached.Contains(new Vector2Int(x,y)))throw new Exception("Isolated ground");
            maps++;
        }
        Check(maps==3000,"3000 floors: 30 seeds x all 100 floors, all walkable cells connected");
        var a=DungeonGenerator.Generate(25,1234);var b=DungeonGenerator.Generate(25,1234);
        Check(a.spawn==b.spawn&&a.exit==b.exit&&a.chest==b.chest&&a.rocks.SetEquals(b.rocks),"Deterministic seed and chest location");
        Check(c.Starter.damage==5&&Mathf.Approximately(c.Starter.criticalChance,.1f)&&c.Starter.criticalMultiplier==2,"Starter sword exactly 5 damage / 10% crit / x2");
        int criticals=0;for(int i=0;i<10000;i++){int value=c.Starter.RollDamage((i+.5f)/10000,out bool crit);if(crit)criticals++;if(value!=(crit?10:5))throw new Exception("Damage formula");}
        Check(criticals==1000,"10000 stratified rolls: exactly 10% crit and 5/10 damage");
        Check(c.Starter.RollDamage(.1f,out bool boundary)==5&&!boundary,"Crit boundary is exclusive at .1");
        previous=0;foreach(int f in new[]{25,50,75,100}){var reward=c.Reward(f);Check(reward.damage>previous&&reward.criticalMultiplier==2,"Increasing milestone sword "+f);previous=reward.damage;var range=DungeonContent.MoneyRange(f);for(int seed=0;seed<100;seed++){int money=new System.Random(seed^f*48271).Next(range.x,range.y+1);if(money<range.x||money>range.y)throw new Exception("Money range");}}
        var registry=new SwingHitRegistry();Check(registry.TryHit(1)&&!registry.TryHit(1)&&registry.TryHit(2),"One hit per target per swing");registry.Begin();Check(registry.TryHit(1),"Next swing can hit again");
        var state=new DungeonSaveData{seed=42};Check(state.CanElevate(1)&&!state.CanElevate(5)&&!state.CanElevate(100),"Fresh elevator only has entry");state.Reach(5);state.Reach(25);Check(state.CanElevate(5)&&state.CanElevate(25)&&!state.CanElevate(20),"Only visited five-floor milestones unlock");
        string old=DungeonSaveStore.PathOverride;DungeonSaveStore.PathOverride=Path.GetFullPath("Temp/DungeonTests/edit-"+Guid.NewGuid().ToString("N")+".json");
        try
        {
            state.health=33;state.energy=123;state.money=1700;state.starterGranted=true;state.inventory.Add(new SavedSlot{slot=3,id=c.Starter.itemID,quantity=1});state.chests.Add(new ChestRecord{floor=25,money=1000,claimed=true});
            Check(DungeonSaveStore.Write(state,out string error),"Atomic save write: "+error);var loaded=DungeonSaveStore.Read(out error);
            Check(loaded!=null&&loaded.health==33&&loaded.energy==123&&loaded.chests[0].claimed&&loaded.inventory[0].id==c.Starter.itemID&&loaded.CanElevate(25),"Roundtrip vitals, inventory, chest, currency and elevator");
            Check(!loaded.hasFarm&&loaded.farm==null&&!loaded.hasGameTime&&loaded.gameTime==null,"Optional farm and clock remain absent across JsonUtility inline serialization");
            state.hasFarm=true;state.farm=new FarmRecord();state.hasGameTime=true;state.gameTime=new GameTimeState{date=new GameDate(2026,3,1),hour=6};
            Check(DungeonSaveStore.Write(state,out error),"Write intentionally empty farm with a valid saved clock");loaded=DungeonSaveStore.Read(out error);
            Check(loaded!=null&&loaded.hasFarm&&loaded.farm.crops.Count==0&&loaded.hasGameTime&&loaded.gameTime.date.IsValid,"Intentionally empty farm remains distinct from absent farm");
            state.money=1800;Check(DungeonSaveStore.Write(state,out error),"Atomic replacement produces backup");File.WriteAllText(DungeonSaveStore.SavePath,"corrupt");loaded=DungeonSaveStore.Read(out error);Check(loaded!=null&&loaded.money==1700,"Corrupt primary recovers verified previous snapshot");
            state.version=1;DungeonSaveStore.Write(state,out error);state.version=99;DungeonSaveStore.Write(state,out error);loaded=DungeonSaveStore.Read(out error);
            Check(loaded==null&&error.Contains("newer"),"Future save versions are protected instead of silently loading an older backup");
        }
        finally{DungeonSaveStore.PathOverride=old;}
        foreach(var theme in c.themes)Check(theme.floors.All(t=>t!=null)&&theme.wall!=null&&theme.wallTop!=null&&theme.wallLeft!=null&&theme.wallRight!=null,"Tile theme references complete");
        Check(c.chestFrames.All(s=>s!=null)&&c.enemies.All(e=>e.frames.Length==16&&e.frames.All(s=>s!=null)),"All animation frames resolve");
        foreach(var sprite in c.weapons.Select(w=>w.icon).Concat(c.enemies.SelectMany(e=>e.frames)))
        {var importer=(TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(sprite));if(importer.filterMode!=FilterMode.Point||importer.textureCompression!=TextureImporterCompression.Uncompressed||importer.spritePixelsPerUnit!=16)throw new Exception("Pixel import mismatch");}
        Check(EditorBuildSettings.scenes.Any(s=>s.path==DungeonEntrance.ScenePath&&s.enabled),"Dungeon in build settings");
        Directory.CreateDirectory("Docs/Dungeon");string result=$"PASS: {passed.Count} checks, {maps} generated floors\n"+string.Join("\n",passed);File.WriteAllText("Docs/Dungeon/editmode-results.txt",result);Debug.Log(result.Split('\n')[0]);return result;
    }
}
