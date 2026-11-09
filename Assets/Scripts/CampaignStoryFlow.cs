using System;
using System.Linq;
using UnityEngine;

namespace TreasureRoutes
{
    public partial class TreasureGame
    {
        bool showTitleScreen,hasContinueGame,returnToTitleAfterLab,storySmoke;
        Battle royalNoticeBattle;
        bool royalFleetNoticeShown;
        string royalVictorySummary="";

        void ContinueFromTitle()
        {
            if(!showTitleScreen||!hasContinueGame)return;
            showTitleScreen=false;overlay="";
        }

        void RequestNewVoyage()
        {
            if(hasContinueGame||ManualSaveSlots.Exists(saveFile))overlay="restart";
            else ShowVoyagePrologue();
        }

        void ShowVoyagePrologue() { overlay="prologue"; }
        void CancelStoryVoyage() { overlay=""; }

        void StartStoryVoyage()
        {
            // Opening or cancelling the story never replaces an existing game.
            // Only the explicit embark action creates and saves the new voyage.
            if(overlay!="prologue")return;
            campaign=Campaign.New();battle=null;navalLab=false;campaignBeforeLab=null;
            mode="map";overlay="";showTitleScreen=false;hasContinueGame=true;
            returnToTitleAfterLab=false;paused=false;sailing=-1;battleSpeed=1;
            selectedPort=0;selectedRoute=-1;selectedFleet=0;selected.Clear();
            ordering=dragging=panning=false;activeOutpost=-1;checkpoint=null;
            royalNoticeBattle=null;royalFleetNoticeShown=false;royalVictorySummary="";
            manualSlotInfos=null;automaticSlotInfo=null;pendingSavePath=null;saveMenuReturnOverlay="";
            ResetFirstBattleTutorial();ResetChallengeMap();
            notice="开拓号已备航。先留下手动存档，再挑战普利茅斯，开始第一场海战教学。";
            Save();
        }

        void OpenTitleSaveMenu()
        {
            if(!showTitleScreen)return;
            notice="选择一个存档继续航程。读取前会再次确认。";
            OpenSaveMenu();
        }
        void OpenTitlePractice() { if(showTitleScreen)overlay="lab"; }

        void ReturnToTitleScreen()
        {
            if(navalLab)LeaveNavalLab();
            if(mode!="map")return;
            showTitleScreen=true;hasContinueGame=true;overlay="";
            ordering=dragging=panning=false;
        }

        void UpdateRoyalStory()
        {
            if(smoke&&!storySmoke)return;
            if(showTitleScreen||navalLab||mode!="battle"||battle==null)return;
            if(royalNoticeBattle!=battle)
            {royalNoticeBattle=battle;royalFleetNoticeShown=false;}
            // Clear can also mean the cargo escaped. This notice celebrates the
            // escort defeat only; actual campaign victory still requires loot
            // recovery and the normal, successful return/settlement operation.
            if(overlay!=""||royalFleetNoticeShown||battle.Settled||battle.Defeated
                ||!battle.boss||!battle.flagshipSunk||!battle.Clear)return;
            royalFleetNoticeShown=true;overlay="royalFleetDefeated";
            ordering=dragging=panning=false;
        }

        void DismissRoyalFleetNotice()
        {
            if(overlay!="royalFleetDefeated")return;
            overlay="";
            if(battle!=null)battle.message=battle.Victory?"皇家珍宝已装船。结束战斗并安全返港。":
                battle.ships.Any(s=>s.enemy&&s.data.type==4&&s.escaped)?"有货船逃脱，本次未完成珍宝目标。搜取剩余战利品后返港，再次挑战。":
                "先搜取白旗货船或珍宝箱，再结束战斗、安全返港。";
        }

        string RoyalFleetMessage
        {
            get
            {
                if(battle==null)return "";
                int escaped=battle.ships.Count(s=>s.enemy&&s.data.type==4&&s.escaped);
                if(escaped>0)return "帝王旗舰已沉没，但有 "+escaped+" 艘运金货船逃脱，本次未完成珍宝目标。\n搜取海上的剩余战利品，返港整备后可再次挑战。";
                if(battle.Victory)return "皇家珍宝已装船，最后一步是安全返港。\n本次已携带 "+battle.HeldGold+" 金币；点击结束战斗，确认返航后收入金库。";
                return "敌方护航舰队已被击溃，皇家珍宝还在战场上。\n搜取白旗货船或珍宝箱，再安全返港，才能完成这趟航程。";
            }
        }
    }
}
