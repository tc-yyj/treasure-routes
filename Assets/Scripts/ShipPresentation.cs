using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static TreasureRoutes.NavalArt;

namespace TreasureRoutes
{
    public partial class TreasureGame
    {
        int inspectedShip=-1;
        readonly List<Rect> shipNameLabels=new List<Rect>();
        void DrawHullDetails(Ship s,Func<int,Vector2> project,float unit,Color faction,bool selectedHull,bool preview=false)
        {
            if(Event.current.type!=EventType.Repaint)return;
            float visualTime=battle!=null?battle.time:0;
            float sinking=s.sunk&&battle!=null?Mathf.Clamp01((visualTime-s.sunkAt)/3.4f):0;
            float alpha=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.4f,1,sinking));
            float hullUnit=unit*(1-sinking*.12f);
            var points=new Vector2[s.cells.Count];for(int k=0;k<points.Length;k++)points[k]=project(k);
            var shape=HullGeometry.Build(points,hullUnit,s.data.type==4,s.data.type);
            if(!preview)DrawHullWater(s,shape,unit,alpha);
            // Shadow uses the same source alpha as the hull; an untextured
            // ribbon would leave rectangular patches behind transparent bows.
            for(int k=s.cells.Count-1;k>=0;k--)
                ShipSection(shape,k,HullDamageState(s.data,k),s.data.type==4,new Color(0,0,0,.18f*alpha),Vector2.down*unit*.055f);
            // Selection is shown by the name, health bar, order line and ship
            // card. A solid ribbon under the sprite leaked past narrow timber
            // edges and through damage holes, looking like rectangular patches.
            // State is read directly from the simulation, including while paused.
            // Impact effects provide the transition: fading two transparent hulls
            // separately made intact decks briefly translucent and froze old art.
            for(int k=s.cells.Count-1;k>=0;k--)
            {
                Vector2 p=shape.SectionCentre(k),forward=shape.SectionForward(k);
                float angle=Mathf.Atan2(forward.y,forward.x)*Mathf.Rad2Deg+90;
                int state=HullDamageState(s.data,k);
                Color tint=ShipWoodTint(s.data.type,state,alpha);
                ShipSection(shape,k,state,s.data.type==4,tint);
                if(s.data.type!=4)DrawClassDeck(s,shape,k,hullUnit,state,alpha);
                if(k==s.cells.Count-1&&state<2)
                {
                    DrawFactionPennant(s,p,forward,hullUnit,alpha,visualTime);
                }
            }
        }

        static Color ShipWoodTint(int type,int state,float alpha)
        {
            if(type==4)return new Color(1,1,1,alpha);
            Color wood=type==0?new Color(.97f,1,.99f):type==1?new Color(.96f,.96f,.95f)
                :type==2?new Color(.79f,.85f,.87f):new Color(.91f,.82f,.77f);
            if(state==1)wood=Color.Lerp(wood,new Color(.71f,.73f,.70f),.18f);
            if(state==2)wood=new Color(.78f,.81f,.78f);
            wood.a=alpha;return wood;
        }

        void DrawClassDeck(Ship ship,HullGeometry shape,int part,float unit,int state,float alpha)
        {
            if(state==2||unit*ScreenScale<9)return;
            Vector2 centre=shape.SectionCentre(part),forward=shape.SectionForward(part);
            Vector2 across=new Vector2(-forward.y,forward.x);
            float beam=unit*.44f*HullGeometry.BeamProfile(ship.data.type,(part+.5f)/ship.cells.Count);
            float wear=state==1?.55f:1;
            Color rail=ship.data.type==2?new Color(.20f,.25f,.24f,.74f*alpha*wear)
                :new Color(.24f,.17f,.10f,.53f*alpha*wear);
            Color trim=ship.data.type==3?new Color(.82f,.65f,.34f,.72f*alpha*wear)
                :new Color(.77f,.69f,.49f,.43f*alpha*wear);
            float railWidth=Mathf.Max(Pixels(.7f),unit*(ship.data.type==2?.048f:.025f));
            if(part>0&&part<ship.cells.Count-1)
                for(int side=-1;side<=1;side+=2)
                {
                    int first=part*HullGeometry.StripsPerSection;
                    for(int k=first;k<first+HullGeometry.StripsPerSection;k++)
                    {
                        Vector2 a=Vector2.Lerp(shape.centres[k],side<0?shape.left[k]:shape.right[k],.70f);
                        Vector2 b=Vector2.Lerp(shape.centres[k+1],side<0?shape.left[k+1]:shape.right[k+1],.70f);
                        Line(a,b,rail,railWidth);
                        if(ship.data.type>=2)Line(a,b,trim,Mathf.Max(Pixels(.5f),unit*.012f));
                    }
                }
            // The source art already contains hatches, ladders and cannon
            // fittings. Extra rectangular hatches obscured those details.
            if(part==ship.cells.Count-1&&ship.data.type==3)
            {
                // Broad, brass-edged quarterdeck makes the five-section hull
                // recognizable without extending beyond its legal cell width.
                Vector2 deck=centre-forward*unit*.12f;
                Line(deck-across*beam*.74f,deck+across*beam*.74f,new Color(.27f,.16f,.12f,.78f*alpha*wear),unit*.26f);
                Line(deck-across*beam*.79f,deck+across*beam*.79f,trim,Mathf.Max(Pixels(.85f),unit*.045f));
                for(int port=-1;port<=1;port++)
                {
                    Vector2 slot=deck+across*beam*.42f*port;
                    Line(slot-forward*unit*.06f,slot+forward*unit*.06f,new Color(.94f,.79f,.43f,.82f*alpha*wear),Mathf.Max(Pixels(.7f),unit*.06f));
                }
            }
        }

        void DrawFactionPennant(Ship ship,Vector2 stern,Vector2 forward,float unit,float alpha,float clock)
        {
            Vector2 across=new Vector2(-forward.y,forward.x);
            Vector2 mast=stern+forward*unit*.12f;
            float length=Mathf.Max(Pixels(4.5f),unit*(ship.data.type==3?.35f:.29f));
            float width=Mathf.Max(Pixels(2.4f),unit*.15f);
            float flutter=Mathf.Sin(clock*5+ship.cells.Count)*width*.13f;
            Vector2 root=mast-across*width*.5f,tip=root-forward*length+across*flutter;
            Color team=ship.surrendered?Paper:ship.enemy?Hex("d78064"):Hex("76c5cb");team.a=alpha*.94f;
            Line(mast-across*width*.8f,mast+across*width*.7f,new Color(.13f,.17f,.17f,.85f*alpha),Mathf.Max(Pixels(.7f),unit*.022f));
            Triangle(root,root+across*width,tip+across*width*.50f,team);
            Line(root,tip+across*width*.50f,new Color(.91f,.87f,.67f,.48f*alpha),Mathf.Max(Pixels(.5f),unit*.01f));
        }

        void DrawHullWater(Ship s,HullGeometry shape,float unit,float alpha)
        {
            if(!s.moving||s.sunk)return;
            Vector2 bow=shape.centres[0],stern=shape.centres[shape.centres.Length-1];
            Vector2 heading=shape.SectionForward(s.cells.Count-1);
            Vector2 across=new Vector2(-heading.y,heading.x);
            // Three short travelling ripples stay close to the stern and cannot
            // be mistaken for navigation paths or incoming cannon fire.
            for(int i=0;i<3;i++)
            {
                // Progress already contains the captain's cruise-speed bonus and
                // the turning half-speed. No render-time or speed-switch clock.
                float phase=Mathf.Repeat(s.progress+i/3f,1);
                Vector2 centre=stern-heading*unit*(.08f+phase*1.25f);
                float spread=unit*(.18f+phase*.25f);
                Color foam=new Color(.69f,.87f,.84f,.16f*(1-phase)*alpha);
                Line(centre-heading*unit*.14f-across*spread,centre+heading*unit*.11f,foam,Mathf.Max(.8f,unit*.025f));
                Line(centre+heading*unit*.11f,centre-heading*unit*.14f+across*spread,foam,Mathf.Max(.8f,unit*.025f));
            }
            Vector2 front=shape.SectionForward(0),normal=new Vector2(-front.y,front.x);
            var nose=bow;
            var bowFoam=new Color(.74f,.89f,.85f,.19f*alpha);
            Line(nose,nose-front*unit*.42f+normal*unit*.35f,bowFoam,Mathf.Max(.8f,unit*.027f));
            Line(nose,nose-front*unit*.42f-normal*unit*.35f,bowFoam,Mathf.Max(.8f,unit*.027f));
        }

        void DrawShipInspection(Ship s,int id)
        {
            if(inspectedShip!=id)inspectedShip=id;
            Rect r=new Rect(1202,177,342,87);Box(r,Hex("172f35"));Outline(r,LineColor);
            float unit=Mathf.Min(62,298f/s.cells.Count);
            // Head at the right: health/cannon buttons below follow the same order.
            Func<int,Vector2> position=k=>new Vector2(r.center.x+(s.cells.Count-1)*unit*.5f-k*unit,r.center.y-4);
            DrawHullDetails(s,position,unit,Blue,false,true);
            Text(new Rect(r.x+7,r.yMax-18,328,17),"船尾                     船体放大检视                     船首",11,Muted,false,TextAnchor.MiddleCenter);
        }

        void DrawBattleGrid()
        {
            if(Event.current.type!=EventType.Repaint)return;
            // Integer world positions are compartment centres; grid boundaries sit at half cells.
            Vector2 minimum=SeaWorld(Vector2.zero),maximum=SeaWorld(sea.size);
            int xMin=Mathf.Clamp(Mathf.FloorToInt(minimum.x-.5f),0,Battle.Width-1),xMax=Mathf.Clamp(Mathf.CeilToInt(maximum.x-.5f),0,Battle.Width-1);
            int yMin=Mathf.Clamp(Mathf.FloorToInt(minimum.y-.5f),0,Battle.Height-1),yMax=Mathf.Clamp(Mathf.CeilToInt(maximum.y-.5f),0,Battle.Height-1);
            float left=Mathf.Max(.5f,minimum.x),right=Mathf.Min(Battle.Width-.5f,maximum.x);
            float top=Mathf.Max(.5f,minimum.y),bottom=Mathf.Min(Battle.Height-.5f,maximum.y);
            float detail=Mathf.InverseLerp(15,29,cell*ScreenScale);
            float minor=ordering?.050f:Mathf.Lerp(0,.029f,detail);
            float major=ordering?.105f:Mathf.Lerp(.042f,.076f,detail);
            for(int x=xMin;x<=xMax;x++)
                if(x%5==0||minor>.001f)
                    Line(SeaPoint(new Vector2(x+.5f,top)),SeaPoint(new Vector2(x+.5f,bottom)),new Color(.65f,.8f,.78f,x%5==0?major:minor));
            for(int y=yMin;y<=yMax;y++)
                if(y%5==0||minor>.001f)
                    Line(SeaPoint(new Vector2(left,y+.5f)),SeaPoint(new Vector2(right,y+.5f)),new Color(.65f,.8f,.78f,y%5==0?major:minor));
        }
        void DrawGridScale()
        {
            float y=sea.height-34;
            Box(new Rect(10,y-29,Mathf.Max(272,cell*5+58),57),new Color(.04f,.11f,.14f,.88f));
            Text(new Rect(20,y-23,300,21),"1小格 = 1舱长度 · 未设定米制",13,Muted);
            Vector2 a=new Vector2(20,y+8),b=a+Vector2.right*cell*5;
            Line(a,b,Paper,1.5f);
            for(int i=0;i<=5;i++){var p=a+Vector2.right*cell*i;Line(p-Vector2.up*4,p+Vector2.up*4,Paper,1.3f);}
            Text(new Rect(b.x+7,b.y-10,80,20),"5格",13,Paper);
        }
    }
}
