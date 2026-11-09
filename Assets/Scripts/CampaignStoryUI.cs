using System.Linq;
using UnityEngine;
using static TreasureRoutes.NavalArt;

namespace TreasureRoutes
{
    public partial class TreasureGame
    {
        Texture2D storyCover;
        bool storyCoverLoaded;

        void StoryChart(Rect r,float alpha=1)
        {
            Box(r,Hex("cdbb89"));
            if(parchment!=null)
            {
                Color old=GUI.color;
                GUI.color=new Color(1,1,1,alpha);
                GUI.DrawTextureWithTexCoords(r,parchment,new Rect(.005f,.17f,.84f,.79f));
                GUI.color=old;
            }
            Outline(r,Hex("89784f"));
        }

        void StoryCover(Rect r)
        {
            if(!storyCoverLoaded)
            {
                storyCover=Resources.Load<Texture2D>("Cover/GalleonSketch1600");
                storyCoverLoaded=true;
            }
            // An ink sketch on parchment belongs to the chart itself. Keep
            // every mast and spar visible without stretching or cropping.
            if(storyCover!=null)GUI.DrawTexture(r,storyCover,ScaleMode.ScaleToFit,true);
            else Compass(r.center,Mathf.Min(r.width,r.height)*.26f,new Color(Ink.r,Ink.g,Ink.b,.45f));
        }

        void StoryRule(float x,float y,float width,Color color)
        {
            Line(new Vector2(x,y),new Vector2(x+width,y),new Color(color.r,color.g,color.b,.45f));
            Circle(new Vector2(x,y),3,color);Circle(new Vector2(x+width,y),3,color);
        }

        void DrawTitleScreen()
        {
            bool before=GUI.enabled;GUI.enabled=before&&overlay=="";
            Box(new Rect(0,0,1600,1000),Hex("0b1c21"));
            StoryChart(new Rect(52,58,970,876));
            Box(new Rect(75,83,924,372),new Color(.91f,.84f,.66f,.80f));
            Text(new Rect(112,118,770,28),"大 西 洋 航 海 纪 事   /   约 1600 年",20,Ink);
            Text(new Rect(105,172,800,88),"珍 宝 航 线",72,Hex("302e23"));
            Text(new Rect(112,266,760,32),"TREASURE ROUTES",25,Hex("69593e"));
            StoryRule(114,327,772,Hex("857246"));
            Text(new Rect(113,356,780,69),"从一艘开拓号出发。\n夺取黄金，壮大舰队，截断王室的珍宝航线。",25,Ink);

            Rect plate=new Rect(114,475,780,315);
            Box(plate,new Color(.90f,.83f,.67f,.76f));
            Outline(plate,new Color(Ink.r,Ink.g,Ink.b,.15f));
            StoryCover(new Rect(129,487,450,289));
            Text(new Rect(613,526,245,25),"你的第一艘战船",17,Hex("756344"));
            Text(new Rect(609,576,252,47),"开拓号",32,Ink);
            StoryRule(615,641,218,Hex("857246"));
            Text(new Rect(613,666,246,34),"从这里起航",22,Ink);
            Text(new Rect(113,817,760,35),"据点挑战   ·   舰队养成   ·   侧舷齐射",23,Ink);
            Text(new Rect(114,868,766,29),"以大航海时代为灵感的架空海战冒险",17,Hex("675c45"));

            NauticalPanel(new Rect(1060,58,488,876));
            Text(new Rect(1102,112,398,30),"舰 长 日 志",20,Gold);
            Text(new Rect(1102,156,398,44),hasContinueGame?"欢迎归航":"新的航程，等你启航",29,Paper);
            Box(new Rect(1101,226,406,101),Hex("162e33"));
            if(hasContinueGame)
            {
                string portName=World.Ports[Mathf.Clamp(campaign.port,0,World.Ports.Length-1)].name;
                Text(new Rect(1121,241,367,29),"停泊于 "+portName,20,Paper);
                Text(new Rect(1121,281,367,26),campaign.fleet.Count+" 艘战船    ·    金库 "+campaign.gold.ToString("N0")+" 金",18,Muted);
            }
            else
            {
                Text(new Rect(1121,241,367,30),"普利茅斯，开拓号正待出航。",19,Paper);
                Text(new Rect(1121,281,367,26),"首场挑战包含操作教学",17,Muted);
            }
            if(Button(new Rect(1101,354,406,62),"继续航程",hasContinueGame,hasContinueGame))ContinueFromTitle();
            if(Button(new Rect(1101,432,406,62),"开始新航程",true,!hasContinueGame))RequestNewVoyage();
            if(Button(new Rect(1101,510,406,54),"读取存档"))OpenTitleSaveMenu();
            if(Button(new Rect(1101,580,406,54),"海战试航"))OpenTitlePractice();
            if(Button(new Rect(1101,650,195,54),"玩法说明"))overlay="help";
            if(Button(new Rect(1312,650,195,54),"声音设置"))OpenSoundSettings();
            StoryRule(1103,737,400,LineColor);
            if(QuietButton(new Rect(1101,762,406,47),"退出游戏"))Application.Quit();
            Text(new Rect(1101,852,406,29),"P"+Application.version+"   /   海战原型",16,Muted,false,TextAnchor.MiddleCenter);
            GUI.enabled=before;
        }

        bool DrawStoryOverlay()
        {
            if(overlay!="prologue"&&overlay!="royalFleetDefeated"&&overlay!="royalVoyageComplete")return false;
            Box(new Rect(0,0,1600,1000),new Color(.015f,.055f,.065f,.94f));
            if(overlay=="prologue")
            {
                NauticalPanel(new Rect(160,108,1280,784));
                StoryChart(new Rect(177,126,393,748));
                Box(new Rect(195,148,357,197),new Color(.91f,.84f,.66f,.88f));
                Text(new Rect(220,172,310,30),"序 章",22,Ink);
                Text(new Rect(218,223,322,58),"黄金与战旗",38,Hex("302e23"));
                Text(new Rect(222,292,309,28),"THE FIRST VOYAGE",17,Hex("756344"));
                Compass(new Vector2(374,482),99,new Color(Ink.r,Ink.g,Ink.b,.64f));
                Box(new Rect(195,612,357,214),new Color(.90f,.83f,.67f,.76f));
                Outline(new Rect(195,612,357,214),new Color(Ink.r,Ink.g,Ink.b,.15f));
                StoryCover(new Rect(205,622,337,167));
                Text(new Rect(214,797,318,25),"开拓号，准备出港。",18,Ink,false,TextAnchor.MiddleCenter);

                Text(new Rect(626,158,750,28),"约 1600 年  /  大西洋",20,Gold);
                Text(new Rect(623,208,750,58),"海图尽头，黄金正驶向王冠。",33,Paper);
                StoryRule(628,290,750,Gold);
                Text(new Rect(628,322,733,96),"黄金从海外据点装船，沿着大西洋航线运回欧洲。商船满载财富，护卫的炮口守着王室的航路。",24,Paper);
                Text(new Rect(628,438,733,98),"你的航程从普利茅斯开始。开拓号、船长开拓者和 200 金币，是你闯入这片海域的全部资本。",24,Paper);
                Text(new Rect(628,554,733,114),"挑战据点，换来修理、购船与招募的机会；让舰队日渐强大，最终击沉帝王旗舰，夺取皇家珍宝。",24,Paper);
                Text(new Rect(628,683,733,28),"架空航海冒险 · 首场挑战将带你完成操作教学",17,Muted);
                if(Button(new Rect(628,738,733,63),"升起战旗 · 开始航程",true,true))StartStoryVoyage();
                if(QuietButton(new Rect(1180,815,181,38),"返回"))CancelStoryVoyage();
                return true;
            }

            bool home=overlay=="royalVoyageComplete";
            Rect panel=new Rect(272,111,1056,784);NauticalPanel(panel);
            Color seal=home?Gold:Blue;
            Compass(new Vector2(800,211),52,new Color(seal.r,seal.g,seal.b,.65f));
            Text(new Rect(347,282,906,26),home?"航 程 达 成":"舰 队 决 战  ·  胜 利",20,Gold,false,TextAnchor.MiddleCenter);
            Text(new Rect(321,326,958,60),home?"皇家珍宝，已安全归港":"珍宝护航舰队已被击溃",42,Paper,false,TextAnchor.MiddleCenter);
            StoryRule(400,413,800,Gold);

            if(home)
            {
                Text(new Rect(374,445,852,95),royalVictorySummary,23,Paper,false,TextAnchor.MiddleCenter);
                StoryStat(new Rect(378,568,258,101),"金库现有",campaign.gold.ToString("N0")+" 金");
                StoryStat(new Rect(672,568,258,101),"累计掠夺",campaign.earned.ToString("N0")+" 金");
                StoryStat(new Rect(966,568,258,101),"成功归航",campaign.raids+" 次");
                Text(new Rect(378,696,846,29),"你的战旗已经驶过珍宝航线。尚未完成的挑战，仍在海图上等待。",18,Muted,false,TextAnchor.MiddleCenter);
                if(Button(new Rect(378,752,406,64),"继续航程",true,true))overlay="";
                if(Button(new Rect(819,752,405,64),"返回主界面"))ReturnToTitleScreen();
            }
            else
            {
                Text(new Rect(374,444,852,122),RoyalFleetMessage,24,Paper,false,TextAnchor.MiddleCenter);
                int elapsed=battle==null?0:Mathf.FloorToInt(battle.time);
                int sunk=battle==null?0:battle.ships.Count(s=>s.enemy&&s.sunk);
                StoryStat(new Rect(439,588,342,87),"海战用时",elapsed/60+" 分 "+(elapsed%60).ToString("00")+" 秒");
                StoryStat(new Rect(819,588,342,87),"击沉敌舰",sunk+" 艘");
                Text(new Rect(378,700,846,28),"战利品尚未入库 · 返回战场后，可使用右侧「一键搜取」",18,Muted,false,TextAnchor.MiddleCenter);
                if(Button(new Rect(378,752,846,64),"返回战场 · 搜取战利品",true,true))DismissRoyalFleetNotice();
            }
            Text(new Rect(378,843,846,23),home?"TREASURE ROUTES  /  THE VOYAGE CONTINUES":"你的舰队赢下了海战，航程将在返港时结算。",15,Muted,false,TextAnchor.MiddleCenter);
            return true;
        }

        void StoryStat(Rect r,string title,string value)
        {
            Box(r,Hex("183137"));Outline(r,LineColor);
            Text(new Rect(r.x+10,r.y+12,r.width-20,23),title,17,Muted,false,TextAnchor.MiddleCenter);
            Text(new Rect(r.x+10,r.y+44,r.width-20,34),value,26,Gold,false,TextAnchor.MiddleCenter);
        }
    }
}
