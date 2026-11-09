using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static TreasureRoutes.NavalArt;

namespace TreasureRoutes
{
    public partial class TreasureGame
    {
        Rect? routeReviewRegion;
        string routeReviewTitle;
        Vector2 RouteReviewPoint(Vector2 p)
        {
            Rect crop=routeReviewRegion.Value;
            return new Vector2(map.x+(p.x-crop.x)/crop.width*map.width,map.y+(p.y-crop.y)/crop.height*map.height);
        }
        void DrawRouteReview()
        {
            Rect crop=routeReviewRegion.Value;
            GUI.DrawTextureWithTexCoords(map,parchment,new Rect(crop.x,1-crop.yMax,crop.width,crop.height));
            Text(new Rect(map.x,map.y-29,map.width,24),routeReviewTitle+" · 航路放大核对",18,Gold);
            DrawClip=map;
            foreach(var route in World.Routes)
            {
                var pts=new List<Vector2>{World.Ports[route.a].pos};pts.AddRange(route.bends);pts.Add(World.Ports[route.b].pos);
                for(int i=1;i<pts.Count;i++)Line(RouteReviewPoint(pts[i-1]),RouteReviewPoint(pts[i]),new Color(.27f,.18f,.10f,.86f),2);
            }
            DrawClip=null;
            foreach(var port in World.Ports.Where(p=>crop.Contains(p.pos)))
            {
                var point=RouteReviewPoint(port.pos);Circle(point,4,Red);
                Text(new Rect(point.x+8,point.y-10,150,22),port.name,16,Ink);
            }
            Outline(map,Gold);
        }
        IEnumerator CaptureRouteRegions()
        {
            Rect[] crops={new Rect(.59f,.25f,.23f,.41f),new Rect(.43f,.53f,.20f,.25f),new Rect(.11f,.37f,.22f,.20f),new Rect(.655f,.06f,.15f,.25f)};
            string[] names={"西非海岸","巴西东北岸","加勒比海","欧洲近岸"};
            for(int i=0;i<crops.Length;i++)
            {
                routeReviewRegion=crops[i];routeReviewTitle=names[i];
                yield return CampaignSmokeCapture((16+i).ToString("00")+"-route-coast-"+i+".png");
            }
            routeReviewRegion=null;
        }
    }
}
