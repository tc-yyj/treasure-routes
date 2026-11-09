using UnityEngine;
using static TreasureRoutes.NavalArt;

namespace TreasureRoutes
{
    public partial class TreasureGame
    {
        void NauticalPanel(Rect r)
        {
            Box(new Rect(r.x+3,r.y+5,r.width,r.height),new Color(0,0,0,.17f));
            Box(r,Deep);Outline(r,LineColor);
            Box(new Rect(r.x+1,r.y+1,r.width-2,3),new Color(Gold.r,Gold.g,Gold.b,.32f));
            foreach(float x in new[]{r.x+9,r.xMax-9})
            {
                float d=x<r.center.x?1:-1;
                Line(new Vector2(x,r.y+11),new Vector2(x+d*16,r.y+11),new Color(Gold.r,Gold.g,Gold.b,.5f));
                Line(new Vector2(x,r.y+11),new Vector2(x,r.y+20),new Color(Gold.r,Gold.g,Gold.b,.5f));
            }
        }

        bool QuietButton(Rect r,string label)
        {
            bool hover=r.Contains(DesignMouse());
            if(hover)Box(r,Hex("203b40"));
            Text(r,label,17,hover?Paper:Muted,false,TextAnchor.MiddleCenter);
            return GUI.Button(r,"",GUIStyle.none);
        }

        void CommandSection(float y,string label)
        {
            Text(new Rect(1202,y,128,23),label,15,Muted);
            Line(new Vector2(1336,y+10),new Vector2(1544,y+10),LineColor);
        }

        void DrawTurnGlyph(Vector2 p,Color color)
        {
            // A small bent arrow replaces a whole text plate on every vessel.
            Line(p+new Vector2(-4,4),p+new Vector2(-4,-4),color,1.5f);
            Line(p+new Vector2(-4,-4),p+new Vector2(5,-4),color,1.5f);
            Line(p+new Vector2(5,-4),p+new Vector2(2,-7),color,1.5f);
            Line(p+new Vector2(5,-4),p+new Vector2(2,-1),color,1.5f);
        }

        bool ShipEmphasized(int id)
        {
            if(selected.Count==1&&selected[0]==id)return true;
            if(selected.Count==1&&selected[0]>=0&&selected[0]<battle.ships.Count&&battle.ships[selected[0]].targetId==id)return true;
            Vector2 pointer=DesignMouse()-NavalArt.DrawOffset;
            return overlay==""&&Vector2.Distance(pointer,SeaPoint(battle.ships[id].Center))<Mathf.Max(16,cell*.75f);
        }

        void TargetBrackets(Vector2 centre,float width,float height,Color color)
        {
            float arm=7;
            for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)
            {
                Vector2 corner=centre+new Vector2(x*width*.5f,y*height*.5f);
                Line(corner,corner-new Vector2(x*arm,0),color,1.5f);
                Line(corner,corner-new Vector2(0,y*arm),color,1.5f);
            }
        }
    }
}
