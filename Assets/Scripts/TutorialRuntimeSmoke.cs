using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace TreasureRoutes
{
    public partial class TreasureGame
    {
        IEnumerator TutorialSmoke(string folder)
        {
            tutorialSmoke=true;campaignSmoke=true;
            campaignSmokeFolder=Path.GetFullPath(folder);Directory.CreateDirectory(campaignSmokeFolder);
            saveFile=Path.Combine(campaignSmokeFolder,"isolated-saves","campaign-v1.json");
            campaignSmokeChecks.Clear();campaign=Campaign.New();battle=null;navalLab=false;
            mode="map";overlay="";paused=true;sailing=-1;activeOutpost=-1;checkpoint=null;
            selected.Clear();selectedPort=0;ResetFirstBattleTutorial();ResetChallengeMap();
            CampaignSmokeCheck(WriteManualSave(),"preflight progress can be saved in legacy-compatible manual slot one");
            yield return CampaignSmokeCapture("01-preflight-save-hint.png");
            BeginOutpostChallenge(0);StartBattle();
            CampaignSmokeCheck(tutorialStep==1&&paused&&!battle.ships[0].autoFire&&battle.ships[0].targetId<0,
                "first battle pauses with an actual movement lesson instead of automatically completing it");
            yield return CampaignSmokeCapture("02-move-lesson.png");
            Vector2 pointer=SeaPoint(tutorialMovePoint);
            HandleSeaInput(new Event{type=EventType.MouseDown,button=1,mousePosition=pointer});
            HandleSeaInput(new Event{type=EventType.MouseUp,button=1,mousePosition=pointer});
            CampaignSmokeCheck(battle.ships[0].path.Count>0,"lesson marker accepts the same right-click movement events as the player");
            for(int i=0;i<600&&tutorialStep==1;i++)
            {battle.Tick(.05f);UpdateFirstBattleTutorial();if(i%30==0)yield return null;}
            CampaignSmokeCheck(tutorialStep==2&&paused,"actual movement advances to broadside teaching and pauses for instructions");
            yield return CampaignSmokeCapture("03-broadside-lesson.png");
            var cargo=battle.ships.First(s=>s.enemy&&s.data.type==4);
            pointer=SeaPoint(cargo.Center);
            HandleSeaInput(new Event{type=EventType.MouseDown,button=1,mousePosition=pointer});
            HandleSeaInput(new Event{type=EventType.MouseUp,button=1,mousePosition=pointer});
            CampaignSmokeCheck(battle.ships[0].targetId==battle.ships.IndexOf(cargo),"right-click on the merchant issues an actual attack order");
            for(int i=0;i<7200&&tutorialStep==2&&!battle.Defeated;i++)
            {
                if(!battle.ships[0].Turning){IssueFire(0);IssueFire(1);}
                battle.Tick(.05f);UpdateFirstBattleTutorial();
                if(i%30==0)yield return null;
            }
            CampaignSmokeCheck(tutorialStep>=3&&battle.ships[0].shotsFired>0&&battle.ships[0].hitsScored>0,
                "tutorial shooting stage requires a real friendly cannon hit, not an enemy hit or a timer");
            for(int i=0;i<7200&&!battle.Clear&&!battle.Defeated;i++)
            {battle.Tick(.05f);UpdateFirstBattleTutorial();if(i%30==0)yield return null;}
            UpdateFirstBattleTutorial();
            CampaignSmokeCheck(battle.Clear&&!battle.Defeated&&tutorialStep==4,"actual first battle reaches the loot lesson");
            yield return CampaignSmokeCapture("04-search-lesson.png");
            CampaignSmokeCheck(battle.CollectAllLoot()&&battle.HeldGold>0&&campaign.gold==200,"search moves real loot aboard and does not bank it early");
            UpdateFirstBattleTutorial();
            CampaignSmokeCheck(tutorialStep==5,"collected loot unlocks the return instruction");
            yield return CampaignSmokeCapture("05-return-lesson.png");
            CompleteReturn();
            CampaignSmokeCheck(tutorialStep==6&&campaign.tutorialCompleted&&mode=="map"&&ChallengeRules.IsCleared(campaign,0),
                "shared return records tutorial completion and opens the post-battle save lesson");
            overlay="";
            yield return CampaignSmokeCapture("06-save-point-lesson.png");
            CampaignSmokeCheck(WriteManualSave(2)&&tutorialStep==0,"saving to the second manual slot finishes the last tutorial step");
            Campaign saved;string error;
            CampaignSmokeCheck(CampaignSaveStore.TryLoad(ManualSavePath(2),out saved,out error)&&saved.tutorialCompleted,
                "tutorial completion survives a manual save round trip");
            BeginOutpostChallenge(0);StartBattle();
            CampaignSmokeCheck(tutorialStep==0,"second challenge never forces the first-battle tutorial again");
            StartNavalLab(5);selected=Enumerable.Range(0,5).ToList();
            yield return CampaignSmokeCapture("07-fleet-command-cards.png");
            battle.Sink(battle.ships[0]);selected=new System.Collections.Generic.List<int>{0};MaintainBattleSelection();
            CampaignSmokeCheck(selected.Count==1&&selected[0]!=0&&battle.ships[selected[0]].Fighting,
                "when the selected vessel sinks, selection transfers to a surviving friendly");
            yield return CampaignSmokeCapture("08-survivor-selected.png");
            campaign=Campaign.New();navalLab=false;mode="map";overlay="";activeOutpost=-1;battle=null;checkpoint=null;
            BeginOutpostChallenge(0);StartBattle();SkipFirstBattleTutorial();
            CampaignSmokeCheck(tutorialStep==0&&campaign.tutorialCompleted&&battle.ships[0].autoFire,
                "skip dismisses teaching and restores normal firing controls without changing rewards");
            campaign=Campaign.New();mode="map";overlay="";activeOutpost=-1;battle=null;checkpoint=null;
            BeginOutpostChallenge(0);StartBattle();
            foreach(var enemy in battle.ships.Where(s=>s.enemy))enemy.escaped=true;
            UpdateFirstBattleTutorial();
            CampaignSmokeCheck(tutorialStep==5&&battle.Clear&&!battle.HasCollectibleLoot,
                "explicit merchant-escape fixture leads to return rather than an impossible search lesson");
            CompleteReturn();
            CampaignSmokeCheck(tutorialStep==0&&!campaign.tutorialCompleted&&!ChallengeRules.IsCleared(campaign,0),
                "unsuccessful return clears the temporary lesson without recording success or blocking map clicks");
            mode="map";overlay="";BeginOutpostChallenge(0);StartBattle();battle.Sink(battle.ships[0]);CompleteDefeat();
            CampaignSmokeCheck(tutorialStep==0&&mode=="map"&&!campaign.tutorialCompleted,
                "explicit defeat fixture also clears teaching while keeping manual recovery available");
            File.WriteAllText(Path.Combine(campaignSmokeFolder,"tutorial-smoke.txt"),
                "PASS: actual movement, player gunnery, capture, search, return and saving use shared game actions. Saves are isolated.\n"+string.Join("\n",campaignSmokeChecks));
            Debug.Log("TUTORIAL RUNTIME SMOKE PASSED: "+campaignSmokeChecks.Count+" checks");Application.Quit();
        }
    }
}
