using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static TreasureRoutes.NavalArt;

namespace TreasureRoutes
{
    public partial class TreasureGame
    {
        // This crop keeps the source chart's proportions while including Brazil's
        // north-east coast and the Gulf of Guinea. All pins remain image coordinates.
        readonly Rect challengeChartCrop = new Rect(.016f, .035f, .968f, .760f);
        static readonly int[] OutpostDisplayOrder = { 0, 1, 2, 8, 9, 4, 6, 5, 7, 3 };
        static readonly Vector2[] OutpostLabelOffsets = {
            new Vector2(-184,-20), new Vector2(27,-18),
            new Vector2(-184,-44), new Vector2(28,5),
            new Vector2(-83,-59), new Vector2(-30,24),
            new Vector2(36,-34), new Vector2(-114,37),
            new Vector2(-198,-55), new Vector2(30,-18)
        };
        int challengeMapTab;

        void ResetChallengeMap()
        {
            SelectOutpost(Mathf.Clamp(campaign.port, 0, World.Ports.Length - 1));
        }

        void SelectOutpost(int index)
        {
            if (index < 0 || index >= World.Ports.Length) return;
            selectedPort = index;
            selectedRoute = -1;
            challengeMapTab = 0;
            notice = ChallengeRules.CanChallenge(campaign, index)
                ? "每城最多成功通关2次，失败与撤退不耗次数；首胜后可停靠购船、维修，在当地招募船长。"
                : ChallengeRules.RequirementText(campaign, index);
        }

        Vector2 ChallengeMapPoint(Vector2 normalized)
        {
            return new Vector2(map.x + (normalized.x - challengeChartCrop.x) / challengeChartCrop.width * map.width,
                map.y + (normalized.y - challengeChartCrop.y) / challengeChartCrop.height * map.height);
        }

        string OutpostNumber(int index)
        {
            int order = Array.IndexOf(OutpostDisplayOrder, index);
            return ((order < 0 ? index : order) + 1).ToString("00");
        }

        string OutpostRegion(int index)
        {
            if (index == 8) return "南美 · 巴西东北岸";
            if (index == 9) return "西非 · 几内亚湾";
            return index < 4 ? "欧洲港区" : "加勒比海域";
        }

        Color OutpostColor(int index)
        {
            return ChallengeRules.IsCleared(campaign, index) ? Hex("675238")
                : ChallengeRules.IsUnlocked(campaign, index) ? Hex("795123") : Hex("8a7a61");
        }

        string OutpostState(int index)
        {
            int wins = ChallengeRules.WonCount(campaign, index);
            if (wins > 0) return "已胜 " + wins + "/" + ChallengeRules.MaxWins;
            return (ChallengeRules.IsUnlocked(campaign, index) ? "可挑战" : "未解锁") + " · 已胜0/" + ChallengeRules.MaxWins;
        }

        void DrawChallengeMap()
        {
            if (selectedPort < 0 || selectedPort >= World.Ports.Length) ResetChallengeMap();
            int completed = Enumerable.Range(0, World.Ports.Length).Count(i => ChallengeRules.IsCleared(campaign, i));
            Text(new Rect(34, 114, 1115, 25), "据点挑战  " + completed + " / " + World.Ports.Length
                + "    ·    " + (campaign.won ? "已夺回皇家珍宝，可继续挑战各地船队" : "最终目标：击败塞维利亚珍宝船队，带回皇家珍宝"), 16, Gold);

            GUI.DrawTextureWithTexCoords(map, parchment, new Rect(challengeChartCrop.x,
                1 - challengeChartCrop.yMax, challengeChartCrop.width, challengeChartCrop.height));
            Box(map, new Color(.94f, .89f, .76f, .16f));
            Outline(map, Gold);
            DrawChallengeRoutes();

            // Region titles identify playable areas without replacing the original geography.
            ChartRegionLabel(new Rect(435, 415, 278, 51), "大  西  洋", "据点之间可直接出击", 26);
            ChartRegionLabel(new Rect(282, 487, 220, 49), "加 勒 比 海", "集结港与黄金支线", 19);
            ChartRegionLabel(new Rect(943, 264, 182, 49), "欧 洲 港 区", "起航 · 扩编 · 决战", 18);
            ChartRegionLabel(new Rect(907, 529, 207, 48), "西 非", "几内亚湾据点", 19);
            ChartRegionLabel(new Rect(257, 715, 173, 48), "南 美", "巴西东北岸据点", 19);

            // Small ink notes share the chart's paper; they do not sit on a UI card.
            var legend = new Rect(map.x + 18, map.y + 15, 332, 90);
            Color noteInk = Hex("574630");
            ChartPaperVeil(new Rect(legend.x - 4, legend.y - 2, 261, 25), .36f);
            Text(new Rect(legend.x + 4, legend.y, 318, 22), "点击据点查看挑战与船坞", 15, noteInk);
            ChartPaperVeil(new Rect(legend.x - 4, legend.y + 23, 307, 22), .32f);
            ChartStateMark(new Vector2(legend.x + 11, legend.y + 34), true, false, noteInk);
            Text(new Rect(legend.x + 25, legend.y + 22, 82, 24), "可挑战", 13, noteInk);
            ChartStateMark(new Vector2(legend.x + 113, legend.y + 34), true, true, noteInk);
            Text(new Rect(legend.x + 127, legend.y + 22, 82, 24), "已攻克", 13, Hex("9d3428"));
            ChartStateMark(new Vector2(legend.x + 215, legend.y + 34), false, false, noteInk);
            Text(new Rect(legend.x + 229, legend.y + 22, 99, 24), "未解锁", 13, noteInk);
            int next = OutpostDisplayOrder.OrderBy(i => i == 5 || i == 7 ? 1 : 0).FirstOrDefault(i => i < World.Ports.Length
                && ChallengeRules.IsUnlocked(campaign, i) && !ChallengeRules.IsCleared(campaign, i));
            string nextText = completed == World.Ports.Length ? "所有据点均已完成" : "下一步  " + OutpostNumber(next) + " · " + World.Ports[next].name;
            float nextWidth = Mathf.Min(326, Style(16, noteInk).CalcSize(new GUIContent(nextText)).x + 16);
            ChartPaperVeil(new Rect(legend.x - 4, legend.y + 48, nextWidth, 26), .4f);
            Text(new Rect(legend.x + 4, legend.y + 48, 324, 24), nextText, 16, noteInk);
            ChartPaperVeil(new Rect(legend.x - 4, legend.y + 72, 304, 18), .25f);
            Text(new Rect(legend.x + 4, legend.y + 71, 324, 21), "红叉＝已攻克 · 两点记录成功次数", 14, noteInk);

            for (int i = 0; i < World.Ports.Length; i++) DrawOutpostPin(i);

            // The lower-right credit stays clear of the Brazilian pin and its label.
            var credit = new Rect(map.xMax - 422, map.yMax - 30, 410, 23);
            ChartPaperVeil(credit, .36f);
            Text(new Rect(credit.x + 7, credit.y + 2, 399, 21), "Levasseur · 1601 / BnF · 据点与连线为游戏标注", 12, new Color(.31f,.25f,.17f,.82f));

            DrawOutpostPanel();
            Text(new Rect(34, 808, 1110, 29), !string.IsNullOrEmpty(lastSaveError)
                ? "自动保存未完成：原存档已保留。请打开“保存 / 读取”，当前操作仍保留在本次游戏中。"
                : string.IsNullOrEmpty(notice) ? "完成据点解锁后续挑战；先搜取战利品，再安全返航。" : notice, 15, Gold);
        }

        void ChartRegionLabel(Rect rect, string title, string subtitle, int titleSize)
        {
            Color ink = new Color(.36f, .29f, .19f, .78f);
            float width = Style(titleSize, ink).CalcSize(new GUIContent(title)).x;
            ChartPaperVeil(new Rect(rect.center.x - width * .5f - 9, rect.y, width + 18, 29), .18f);
            Text(new Rect(rect.x, rect.y + 1, rect.width, 28), title, titleSize, ink, false, TextAnchor.MiddleCenter);
            Text(new Rect(rect.x, rect.y + 29, rect.width, 17), subtitle, 11,
                new Color(.38f, .31f, .21f, .73f), false, TextAnchor.MiddleCenter);
        }

        void ChartPaperVeil(Rect rect, float opacity)
        {
            // Nested translucent strips feather a small readable patch beneath ink.
            // This preserves the real map texture and avoids rectangular label cards.
            const int layers = 6;
            float alpha = 1 - Mathf.Pow(1 - opacity, 1f / layers);
            for (int i = 0; i < layers; i++)
            {
                float xInset = i * 1.7f, yInset = i * .7f;
                Box(new Rect(rect.x + xInset, rect.y + yInset,
                    Mathf.Max(1, rect.width - xInset * 2), Mathf.Max(1, rect.height - yInset * 2)),
                    new Color(.94f, .88f, .75f, alpha));
            }
        }

        void ChartInkRing(Vector2 center, float radius, Color tint, float width = .9f)
        {
            const int sides = 28;
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2 / sides, b = (i + 1) * Mathf.PI * 2 / sides;
                Line(center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius,
                    center + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * radius, tint, width);
            }
        }

        void ChartStateMark(Vector2 point, bool unlocked, bool cleared, Color tint)
        {
            if (cleared)
            {
                ChartConqueredCross(point, 5, 1.7f);
            }
            else if (unlocked) Circle(point, 2.5f, tint);
            else
            {
                Outline(new Rect(point.x - 3, point.y - 1, 6, 5), tint);
                Line(point + new Vector2(-2, -1), point + new Vector2(-2, -4), tint, .9f);
                Line(point + new Vector2(-2, -4), point + new Vector2(2, -4), tint, .9f);
                Line(point + new Vector2(2, -4), point + new Vector2(2, -1), tint, .9f);
            }
        }

        void ChartConqueredCross(Vector2 point, float radius, float width)
        {
            Color redInk = Hex("9d3428");
            Line(point + new Vector2(-radius, -radius), point + new Vector2(radius, radius), redInk, width);
            Line(point + new Vector2(-radius, radius), point + new Vector2(radius, -radius), redInk, width);
        }

        void DrawChallengeRoutes()
        {
            foreach (var route in World.Routes)
            {
                if (route.a >= World.Ports.Length || route.b >= World.Ports.Length) continue;
                var points = new List<Vector2> { ChallengeMapPoint(World.Ports[route.a].pos) };
                points.AddRange(route.bends.Select(ChallengeMapPoint));
                points.Add(ChallengeMapPoint(World.Ports[route.b].pos));
                bool chosen = route.Connects(selectedPort);
                bool available = ChallengeRules.IsUnlocked(campaign, route.a) && ChallengeRules.IsUnlocked(campaign, route.b);
                Color line = route.risk == 3 ? new Color(.47f, .25f, .16f, chosen ? .76f : .34f)
                    : available ? new Color(.39f, .27f, .15f, chosen ? .76f : .47f)
                    : new Color(.43f, .35f, .25f, chosen ? .5f : .27f);
                // Use the route's verified waypoints directly: curved interpolation
                // would cut across a coast even when every control point is at sea.
                for (int k = 1; k < points.Count; k++) Dashed(points[k - 1], points[k], line, chosen ? 1.55f : .95f);
            }
        }

        void DrawOutpostPin(int index)
        {
            Vector2 point = ChallengeMapPoint(World.Ports[index].pos);
            bool chosen = index == selectedPort, here = index == campaign.port;
            bool cleared = ChallengeRules.IsCleared(campaign, index), unlocked = ChallengeRules.IsUnlocked(campaign, index);
            Color tint = OutpostColor(index);
            float labelWidth = index == 3 ? 213 : index == 6 ? 186 : 176;
            Vector2 offset = index < OutpostLabelOffsets.Length ? OutpostLabelOffsets[index] : new Vector2(24, -18);
            var label = new Rect(point + offset, new Vector2(labelWidth, 48));
            label.x = Mathf.Clamp(label.x, map.x + 10, map.xMax - label.width - 10);
            label.y = Mathf.Clamp(label.y, map.y + 8, map.yMax - label.height - 9);
            Color nameInk = chosen || here ? Hex("3e2919") : unlocked ? Hex("57402a") : Hex("76684f");
            float nameWidth = Mathf.Min(label.width - 26, Style(19, nameInk, chosen || here).CalcSize(new GUIContent(World.Ports[index].name)).x);
            var nameRect = new Rect(label.x + 9, label.y + 2, nameWidth + 3, 25);
            Vector2 leader = new Vector2(Mathf.Clamp(point.x, nameRect.x - 5, nameRect.xMax + 5),
                Mathf.Clamp(point.y, nameRect.y + 6, nameRect.yMax - 3));
            Line(point, leader, new Color(tint.r, tint.g, tint.b, .67f), chosen ? 1.15f : .8f);

            if (cleared)
            {
                // Red crossed ink stamps mean conquered. The permanent text below
                // the port name states the remaining challenge or supply access.
                Circle(point, 15, new Color(.94f, .88f, .75f, .7f));
                ChartInkRing(point, 13, Hex("9d3428"), 1.5f);
                ChartConqueredCross(point, 8.5f, 2.7f);
                if (chosen) ChartInkRing(point, 17, new Color(.61f, .2f, .16f, .6f), 1.1f);
            }
            else
            {
                Circle(point, unlocked ? 14 : 12, unlocked ? Hex("d9bb76") : new Color(.94f, .88f, .75f, .8f));
                ChartInkRing(point, unlocked ? 14 : 12, new Color(tint.r, tint.g, tint.b, unlocked ? 1f : .75f), unlocked ? 1.8f : 1f);
                if (chosen) ChartInkRing(point, 15.5f, new Color(tint.r, tint.g, tint.b, .46f), .8f);
                Text(new Rect(point.x - 16, point.y - 12, 32, 24), OutpostNumber(index), 14, nameInk, unlocked, TextAnchor.MiddleCenter);
            }

            ChartPaperVeil(new Rect(nameRect.x - 7, nameRect.y - 2, nameWidth + 18, 29), chosen || here ? .78f : .66f);
            Text(nameRect, World.Ports[index].name, 19, nameInk, chosen || here);
            // The chart node is the sole conquered cross for this city.
            if (!cleared && !unlocked) ChartStateMark(new Vector2(nameRect.xMax + 9, nameRect.y + 12), false, false, tint);
            if (chosen)
                Line(new Vector2(nameRect.x, nameRect.yMax - 1), new Vector2(nameRect.x + nameWidth, nameRect.yMax - 1), nameInk, 1.25f);
            if (here)
            {
                // A tiny ink pennant and the stop note distinguish the fleet's
                // actual port from the currently inspected challenge.
                Vector2 mast = point + new Vector2(-23, -24);
                Line(mast + new Vector2(0, 27), mast, nameInk, 2f);
                Box(new Rect(mast.x + 1, mast.y + 1, 15, 10), Hex("285a5c"));
                Outline(new Rect(mast.x + 1, mast.y + 1, 15, 10), new Color(.94f,.88f,.75f,.85f));
            }
            if (chosen || here || cleared || unlocked)
            {
                int wins = ChallengeRules.WonCount(campaign, index);
                string state = (here ? "停泊 · " : "") + (cleared ? wins < ChallengeRules.MaxWins ? "可再战" : "可补给" : unlocked ? "可挑战" : "未解锁");
                Color stateInk = cleared ? Hex("913b2a") : nameInk;
                ChartPaperVeil(new Rect(label.x + 4, label.y + 27, label.width - 7, 22), .74f);
                for (int win = 0; win < ChallengeRules.MaxWins; win++)
                {
                    Vector2 dot = new Vector2(label.x + 13 + win * 13, label.y + 38);
                    Circle(dot, 3.5f, win < wins ? Hex("913b2a") : Hex("ebdfbe"));
                    ChartInkRing(dot, 3.5f, Hex("8b6c44"), .8f);
                }
                Text(new Rect(label.x + 38, label.y + 27, label.width - 42, 22), state, 14, stateInk);
            }
            if (!TutorialConsumesPointer(DesignMouse()) && (GUI.Button(new Rect(point.x - 20, point.y - 20, 40, 40), "", GUIStyle.none)
                || GUI.Button(label, "", GUIStyle.none))) SelectOutpost(index);
        }

        void DrawOutpostPanel()
        {
            Rect panel = new Rect(1180, 116, 388, 712);
            NauticalPanel(panel);
            var port = World.Ports[selectedPort];
            Text(new Rect(1202, 133, 342, 24), "据点 " + OutpostNumber(selectedPort) + "  /  " + OutpostRegion(selectedPort), 14, Gold);
            Text(new Rect(1202, 168, 342, 39), port.name, 28, Paper, true);
            Text(new Rect(1202, 214, 342, 23), port.nation + "  ·  " + OutpostState(selectedPort), 16, Muted);
            if (Button(new Rect(1202, 250, 165, 37), "挑战情报", true, challengeMapTab == 0)) challengeMapTab = 0;
            if (Button(new Rect(1379, 250, 165, 37), "港口船坞", ChallengeRules.IsCleared(campaign, selectedPort), challengeMapTab == 1)) challengeMapTab = 1;
            if (challengeMapTab == 0) DrawOutpostChallengeDetails(); else DrawOutpostDock();
        }

        void DrawOutpostChallengeDetails()
        {
            bool unlocked = ChallengeRules.IsUnlocked(campaign, selectedPort);
            bool cleared = ChallengeRules.IsCleared(campaign, selectedPort);
            bool canChallenge = ChallengeRules.CanChallenge(campaign, selectedPort);
            var preview = ChallengeRules.EncounterFor(campaign,selectedPort);
            Text(new Rect(1202, 306, 342, 31), preview.title, 21, Paper);
            Text(new Rect(1202, 350, 342, 42), selectedPort == 3
                ? "击沉旗舰，带回皇家珍宝。\n完成后结束主线航程。"
                : "击败据点船队，搜取战利品。\n带领存活舰船安全返航。", 17, Gold);

            Text(new Rect(1202, 409, 342, 25), "敌方 · " + SeaTerrain.Name(preview.terrain), 15, Blue);
            Text(new Rect(1202, 440, 342, 68), preview.Composition + (preview.escorts.Length == 0 ? " · 无护卫" : ""), 17, Paper);
            Text(new Rect(1202, 514, 342, 25), "船队总载金 " + preview.gold + " 金  ·  沉船每舱 20 金", 14, Gold);
            Text(new Rect(1202, 544, 342, 26), ChallengeRules.Recommended(selectedPort), 16, Blue);
            var captain = GrowthRules.CaptainForPort(selectedPort);
            if (captain != null)
                Text(new Rect(1202, 575, 342, 25), (CaptainOwned(captain) ? "船长已加入：" : cleared ? "当地可招募：" : "首胜解锁：")
                    + CaptainQualityName(captain), 16, CaptainQualityColor(captain));

            var requirement = new Rect(1202, 607, 342, 73);
            Box(requirement, Hex("182e31"));
            Text(new Rect(requirement.x + 10, requirement.y + 9, requirement.width - 20, 56),
                ChallengeRules.RequirementText(campaign, selectedPort)+"\n"+ChallengeRules.VariantLabel(campaign,selectedPort), 15, unlocked ? Muted : Gold);
            Text(new Rect(1202, 681, 342, 19), PortReadinessText(), 14, PortCriticalShips > 0 ? Red : Muted);
            string challengeLabel = !unlocked ? "尚未解锁" : !canChallenge ? "已胜 2/2 · 本城挑战完成"
                : cleared ? "再次挑战 · 已胜 1/2" : "查看战前准备";
            if (Button(new Rect(1202, 700, 342, 51), challengeLabel, canChallenge, true))
                BeginOutpostChallenge(selectedPort);

            if (cleared && selectedPort != campaign.port)
            {
                if (Button(new Rect(1202, 764, 342, 37), "停靠此据点 · 前往船坞")) DockAtCompletedOutpost(selectedPort);
            }
            else if (selectedPort == campaign.port)
            {
                if (Button(new Rect(1202, 764, 342, 37), cleared ? "当前停泊 · 整备舰队" : "首次成功后开放当地船坞", cleared)) challengeMapTab = 1;
            }
            else Text(new Rect(1202, 762, 342, 40), "挑战可直接出击；完成后解锁此处船坞。", 14, Muted);
        }

        void DockAtCompletedOutpost(int index)
        {
            if (!ChallengeRules.IsCleared(campaign, index)) return;
            campaign.port = index;
            selectedPort = index;
            selectedRoute = -1;
            challengeMapTab = 1;
            Save();
            notice = "已停靠" + World.Ports[index].name + "。可购买、维修或回收舰船；停靠不会再次发放战利品。";
        }

        void DrawOutpostDock()
        {
            var port = World.Ports[selectedPort];
            bool here = selectedPort == campaign.port;
            bool servicesOpen = here && ChallengeRules.IsCleared(campaign, selectedPort);
            if (!here && ChallengeRules.IsCleared(campaign, selectedPort))
            {
                if (Button(new Rect(1202, 305, 342, 39), "停靠此据点并开放船坞", true, true)) DockAtCompletedOutpost(selectedPort);
            }
            else Text(new Rect(1202, 303, 342, 40), servicesOpen ? "船坞开放  ·  舰队 " + campaign.fleet.Count + " / " + Rules.FleetLimit + " 艘"
                : "库存预览 · 首次成功后开放购船、维修与招募。", 16, servicesOpen ? Gold : Muted);

            for (int i = 0; i < port.stock.Length; i++)
            {
                int type = port.stock[i];
                float y = 350 + i * 83;
                Rect product = new Rect(1202, y, 342, 78);
                Box(product, Hex("19343a")); Outline(product, Hex("345156"));
                string role=type==0?"快速截击":type==1?"均衡主力":"正面承伤";
                Text(new Rect(1212, y + 4, 210, 23), Rules.Names[type]+" · "+role, 18, Paper, true);
                DrawDockHullThumbnail(new Rect(1210, y + 30, 87, 25), type);
                Text(new Rect(1210, y + 55, 87, 20), Rules.Price[type]+" 金",14,Gold,false,TextAnchor.MiddleCenter);
                Text(new Rect(1308, y + 31, 225, 20), "耐久 "+(Rules.Length[type]*Rules.Health[type]).ToString("0")+"   航速 "+Rules.Speed[type].ToString("0.00")+"格/秒", 15, Paper);
                Text(new Rect(1308, y + 55, 225, 20), type>0?"炮伤18/30 · 射程8/11":"炮伤18 · 射程8", 14, Blue);
                bool available = servicesOpen && campaign.gold >= Rules.Price[type] && campaign.fleet.Count < Rules.FleetLimit;
                string purchase = !servicesOpen ? here ? "待攻克" : "需停靠"
                    : campaign.fleet.Count >= Rules.FleetLimit ? "舰位已满"
                    : campaign.gold < Rules.Price[type] ? "差" + (Rules.Price[type] - campaign.gold) + "金" : "购入";
                if (GrowthSmallButton(new Rect(1432, y + 5, 102, 25), purchase, available, available))
                {
                    if (campaign.Buy(type)) { Save(); notice = Rules.Names[type] + "加入舰队，当前 " + campaign.fleet.Count + " / " + Rules.FleetLimit + " 艘。"; }
                }
            }
            Text(new Rect(1202, 606, 342, 40), "炮值按轻/重排列 · 射程单位：格\n" + (here ? PortReadinessText() : "当前停泊：" + World.Ports[campaign.port].name), 14, PortCriticalShips > 0 ? Gold : Muted);
            string repairLabel = !servicesOpen ? here ? "首胜后开放修理" : "停靠后可修理"
                : campaign.RepairCost == 0 ? "全舰耐久完好"
                : campaign.gold < campaign.RepairCost ? "修复全舰队 · 还差 " + (campaign.RepairCost - campaign.gold) + " 金"
                : "修复全舰队 · " + campaign.RepairCost + " 金";
            if (Button(new Rect(1202, 651, 342, 43), repairLabel,
                servicesOpen && campaign.RepairCost > 0 && campaign.gold >= campaign.RepairCost))
            {
                if (campaign.Repair()) { Save(); notice = "所有受损舱位已修复。"; }
            }
            if (Button(new Rect(1202, 709, 342, 42), "回收选中舰船 · 售价 60%", servicesOpen && campaign.fleet.Count > 1)) overlay = "sell";
            if (GrowthSmallButton(new Rect(1202, 768, 342, 31), "当地酒馆 · 首胜后招募专属船长", servicesOpen)) OpenCaptainTavern();
        }
    }
}
