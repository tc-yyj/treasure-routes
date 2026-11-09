using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static TreasureRoutes.NavalArt;

namespace TreasureRoutes
{
    public partial class TreasureGame
    {
        const int CaptainTavernPageSize = 6;
        int captainPage, captainTavernPage, upgradeFleetIndex = -1;
        bool growthShowMiniMap, captainDragging;
        string pressedCaptainId, returningCaptainId, growthNotice = "";
        Vector2 captainPressPoint, captainPointer, captainSourcePoint, captainReturnFrom, captainReturnTo;
        float captainReturnStarted = -10;

        bool GrowthAtPort { get { return campaign != null && mode == "map" && !navalLab && sailing < 0; } }
        public Rect FleetCardRect(int index) { return new Rect(32 + index * 226, 861, 212, 126); }
        public Rect FleetStarRect(int index) { var r = FleetCardRect(index); return new Rect(r.x + 9, r.y + 28, 100, 24); }
        public Rect FleetUpgradeButtonRect(int index) { var r = FleetCardRect(index); return new Rect(r.x + 124, r.y + 30, 78, 23); }
        public Rect FleetCaptainSlotRect(int index) { var r = FleetCardRect(index); return new Rect(r.x + 8, r.y + 84, 196, 35); }
        public Rect CaptainRosterRect() { return new Rect(1180, 837, 388, 150); }
        public Rect CaptainRosterCardRect(int visibleIndex) { return new Rect(1190, 873 + visibleIndex * 44, 368, 40); }
        public Rect CaptainReserveDropRect() { return new Rect(1188, 872, 372, 91); }
        public Rect CaptainTavernCardRect(int visibleIndex) { return new Rect(430 + visibleIndex % 2 * 380, 321 + visibleIndex / 2 * 100, 360, 94); }
        public Rect CaptainTavernRecruitRect(int visibleIndex) { var r = CaptainTavernCardRect(visibleIndex); return new Rect(r.x + 265, r.y + 7, 83, 28); }

        bool CaptainOwned(CaptainProfile captain)
        {
            return captain != null && campaign.recruitedCaptains != null && campaign.recruitedCaptains.Contains(captain.id);
        }

        Color CaptainQualityColor(CaptainProfile captain)
        {
            return captain != null && captain.tier == CaptainTier.Gold ? Gold : Hex("c69fe6");
        }

        string CaptainQualityName(CaptainProfile captain)
        {
            return (captain.tier == CaptainTier.Gold ? "Ⅱ " : "Ⅰ ") + captain.name;
        }

        string CaptainCompactBonus(CaptainProfile captain)
        {
            return captain.isPioneer ? "四项5% · 装填减时" : captain.bonusLabel;
        }

        string CaptainFullBonus(CaptainProfile captain)
        {
            return captain.isPioneer ? "航速+5% · 伤害+5% · 耐久+5% · 装填-5%" : captain.bonusLabel;
        }

        string CaptainAcquisitionSummary()
        {
            return "每城首胜解锁1位，需在当地花" + GrowthRules.RecruitCost + "金招募；开拓者开局加入。";
        }

        List<CaptainProfile> RecruitedCaptainCards()
        {
            return GrowthRules.AllCaptains.Where(p => campaign.recruitedCaptains != null
                && campaign.recruitedCaptains.Contains(p.id)).ToList();
        }

        Vessel FleetGrowthVessel(int index)
        {
            if (index < 0 || index >= campaign.fleet.Count) return null;
            return mode == "battle" && battle != null && index < battle.ships.Count
                ? battle.ships[index].data : campaign.fleet[index];
        }

        void GrowthNotice(string message)
        {
            growthNotice = message;
            if (mode == "battle" && battle != null) battle.message = message; else notice = message;
        }

        public bool TryRecruitCaptain(string id)
        {
            if (!GrowthAtPort || (overlay != "" && overlay != "tavern")) return false;
            var captain = GrowthRules.Captain(id);
            if (captain == null) return false;
            if (CaptainOwned(captain))
            {
                GrowthNotice(captain.name + "已经加入舰队。");
                return false;
            }
            if (!GrowthRules.IsCaptainUnlocked(campaign, id))
            {
                GrowthNotice(GrowthRules.UnlockDescription(campaign, id) + "。");
                return false;
            }
            if (!GrowthRules.CanRecruitAtCurrentPort(campaign, id))
            {
                GrowthNotice(captain.isPioneer ? "开拓者随初始舰队加入，无需招募。"
                    : "请前往" + World.Ports[captain.unlockPort].name + "，在当地酒馆招募" + captain.name + "。");
                return false;
            }
            if (!campaign.RecruitCaptain(id))
            {
                GrowthNotice(CaptainOwned(captain) ? captain.name + "已经加入舰队。"
                    : "招募需要 " + GrowthRules.RecruitAfterUnlockCost(captain) + " 金币。");
                return false;
            }
            captainPage = RecruitedCaptainCards().FindIndex(p => p.id == id) / 2;
            Save();
            GrowthNotice(captain.name + "已在右侧待命。返回港口画面后，拖到舰船卡上任命。"
                + (string.IsNullOrEmpty(lastSaveError) ? "" : " " + lastSaveError));
            return true;
        }

        public bool TryUpgradeFleetShip(int index)
        {
            if (!GrowthAtPort || (overlay != "" && overlay != "shipUpgrade")
                || index < 0 || index >= campaign.fleet.Count) return false;
            var vessel = campaign.fleet[index];
            int price = GrowthRules.UpgradeCost(vessel);
            if (!campaign.UpgradeShip(index))
            {
                GrowthNotice(vessel.stars >= 3 ? "这艘船已经达到三星。" : "升星需要 " + price + " 金币。");
                return false;
            }
            Save();
            GrowthNotice(vessel.name + "已升至 " + vessel.stars + " 星，保留原有战损比例。"
                + (string.IsNullOrEmpty(lastSaveError) ? "" : " " + lastSaveError));
            return true;
        }

        void OpenCaptainTavern()
        {
            if (!GrowthAtPort || overlay != "") return;
            CancelCaptainDrag(false);
            captainTavernPage = 0;
            growthNotice = CaptainAcquisitionSummary();
            overlay = "tavern";
        }

        void OpenShipUpgrade(int index)
        {
            if (!GrowthAtPort || overlay != "" || index < 0 || index >= campaign.fleet.Count) return;
            CancelCaptainDrag(false);
            upgradeFleetIndex = index;
            selectedFleet = index;
            growthNotice = "升星不修复战损；当前耐久会按原比例换算。";
            overlay = "shipUpgrade";
        }

        bool GrowthSmallButton(Rect rect, string label, bool enabled = true, bool primary = false)
        {
            bool hover = rect.Contains(DesignMouse());
            Box(rect, enabled ? primary ? Gold : hover ? Hex("365557") : Hex("253e42") : Hex("203034"));
            Outline(rect, primary && enabled ? Gold : LineColor);
            Text(rect, label, 14, enabled ? primary ? Deep : Paper : Muted, primary && enabled, TextAnchor.MiddleCenter);
            bool before = GUI.enabled;
            GUI.enabled = before && enabled;
            bool clicked = GUI.Button(rect, "", GUIStyle.none);
            GUI.enabled = before;
            return clicked;
        }

        void DrawGrowthStars(Rect rect, int stars, int fontSize = 23)
        {
            for (int star = 0; star < 3; star++)
                Text(new Rect(rect.x + star * 27, rect.y, 27, rect.height), star < stars ? "★" : "☆",
                    fontSize, star < stars ? Gold : Muted, false, TextAnchor.MiddleCenter);
        }

        void DrawCaptainBadge(Vector2 center, CaptainProfile captain, float radius)
        {
            Color ink = captain == null ? Hex("668d8e") : CaptainQualityColor(captain);
            Circle(center, radius, ink);
            Circle(center, radius - 1.7f, Hex("203b40"));
            if(captain != null)
            {
                DrawCaptainTraitIcon(center,captain.trait,radius*.62f,ink);
                if(captain.tier==CaptainTier.Gold)
                    Line(center+new Vector2(-radius*.35f,radius+.7f),center+new Vector2(radius*.35f,radius+.7f),ink,1.7f);
            }
        }

        void DrawFleetGrowth()
        {
            HandleCaptainInputFromGui();
            bool before = GUI.enabled;
            GUI.enabled = before && overlay == "" && sailing < 0;
            Text(new Rect(32, 839, 1120, 19), "我的舰队  " + campaign.fleet.Count + " / 5    "
                + (GrowthAtPort ? "点击星级升星 · 拖动指挥官到舰船任命或交换 · 拖回右侧卸任"
                    : "1—5选船 · A全选 · 船卡显示命令与左右舷状态"), 14, Muted);
            for (int index = 0; index < 5; index++) DrawFleetGrowthCard(index);
            DrawCaptainRoster();
            GUI.enabled = before;
            DrawCaptainDragGhost();
        }

        void DrawFleetGrowthCard(int index)
        {
            Rect rect = FleetCardRect(index);
            Vessel vessel = FleetGrowthVessel(index);
            bool chosen = mode == "battle" ? selected.Contains(index) : selectedFleet == index;
            bool dropTarget = captainDragging && GrowthAtPort && vessel != null && rect.Contains(captainPointer);
            Box(rect, dropTarget ? Hex("365844") : chosen ? Hex("284448") : Deep);
            Outline(rect, dropTarget || chosen ? Gold : LineColor, dropTarget ? 2 : 1);
            if (vessel == null)
            {
                Text(new Rect(rect.x, rect.y + 35, rect.width, 40), "空余舰位", 17, LineColor, false, TextAnchor.MiddleCenter);
                return;
            }
            if (mode == "battle") { DrawBattleFleetCard(index,rect,vessel); return; }
            Text(new Rect(rect.x + 10, rect.y + 5, rect.width - 20, 23), (index + 1) + "  " + vessel.name, 17, Paper);
            DrawGrowthStars(FleetStarRect(index), vessel.stars);
            if (GrowthSmallButton(FleetUpgradeButtonRect(index), vessel.stars >= 3 ? "已满星" : "升星",
                GrowthAtPort && vessel.stars < 3, GrowthAtPort && vessel.stars < 3)) OpenShipUpgrade(index);
            if (GrowthAtPort && GUI.Button(FleetStarRect(index), "", GUIStyle.none)) OpenShipUpgrade(index);

            bool critical = vessel.Health < .3f;
            Color healthColor = critical ? Red : vessel.Health < .999f ? Gold : Blue;
            string health = (critical ? "需维修 " : "耐久 ")
                + Mathf.CeilToInt(vessel.hp.Sum()) + " / " + Mathf.RoundToInt(vessel.MaxCompartmentHealth * vessel.hp.Length);
            Text(new Rect(rect.x + 10, rect.y + 56, rect.width - 20, 21), health, 15, critical ? Red : Paper, critical);
            Box(new Rect(rect.x + 10, rect.y + 78, rect.width - 20, 3), LineColor);
            Box(new Rect(rect.x + 10, rect.y + 78, (rect.width - 20) * Mathf.Clamp01(vessel.Health), 3), healthColor);
            DrawFleetCaptainSlot(index, vessel, dropTarget);

            // Captain and upgrade controls own their own events. The remaining card
            // still selects a ship, including during battle and when a slot is empty.
            if (overlay == "" && GUI.Button(rect, "", GUIStyle.none))
            {
                selectedFleet = index;
                if (mode == "battle" && battle.ships[index].Active) selected = new List<int> { index };
            }
        }

        void DrawFleetCaptainSlot(int index, Vessel vessel, bool dropTarget)
        {
            Rect slot = FleetCaptainSlotRect(index);
            var captain = string.IsNullOrEmpty(vessel.captainId) ? null : GrowthRules.Captain(vessel.captainId);
            Box(slot, dropTarget ? Hex("3a513d") : Hex("172f35"));
            Outline(slot, dropTarget ? Gold : Hex("345056"));
            if (captain == null)
            {
                Text(new Rect(slot.x + 8, slot.y + 1, slot.width - 16, 18), "指挥官 · 空缺", 14, Muted);
                Text(new Rect(slot.x + 8, slot.y + 18, slot.width - 16, 17), GrowthAtPort ? "从右侧拖入任命" : "返回港口后任命", 13, Muted);
                return;
            }
            DrawCaptainBadge(new Vector2(slot.x + 17, slot.center.y), captain, 12);
            Text(new Rect(slot.x + 35, slot.y, slot.width - 41, 20), CaptainQualityName(captain), 15, CaptainQualityColor(captain),true);
            Text(new Rect(slot.x + 35, slot.y + 18, slot.width - 41, 17), CaptainCompactBonus(captain), 13, Muted);
        }

        void DrawCaptainRoster()
        {
            if (mode == "battle")
            {
                DrawTacticalMap();
                return;
            }
            Rect panel = CaptainRosterRect();
            NauticalPanel(panel);
            Text(new Rect(1192, 842, 180, 24), GrowthAtPort ? "指挥官 / 酒馆" : "指挥官 · 战斗锁定", 17, Paper);
            if (GrowthSmallButton(new Rect(1383, 842, 83, 25), "酒馆招募", GrowthAtPort)) OpenCaptainTavern();
            if (mode == "battle" && GrowthSmallButton(new Rect(1475, 842, 81, 25), "小海图")) growthShowMiniMap = true;

            var captains = RecruitedCaptainCards();
            int pages = Mathf.Max(1, Mathf.CeilToInt(captains.Count / 2f));
            captainPage = Mathf.Clamp(captainPage, 0, pages - 1);
            if (captainDragging && GrowthAtPort && CaptainReserveDropRect().Contains(captainPointer))
            {
                Box(CaptainReserveDropRect(), new Color(.45f, .58f, .29f, .15f));
                Outline(CaptainReserveDropRect(), Gold, 2);
            }
            if (captains.Count == 0)
            {
                Text(new Rect(1195, 883, 356, 30), "首次攻下城市，解锁对应船长。", 15, Muted);
                Text(new Rect(1195, 919, 356, 39), CaptainAcquisitionSummary(), 13, Gold);
            }
            for (int visible = 0; visible < 2; visible++)
            {
                int index = captainPage * 2 + visible;
                if (index >= captains.Count) break;
                CaptainProfile captain = captains[index];
                Rect card = CaptainRosterCardRect(visible);
                Box(card, Hex("1c353b")); Outline(card, Hex("35535a"));
                DrawCaptainBadge(new Vector2(card.x + 19, card.center.y), captain, 13);
                int assigned = campaign.fleet.FindIndex(v => v.captainId == captain.id);
                Text(new Rect(card.x + 39, card.y, 164, 22), CaptainQualityName(captain), 17, CaptainQualityColor(captain),true);
                Text(new Rect(card.x + 188, card.y + 3, card.width - 196, 20), assigned < 0 ? "待命" : "在 " + campaign.fleet[assigned].name,
                    14, assigned < 0 ? Gold : Muted, false, TextAnchor.MiddleRight);
                Text(new Rect(card.x + 39, card.y + 21, card.width - 47, 19), captain.isPioneer
                    ? CaptainCompactBonus(captain) : captain.role + " · " + captain.bonusLabel, 14, Muted);
            }
            Text(new Rect(1192, 966, 239, 18), GrowthAtPort ? "P"+Application.version+" · 拖回此栏卸任" : "P"+Application.version+" · 返回港口后调配", 13, Muted);
            if (GrowthSmallButton(new Rect(1431, 965, 27, 18), "‹", pages > 1)) captainPage = (captainPage + pages - 1) % pages;
            Text(new Rect(1461, 965, 65, 19), (captainPage + 1) + " / " + pages, 14, Muted, false, TextAnchor.MiddleCenter);
            if (GrowthSmallButton(new Rect(1529, 965, 27, 18), "›", pages > 1)) captainPage = (captainPage + 1) % pages;
        }

        void HandleCaptainInputFromGui()
        {
            var original = Event.current;
            var input = new Event(original) { mousePosition = DesignMouse() };
            HandleCaptainInput(input);
            if (input.type == EventType.Used && original.type != EventType.Used) original.Use();
        }

        string CaptainSourceAt(Vector2 pointer, out Vector2 center)
        {
            center = pointer;
            for (int i = 0; i < campaign.fleet.Count; i++)
            {
                if (!FleetCaptainSlotRect(i).Contains(pointer)) continue;
                var vessel = FleetGrowthVessel(i);
                if (vessel == null || string.IsNullOrEmpty(vessel.captainId)) return null;
                center = FleetCaptainSlotRect(i).center;
                return vessel.captainId;
            }
            if (mode == "battle" && growthShowMiniMap) return null;
            var captains = RecruitedCaptainCards();
            for (int visible = 0; visible < 2; visible++)
            {
                int index = captainPage * 2 + visible;
                if (index < captains.Count && CaptainRosterCardRect(visible).Contains(pointer))
                { center = CaptainRosterCardRect(visible).center; return captains[index].id; }
            }
            return null;
        }

        int CaptainDropShip(Vector2 pointer)
        {
            for (int i = 0; i < campaign.fleet.Count; i++) if (FleetCardRect(i).Contains(pointer)) return i;
            return -1;
        }

        // Events supplied by tests or the GUI use the same 1600x1000 design coordinates.
        // No appointment changes until a real drag has ended on a valid drop target.
        public void HandleCaptainInput(Event input)
        {
            if (campaign == null) return;
            if (!GrowthAtPort || overlay != "")
            {
                CancelCaptainDrag(false);
                if (mode == "battle" && overlay == "" && input.type == EventType.MouseDown && input.button == 0)
                {
                    Vector2 center;
                    if (CaptainSourceAt(input.mousePosition, out center) != null)
                        GrowthNotice("战斗中不能调配指挥官；返回港口后可拖动任命。");
                }
                return;
            }
            if (input.type == EventType.ScrollWheel && CaptainRosterRect().Contains(input.mousePosition))
            {
                int pages = Mathf.Max(1, Mathf.CeilToInt(RecruitedCaptainCards().Count / 2f));
                captainPage = Mathf.Clamp(captainPage + (input.delta.y > 0 ? 1 : -1), 0, pages - 1);
                input.Use(); return;
            }
            if (input.type == EventType.MouseDown && input.button == 0)
            {
                Vector2 center;
                string captainId = CaptainSourceAt(input.mousePosition, out center);
                if (string.IsNullOrEmpty(captainId)) return;
                pressedCaptainId = captainId;
                captainPressPoint = captainPointer = input.mousePosition;
                captainSourcePoint = center;
                captainDragging = false;
                returningCaptainId = null;
                input.Use();
            }
            else if (input.type == EventType.MouseDrag && !string.IsNullOrEmpty(pressedCaptainId))
            {
                captainPointer = input.mousePosition;
                if (Vector2.Distance(captainPressPoint, captainPointer) >= 6) captainDragging = true;
                input.Use();
            }
            else if (input.type == EventType.MouseUp && input.button == 0 && !string.IsNullOrEmpty(pressedCaptainId))
            {
                captainPointer = input.mousePosition;
                if (captainDragging) CompleteCaptainDrop();
                else GrowthNotice("按住指挥官卡拖到舰船上任命；拖回右侧栏卸任。");
                pressedCaptainId = null; captainDragging = false;
                input.Use();
            }
        }

        void CompleteCaptainDrop()
        {
            var captain = GrowthRules.Captain(pressedCaptainId);
            if (captain == null) { CancelCaptainDrag(true); return; }
            int ship = CaptainDropShip(captainPointer);
            int previous = campaign.fleet.FindIndex(v => v.captainId == captain.id);
            bool changed = false, valid = false;
            if (ship >= 0)
            {
                valid = ship == previous || (changed = campaign.AssignCaptain(captain.id, ship));
                if (valid)
                {
                    selectedFleet = ship;
                    GrowthNotice(captain.name + "已任命至" + campaign.fleet[ship].name + "。指挥官加成已生效，战损比例保留。");
                }
            }
            else if (CaptainReserveDropRect().Contains(captainPointer))
            {
                valid = previous < 0 || (changed = campaign.UnassignCaptain(captain.id));
                if (valid) GrowthNotice(captain.name + "已回到待命栏，可再次拖到其他舰船。");
            }
            if (changed) Save();
            if (!valid)
            {
                GrowthNotice("这里不能放置指挥官；请拖到已有舰船卡，或右侧待命栏。");
                CancelCaptainDrag(true);
            }
        }

        void CancelCaptainDrag(bool returnToSource)
        {
            if (!returnToSource) returningCaptainId = null;
            if (returnToSource && !string.IsNullOrEmpty(pressedCaptainId))
            {
                returningCaptainId = pressedCaptainId;
                captainReturnFrom = captainPointer;
                captainReturnTo = captainSourcePoint;
                captainReturnStarted = Time.unscaledTime;
            }
            pressedCaptainId = null;
            captainDragging = false;
        }

        void DrawCaptainDragGhost()
        {
            string id = captainDragging ? pressedCaptainId : returningCaptainId;
            if (string.IsNullOrEmpty(id) || overlay != "") return;
            Vector2 pointer = captainPointer;
            if (!captainDragging)
            {
                float progress = (Time.unscaledTime - captainReturnStarted) / .28f;
                if (progress >= 1) { returningCaptainId = null; return; }
                pointer = Vector2.Lerp(captainReturnFrom, captainReturnTo, 1 - Mathf.Pow(1 - progress, 3));
            }
            var captain = GrowthRules.Captain(id);
            if (captain == null) return;
            Rect ghost = new Rect(Mathf.Clamp(pointer.x + 15, 8, 1360), Mathf.Clamp(pointer.y - 23, 8, 941), 225, 48);
            Box(ghost, new Color(.06f, .16f, .18f, .96f)); Outline(ghost, Gold, 1.5f);
            DrawCaptainBadge(new Vector2(ghost.x + 20, ghost.center.y), captain, 14);
            Text(new Rect(ghost.x + 41, ghost.y + 2, 178, 23), CaptainQualityName(captain), 16, CaptainQualityColor(captain));
            Text(new Rect(ghost.x + 41, ghost.y + 25, 178, 20), CaptainCompactBonus(captain), 14, Muted);
        }

        bool DrawGrowthOverlay()
        {
            if (overlay == "tavern") { DrawCaptainTavern(); return true; }
            if (overlay == "shipUpgrade") { DrawShipUpgradePreview(); return true; }
            return false;
        }

        void DrawCaptainTavern()
        {
            Text(new Rect(430, 235, 740, 42), "港口酒馆 · 船长名录", 29, Paper);
            Text(new Rect(430, 284, 236, 26), "紫名Ⅰ · 单项10%", 17, Hex("c69fe6"));
            Text(new Rect(679, 284, 236, 26), "金名Ⅱ · 单项15%", 17, Gold);
            Text(new Rect(928, 284, 242, 26), "开拓者 · 四项5%", 17, Gold);
            int pages = Mathf.Max(1, Mathf.CeilToInt(GrowthRules.AllCaptains.Length / (float)CaptainTavernPageSize));
            captainTavernPage = Mathf.Clamp(captainTavernPage, 0, pages - 1);
            for (int visible = 0; visible < CaptainTavernPageSize; visible++)
            {
                int index = captainTavernPage * CaptainTavernPageSize + visible;
                if (index >= GrowthRules.AllCaptains.Length) break;
                var captain = GrowthRules.AllCaptains[index];
                Rect card = CaptainTavernCardRect(visible);
                bool recruited = CaptainOwned(captain);
                bool unlocked = GrowthRules.IsCaptainUnlocked(campaign, captain.id);
                bool recruitHere = GrowthRules.CanRecruitAtCurrentPort(campaign, captain.id);
                int price = GrowthRules.RecruitAfterUnlockCost(captain);
                Color quality = CaptainQualityColor(captain);
                Box(card, unlocked ? Hex("19343a") : Hex("172d33"));
                Outline(card, recruited ? Hex("68847b") : LineColor);
                Box(new Rect(card.x+1,card.y+1,3,card.height-2),new Color(quality.r,quality.g,quality.b,unlocked?.8f:.38f));
                DrawCaptainBadge(new Vector2(card.x + 21, card.y + 22), captain, 14);
                Text(new Rect(card.x + 44, card.y + 6, 211, 25), CaptainQualityName(captain), 19, quality,true);
                Text(new Rect(card.x + 13, card.y + 39, captain.isPioneer?272:242, 25), CaptainTraitTitle(captain), 16, Paper);
                string bonus = (captain.trait==CaptainTrait.Reload?"−":captain.isPioneer?"":"+")+(captain.Bonus*100).ToString("0")+"%";
                Text(new Rect(card.x + 269, card.y + 34, 78, 33), bonus, 25, quality,true,TextAnchor.MiddleRight);
                // Keep the city visible even after acquisition; legacy owners retain access.
                string source = captain.isPioneer ? "开局加入 · 装填为耗时减少" : recruited ? "解锁城市 · " + World.Ports[captain.unlockPort].name
                    : !unlocked ? "首胜解锁 · " + World.Ports[captain.unlockPort].name
                    : recruitHere ? World.Ports[captain.unlockPort].name + " · 可在当地招募"
                    : "前往" + World.Ports[captain.unlockPort].name + "招募";
                Text(new Rect(card.x + 13, card.y + 70, 334, 22), source, 14, Muted);
                string action = recruited ? "已拥有" : !unlocked ? "待首胜" : !recruitHere ? "异地招募"
                    : campaign.gold<price ? "差"+(price-campaign.gold)+"金" : "招募 " + price;
                if (GrowthSmallButton(CaptainTavernRecruitRect(visible), action,
                    GrowthAtPort && recruitHere && campaign.gold >= price, recruitHere)) TryRecruitCaptain(captain.id);
            }
            int owned = GrowthRules.AllCaptains.Count(CaptainOwned);
            Text(new Rect(430, 624, 480, 22), "已拥有 " + owned + " / " + GrowthRules.AllCaptains.Length + " · 一船一人 · 港口拖动调配", 15, Muted);
            if (GrowthSmallButton(new Rect(946, 621, 65, 27), "上一页", captainTavernPage > 0)) captainTavernPage--;
            Text(new Rect(1020, 623, 74, 23), (captainTavernPage + 1) + " / " + pages, 14, Paper, false, TextAnchor.MiddleCenter);
            if (GrowthSmallButton(new Rect(1103, 621, 65, 27), "下一页", captainTavernPage < pages - 1)) captainTavernPage++;
            Text(new Rect(430, 655, 740, 27), growthNotice, 14, Muted);
            if (Button(new Rect(430, 691, 740, 45), "返回港口 · 调配指挥官", true, true)) overlay = "";
        }

        void DrawShipUpgradePreview()
        {
            if (upgradeFleetIndex < 0 || upgradeFleetIndex >= campaign.fleet.Count)
            {
                Text(new Rect(430, 270, 740, 55), "这艘舰船已不在舰队中。", 24, Paper);
                if (Button(new Rect(430, 691, 740, 45), "返回舰队", true, true)) overlay = "";
                return;
            }
            Vessel vessel = campaign.fleet[upgradeFleetIndex];
            Vessel preview = vessel.Copy();
            preview.stars = Mathf.Min(3, vessel.stars + 1);
            int price = GrowthRules.UpgradeCost(vessel);
            Text(new Rect(430, 239, 740, 42), vessel.name + " · 舰船升星", 29, Paper);
            DrawGrowthStars(new Rect(442, 296, 110, 32), vessel.stars, 27);
            Text(new Rect(569, 296, 96, 32), "升至", 18, Muted, false, TextAnchor.MiddleCenter);
            DrawGrowthStars(new Rect(687, 296, 110, 32), preview.stars, 27);
            Text(new Rect(872, 298, 296, 30), vessel.stars >= 3 ? "已达到三星" : "花费 " + price + " 金 / 金库 " + campaign.gold, 19, Gold);
            DrawUpgradeStat(359, "耐久上限", (vessel.MaxCompartmentHealth * vessel.hp.Length).ToString("0"), (preview.MaxCompartmentHealth * preview.hp.Length).ToString("0"));
            DrawUpgradeStat(405, "航速（格/秒）", vessel.CruiseSpeed.ToString("0.00"), preview.CruiseSpeed.ToString("0.00"));
            DrawUpgradeStat(451, "炮击威力", (vessel.DamageFactor * 100).ToString("0") + "%", (preview.DamageFactor * 100).ToString("0") + "%");
            DrawUpgradeStat(497, "装填秒数（轻 / 重）", ReloadSecondsLabel(vessel), ReloadSecondsLabel(preview));
            Text(new Rect(430, 557, 740, 51), "以上数值已计入船长加成，装填显示实际秒数。\n升星保留战损比例，不会修满耐久；每船最多三星。", 17, Muted);
            Text(new Rect(430, 627, 740, 36), growthNotice, 16, Gold);
            if (Button(new Rect(430, 691, 350, 45), "取消")) overlay = "";
            if (Button(new Rect(800, 691, 370, 45), vessel.stars >= 3 ? "已满星" : "升至 " + preview.stars + " 星 · " + price + " 金",
                GrowthAtPort && vessel.stars < 3 && campaign.gold >= price, true))
            { if (TryUpgradeFleetShip(upgradeFleetIndex)) overlay = ""; }
        }

        void DrawUpgradeStat(float y, string title, string before, string after)
        {
            Box(new Rect(430, y, 740, 38), Hex("19343a"));
            Text(new Rect(443, y + 6, 287, 27), title, 18, Paper);
            Text(new Rect(748, y + 6, 151, 27), before, 18, Muted, false, TextAnchor.MiddleCenter);
            Text(new Rect(912, y + 6, 60, 27), "→", 18, Muted, false, TextAnchor.MiddleCenter);
            Text(new Rect(984, y + 6, 172, 27), after, 18, Gold, false, TextAnchor.MiddleCenter);
        }
        string ReloadSecondsLabel(Vessel vessel)
        {
            string light=(3*vessel.ReloadFactor).ToString("0.0");
            return vessel.hp.Length<3?light+" / —":light+" / "+((vessel.IsPioneer?4:5.5f)*vessel.ReloadFactor).ToString("0.0");
        }
    }
}
