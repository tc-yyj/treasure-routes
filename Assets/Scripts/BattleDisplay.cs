using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static TreasureRoutes.NavalArt;

namespace TreasureRoutes
{
    public partial class TreasureGame
    {
        static readonly Color[] RouteColors={Hex("76cfde"),Hex("e1c279"),Hex("9acba4"),Hex("b8aae4"),Hex("e4ad86")};
        readonly Dictionary<string,List<Vector4>> rangeOutlines=new Dictionary<string,List<Vector4>>();
        float MinimumZoom {get{return Mathf.Min(64f/Battle.Width,36f/Battle.Height);}}
        Color RouteColor(int id){return RouteColors[Mathf.Abs(id)%RouteColors.Length];}

        void DrawAlliedRoutes()
        {
            if(Event.current.type!=EventType.Repaint)return;
            for(int id=0;id<battle.ships.Count;id++)
            {
                var ship=battle.ships[id];if(ship.enemy||!ship.Fighting)continue;
                var raw=new List<Vector2>{ship.Position()};
                if(ship.moving)raw.Add(ship.nextCells[0]);
                foreach(var point in ship.path)raw.Add(point);
                if(raw.Count<2)continue;
                var route=new List<Vector2>{raw[0]};
                for(int k=1;k<raw.Count-1;k++)
                {
                    Vector2 a=raw[k]-raw[k-1],b=raw[k+1]-raw[k];
                    if(a.sqrMagnitude>.0001f&&b.sqrMagnitude>.0001f&&Vector2.Dot(a.normalized,b.normalized)<.999f)route.Add(raw[k]);
                }
                route.Add(raw[raw.Count-1]);
                bool active=selected.Contains(id);Color color=RouteColor(id);color.a=active?.78f:.25f;
                for(int k=1;k<route.Count;k++)
                {
                    Vector2 a=SeaPoint(route[k-1]),b=SeaPoint(route[k]);
                    if(active)Line(a,b,new Color(.025f,.07f,.09f,.42f),3);
                    Line(a,b,color,active?1.8f:1.05f);
                    Vector2 delta=b-a;float distance=delta.magnitude;if(distance<1)continue;
                    Vector2 direction=delta/distance,normal=new Vector2(-direction.y,direction.x);
                    for(float d=Mathf.Min(distance*.5f,cell*2);d<distance-3;d+=Mathf.Max(active?65:100,cell*6))
                    {Vector2 p=a+direction*d;Line(p-direction*5+normal*3,p,color,1.6f);Line(p-direction*5-normal*3,p,color,1.6f);}
                }
                Vector2 end=SeaPoint(route[route.Count-1]);
                Outline(new Rect(end.x-3,end.y-3,6,6),color,1.2f);
                if(active)Text(new Rect(end.x+6,end.y-11,23,22),(id+1).ToString(),16,color,true,TextAnchor.MiddleCenter);
            }
        }

        List<Vector4> WholeShipOutline(Ship ship)
        {
            int mask=0;for(int i=0;i<ship.cells.Count;i++)if(battle.HasCannon(ship,i))mask|=1<<i;
            // The flagship shares a hull class with the guard but has different
            // guns. Include actual ranges so the cached outline describes this ship.
            string key=ship.data.type+":"+(ship.data.IsPioneer?1:0)+":"+mask+":"+
                string.Join(",",Enumerable.Range(0,ship.cells.Count).Select(i=>battle.HasCannon(ship,i)?battle.CannonRange(ship,i):0));
            List<Vector4> result;if(rangeOutlines.TryGetValue(key,out result))return result;
            result=new List<Vector4>();var guns=new List<Vector2>();
            for(int i=0;i<ship.cells.Count;i++)if((mask&(1<<i))!=0)
                guns.Add(new Vector2((ship.cells.Count-1)*.5f-i,battle.CannonRange(ship,i)));
            for(int gun=0;gun<guns.Count;gun++)
            {
                Vector2 origin=new Vector2(guns[gun].x,0);float radius=guns[gun].y;
                var edges=new List<Vector2>{origin};
                for(int i=0;i<=60;i++)
                {float angle=(45+i*1.5f)*Mathf.Deg2Rad;edges.Add(origin+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*radius);}
                edges.Add(origin);
                for(int edge=1;edge<edges.Count;edge++)
                {
                    Vector2 a=edges[edge-1],b=edges[edge];int count=Mathf.CeilToInt(Vector2.Distance(a,b)/.10f);
                    Vector2? runStart=null;Vector2 runEnd=Vector2.zero;
                    for(int step=0;step<count;step++)
                    {
                        Vector2 p=Vector2.Lerp(a,b,(float)step/count),q=Vector2.Lerp(a,b,(float)(step+1)/count),mid=(p+q)*.5f;
                        // Suppress all covered edges: only the union's outside contour remains.
                        bool hidden=mid.y<.46f;
                        for(int other=0;other<guns.Count&&!hidden;other++)if(other!=gun)
                        {
                            Vector2 d=mid-new Vector2(guns[other].x,0);
                            hidden=d.y>Mathf.Abs(d.x)+.001f&&d.sqrMagnitude<guns[other].y*guns[other].y-.001f;
                        }
                        if(!hidden){if(!runStart.HasValue)runStart=p;runEnd=q;}
                        else if(runStart.HasValue){result.Add(new Vector4(runStart.Value.x,runStart.Value.y,runEnd.x,runEnd.y));runStart=null;}
                    }
                    if(runStart.HasValue)result.Add(new Vector4(runStart.Value.x,runStart.Value.y,runEnd.x,runEnd.y));
                }
            }
            rangeOutlines[key]=result;return result;
        }
        void DrawGunneryRange(Ship ship,int shipIndex)
        {
            if(ship.Turning||Event.current.type!=EventType.Repaint)return;
            Vector2 forward=Rules.Dirs[ship.heading],center=ship.Center;
            var outline=WholeShipOutline(ship);
            for(int side=0;side<2;side++)
            {
                Vector2 lateral=battle.BroadsideDirection(ship,side);
                Color tint=new Color(Gold.r,Gold.g,Gold.b,.38f);
                foreach(var edge in outline)
                    Line(SeaPoint(center+forward*edge.x+lateral*edge.y),SeaPoint(center+forward*edge.z+lateral*edge.w),tint,1.25f);
            }
        }

        void DrawTacticalMap()
        {
            Rect panel=new Rect(1180,840,388,146);NauticalPanel(panel);
            Text(new Rect(1196,857,142,26),"战术海图",19,Paper,true);
            Text(new Rect(1196,887,143,65),"点击定位\nHome 全景\nF 聚焦舰船",15,Muted);
            Text(new Rect(1196,960,145,20),"P"+Application.version,14,Muted);
            Rect mini=new Rect(1345,846,204,136);Box(mini,Hex("1c3d46"));Outline(mini,LineColor);
            Func<Vector2,Vector2> project=p=>new Vector2(mini.x+p.x/Battle.Width*mini.width,mini.y+p.y/Battle.Height*mini.height);
            foreach(var sand in battle.Shoals)
            {
                Vector2 p=project(sand);
                Box(new Rect(p.x-mini.width/Battle.Width*.5f,p.y-mini.height/Battle.Height*.5f,
                    mini.width/Battle.Width+.15f,mini.height/Battle.Height+.15f),Hex("baa168"));
            }
            foreach(var ship in battle.ships)
            {
                if(!ship.Active)continue;int id=battle.ships.IndexOf(ship);Vector2 p=project(ship.Center);
                Color color=ship.enemy?Red:RouteColor(id);Circle(p,selected.Contains(id)?3.2f:2.3f,color);
            }
            Vector2 a=project(viewCenter-new Vector2(sea.width,sea.height)*.5f/cell),b=project(viewCenter+new Vector2(sea.width,sea.height)*.5f/cell);
            Rect view=Rect.MinMaxRect(Mathf.Clamp(a.x,mini.x,mini.xMax),Mathf.Clamp(a.y,mini.y,mini.yMax),Mathf.Clamp(b.x,mini.x,mini.xMax),Mathf.Clamp(b.y,mini.y,mini.yMax));
            Outline(view,new Color(Paper.r,Paper.g,Paper.b,.7f));
            if(overlay==""&&Event.current.type==EventType.MouseDown&&Event.current.button==0&&mini.Contains(DesignMouse()))
            {
                Vector2 pointer=DesignMouse();viewCenter=new Vector2((pointer.x-mini.x)/mini.width*Battle.Width,(pointer.y-mini.y)/mini.height*Battle.Height);
                ClampView();Event.current.Use();
            }
        }
    }
}
