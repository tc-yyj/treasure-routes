using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine;
using TreasureRoutes;

public static class PrototypeBuild
{
    static int passed;
    static List<string> reports = new List<string>();
    static void Check(bool ok,string name) { if(!ok)throw new Exception("CHECK FAILED: "+name);passed++;reports.Add(name);Debug.Log("PASS: "+name); }
    static Battle Empty(int type=1)
    {
        var b=new Battle(new List<Vessel>{new Vessel(type)},new Encounter{gold=180,escorts=new int[0]});
        b.ships.RemoveAt(1);return b;
    }
    public static void Verify()
    {
        passed=0;reports.Clear();
        var c=Campaign.New();Check(c.fleet.Count==1&&c.fleet[0].type==1&&c.gold==200,"initial fleet and economy");
        Check(ChallengeRules.MarkCleared(c,0),"economic fixture has completed the current city's service unlock");
        Check(!c.Buy(0)&&c.gold==200,"insufficient funds reject purchase atomically");
        c.gold=10000;for(int i=0;i<4;i++)Check(c.Buy(0),"buy fleet slot "+i);
        int before=c.gold;Check(!c.Buy(2)&&c.fleet.Count==5&&c.gold==before,"five ship cap");
        c.fleet[0].hp[0]=0;c.fleet[0].hp[1]=25;
        Check(c.RepairCost==20,"repair charges only damaged compartments");Check(c.Repair()&&c.gold==before-20&&c.fleet[0].Health==1,"repair fully restores broken compartments");
        Check(!Campaign.New().Sell(0),"cannot sell last ship");
        int g=c.gold;Check(c.Sell(1)&&c.gold==g+180,"sale returns sixty percent");
        var b=Empty();var s=b.ships[0];s.autoFire=false;s.path=new Queue<Vector2Int>(new[]{s.cells[0]+Vector2Int.up,s.cells[0]+Vector2Int.up*2});
        b.Tick(.1f);Check(s.Turning&&Mathf.Abs(s.Speed-.5f)<.001f,"turn speed is exactly half");
        Check(!b.Fire(0,0),"turning forbids fire");
        for(int i=0;i<45;i++)b.Tick(.1f);
        Check(!s.Turning&&!s.moving&&Mathf.Abs(s.Speed-1)<.001f,"straightened hull recovers normal speed");
        b=Empty();s=b.ships[0];s.data.hp[0]=0;Check(s.Speed==1,"damage does not impose additional speed penalty");
        var path=b.FindPath(0,s.cells[0]+Vector2Int.left*4);Check(path!=null&&path.Count>4,"reverse destination needs a real turning route");
        b=new Battle(new List<Vessel>{new Vessel(1)},new Encounter{gold=250,escorts=new int[0]});var cargo=b.ships.Last();
        b.CheckSurrenders();Check(!cargo.surrendered,"unescorted cargo does not surrender at start");
        b.Damage(cargo,0,100);Check(!cargo.surrendered,"one broken cargo compartment is insufficient");
        b.Damage(cargo,1,100);b.CheckSurrenders();Check(cargo.surrendered&&!cargo.sunk&&b.chests.Count==0,"two broken compartments trigger surrender without chest");
        float hp=cargo.data.hp[2];b.Damage(cargo,2,999);Check(cargo.data.hp[2]==hp,"surrendered vessel immune to further projectiles");
        b=new Battle(new List<Vessel>{new Vessel(1)},new Encounter{gold=250,escorts=new[]{0}});cargo=b.ships.Last();
        b.ships[1].escaped=true;b.CheckSurrenders();Check(!cargo.surrendered,"escaped escort does not count as sunk");
        b.ships[1].escaped=false;b.Sink(b.ships[1]);b.CheckSurrenders();Check(cargo.surrendered,"all bound escorts sunk triggers surrender");
        b.Sink(b.ships[1]);Check(b.chests.Count==1&&b.chests[0].gold==40,"one chest per enemy and no duplicate death reward");
        for(int type=0;type<5;type++)
        {var test=Empty();var enemy=new Ship(new Vessel(type),true,new Vector2Int(35,18),0);test.ships.Add(enemy);test.Sink(enemy);Check(test.chests.Count==1&&test.chests[0].gold==Rules.Length[type]*20,"drop equals original compartments times twenty type "+type);}
        b=Empty();s=b.ships[0];b.Sink(s);Check(b.chests.Count==0,"unladen player death creates no currency");
        b=Empty();s=b.ships[0];s.loot=80;b.Sink(s);Check(b.chests.Count==1&&b.chests[0].gold==80,"player death only redrops carried loot");
        b=Empty();s=b.ships[0];b.chests.Add(new Chest{pos=s.Center,gold=60});c=Campaign.New();
        for(int i=0;i<19;i++)b.Tick(.1f);Check(!b.chests[0].collected&&c.gold==200,"pickup requires dwell time and is not automatically banked");
        for(int i=0;i<5;i++)b.Tick(.1f);Check(b.chests[0].collected&&s.loot==60&&c.gold==200,"pickup goes to carrier");
        b.chests.Add(new Chest{pos=new Vector2(50,30),gold=100});
        Check(b.Settle(c)&&c.gold==260&&b.Unclaimed==100,"settlement only banks collected loot");
        Check(!b.Settle(c)&&c.gold==260,"settlement cannot pay twice");
        foreach(int type in new[]{0,2})
        {
            b=Empty(type);var loot=new Chest{pos=new Vector2(20,18),gold=80};b.chests.Add(loot);
            Check(b.ApproachLoot(0,loot.pos),"even-length hull can plan collection approach type "+type);
            for(int tick=0;tick<1800&&!loot.collected;tick++)b.Tick(.05f);
            Check(loot.collected&&b.ships[0].loot==80,"even-length hull reaches two-cell pickup range type "+type);
        }
        b=new Battle(new List<Vessel>{new Vessel(1)},Encounter.For(World.Routes[0],0));b.Attack(0,b.ships.Count-1);
        for(int i=0;i<5200&&!b.Clear&&!b.Defeated;i++) { b.Tick(.05f); if(i%400==0)Debug.Log("SIM "+b.time+" "+string.Join(" | ",b.ships.Select(x=>x.data.name+" head="+x.cells[0]+" hp="+string.Join(",",x.data.hp)+" dir="+x.heading+" turn="+x.turnLeft+" path="+x.path.Count+" target="+x.targetId+" escaped="+x.escaped))+" shots="+b.shotEvents); }
        Check(b.shotEvents>0,"attack command navigates to a working broadside");
        Check(b.ships.Last().surrendered,"starting ship can intercept and force tutorial cargo surrender");
        Check(!b.Defeated,"starting ship survives tutorial");
        b=Empty(4);s=b.ships[0];s.cells=new List<Vector2Int>{new Vector2Int(20,10),new Vector2Int(19,10),new Vector2Int(18,10)};
        b.ships.Add(new Ship(new Vessel(1),true,new Vector2Int(20,17),0));
        Check(b.Fire(0,1)&&b.shots.Count==1,"cargo fires exactly one cannon");
        Check(!b.Fire(0,0)&&s.leftLoad==s.rightLoad,"cargo sides share one reload");
        b=new Battle(new List<Vessel>{new Vessel(1)},new Encounter{gold=250,escorts=new int[0]});cargo=b.ships.Last();
        b.Damage(cargo,0,99);b.Damage(cargo,1,99);b.Damage(cargo,2,99);b.CheckSurrenders();
        Check(cargo.sunk&&!cargo.surrendered&&b.chests.Count==1,"same-tick lethal salvo takes precedence over surrender");
        b=new Battle(new[]{1,0,0,1,2}.Select(t=>new Vessel(t)).ToList(),Encounter.For(World.Routes[8],0));
        for(int i=0;i<5;i++)b.Attack(i,5);
        for(int tick=0;tick<7200&&!b.Clear&&!b.Defeated;tick++)
        {
            for(int i=0;i<5;i++)if(b.ships[i].Active&&(b.ships[i].targetId<0||!b.ships[b.ships[i].targetId].Fighting))
            {int target=b.ships.FindIndex(v=>v.enemy&&v.Fighting&&v.data.type!=4);if(target>=0)b.Attack(i,target);}
            b.Tick(.05f);
        }
        Debug.Log("FLEET SIM "+b.time+" clear="+b.Clear+" defeat="+b.Defeated+" sunk="+b.sunkEnemies+" shots="+b.shotEvents+" "+string.Join(" | ",b.ships.Select(x=>x.data.name+" hp="+x.data.hp.Sum()+" pos="+x.cells[0]+" sunk="+x.sunk)));
        Check(b.ships.Count==11&&b.ships.Count(ship=>ship.enemy&&ship.data.type==4)==2&&b.shotEvents>15&&b.hitEvents>15,"five-player versus six-enemy royal engagement runs and deals damage");
        b=new Battle(new List<Vessel>{new Vessel(1)},Encounter.For(World.Routes[8],0));
        foreach(var enemy in b.ships.Where(v=>v.enemy&&v.data.type!=4).ToList())b.Sink(enemy);b.CheckSurrenders();
        Check(b.flagshipSunk&&b.ships.Last().surrendered&&!b.Victory,"boss requires treasure in addition to flagship kill");
        b.ships[0].hasTreasure=true;Check(b.Victory,"surviving carrier plus flagship kill fulfils boss objective");
        foreach(float scale in new[]{.72f,.8f,.9f,1f})
        {
            var parent=Matrix4x4.TRS(new Vector3(35,17,0),Quaternion.identity,new Vector3(scale,scale,1));var pivot=new Vector2(430,390);
            var rotated=NavalArt.Rotation(parent,pivot,90);
            Check(Vector3.Distance(rotated.MultiplyPoint3x4(pivot),parent.MultiplyPoint3x4(pivot))<.001f,"scaled rotation preserves pivot "+scale);
        }
        b=Empty();s=b.ships[0];s.autoFire=false;var destination=new Vector2Int(25,21);
        Check(b.Navigate(0,destination,1),"right-drag destination with final heading is reachable");
        for(int tick=0;tick<1600;tick++)b.Tick(.05f);
        Check(s.cells[0]==destination&&s.heading==1&&!s.Turning&&!s.moving,"directed movement ends straight at requested heading");
        b=Empty();s=b.ships[0];Check(b.Navigate(0,new Vector2Int(25,18)),"movement can be ordered");b.Tick(.1f);s.Stop();
        for(int tick=0;tick<30;tick++)b.Tick(.1f);
        Check(!s.moving&&s.path.Count==0&&s.cells[0].x==11,"stop completes only the reserved cell");
        var v2=V2CombatVerification.Verify();passed+=v2.Count;reports.AddRange(v2);
        var sector=SectorCombatVerification.Verify();passed+=sector.Count;reports.AddRange(sector);
        var fleet=FleetBattleVerification.Verify();passed+=fleet.Count;reports.AddRange(fleet);
        var space=BattleSpaceVerification.Verify();passed+=space.Count;reports.AddRange(space);
        var clock=BattleClockVerification.Verify();passed+=clock.Count;reports.AddRange(clock);
        var postBattleLoot=PostBattleLootVerification.Verify();passed+=postBattleLoot.Count;reports.AddRange(postBattleLoot);
        var flow=CampaignFlowVerification.Verify();passed+=flow.Count;reports.AddRange(flow);
        var saves=CampaignSaveVerification.Verify();passed+=saves.Count;reports.AddRange(saves);
        var pioneer=PioneerVerification.Verify();passed+=pioneer.Count;reports.AddRange(pioneer);
        var growth=GrowthVerification.Verify();passed+=growth.Count;reports.AddRange(growth);
        var patrol=MerchantPatrolVerification.Verify();passed+=patrol.Count;reports.AddRange(patrol);
        var hullGeometry=HullGeometryVerification.Verify();passed+=hullGeometry.Count;reports.AddRange(hullGeometry);
        var terrain=SeaTerrainVerification.Verify();passed+=terrain.Count;reports.AddRange(terrain);
        var multiMerchant=MultiMerchantPatrolVerification.Verify();passed+=multiMerchant.Count;reports.AddRange(multiMerchant);
        var commandPolish=CombatPolishVerification.Verify();passed+=commandPolish.Count;reports.AddRange(commandPolish);
        var scenarios=ScenarioVariationVerification.Verify();passed+=scenarios.Count;reports.AddRange(scenarios);
        var manualSlots=ManualSaveSlotsVerification.Verify();passed+=manualSlots.Count;reports.AddRange(manualSlots);
        var tutorial=FirstBattleLessonVerification.Verify();passed+=tutorial.Count;reports.AddRange(tutorial);
        Directory.CreateDirectory("Builds");File.WriteAllText("Builds/verification.txt",passed+" checks passed\n"+string.Join("\n",reports));
        Debug.Log("PROTOTYPE VERIFICATION: "+passed+" PASSED");
    }
    [MenuItem("Treasure Routes/Build Windows Prototype")]
    public static void Build()
    {
        foreach(string asset in AssetDatabase.FindAssets("t:Texture2D",new[]{"Assets/Resources/Charts","Assets/Resources/Ships","Assets/Resources/Cover"}))
        {
            var importer=(TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(asset));
            importer.textureType=TextureImporterType.Default;importer.maxTextureSize=4096;importer.mipmapEnabled=false;
            importer.alphaIsTransparency=true;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.filterMode=FilterMode.Bilinear;importer.mipmapEnabled=importer.assetPath.Contains("/Ships/")||importer.assetPath.Contains("/Cover/");
            importer.npotScale=TextureImporterNPOTScale.None;importer.wrapMode=TextureWrapMode.Clamp;importer.SaveAndReimport();
        }
        ShipArtAudit.Inspect();
        foreach(string asset in AssetDatabase.FindAssets("t:AudioClip",new[]{"Assets/Resources/NavalMusic"}))
        {
            var importer=(AudioImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(asset));
            var settings=importer.defaultSampleSettings;
            settings.loadType=AudioClipLoadType.CompressedInMemory;
            settings.compressionFormat=AudioCompressionFormat.Vorbis;settings.quality=.7f;settings.preloadAudioData=true;
            importer.defaultSampleSettings=settings;importer.forceToMono=false;
            importer.loadInBackground=false;importer.SaveAndReimport();
        }
        Verify();
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        Directory.CreateDirectory("Assets/Scenes");EditorSceneManager.SaveScene(scene,"Assets/Scenes/TreasureRoutes.unity");
        PlayerSettings.companyName="YeYujie";PlayerSettings.productName="珍宝航线";PlayerSettings.bundleVersion="0.15.0";
        PlayerSettings.defaultScreenWidth=1280;PlayerSettings.defaultScreenHeight=800;PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
        PlayerSettings.resizableWindow=true;PlayerSettings.runInBackground=true;PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone,ScriptingImplementation.Mono2x);
        EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene("Assets/Scenes/TreasureRoutes.unity",true)};
        string buildDirectory="Windows";
        string[] arguments=Environment.GetCommandLineArgs();
        int outputArgument=Array.IndexOf(arguments,"-prototype-build-folder");
        if(outputArgument>=0)
        {
            if(outputArgument+1>=arguments.Length)throw new ArgumentException("Missing prototype build folder");
            buildDirectory=arguments[outputArgument+1];
            if(string.IsNullOrWhiteSpace(buildDirectory)||buildDirectory=="."||buildDirectory==".."||buildDirectory.IndexOfAny(Path.GetInvalidFileNameChars())>=0)
                throw new ArgumentException("Prototype build folder must be a single folder name");
        }
        string buildPath=Path.Combine("Builds",buildDirectory,"TreasureRoutes.exe");
        var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{"Assets/Scenes/TreasureRoutes.unity"},locationPathName=buildPath,target=BuildTarget.StandaloneWindows64,options=BuildOptions.None});
        if(report.summary.result!=BuildResult.Succeeded)throw new Exception("Windows build failed: "+report.summary.result);
        File.Copy("Assets/Resources/MusicCredits.txt",Path.Combine("Builds",buildDirectory,"音乐来源与授权.txt"),true);
        Debug.Log("PROTOTYPE WINDOWS BUILD OK");
    }
}
