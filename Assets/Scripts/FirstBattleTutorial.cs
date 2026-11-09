using System;
using System.Linq;
using UnityEngine;
using static TreasureRoutes.NavalArt;

namespace TreasureRoutes
{
    public partial class Campaign { public bool tutorialCompleted; }

    public static class FirstBattleLesson
    {
        public static bool Eligible(Campaign campaign,int outpost)
        {return campaign!=null&&outpost==0&&!campaign.tutorialCompleted&&!ChallengeRules.IsCleared(campaign,0);}
    }

    public partial class TreasureGame
    {
        int tutorialStep;
        bool tutorialSmoke;
        Vector2Int tutorialStart,tutorialMovePoint;
        Rect TutorialPanel {get{return mode=="map"?new Rect(48,680,690,112):new Rect(48,242,560,140);}}

        void BeginFirstBattleTutorial()
        {
            ResetFirstBattleTutorial();
            if(navalLab||(smoke&&!tutorialSmoke)||!FirstBattleLesson.Eligible(campaign,activeOutpost))return;
            tutorialStep=1;tutorialStart=battle.ships[0].cells[0];tutorialMovePoint=tutorialStart+Vector2Int.right*6;
            foreach(var ship in battle.ships.Where(s=>!s.enemy)){ship.Stop();ship.autoFire=false;}
            paused=true;showRange=true;battleSpeed=1;
            battle.message="新手航程：先下达移动指令，再按空格开始。可随时跳过教程。";
        }

        void ResetFirstBattleTutorial(){tutorialStep=0;}

        void UpdateFirstBattleTutorial()
        {
            if(tutorialStep<1||tutorialStep>5||mode!="battle"||battle==null||battle.Defeated)return;
            var ship=battle.ships.FirstOrDefault(s=>!s.enemy&&s.Fighting);
            if(ship==null)return;
            if(tutorialStep==1&&Vector2Int.Distance(ship.cells[0],tutorialStart)>=3)
            {tutorialStep=2;paused=true;battle.message="已学会移动。右键商船指定目标，空格继续；船身拉直后按Q/E试射。";}
            if(tutorialStep==2&&battle.ships.Any(s=>!s.enemy&&s.hitsScored>0))
            {tutorialStep=3;foreach(var friend in battle.ships.Where(s=>!s.enemy))friend.autoFire=true;}
            if(tutorialStep<=3&&battle.Clear)
            {tutorialStep=battle.HasCollectibleLoot?4:5;paused=true;}
            if(tutorialStep==4&&battle.HeldGold>0)tutorialStep=5;
            if(tutorialStep==4&&!battle.HasCollectibleLoot)tutorialStep=5;
        }

        void OnTutorialReturned(bool objective)
        {
            if(tutorialStep<=0)return;
            if(objective){campaign.tutorialCompleted=true;tutorialStep=6;}
            else ResetFirstBattleTutorial();
        }

        void OnTutorialManualSaved()
        {
            if(tutorialStep==6)
            {tutorialStep=0;notice="教程完成：已留下手动存档。现在可以购船、升星或挑战下一座城市。";}
        }

        void SkipFirstBattleTutorial()
        {
            campaign.tutorialCompleted=true;tutorialStep=0;
            if(mode=="battle"&&battle!=null)
            {
                foreach(var ship in battle.ships.Where(s=>!s.enemy&&s.Fighting))ship.autoFire=true;
                if(!battle.Clear&&battle.ships[0].targetId<0&&battle.ships[0].path.Count==0)
                {int target=battle.ships.FindIndex(s=>s.enemy&&s.Fighting);if(target>=0)battle.Attack(0,target);}
                battle.message="已跳过教程；空格开始/暂停，H查看操作。";
            }
            else Save();
        }

        bool TutorialConsumesPointer(Vector2 pointer)
        {
            if(overlay!="")return false;
            if(tutorialStep>0)return TutorialPanel.Contains(pointer);
            return mode=="map"&&!navalLab&&FirstBattleLesson.Eligible(campaign,0)&&(!smoke||tutorialSmoke)
                &&new Rect(48,704,690,83).Contains(pointer);
        }

        void DrawTutorialSeaMarker()
        {
            if(tutorialStep!=1)return;
            Vector2 p=SeaPoint(tutorialMovePoint);
            Circle(p,Mathf.Max(12,cell*.65f),new Color(Blue.r,Blue.g,Blue.b,.2f));
            Outline(new Rect(p.x-12,p.y-12,24,24),Blue,2);
            Text(new Rect(p.x-70,p.y+20,140,25),"右键移动到这里",14,Blue,false,TextAnchor.MiddleCenter);
        }

        void DrawFirstBattleTutorial()
        {
            if(overlay!="")return;
            if(tutorialStep==0)
            {
                if(mode=="map"&&!navalLab&&FirstBattleLesson.Eligible(campaign,0)&&(!smoke||tutorialSmoke))
                {
                    Rect preflight=new Rect(48,704,690,83);Box(preflight,Deep);Outline(preflight,Gold);
                    Text(new Rect(64,714,490,24),"首次起航：先留一个手动存档，再挑战普利茅斯。",16,Paper);
                    Text(new Rect(64,746,500,23),"第一场有分步骤教学；存档可在战斗或失败时读取。",14,Muted);
                    if(Button(new Rect(558,725,164,37),"保存 / 读取",true,true))OpenSaveMenu();
                }
                return;
            }
            if(tutorialStep<=5&&(mode!="battle"||battle==null||battle.Defeated))return;
            Rect r=TutorialPanel;Box(r,Deep);Outline(r,Gold,1.5f);
            string[] titles={"","移动与暂停","摆出侧舷并开炮","迫使商船投降","搜取战利品","安全返航","留下存档点"};
            string[] instructions={"",
                "右键蓝色航点，再按空格开始移动。\n移动中可再按空格暂停，慢慢安排下一步。",
                "右键商船指定目标，按空格继续。\n船头不能齐射；转弯半速且禁火。拉直后按Q/E开炮。",
                "命中了！自动齐射已开启，可按T切换。\n打破货船至少半数舱位会投降，投降后停止攻击。",
                "投降还没拿到钱。右键白旗船并靠近搜取。\n也可点右侧“一键搜取全部”；沉船只掉每舱20金。",
                "战利品已装船。点右侧“结束战斗”，确认返航。\n返航才进入金库；战斗中撤退会放弃战利品。",
                "首次攻克已开放购船、修理和酒馆。\n保存到任一槽，之后失败可读取这个进度。"};
            if(tutorialStep==5&&battle!=null&&battle.Clear&&!ChallengeRules.ObjectiveComplete(battle,0))
            {titles[5]="返港重新挑战";instructions[5]="商船已逃脱，本次未完成据点。\n点“结束战斗”返回港口，可以重新挑战或读取存档。";}
            Text(new Rect(r.x+15,r.y+12,r.width-145,25),"新手航程 "+tutorialStep+" / 6 · "+titles[tutorialStep],19,Gold);
            Text(new Rect(r.x+15,r.y+45,tutorialStep==6?r.width-215:r.width-30,tutorialStep==6?55:62),instructions[tutorialStep],16,Paper);
            if(tutorialStep==6)
            {if(Button(new Rect(r.x+r.width-184,r.y+65,169,34),"打开三个存档槽",true,true))OpenSaveMenu();}
            else Text(new Rect(r.x+15,r.y+111,r.width-30,22),paused?"当前暂停 · 按空格继续":"正在航行 · 可按空格暂停",14,Blue);
            if(GrowthSmallButton(new Rect(r.x+r.width-112,r.y+12,96,25),tutorialStep==6?"稍后保存":"跳过教程"))SkipFirstBattleTutorial();
        }
    }
}
