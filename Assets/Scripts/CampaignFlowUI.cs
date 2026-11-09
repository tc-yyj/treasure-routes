using System;
using System.IO;
using System.Linq;
using UnityEngine;
using static TreasureRoutes.NavalArt;

namespace TreasureRoutes
{
    public partial class TreasureGame
    {
        int activeOutpost = -1;
        string pendingSavePath, lastSaveError = "";
        string ManualSaveFile { get { return ManualSavePath(1); } }

        void PrepareChallengeFleet()
        {
            battle.fleetExercise=true;
            if(campaign.fleet.Count<3 && encounter.terrain==0 && encounter.CargoCount==1 && encounter.challengeVariant==0)return;
            Vector2Int[] stations={new Vector2Int(26,20),new Vector2Int(14,32),new Vector2Int(38,32),new Vector2Int(27,32),new Vector2Int(26,44)};
            var friends=battle.ships.Where(s=>!s.enemy).ToList();
            if(friends.Count==5)
            {
                // Largest hull in the centre, smallest aft; keep user fleet card order unchanged.
                var ordered=friends.OrderByDescending(s=>s.cells.Count).ToList();
                Ship[] formation={ordered[2],ordered[4],ordered[1],ordered[0],ordered[3]};
                for(int i=0;i<5;i++)PlaceChallengeShip(formation[i],stations[i],0);
            }
            else for(int i=0;i<friends.Count;i++)PlaceChallengeShip(friends[i],new Vector2Int(23+(i%2)*10,17+i*10),0);
            Vector2Int[] hostile={new Vector2Int(68,32),new Vector2Int(57,32),new Vector2Int(69,20),new Vector2Int(69,44)};
            var guards=battle.ships.Where(s=>s.enemy&&s.data.type!=4).ToList();
            for(int i=0;i<guards.Count;i++)PlaceChallengeShip(guards[i],hostile[i],2);
            var merchants=battle.ships.Where(s=>s.enemy&&s.data.type==4).ToList();
            for(int i=0;i<merchants.Count;i++)
            {
                PlaceChallengeShip(merchants[i],new Vector2Int(81,merchants.Count==1?32:22+i*20),2);
                merchants[i].cargoWaypoint=1;
            }
            ChallengeScenario.ApplyRematchDeployment(battle);
            zoom=.85f;viewCenter=new Vector2(48,32);
        }

        void PlaceChallengeShip(Ship ship,Vector2Int head,int heading)
        {
            ship.heading=heading;ship.cells.Clear();
            for(int i=0;i<ship.data.hp.Length;i++)ship.cells.Add(head-Rules.Dirs[heading]*i);
        }

        void BeginOutpostChallenge(int id)
        {
            if(navalLab || mode != "map" || !ChallengeRules.CanChallenge(campaign,id))return;
            activeOutpost=id;destination=id;encounter=ChallengeRules.EncounterFor(campaign,id);
            checkpoint=JsonUtility.ToJson(campaign);Save();overlay="challengeBrief";
        }

        void ReturnToCampaign(string summary)
        {
            if(tutorialStep>0&&tutorialStep<6)ResetFirstBattleTutorial();
            mode="map";paused=false;sailing=-1;selectedPort=campaign.port;selectedRoute=-1;
            selectedFleet=0;selected.Clear();ordering=dragging=panning=false;
            activeOutpost=-1;checkpoint=null;Save();
            ResetChallengeMap();
            result=summary+(string.IsNullOrEmpty(lastSaveError)?"\n\n进度已自动保存。":"\n\n"+lastSaveError);
            overlay="result";notice="选中可挑战据点，查看敌方编成；也可在船坞补充舰队。";
        }

        void CompleteReturn()
        {
            if(navalLab || battle==null || !battle.Clear || battle.Defeated || battle.Settled)return;
            bool wasWon=campaign.won;
            int gained=battle.HeldGold, lost=campaign.fleet.Count-battle.ships.Count(s=>!s.enemy&&!s.sunk);
            bool objective=activeOutpost>=0&&ChallengeRules.ObjectiveComplete(battle,activeOutpost);
            int completedId=activeOutpost;
            if(!battle.Settle(campaign))return;
            bool first=objective&&!ChallengeRules.IsCleared(campaign,completedId);
            if(objective) ChallengeRules.RecordVictory(campaign,completedId);
            if(objective)campaign.port=completedId;
            OnTutorialReturned(objective);
            string progress=objective?(first?"首次攻克：购船、维修和本城船长招募已开放。\n解锁船长："+GrowthRules.CaptainForPort(completedId).name+"。":"第二次通关完成，本城挑战已结束；仍可停靠补给。"):
                "据点目标未完成，保留已有进度，可重新挑战。";
            if(objective)progress+="\n本城成功通关 "+ChallengeRules.WonCount(campaign,completedId)+" / 2 次。";
            ReturnToCampaign("带回 "+gained+" 金币，损失 "+lost+" 艘舰船。\n"+progress+"\n战损保留；请在船坞维修、购船。");
            if(!wasWon&&campaign.won)
            {
                royalVictorySummary="皇家珍宝已安全带回 "+World.Ports[campaign.port].name+"。\n本次带回 "+gained+" 金币，损失 "+lost+" 艘舰船。\n"
                    +(string.IsNullOrEmpty(lastSaveError)?"这一刻已记入你的航程，进度已自动保存。":lastSaveError);
                overlay="royalVoyageComplete";
            }
        }

        void CompleteRetreat()
        {
            if(navalLab||battle==null||!battle.CanRetreat)return;
            int fee=battle.RetreatCost(campaign), gold=battle.HeldGold;
            int losses=campaign.fleet.Count-battle.ships.Count(s=>!s.enemy&&s.Fighting);
            if(!battle.Retreat(campaign))return;
            ReturnToCampaign("舰队已撤回 "+World.Ports[campaign.port].name+"。\n支付 "+fee+" 金币，放弃本场全部战利品（已携带 "+gold+" 金）。\n损失 "+losses+" 艘舰船；存活舰船保留战损。\n本次不计为据点完成。");
        }

        string RetreatCountdownText()
        {
            int remaining=battle==null?Mathf.CeilToInt(Battle.RetreatUnlockTime):battle.RetreatSecondsRemaining;
            return (remaining/60)+":"+(remaining%60).ToString("00");
        }

        void CompleteDefeat()
        {
            if(navalLab||battle==null)return;
            int fee=battle.DefeatCost(campaign), losses=campaign.fleet.Count;
            if(!battle.ResolveDefeat(campaign))return;
            ReturnToCampaign("舰队全灭，损失 "+losses+" 艘舰船。\n救援费用 "+fee+" 金币，本场战利品全部丢失。\n在原据点获得一艘半血游骑兵，可继续挑战。\n已完成据点保留。");
        }

        bool WriteManualSave() { return WriteManualSave(1); }

        bool WriteManualSave(int slot)
        {
            if(!CanWriteManualSave || slot < 1 || slot > ManualSaveSlots.Count)return false;
            string error;
            bool ok=CampaignSaveStore.TrySave(ManualSavePath(slot),campaign,out error);
            notice=ok?"手动槽 "+slot+" 已保存。自动进度不会覆盖它。":"保存失败："+error;
            if(ok)OnTutorialManualSaved();
            RefreshSaveMenu();
            return ok;
        }

        bool RestoreCampaign(string path)
        {
            Campaign restored;string error;
            if(!CampaignSaveStore.TryLoad(path,out restored,out error))
            {notice="读取失败："+error;overlay=mode=="battle"&&battle!=null&&battle.Defeated?"defeat":"saveMenu";return false;}
            campaign=restored;navalLab=false;campaignBeforeLab=null;battle=null;
            showTitleScreen=false;hasContinueGame=true;returnToTitleAfterLab=false;
            mode="map";overlay="";paused=false;sailing=-1;activeOutpost=-1;
            checkpoint=null;selectedPort=campaign.port;selectedRoute=-1;selectedFleet=0;selected.Clear();
            ResetFirstBattleTutorial();
            ResetChallengeMap();
            manualSlotInfos=null;automaticSlotInfo=null;pendingSavePath=null;saveMenuReturnOverlay="";
            notice="已读取存档。"+(string.IsNullOrEmpty(error)?"":error);
            // Loading is read-only. The restored state becomes the autosave on the next normal save action.
            return true;
        }

        string SaveDescription(string path)
        {
            var info=ManualSaveSlots.ReadInfo(path);
            return (info.exists?info.timeLabel+" · ":"")+info.details;
        }

        bool DrawCampaignOverlay()
        {
            if(overlay=="challengeBrief")
            {
                Text(new Rect(430,239,740,40),"挑战据点 · "+World.Ports[activeOutpost].name,30,Paper);
                Text(new Rect(430,294,740,34),encounter.title+" · "+ChallengeRules.VariantLabel(campaign,activeOutpost),22,Gold);
                Text(new Rect(430,335,740,23),"本城已胜 "+ChallengeRules.WonCount(campaign,activeOutpost)+" / 2 · 仅成功通关计次，失败和撤退不扣次数",16,Gold);
                Text(new Rect(430,368,740,80),encounter.Composition+"\n货船载金 "+encounter.gold+" 金币",22);
                Text(new Rect(430,454,740,136),ChallengeRules.Recommended(activeOutpost)+"\n"+ChallengeRules.VariantDescription(campaign,activeOutpost)+"\n货船前180秒巡航，满3:00开始逃离；放走货船不能完成据点。"+
                    (encounter.boss?"\n最终目标：击沉帝王旗舰，带回皇家珍宝。":""),18,Muted);
                Text(new Rect(430,596,740,38),"满180秒可撤退：扣金库20%，放弃战利品，保留战损。",16,Gold);
                if(FirstBattleLesson.Eligible(campaign,activeOutpost))
                    Text(new Rect(430,637,740,33),"首次出航建议先保存到手动档；首次战斗包含可跳过教程。",15,Muted);
                if(Button(new Rect(430,682,350,58),"返回地图")){overlay="";activeOutpost=-1;}
                if(Button(new Rect(800,682,370,58),"开始挑战",true,true))StartBattle();
                return true;
            }
            if(overlay=="retreatConfirm")
            {
                if(battle==null){overlay="";return true;}
                Text(new Rect(430,250,740,48),"撤退并返回原据点",32,Paper);
                Text(new Rect(430,340,740,245),"撤退费用："+battle.RetreatCost(campaign)+" 金币（金库20%，向上取整）。\n\n放弃本场全部金币和珍宝，包括已携带的 "+battle.HeldGold+" 金。\n存活舰船保留战损，已沉没舰船永久损失。\n本次不解锁新据点。",22,Muted);
                if(!battle.RetreatUnlocked)
                    Text(new Rect(430,599,740,47),"满180秒（3:00）才可撤退，还剩 "+RetreatCountdownText()+"。请继续战斗以推进时间。",17,Gold);
                if(Button(new Rect(430,682,350,58),"继续战斗"))overlay="";
                string retreatTitle=battle.RetreatUnlocked?"确认撤退":"撤退未开放 · "+RetreatCountdownText();
                if(Button(new Rect(800,682,370,58),retreatTitle,battle.CanRetreat,true))CompleteRetreat();
                return true;
            }
            if(overlay=="defeat")
            {
                Text(new Rect(430,250,740,48),"挑战失败 · 舰队全灭",32,Paper);
                Text(new Rect(430,340,740,230),"本场战利品全部丢失，原舰队无法带回。\n\n返回原据点，支付 "+battle.DefeatCost(campaign)+" 金币救援费（金库30%）。\n获得一艘半血游骑兵，继续已有据点进度。\n也可以读取此前主动保存的手动存档。",22,Muted);
                if(notice.StartsWith("读取失败"))Text(new Rect(430,601,740,63),notice,15,Red);
                if(Button(new Rect(430,682,350,58),"选择存档 · 返回此前进度"))OpenSaveMenu();
                if(Button(new Rect(800,682,370,58),"承担损失 · 返回据点",true,true))CompleteDefeat();
                return true;
            }
            if(overlay=="saveMenu")
            {
                DrawSaveMenu();
                return true;
            }
            if(overlay=="loadConfirm"||overlay=="saveOverwrite")
            {
                bool saving=overlay=="saveOverwrite";
                Text(new Rect(430,255,740,48),(saving?"覆盖 ":"读取 ")+pendingSaveLabel,32,Paper);
                Text(new Rect(430,334,740,78),SaveDescription(pendingSavePath),18,Gold);
                Text(new Rect(430,437,740,185),saving?"用当前金库、舰队和据点进度覆盖此槽。\n其他手动槽和自动进度均不改变；此槽原版本保留为备份。":"将回到该存档的港口、舰队与据点进度。\n当前未保存的进度和正在进行的战斗会被替换。",22,Muted);
                if(Button(new Rect(430,682,350,58),"取消"))CancelSaveConfirmation();
                if(Button(new Rect(800,682,370,58),saving?"确认保存":"确认读取",true,true))
                {if(saving)ConfirmManualOverwrite();else ConfirmSlotLoad();}
                return true;
            }
            return false;
        }
    }
}
