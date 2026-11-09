using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static TreasureRoutes.NavalArt;

namespace TreasureRoutes
{
    public partial class TreasureGame
    {
        readonly Dictionary<int, Ship> dockHullPreviews = new Dictionary<int, Ship>();
        int PortCriticalShips { get { return campaign.fleet.Count(ship => ship.Health < .3f); } }

        string PortReadinessText()
        {
            int critical = PortCriticalShips;
            if (critical > 0) return "出战准备：" + critical + "艘重创 · 建议先维修";
            int damaged = campaign.fleet.Count(ship => ship.Health < .999f);
            return damaged > 0 ? "出战准备：" + damaged + "艘受损 · 可在船坞维修"
                : "舰队状态良好 · " + campaign.fleet.Count + " / " + Rules.FleetLimit + " 艘";
        }

        void DrawDockHullThumbnail(Rect rect, int type)
        {
            Ship ship;
            if (!dockHullPreviews.TryGetValue(type, out ship))
            {
                ship = new Ship(new Vessel(type), false, Vector2Int.zero, 0);
                dockHullPreviews[type] = ship;
            }
            Box(rect, Hex("112b32"));
            Line(new Vector2(rect.x + 6, rect.center.y), new Vector2(rect.xMax - 6, rect.center.y),
                new Color(.54f,.7f,.7f,.13f));
            float unit = Mathf.Min(18f, (rect.width - 12) / ship.cells.Count);
            DrawHullDetails(ship, part => rect.center + Vector2.right * ((ship.cells.Count - 1) * .5f - part) * unit,
                unit, Blue, false, true);
        }

        string CaptainTraitTitle(CaptainProfile captain)
        {
            if (captain == null) return "指挥官";
            return captain.trait == CaptainTrait.Speed ? "航速提升"
                : captain.trait == CaptainTrait.Damage ? "炮击伤害"
                : captain.trait == CaptainTrait.Reload ? "装填耗时"
                : captain.trait == CaptainTrait.Health ? "船舱耐久" : "航速 / 炮伤 / 耐久 / 装填";
        }

        void DrawCaptainTraitIcon(Vector2 centre, CaptainTrait trait, float radius, Color ink)
        {
            float stroke = Mathf.Max(1.1f, radius * .15f);
            if (trait == CaptainTrait.Speed)
            {
                for (int i = 0; i < 3; i++)
                {
                    Vector2 a = centre + new Vector2(-radius * .75f, (i - 1) * radius * .6f);
                    Vector2 b = a + Vector2.right * radius * (i == 1 ? 1.65f : 1.25f);
                    Line(a, b, ink, stroke);
                    Line(b - new Vector2(radius * .35f, radius * .27f), b, ink, stroke);
                }
            }
            else if (trait == CaptainTrait.Damage)
            {
                Line(centre + new Vector2(-radius*.8f,radius*.5f), centre + new Vector2(radius*.75f,-radius*.5f), ink, stroke*2.2f);
                Circle(centre + new Vector2(-radius*.45f,radius*.6f), radius*.22f, ink);
                Line(centre + new Vector2(radius*.7f,-radius*.8f), centre + new Vector2(radius*.9f,-radius*.2f), ink, stroke);
            }
            else if (trait == CaptainTrait.Reload)
            {
                for (int i = 0; i < 16; i++)
                {
                    float a = (i * 18f - 110) * Mathf.Deg2Rad, b = ((i+1)*18f-110)*Mathf.Deg2Rad;
                    Line(centre+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius*.8f,
                        centre+new Vector2(Mathf.Cos(b),Mathf.Sin(b))*radius*.8f,ink,stroke);
                }
                Line(centre,centre+Vector2.up*radius*.45f,ink,stroke);
                Line(centre,centre+Vector2.right*radius*.35f,ink,stroke);
                Vector2 arrow=centre+new Vector2(-radius*.78f,radius*.14f);
                Line(arrow,arrow+new Vector2(radius*.45f,-radius*.1f),ink,stroke);
                Line(arrow,arrow+new Vector2(radius*.14f,radius*.4f),ink,stroke);
            }
            else if (trait == CaptainTrait.Health)
            {
                Vector2[] points = { centre+new Vector2(-radius*.75f,-radius*.7f), centre+new Vector2(radius*.75f,-radius*.7f),
                    centre+new Vector2(radius*.62f,radius*.25f), centre+new Vector2(0,radius*.85f), centre+new Vector2(-radius*.62f,radius*.25f) };
                for(int i=0;i<points.Length;i++)Line(points[i],points[(i+1)%points.Length],ink,stroke);
                Line(centre+Vector2.up*radius*.45f,centre+Vector2.down*radius*.4f,ink,stroke);
                Line(centre+Vector2.left*radius*.35f,centre+Vector2.right*radius*.35f,ink,stroke);
            }
            else
            {
                for(int direction=0;direction<4;direction++)
                {
                    Vector2 axis=Rules.Dirs[direction],normal=new Vector2(-axis.y,axis.x);
                    Line(centre+normal*radius*.23f,centre+axis*radius*.9f,ink,stroke);
                    Line(centre+axis*radius*.9f,centre-normal*radius*.23f,ink,stroke);
                }
                Circle(centre,radius*.18f,ink);
            }
        }
    }
}
