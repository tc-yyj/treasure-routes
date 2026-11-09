using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using static TreasureRoutes.NavalArt;

namespace TreasureRoutes
{
    // Runtime play, screenshots and full-battle checks share this exact formation.
    public static class NavalLabScenario
    {
        public static int[] Types(int count)
        {
            if(count==1)return new[]{1};
            if(count==3)return new[]{1,0,2};
            if(count==5)return new[]{1,0,2,3,1};
            throw new ArgumentOutOfRangeException("count","海战试航支持 1、3 或 5 艘编队。");
        }

        public static Battle Create(int count,int terrain=0)
        {
            int[] types=Types(count);
            Vector2Int[] playerHeads=count==1?new[]{new Vector2Int(30,32)}:
                count==3?new[]{new Vector2Int(26,22),new Vector2Int(18,42),new Vector2Int(36,32)}:
                new[]{new Vector2Int(26,20),new Vector2Int(14,32),new Vector2Int(38,32),new Vector2Int(27,32),new Vector2Int(26,44)};
            var fleet=types.Select(t=>new Vessel(t)).ToList();
            var encounter=new Encounter{title=count+" 对 "+count+" · 对向遭遇",gold=0,escorts=new int[0],terrain=terrain};
            var battle=new Battle(fleet,encounter){fleetExercise=true};
            battle.ships.Clear();
            for(int team=0;team<2;team++)for(int i=0;i<count;i++)
            {
                // Fleets enter from opposite sides, bows facing one another.
                // Five ships form a cross: armored vanguard, imperial center,
                // ranger rear guard and guards on both flanks. Compartment count
                // is reflected in the bow offset so the actual hull centres form
                // the cross, with twelve cells of room between adjacent stations.
                Vector2Int head=playerHeads[i];
                if(team==1)head.x=Battle.Width-1-head.x;
                var ship=new Ship(new Vessel(types[i]),team==1,head,team==0?0:2);
                ship.targetId=team==0?i+count:i;
                battle.ships.Add(ship);
            }
            battle.PreviewOrders();
            return battle;
        }
    }

    public partial class TreasureGame
    {
        bool navalLab;
        int labSize=3;
        int labTerrain;
        Campaign campaignBeforeLab;

        void StartNavalLab(int count)
        {
            if(showTitleScreen)returnToTitleAfterLab=true;
            showTitleScreen=false;
            ResetFirstBattleTutorial();
            if(!navalLab)campaignBeforeLab=campaign;
            navalLab=true;labSize=count;
            battle=NavalLabScenario.Create(count,labTerrain);
            campaign=Campaign.New();campaign.gold=0;campaign.fleet=battle.ships.Where(s=>!s.enemy).Select(s=>s.data.Copy()).ToList();
            encounter=new Encounter{title=count+" 对 "+count+" · "+SeaTerrain.Name(labTerrain),gold=0,escorts=new int[0],terrain=labTerrain};
            mode="battle";overlay="";paused=true;sailing=-1;battleSpeed=1;
            selected=new List<int>{0};selectedFleet=0;
            zoom=count==1?1.3f:count==3?1f:.85f;viewCenter=new Vector2(48,32);
            ordering=dragging=panning=false;oldShots=oldHits=oldSinks=0;
            battle.message=count==5?
                SeaTerrain.Description(labTerrain)+" 十字阵：具装在前、帝王居中、游骑兵在后、近卫两翼。空格接敌。":
                SeaTerrain.Description(labTerrain)+" 己方从左、敌方从右遭遇。空格接敌，右键指定航点或目标。";
        }
        void LeaveNavalLab()
        {
            if(campaignBeforeLab!=null)campaign=campaignBeforeLab;
            navalLab=false;campaignBeforeLab=null;mode="map";overlay="";battle=null;paused=false;
            selectedPort=campaign.port;selectedRoute=-1;selectedFleet=0;
            showTitleScreen=returnToTitleAfterLab;returnToTitleAfterLab=false;
        }
        void IssueFire(int side)
        {
            var ids=selected.Where(i=>i<battle.ships.Count&&battle.ships[i].Fighting).ToList();
            int fired=ids.Count(i=>battle.Fire(i,side));
            if(fired>0)battle.message=fired+"艘船"+(side==0?"左":"右")+"舷逐炮齐射"+(paused?"已排队，按空格执行。":"：各炮独立装填。");
            else battle.message=ids.Count==0?"先选中自己的舰船。":battle.ShotStatus(ids[0],side);
        }
        void TurnSelected(int delta)
        {
            foreach(int id in selected)
            {
                var s=battle.ships[id];if(!s.Fighting)continue;
                if(s.Turning){battle.message="船体尚未拉直，请完成当前转弯后再转向。";continue;}
                if(!s.moving&&s.path.Count==0){battle.message="停船不能原地转向。先右键指定航点，再按 Z / C。";continue;}
                var origin=s.moving?s.nextCells[0]:s.cells[0];int dir=(s.heading+delta+4)%4;
                if(battle.Navigate(id,origin+Rules.Dirs[dir]*(s.cells.Count+2),dir))battle.message=delta<0?"向左转弯，航速降为一半。":"向右转弯，航速降为一半。";
                else battle.message="转弯空间不足，请选择更开阔的海域。";
            }
        }
        void DrawLabOverlay()
        {
            Text(new Rect(430,239,740,45),overlay=="labEnd"?"本轮海战结束":"海战试航",31,Paper);
            string caption=overlay=="labEnd"?(battle.Defeated?"己方舰队沉没。可立即重开，试试改变朝向与齐射时机。":"敌方舰队已被击败。可重开，继续测试不同编队。"):
                "利用侧舷90°射界交战，各炮独立装填。\n固定航速，转弯半速；船体拉直后才能开火。";
            Text(new Rect(430,313,730,90),caption,21,Muted);
            Text(new Rect(430,413,730,68),"双方从左右对向遭遇，先接敌，再转向展开侧舷。\n5艘采用十字阵：具装在前、帝王居中、游骑兵在后、近卫分列两翼。",19,Gold);
            for(int terrain=0;terrain<3;terrain++)
                if(Button(new Rect(430+terrain*247,493,234,37),SeaTerrain.Name(terrain),true,labTerrain==terrain))labTerrain=terrain;
            if(Button(new Rect(430,542,225,55),"1 对 1 · 遭遇",true,true))StartNavalLab(1);
            if(Button(new Rect(675,542,225,55),"3 对 3 · 交火",true,true))StartNavalLab(3);
            if(Button(new Rect(920,542,250,55),"5 对 5 · 十字阵",true,true))StartNavalLab(5);
            Text(new Rect(430,612,730,46),"先选地图，再选编队开始试航。沙洲阻挡航行，但不阻挡炮击。\n演练独立于航程，不影响舰船、金币和战役存档。",17,Muted);
            if(Button(new Rect(430,680,350,55),navalLab?(returnToTitleAfterLab?"返回主界面":"回到航海图"):"取消")){if(navalLab)LeaveNavalLab();else overlay="";}
            if(Button(new Rect(800,680,370,55),"继续当前画面"))overlay="";
        }
        IEnumerator NavalSmoke(string folder)
        {
            Directory.CreateDirectory(folder);StartNavalLab(1);
            if(battle.ships[0].Center.x>=battle.ships[1].Center.x||battle.ships[0].heading!=0||battle.ships[1].heading!=2)
                throw new Exception("Naval runtime: fleets must enter from opposite sides, bows facing one another");
            yield return new WaitForSecondsRealtime(1);ScreenCapture.CaptureScreenshot(Path.Combine(folder,"01-ready.png"));yield return new WaitForEndOfFrame();
            // Let the actual AI approach and turn before capturing its first shot.
            int approachSteps=0;
            while(battle.shotEvents==0&&approachSteps++<6000)
            {battle.Tick(.02f);if(approachSteps%50==0)yield return null;}
            if(battle.shotEvents==0)throw new Exception("Naval runtime: opposing fleets failed to approach and fire");
            yield return null;
            ScreenCapture.CaptureScreenshot(Path.Combine(folder,"02-muzzle.png"));yield return new WaitForEndOfFrame();
            for(int i=0;i<6;i++)battle.Tick(.02f);yield return null;
            ScreenCapture.CaptureScreenshot(Path.Combine(folder,"03-projectiles.png"));yield return new WaitForEndOfFrame();
            for(int i=0;i<14;i++)battle.Tick(.02f);
            int impactSteps=0;
            while(battle.hitEvents==0&&impactSteps++<1500)
            {battle.Tick(.02f);if(impactSteps%50==0)yield return null;}
            yield return null;
            ScreenCapture.CaptureScreenshot(Path.Combine(folder,"04-impact.png"));yield return new WaitForEndOfFrame();
            if(battle.shotEvents<1||battle.hitEvents<1)throw new Exception("Naval runtime: encounter broadside failed to damage");
            StartNavalLab(3);approachSteps=0;
            while(battle.hitEvents==0&&approachSteps++<6000)
            {battle.Tick(.02f);if(approachSteps%50==0)yield return null;}
            if(battle.hitEvents==0)throw new Exception("Naval runtime: fleet encounter failed to approach and engage");
            paused=false;
            yield return new WaitForSecondsRealtime(8);paused=true;
            ScreenCapture.CaptureScreenshot(Path.Combine(folder,"05-three-versus-three.png"));yield return new WaitForEndOfFrame();
            int hits=battle.hitEvents,shots=battle.shotEvents;
            if(hits==0||shots<6)throw new Exception("V2 runtime: fleet gunnery failed");
            StartNavalLab(1);inspectedShip=0;yield return null;
            ScreenCapture.CaptureScreenshot(Path.Combine(folder,"08-whole-ship-sector.png"));yield return new WaitForEndOfFrame();
            battle.ships[0].data.hp[0]=0;battle.ships[0].data.hp[1]=20;yield return null;
            // Finish the simulated damage transition before freezing its reference image.
            for(int i=0;i<15;i++)battle.Tick(.02f);yield return null;
            ScreenCapture.CaptureScreenshot(Path.Combine(folder,"09-damaged-details.png"));yield return new WaitForEndOfFrame();
            StartNavalLab(5);yield return null;
            if(battle.time!=0||battle.ships.Where(s=>!s.enemy).Any(s=>s.path.Count==0||s.moving))
                throw new Exception("Naval runtime: paused fleet opening must expose real planned routes without moving");
            ScreenCapture.CaptureScreenshot(Path.Combine(folder,"06-five-versus-five.png"));yield return new WaitForEndOfFrame();
            selected.Clear();yield return null;
            ScreenCapture.CaptureScreenshot(Path.Combine(folder,"10-allied-routes-no-selection.png"));yield return new WaitForEndOfFrame();

            // Exercise the same pointer-event path as a real fleet movement order.
            selected=Enumerable.Range(0,battle.ships.Count).Where(i=>!battle.ships[i].enemy).ToList();
            var originalHeads=selected.Select(i=>battle.ships[i].cells[0]).ToArray();
            Vector2 movePointer=SeaPoint(new Vector2(34,48));
            HandleSeaInput(new Event{type=EventType.MouseDown,button=1,mousePosition=movePointer});
            HandleSeaInput(new Event{type=EventType.MouseUp,button=1,mousePosition=movePointer});
            if(ordering||selected.Any(i=>battle.ships[i].targetId!=-1||battle.ships[i].path.Count==0))
                throw new Exception("Naval runtime: right-click fleet order did not replace all five attack orders");
            var orderedHeads=selected.Select(i=>battle.ships[i].path.Last()).ToArray();
            for(int i=0;i<orderedHeads.Length;i++)
            {
                if(orderedHeads[i].x<1||orderedHeads[i].y<1||orderedHeads[i].x>=Battle.Width-1||orderedHeads[i].y>=Battle.Height-1)
                    throw new Exception("Naval runtime: fleet movement endpoint lies outside the sea");
                if(orderedHeads[i]-orderedHeads[0]!=originalHeads[i]-originalHeads[0])
                    throw new Exception("Naval runtime: fleet movement order changed the formation's relative head spacing");
            }
            if(battle.time!=0||battle.ships.Any(s=>s.moving))
                throw new Exception("Naval runtime: issuing a paused movement order must not advance the battle");
            yield return null;
            ScreenCapture.CaptureScreenshot(Path.Combine(folder,"11-fleet-movement-orders.png"));yield return new WaitForEndOfFrame();

            StartNavalLab(5);zoom=MinimumZoom;viewCenter=new Vector2(Battle.Width*.5f,Battle.Height*.5f);ClampView();
            foreach(Vector2 corner in new[]{Vector2.zero,new Vector2(Battle.Width,Battle.Height)})
            {
                Vector2 p=SeaPoint(corner);
                if(p.x<sea.x-.01f||p.x>sea.xMax+.01f||p.y<sea.y-.01f||p.y>sea.yMax+.01f)
                    throw new Exception("Naval runtime: full-sea zoom leaves part of the navigable board outside the viewport");
            }
            yield return null;
            ScreenCapture.CaptureScreenshot(Path.Combine(folder,"12-full-sea.png"));yield return new WaitForEndOfFrame();
            selected=new List<int>{3};inspectedShip=3;FocusSelected();yield return null;
            if(!sea.Contains(SeaPoint(battle.ships[3].Center))||zoom<=MinimumZoom)
                throw new Exception("Naval runtime: focusing the selected emperor failed to show its hull at detail scale");
            ScreenCapture.CaptureScreenshot(Path.Combine(folder,"13-focused-hull-details.png"));yield return new WaitForEndOfFrame();

            string speedReport="";
            foreach(int multiplier in new[]{2,3})
            {
                CycleBattleSpeed();
                if(battleSpeed!=multiplier)throw new Exception("Naval runtime: shared button/key speed cycle skipped a speed");
                float speedStart=battle.time;paused=false;
                yield return new WaitForSecondsRealtime(.5f);paused=true;
                float speedAdvance=battle.time-speedStart;
                if(speedAdvance<.4f*multiplier||speedAdvance>.6f*multiplier)
                    throw new Exception("Naval runtime: "+multiplier+"x speed advanced "+speedAdvance.ToString("0.000")+" battle seconds during a half-second runtime interval");
                speedReport+=multiplier+"x runtime advance="+speedAdvance.ToString("0.000")+" seconds in 0.5 real seconds; ";
                yield return null;
                ScreenCapture.CaptureScreenshot(Path.Combine(folder,"speed-"+multiplier+"x.png"));yield return new WaitForEndOfFrame();
                if(multiplier==3)
                {
                    overlay="help";yield return null;
                    ScreenCapture.CaptureScreenshot(Path.Combine(folder,"speed-help.png"));yield return new WaitForEndOfFrame();overlay="";
                }
                float frozen=battle.time;
                yield return new WaitForSecondsRealtime(.1f);
                if(battle.time!=frozen)throw new Exception("Naval runtime: pause must freeze the battle at every speed");
            }
            CycleBattleSpeed();
            if(battleSpeed!=1)throw new Exception("Naval runtime: speed cycle must wrap from 3x to 1x");
            overlay="lab";yield return null;
            ScreenCapture.CaptureScreenshot(Path.Combine(folder,"07-lab-menu.png"));yield return new WaitForEndOfFrame();

            // A separate campaign fixture covers the post-battle button without
            // touching the naval lab checkpoint or writing a user save.
            LeaveNavalLab();campaign=Campaign.New();
            encounter=new Encounter{title="战后搜取演示",gold=300,escorts=new[]{1}};
            StartBattle();paused=true;
            foreach(var enemy in battle.ships.Where(s=>s.enemy&&s.data.type!=4).ToArray())battle.Sink(enemy);
            battle.CheckSurrenders();
            if(!battle.Clear||!battle.CanCollectAllLoot)
                throw new Exception("Naval runtime: cleared convoy must offer post-battle collection");
            int bankBefore=campaign.gold,expectedLoot=battle.Unclaimed;
            yield return null;
            ScreenCapture.CaptureScreenshot(Path.Combine(folder,"14-post-battle-collection.png"));yield return new WaitForEndOfFrame();
            if(!battle.CollectAllLoot()||battle.HeldGold!=expectedLoot||battle.HeldGold<=0||battle.Unclaimed!=0||campaign.gold!=bankBefore)
                throw new Exception("Naval runtime: one-click collection must put all rewards aboard without crediting the bank");
            if(battle.CanCollectAllLoot||battle.CollectAllLoot())
                throw new Exception("Naval runtime: post-battle rewards were offered twice");
            yield return null;
            ScreenCapture.CaptureScreenshot(Path.Combine(folder,"15-post-battle-collected.png"));yield return new WaitForEndOfFrame();
            File.WriteAllText(Path.Combine(folder,"naval-smoke.txt"),"PASS: expanded 96x64 sea, left/right encounter, AI approached and turned into sector broadside, real muzzle/projectile/impact captures, 3v3 shots="+shots+", hits="+hits+", whole-ship range, 5v5 twelve-cell cross, visible allied routes without selection, real five-ship pointer movement order preserves spacing and valid endpoints, full-sea zoom, selected-hull focus, "+speedReport+"shared 1x/2x/3x cycle and pause verified; post-battle one-click collected "+expectedLoot+" gold aboard without banking or duplicate rewards.");
            yield return new WaitForSecondsRealtime(1);Application.Quit();
        }
    }
}
