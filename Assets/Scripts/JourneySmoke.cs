using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace TreasureRoutes
{
    public partial class TreasureGame
    {
        sealed class JourneyRow
        {
            public int port, winBefore, attempt, startGold, endGold, loot, lost, fleet, repair, buy, upgrade, recruit;
            public float seconds;
            public string result, preparation, policy;
        }
        sealed class JourneyPreparation
        {
            public int repair, buy, upgrade, recruit;
            public readonly List<string> notes = new List<string>();
        }
        readonly List<JourneyRow> journeyRows = new List<JourneyRow>();
        readonly List<string> journeyNotes = new List<string>();
        string journeyFolder;

        void JourneyNote(string message)
        {
            journeyNotes.Add(message);
            Debug.Log("JOURNEY: " + message);
            File.AppendAllText(Path.Combine(journeyFolder, "journey-progress.txt"), message + "\n", Encoding.UTF8);
        }

        bool JourneySave(int slot)
        {
            bool ok = WriteManualSave(slot);
            JourneyNote("手动槽 " + slot + (ok ? " 已保存：" : " 保存失败：") + campaign.gold + " 金，" + campaign.fleet.Count + " 艘，港口 " + World.Ports[campaign.port].name);
            return ok;
        }

        bool JourneyDockForShip(int type)
        {
            if (ChallengeRules.IsCleared(campaign, campaign.port) && World.Ports[campaign.port].stock.Contains(type)) return true;
            int port = Enumerable.Range(0, World.Ports.Length).FirstOrDefault(id => ChallengeRules.IsCleared(campaign, id) && World.Ports[id].stock.Contains(type));
            if (!ChallengeRules.IsCleared(campaign, port) || !World.Ports[port].stock.Contains(type)) return false;
            DockAtCompletedOutpost(port); overlay = ""; return true;
        }

        JourneyPreparation JourneyPrepareFleet()
        {
            var preparation = new JourneyPreparation(); overlay = "";
            if (!ChallengeRules.IsCleared(campaign, campaign.port)) return preparation;
            int repair = campaign.RepairCost;
            if (repair > 0 && campaign.gold >= repair && campaign.Repair())
            { preparation.repair += repair; preparation.notes.Add("维修 " + repair); Save(); }
            const int reserve = 150;
            // A declared purchasing policy: build a mixed fleet through the normal
            // shop, keeping a repair reserve. It never grants ships or edits money.
            while (campaign.fleet.Count < Rules.FleetLimit)
            {
                int type = !campaign.fleet.Any(vessel => vessel.type == 0) ? 0
                    : !campaign.fleet.Any(vessel => vessel.type == 1 && !vessel.IsPioneer) ? 1 : 2;
                if (campaign.gold < Rules.Price[type] + reserve || !JourneyDockForShip(type)) break;
                if (!campaign.Buy(type)) break;
                preparation.buy += Rules.Price[type]; preparation.notes.Add("购买" + Rules.Names[type] + " " + Rules.Price[type]); Save();
            }
            // Gold captains become an optional sink once five hulls are affordable.
            if (campaign.fleet.Count == Rules.FleetLimit)
            {
                foreach (var captain in GrowthRules.AllCaptains.Where(value => !value.isPioneer && value.tier == CaptainTier.Gold))
                {
                    if (campaign.gold < GrowthRules.RecruitCost + reserve || !GrowthRules.IsCaptainUnlocked(campaign, captain.id)
                        || campaign.recruitedCaptains.Contains(captain.id)) continue;
                    int target = campaign.fleet.FindIndex(vessel => string.IsNullOrEmpty(vessel.captainId));
                    if (target < 0) break;
                    DockAtCompletedOutpost(captain.unlockPort); overlay = "";
                    if (!TryRecruitCaptain(captain.id)) continue;
                    if (captain.trait == CaptainTrait.Speed)
                        target = campaign.fleet.FindIndex(vessel => vessel.type == 0 && string.IsNullOrEmpty(vessel.captainId));
                    if (target < 0) target = campaign.fleet.FindIndex(vessel => string.IsNullOrEmpty(vessel.captainId));
                    campaign.AssignCaptain(captain.id, target); Save();
                    preparation.recruit += GrowthRules.RecruitCost; preparation.notes.Add("招募" + captain.name + " " + GrowthRules.RecruitCost);
                }
                var indices = Enumerable.Range(0, campaign.fleet.Count).OrderByDescending(index => campaign.fleet[index].IsPioneer)
                    .ThenByDescending(index => campaign.fleet[index].type).ToArray();
                foreach (int index in indices)
                    while (campaign.fleet[index].stars < 3)
                    {
                        int price = GrowthRules.UpgradeCost(campaign.fleet[index]);
                        if (price <= 0 || campaign.gold < price + reserve || !TryUpgradeFleetShip(index)) break;
                        preparation.upgrade += price; preparation.notes.Add(campaign.fleet[index].name + "升" + campaign.fleet[index].stars + "星 " + price);
                    }
            }
            if (preparation.notes.Count > 0) JourneyNote("港口整备：" + string.Join("；", preparation.notes) + "；余金 " + campaign.gold);
            return preparation;
        }

        void JourneyOrders(int policy)
        {
            var friends = Enumerable.Range(0, battle.ships.Count).Where(index => !battle.ships[index].enemy && battle.ships[index].Fighting).ToArray();
            var guards = Enumerable.Range(0, battle.ships.Count).Where(index => battle.ships[index].enemy && battle.ships[index].Fighting && battle.ships[index].data.type != 4).ToArray();
            var merchants = Enumerable.Range(0, battle.ships.Count).Where(index => battle.ships[index].enemy && battle.ships[index].Fighting && battle.ships[index].data.type == 4).ToArray();
            if (friends.Length == 0) return;
            int interceptor = friends.OrderByDescending(index => battle.ships[index].data.CruiseSpeed).First();
            int guardTarget = guards.OrderBy(index => battle.ships[index].data.hp.Sum()).ThenBy(index => Vector2.Distance(battle.ships[friends[0]].Center, battle.ships[index].Center)).DefaultIfEmpty(-1).First();
            foreach (int index in friends)
            {
                int target = guardTarget;
                if (merchants.Length > 0 && (guards.Length == 0 || policy == 1 && index == interceptor))
                    target = merchants.OrderBy(candidate => Vector2.Distance(battle.ships[index].Center, battle.ships[candidate].Center)).First();
                if (target >= 0 && battle.ships[index].targetId != target) battle.Attack(index, target);
            }
        }

        static string JourneyCsv(string value) { return "\"" + (value ?? "").Replace("\"", "\"\"") + "\""; }
        void JourneyWriteReport(bool complete, string stopReason)
        {
            var csv = new StringBuilder("城市,此前成功次数,本场尝试,战术,开始金币,结束金币,战斗净金币,带回金币,战损艘数,出战艘数,战斗秒数,结果,维修支出,购船支出,升星支出,招募支出,本轮整备\n");
            foreach (var row in journeyRows)
                csv.AppendLine(string.Join(",", new[] { JourneyCsv(World.Ports[row.port].name), row.winBefore.ToString(), row.attempt.ToString(), JourneyCsv(row.policy),
                    row.startGold.ToString(), row.endGold.ToString(), (row.endGold-row.startGold).ToString(), row.loot.ToString(), row.lost.ToString(), row.fleet.ToString(),
                    row.seconds.ToString("F2", System.Globalization.CultureInfo.InvariantCulture), JourneyCsv(row.result), row.repair.ToString(), row.buy.ToString(),
                    row.upgrade.ToString(), row.recruit.ToString(), JourneyCsv(row.preparation) }));
            File.WriteAllText(Path.Combine(journeyFolder, "journey-battles.csv"), csv.ToString(), new UTF8Encoding(true));
            string report = "珍宝航线完整航程自动驾驶验收\n\n" + (complete ? "PASS：真实新档取得皇家珍宝。" : "STOP：本次自动驾驶未完成主线。")
                + "\n" + stopReason + "\n\n范围：全新Campaign；所有金钱、舰船、星级、船长和城市进度均来自正常操作。"
                + "\n路线：普利茅斯→阿姆斯特丹→里斯本→埃尔米纳→伯南布哥→哈瓦那→韦拉克鲁斯→卡塔赫纳→波托韦洛→塞维利亚。"
                + "\n非终城首战和再战各一次，最多19次成功；这是最大合法养成路线，并非最少关卡通关。"
                + "\n固定购船顺序：游骑兵、普通近卫、具装、具装；维修优先，保留150金，满编后再招募金船长和升星。"
                + "\n每场至多两次尝试：先集中攻击弱护卫；失利后读取真实战前槽，改最快船截货。"
                + "\n每次战斗最多900模拟秒、120实时时间秒，整次航程最多20分钟；不会修改数值或补发奖励使测试通过。"
                + "\n模拟使用0.1秒真实Tick，机器人通过攻击指令操船；机器人表现不能代表玩家难度。"
                + "\n测试存档全部位于此验收目录的isolated-saves；正式用户存档没有打开。"
                + "\n\n最终：" + campaign.gold + "金，" + campaign.fleet.Count + "艘，" + campaign.clearedOutposts.Count + "/10城，皇家珍宝=" + campaign.won
                + "，实际战斗尝试=" + journeyRows.Count + "。\n\n" + string.Join("\n", journeyNotes);
            File.WriteAllText(Path.Combine(journeyFolder, "journey-result.txt"), report, Encoding.UTF8);
            File.WriteAllText(Path.Combine(journeyFolder, "journey-final-campaign.json"), JsonUtility.ToJson(campaign, true), Encoding.UTF8);
        }

        IEnumerator JourneySmoke(string folder)
        {
            journeyFolder = Path.GetFullPath(folder); Directory.CreateDirectory(journeyFolder);
            journeyRows.Clear(); journeyNotes.Clear(); File.WriteAllText(Path.Combine(journeyFolder, "journey-progress.txt"), "");
            campaignSmokeFolder = journeyFolder; campaignSmokeChecks.Clear(); smoke = true; campaignSmoke = true;
            string isolated = Path.Combine(journeyFolder, "isolated-saves", "run-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(isolated); saveFile = Path.Combine(isolated, "campaign-v1.json");
            campaign = Campaign.New(); battle = null; navalLab = false; campaignBeforeLab = null; mode = "map"; overlay = "";
            paused = true; sailing = -1; activeOutpost = -1; lastSaveError = ""; checkpoint = null;
            selectedPort = campaign.port; selectedFleet = 0; selected.Clear(); ResetFirstBattleTutorial(); ResetChallengeMap();
            string stopped = ""; bool complete = false;
            var journeyClock = System.Diagnostics.Stopwatch.StartNew();
            Save(); JourneyNote("真实新档开始：" + campaign.gold + "金，" + campaign.fleet.Count + "艘。");
            if (!JourneySave(1)) stopped = "初始手动存档失败。";
            yield return CampaignSmokeCapture("01-genuine-new-campaign.png");
            foreach (int port in new[] { 0, 1, 2, 9, 8, 4, 5, 6, 7, 3 })
            {
                if (stopped != "") break;
                int desiredWins = port == 3 ? 1 : 2;
                while (ChallengeRules.WonCount(campaign, port) < desiredWins && stopped == "")
                {
                    if (journeyClock.Elapsed.TotalMinutes > 20) { stopped = "达到20分钟航程验收时限。"; break; }
                    if (!ChallengeRules.CanChallenge(campaign, port)) { stopped = World.Ports[port].name + "尚未解锁或已满次数。"; break; }
                    var preparation = JourneyPrepareFleet();
                    if (!JourneySave(2)) { stopped = "战前存档失败，停止避免失去可恢复状态。"; break; }
                    if (port == 3)
                    {
                        if (!JourneySave(3)) { stopped = "终战存档失败。"; break; }
                        yield return CampaignSmokeCapture("03-earned-fleet-before-royal-convoy.png");
                    }
                    Campaign savedCheckpoint; string checkpointError;
                    if (!CampaignSaveStore.TryLoad(ManualSavePath(2), out savedCheckpoint, out checkpointError))
                    { stopped = "战前手动槽无法回读：" + checkpointError; break; }
                    // Save normalization may sort city/captain lists. Compare the
                    // restored campaign to the actual saved checkpoint, not the
                    // in-memory insertion order of an otherwise identical journey.
                    string checkpointSnapshot = CampaignSmokeSnapshot(savedCheckpoint);
                    bool succeeded = false;
                    for (int attempt = 0; attempt < 2 && !succeeded; attempt++)
                    {
                        overlay = "";
                        int beforeWins = ChallengeRules.WonCount(campaign, port), beforeGold = campaign.gold, beforeFleet = campaign.fleet.Count;
                        BeginOutpostChallenge(port); StartBattle(); paused = true;
                        if (mode != "battle" || battle == null) { stopped = "正常出战入口未建立战斗。"; break; }
                        JourneyNote("开始 " + World.Ports[port].name + " 第" + (beforeWins + 1) + "胜尝试" + (attempt + 1) + "：" + beforeFleet + "艘，" + beforeGold + "金。");
                        var encounterClock = System.Diagnostics.Stopwatch.StartNew();
                        string battleStop = "";
                        for (int tick = 0; tick < 9000 && !battle.Clear && !battle.Defeated; tick++)
                        {
                            if (tick % 20 == 0) JourneyOrders(attempt);
                            battle.Tick(.1f);
                            if (battle.ships.Any(ship => ship.enemy && ship.data.type == 4 && ship.escaped))
                            { battleStop = "商船已逃离，城市目标无法完成"; break; }
                            if (encounterClock.Elapsed.TotalSeconds > 120 || journeyClock.Elapsed.TotalMinutes > 20)
                            { battleStop = "达到实际运行时限"; break; }
                            if (tick % 25 == 0) yield return null;
                        }
                        int loot = 0;
                        // The royal objective requires treasure aboard a survivor.
                        // Search through the ordinary post-battle action before
                        // evaluating the completion condition, just as a player does.
                        if (battle.CanCollectAllLoot) battle.CollectAllLoot();
                        succeeded = ChallengeRules.ObjectiveComplete(battle, port);
                        float seconds = battle.time;
                        int losses = beforeFleet - battle.ships.Count(ship => !ship.enemy && !ship.sunk);
                        if (succeeded)
                        {
                            if (battle.CanCollectAllLoot) battle.CollectAllLoot();
                            loot = battle.HeldGold; CompleteReturn();
                            succeeded = mode == "map" && ChallengeRules.WonCount(campaign, port) == beforeWins + 1;
                            battleStop = succeeded ? "成功并正常带回战利品" : "目标已完成但正常返航未结算";
                        }
                        else if (battle.Defeated) { battleStop = "舰队全灭"; CompleteDefeat(); }
                        else if (battle.Clear) { battleStop = "清场但城市目标未完成"; CompleteReturn(); }
                        else if (battle.CanRetreat) { if (battleStop == "") battleStop = "达到900模拟秒时限"; CompleteRetreat(); }
                        else if (battleStop == "") battleStop = "运行停止时撤退尚未开放";
                        var row = new JourneyRow { port = port, winBefore = beforeWins, attempt = attempt + 1,
                            startGold = beforeGold, endGold = campaign.gold, loot = loot, lost = losses, fleet = beforeFleet,
                            seconds = seconds, result = battleStop, policy = attempt == 0 ? "护卫优先" : "最快船截货",
                            preparation = attempt == 0 ? string.Join("；", preparation.notes) : "读取同一真实战前槽；未重复整备",
                            repair = attempt == 0 ? preparation.repair : 0, buy = attempt == 0 ? preparation.buy : 0,
                            upgrade = attempt == 0 ? preparation.upgrade : 0, recruit = attempt == 0 ? preparation.recruit : 0 };
                        journeyRows.Add(row);
                        JourneyNote(World.Ports[port].name + "：" + battleStop + "，" + seconds.ToString("F1") + "秒，带回" + loot + "金，损失" + losses + "艘，余金" + campaign.gold + "。");
                        JourneyWriteReport(false, "航程仍在进行。");
                        if (succeeded)
                        {
                            overlay = "";
                            if (beforeWins == 0 && !JourneySave(1)) stopped = "里程碑存档失败。";
                            if (port == 2 && beforeWins == 0) yield return CampaignSmokeCapture("02-earned-european-progress.png");
                            break;
                        }
                        if (attempt == 0 && journeyClock.Elapsed.TotalMinutes <= 20)
                        {
                            if (!RestoreCampaign(ManualSavePath(2)) || CampaignSmokeSnapshot(campaign) != checkpointSnapshot)
                            { stopped = "读取真实战前手动槽失败或恢复内容不一致。"; break; }
                            JourneyNote("正常读取手动槽2，恢复该场战前进度；进行最后一次不同战术尝试。");
                        }
                        else stopped = World.Ports[port].name + "在两次有限尝试内未完成：" + battleStop + "。这是自动驾驶失利，未修改规则补过。";
                    }
                    if (!succeeded && stopped == "") stopped = "战斗未完成，停止推进。";
                }
            }
            complete = campaign.won && ChallengeRules.IsCleared(campaign, 3);
            if (complete) stopped = "通过正常取宝、搜取与返航完成皇家终战。";
            else if (stopped == "") stopped = "流程结束但尚未取得皇家珍宝。";
            JourneyNote(stopped); JourneyWriteReport(complete, stopped);
            yield return CampaignSmokeCapture("99-final-real-campaign-state.png");
            Debug.Log("JOURNEY SMOKE " + (complete ? "PASSED" : "STOPPED") + ": " + stopped);
            Application.Quit(complete ? 0 : 2);
        }
    }
}
