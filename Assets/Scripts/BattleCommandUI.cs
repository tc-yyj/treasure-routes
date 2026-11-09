using System;
using System.Linq;
using UnityEngine;
using static TreasureRoutes.NavalArt;

namespace TreasureRoutes
{
    public partial class TreasureGame
    {
        void MaintainBattleSelection()
        {
            if(mode!="battle"||battle==null)return;
            bool lostSelection=selected.Any(i=>i<0||i>=battle.ships.Count||!battle.ships[i].Fighting);
            selected=selected.Where(i=>i>=0&&i<battle.ships.Count&&!battle.ships[i].enemy&&battle.ships[i].Fighting).ToList();
            if(lostSelection&&selected.Count==0)
            {
                int next=battle.ships.FindIndex(s=>!s.enemy&&s.Fighting);
                if(next>=0)selected.Add(next);
            }
        }

        string ShortShipOrder(Ship ship)
        {
            if(ship.sunk)return "已沉没";
            if(ship.Turning)return "转弯半速 · 禁火";
            if(ship.status.Contains("等待")||ship.status.Contains("受阻")||ship.status.Contains("重新"))return ship.status;
            if(ship.targetId>=0&&ship.targetId<battle.ships.Count&&battle.ships[ship.targetId].Fighting)
                return "攻击 "+battle.ships[ship.targetId].data.name;
            return ship.status;
        }

        string CompactBroadside(Ship ship,int side)
        {
            if(!ship.Fighting)return "—";
            if(ship.Turning)return "禁火";
            int alive=0,ready=0,aimed=0;float next=float.MaxValue;
            for(int part=0;part<ship.data.hp.Length;part++)
            {
                if(!battle.HasCannon(ship,part))continue;
                alive++;float remaining=battle.CannonReloadRemaining(ship,part,side);
                if(remaining<=0)ready++;else next=Mathf.Min(next,remaining);
                if(remaining<=0&&battle.ships.Any(t=>t.Fighting&&t.enemy!=ship.enemy&&battle.CanCannonShoot(ship,part,t,side)))aimed++;
            }
            if(alive==0)return "损毁";
            if(aimed>0)return aimed+"/"+alive+"可射";
            if(ready==0)return next.ToString("0.0")+"秒";
            return ready+"/"+alive+"待敌";
        }

        void DrawBattleFleetCard(int index,Rect rect,Vessel vessel)
        {
            var ship=battle.ships[index];bool danger=ship.Fighting&&vessel.Health<.3f;
            Box(new Rect(rect.x+1,rect.y+1,rect.width-2,3),RouteColor(index));
            Text(new Rect(rect.x+9,rect.y+6,140,25),(index+1)+" "+vessel.name,18,ship.sunk?Muted:Paper,true);
            Text(new Rect(rect.x+148,rect.y+9,55,19),new string('★',vessel.stars)+new string('☆',3-vessel.stars),13,Gold,false,TextAnchor.MiddleRight);
            Text(new Rect(rect.x+9,rect.y+32,194,21),ship.sunk?"已沉没":(danger?"重创 ":"耐久 ")+Mathf.CeilToInt(vessel.hp.Sum())+" / "+Mathf.RoundToInt(vessel.MaxCompartmentHealth*vessel.hp.Length),16,danger||ship.sunk?Red:Muted);
            Box(new Rect(rect.x+9,rect.y+53,194,3),LineColor);
            Box(new Rect(rect.x+9,rect.y+53,194*vessel.Health,3),danger?Red:Blue);
            Text(new Rect(rect.x+9,rect.y+61,194,22),ShortShipOrder(ship),16,ship.Turning?Gold:Paper);
            Text(new Rect(rect.x+9,rect.y+84,194,20),"左 "+CompactBroadside(ship,0)+"  右 "+CompactBroadside(ship,1),14,Blue);
            var captain=GrowthRules.Captain(vessel.captainId);
            Text(new Rect(rect.x+9,rect.y+106,194,19),captain==null?"船长 · 待任命":CaptainQualityName(captain)+" · "+(captain.isPioneer?"全项5%":captain.bonusLabel),14,captain==null?Muted:CaptainQualityColor(captain));
            if(overlay==""&&GUI.Button(rect,"",GUIStyle.none)&&ship.Fighting)
            {selectedFleet=index;selected=new System.Collections.Generic.List<int>{index};}
        }

        void DrawFleetSelectionSummary(System.Collections.Generic.List<int> ids)
        {
            Text(new Rect(1202,177,342,25),"统一下令 · 各舰分别寻找侧舷位置",16,Muted);
            for(int row=0;row<ids.Count;row++)
            {
                int index=ids[row];var ship=battle.ships[index];float y=214+row*46;
                Text(new Rect(1202,y,180,23),(index+1)+" "+ship.data.name+"  "+Mathf.RoundToInt(ship.data.Health*100)+"%",18,ship.data.Health<.3f?Red:RouteColor(index));
                Text(new Rect(1385,y,159,23),ship.Turning?"转向禁火":"左 "+CompactBroadside(ship,0)+" / 右 "+CompactBroadside(ship,1),14,ship.Turning?Gold:Paper,false,TextAnchor.MiddleRight);
                Text(new Rect(1202,y+23,342,21),ShortShipOrder(ship),15,Muted);
            }
        }

        void DrawSelectedBattleFeedback()
        {
            if(selected.Count!=1)return;
            int index=selected[0];if(index<0||index>=battle.ships.Count)return;
            var ship=battle.ships[index];if(!ship.Fighting)return;
            Vector2 origin=SeaPoint(ship.Center);
            if(ship.targetId>=0&&ship.targetId<battle.ships.Count&&battle.ships[ship.targetId].Fighting)
            {
                var target=battle.ships[ship.targetId];Vector2 point=SeaPoint(target.Center);
                Vector2 delta=point-origin;
                if(delta.magnitude>1)
                    for(float d=18;d<delta.magnitude-12;d+=17)
                        Line(origin+delta.normalized*d,origin+delta.normalized*Mathf.Min(d+7,delta.magnitude-12),new Color(Red.r,Red.g,Red.b,.65f),1.4f);
                float minX=target.cells.Select((p,k)=>SeaPoint(target.Position(k)).x).Min(),maxX=target.cells.Select((p,k)=>SeaPoint(target.Position(k)).x).Max();
                float minY=target.cells.Select((p,k)=>SeaPoint(target.Position(k)).y).Min(),maxY=target.cells.Select((p,k)=>SeaPoint(target.Position(k)).y).Max();
                TargetBrackets(point,Mathf.Max(22,maxX-minX+cell),Mathf.Max(22,maxY-minY+cell),new Color(Red.r,Red.g,Red.b,.85f));
            }
            if(ship.lastImpactTime<0||battle.time-ship.lastImpactTime>=1.1f)return;
            Rect tag=new Rect(Mathf.Clamp(origin.x-39,5,sea.width-83),Mathf.Clamp(origin.y+27,90,sea.height-28),78,23);
            Text(tag,ship.lastImpactHit?"命中":"落空",16,ship.lastImpactHit?Paper:Muted,true,TextAnchor.MiddleCenter);
        }
    }
}
