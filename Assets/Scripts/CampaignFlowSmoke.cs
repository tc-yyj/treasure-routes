using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace TreasureRoutes
{
    public partial class TreasureGame
    {
        bool campaignSmoke;
        string campaignSmokeFolder;
        readonly List<string> campaignSmokeChecks = new List<string>();

        void CampaignSmokeCheck(bool condition, string description)
        {
            if (condition)
            {
                campaignSmokeChecks.Add("PASS: " + description);
                Debug.Log("CAMPAIGN SMOKE PASS: " + description);
                return;
            }
            string context = "mode=" + mode + " overlay=" + overlay + " gold=" + campaign.gold
                + " fleet=" + campaign.fleet.Count + " port=" + campaign.port + " outpost=" + activeOutpost
                + " cleared=" + string.Join(",", campaign.clearedOutposts ?? new List<int>())
                + " saveError=" + lastSaveError;
            if (battle != null)
                context += "\nbattle seconds=" + battle.time + " clear=" + battle.Clear + " defeat=" + battle.Defeated
                    + " shots=" + battle.shotEvents + " hits=" + battle.hitEvents + " held=" + battle.HeldGold
                    + "\n" + string.Join(" | ", battle.ships.Select((ship, index) => index + ":" + ship.data.name
                        + " hp=" + string.Join(",", ship.data.hp) + " head=" + ship.cells[0]
                        + " sunk=" + ship.sunk + " surrendered=" + ship.surrendered + " escaped=" + ship.escaped
                        + " searched=" + ship.searched + " target=" + ship.targetId + " status=" + ship.status));
            string failure = "FAIL: " + description + "\n" + context;
            File.WriteAllText(Path.Combine(campaignSmokeFolder, "campaign-smoke.txt"),
                string.Join("\n", campaignSmokeChecks) + "\n" + failure);
            throw new Exception("CAMPAIGN SMOKE " + failure);
        }

        IEnumerator CampaignSmokeCapture(string name)
        {
            // Let the changed UI state reach an actual rendered frame before capture.
            yield return null;
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(campaignSmokeFolder, name));
            yield return null;
            yield return new WaitForEndOfFrame();
        }

        static string CampaignSmokeSnapshot(Campaign value)
        {
            return JsonUtility.ToJson(value);
        }

        void CampaignSmokeCheckAutosave(string description)
        {
            Campaign saved; string error;
            bool loaded = CampaignSaveStore.TryLoad(saveFile, out saved, out error);
            CampaignSmokeCheck(loaded && string.IsNullOrEmpty(error)
                && CampaignSmokeSnapshot(saved) == CampaignSmokeSnapshot(campaign), description + "; " + error);
        }

        IEnumerator CampaignSmoke(string folder)
        {
            campaignSmoke = true;
            campaignSmokeFolder = Path.GetFullPath(folder);
            Directory.CreateDirectory(campaignSmokeFolder);
            string isolatedFolder = Path.Combine(campaignSmokeFolder, "isolated-saves");
            Directory.CreateDirectory(isolatedFolder);
            saveFile = Path.Combine(isolatedFolder, "campaign-v1.json");
            campaignSmokeChecks.Clear();
            campaign = Campaign.New(); battle = null; navalLab = false; campaignBeforeLab = null;
            mode = "map"; overlay = ""; paused = true; sailing = -1; activeOutpost = -1;
            checkpoint = null; selectedFleet = 0; selected.Clear(); lastSaveError = "";
            ResetChallengeMap();
            CampaignSmokeCheck(Path.GetFullPath(saveFile).StartsWith(campaignSmokeFolder + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase) && ManualSaveFile == Path.Combine(isolatedFolder, "manual-slot.json"),
                "all campaign smoke writes use only the isolated automatic/manual save directory");
            CampaignSmokeCheck(World.Ports.Length == 10 && ChallengeRules.IsUnlocked(campaign, 0)
                && !ChallengeRules.IsUnlocked(campaign, 8) && !ChallengeRules.IsUnlocked(campaign, 9)
                && map.Contains(ChallengeMapPoint(World.Ports[8].pos)) && map.Contains(ChallengeMapPoint(World.Ports[9].pos)),
                "new map includes South America and West Africa, locked before opening challenges");
            yield return CampaignSmokeCapture("01-initial-world-map.png");

            // The opening is a real battle using the exact challenge button actions.
            // Pausing the UI lets this deterministic loop supply its normal Tick steps.
            BeginOutpostChallenge(0);
            CampaignSmokeCheck(activeOutpost == 0 && overlay == "challengeBrief", "opening challenge uses the shared briefing action");
            StartBattle(); paused = true;
            int openingSteps = 0;
            while (!battle.Clear && !battle.Defeated && openingSteps++ < 7200)
            {
                battle.Tick(.05f);
                if (openingSteps % 50 == 0) yield return null;
            }
            var tutorialCargo = battle.ships.First(ship => ship.enemy && ship.data.type == 4);
            CampaignSmokeCheck(battle.Clear && !battle.Defeated && battle.shotEvents > 0 && battle.hitEvents > 0
                && tutorialCargo.surrendered && !tutorialCargo.escaped && ChallengeRules.ObjectiveComplete(battle, 0),
                "single starting ship genuinely intercepts, fires and forces tutorial cargo surrender");
            string openingStatistics = "Opening actual combat: " + battle.time.ToString("F2") + " seconds, "
                + battle.shotEvents + " shots, " + battle.hitEvents + " hits.";
            int openingGold = encounter.gold;
            CampaignSmokeCheck(battle.CollectAllLoot() && tutorialCargo.searched
                && battle.HeldGold == openingGold && campaign.gold == 200,
                "shared bulk search collects surrendered tutorial cargo without premature banking");
            CompleteReturn();
            CampaignSmokeCheck(mode == "map" && campaign.gold == 200 + openingGold && campaign.earned == openingGold
                && ChallengeRules.IsCleared(campaign, 0) && ChallengeRules.IsUnlocked(campaign, 1)
                && campaign.raids == 1 && ChallengeRules.WonCount(campaign,0)==1 && !ChallengeRules.IsCleared(campaign, 1),
                "shared return banks actual loot, completes only outpost zero and unlocks one");
            CampaignSmokeCheckAutosave("tutorial return automatically persists exact gold, damage and progress");
            yield return CampaignSmokeCapture("02-tutorial-return.png");

            overlay = "";
            CampaignSmokeCheck(campaign.Buy(0) && campaign.fleet.Count == 2,
                "earned tutorial gold can purchase a second ship through the normal economy");
            Save();
            CampaignSmokeCheck(WriteManualSave(), "shared manual-save action writes a separate slot");
            overlay="saveMenu";
            yield return CampaignSmokeCapture("11-save-menu.png");
            overlay="";
            string manualSnapshot = CampaignSmokeSnapshot(campaign);
            byte[] manualBytes = File.ReadAllBytes(ManualSaveFile);
            int manualGold = campaign.gold, manualPort = campaign.port;

            // Controlled damage fixture: the outcome actions remain the real UI methods.
            // No victory or cargo capture is fabricated for this retreat scenario.
            BeginOutpostChallenge(1); StartBattle(); paused = true;
            var retreatCarrier = battle.ships.First(ship => !ship.enemy);
            int damagedPart = Array.FindIndex(retreatCarrier.data.hp, hp => hp > 0);
            battle.Damage(retreatCarrier, damagedPart, Mathf.Min(9, retreatCarrier.data.hp[damagedPart] * .5f));
            var lostShip = battle.ships.Where(ship => !ship.enemy).Last();
            for (int part = 0; part < lostShip.data.hp.Length; part++) battle.Damage(lostShip, part, 999);
            retreatCarrier.loot = 45; retreatCarrier.hasTreasure = true;
            float[] retreatHealth = (float[])retreatCarrier.data.hp.Clone();
            string retreatCarrierId = retreatCarrier.data.id;
            int retreatFee = battle.RetreatCost(campaign);
            string lockedCampaign = CampaignSmokeSnapshot(campaign);
            CompleteRetreat();
            CampaignSmokeCheck(mode == "battle" && !battle.RetreatUnlocked && !battle.CanRetreat
                && battle.RetreatSecondsRemaining == 180 && !battle.Settled
                && CampaignSmokeSnapshot(campaign) == lockedCampaign && retreatCarrier.loot == 45 && retreatCarrier.hasTreasure,
                "actual shared retreat action at zero seconds is rejected without changing gold, battle state or carried rewards");
            yield return CampaignSmokeCapture("20-retreat-locked.png");
            overlay = "help";
            yield return CampaignSmokeCapture("22-pioneer-help.png");
            overlay = "";
            // Explicit time fixtures exercise the countdown edge without claiming
            // this controlled damage setup was fought for three real minutes.
            battle.time = 179.9f;
            CompleteRetreat();
            CampaignSmokeCheck(mode == "battle" && !battle.RetreatUnlocked && !battle.CanRetreat
                && battle.RetreatSecondsRemaining == 1 && !battle.Settled
                && CampaignSmokeSnapshot(campaign) == lockedCampaign && retreatCarrier.loot == 45 && retreatCarrier.hasTreasure,
                "179.9-second time fixture keeps shared retreat locked with one second remaining and no side effects");
            yield return CampaignSmokeCapture("21-retreat-one-second.png");
            battle.time = Battle.RetreatUnlockTime;
            CampaignSmokeCheck(battle.RetreatUnlocked && battle.RetreatSecondsRemaining == 0 && battle.CanRetreat,
                "exact 180-second time fixture enables the normal retreat confirmation");
            overlay="retreatConfirm";
            yield return CampaignSmokeCapture("12-retreat-confirm.png");
            CompleteRetreat();
            CampaignSmokeCheck(mode == "map" && campaign.gold == manualGold - retreatFee
                && campaign.fleet.Count == 1 && campaign.fleet[0].id == retreatCarrierId
                && campaign.fleet[0].hp.SequenceEqual(retreatHealth) && campaign.port == manualPort
                && campaign.retreats == 1 && !ChallengeRules.IsCleared(campaign, 1) && ChallengeRules.WonCount(campaign,1)==0
                && battle.ships.All(ship => ship.loot == 0 && !ship.hasTreasure),
                "controlled damage and 180-second time fixture: actual retreat charges twenty percent, loses sunk ship, retains damage and abandons loot");
            CampaignSmokeCheckAutosave("retreat automatically persists its exact loss and surviving ship");
            CampaignSmokeCheck(File.ReadAllBytes(ManualSaveFile).SequenceEqual(manualBytes),
                "retreat autosave leaves the earlier manual slot byte-for-byte unchanged");
            yield return CampaignSmokeCapture("03-retreat-return.png");

            CampaignSmokeCheck(RestoreCampaign(ManualSaveFile)
                && CampaignSmokeSnapshot(campaign) == manualSnapshot && mode == "map" && battle == null,
                "shared restore action exactly recovers the pre-retreat treasury, both ships, damage and cleared outposts");
            yield return CampaignSmokeCapture("04-restored-manual-save.png");

            // Controlled total-loss fixture verifies the normal runtime defeat overlay.
            BeginOutpostChallenge(1); StartBattle(); paused = true;
            var defeatedShipIds = campaign.fleet.Select(ship => ship.id).ToArray();
            foreach (var playerShip in battle.ships.Where(ship => !ship.enemy).ToList())
                for (int part = 0; part < playerShip.data.hp.Length; part++) battle.Damage(playerShip, part, 999);
            int defeatFee = battle.DefeatCost(campaign);
            paused = false;
            yield return null;
            yield return null;
            paused = true;
            CampaignSmokeCheck(battle.Defeated && overlay == "defeat",
                "controlled total-loss fixture reaches the actual Update-driven defeat overlay");
            yield return CampaignSmokeCapture("05-defeat-choice.png");
            CompleteDefeat();
            CampaignSmokeCheck(mode == "map" && campaign.gold == manualGold - defeatFee
                && campaign.fleet.Count == 1 && campaign.fleet[0].type == 0
                && campaign.fleet[0].hp.All(hp => hp == Rules.Health[0] * .5f)
                && !defeatedShipIds.Contains(campaign.fleet[0].id) && campaign.defeats == 1
                && campaign.port == manualPort && ChallengeRules.IsCleared(campaign, 0)
                && !ChallengeRules.IsCleared(campaign, 1) && ChallengeRules.WonCount(campaign,1)==0,
                "actual defeat resolution charges thirty percent and supplies a fresh half-health ranger without new progress");
            CampaignSmokeCheckAutosave("defeat recovery automatically persists a playable campaign");
            yield return CampaignSmokeCapture("06-defeat-recovery.png");

            // Remaining screenshots are explicitly progression/UI fixtures, not played wins.
            overlay = ""; battle = null;
            CampaignSmokeCheck(ChallengeRules.MarkCleared(campaign, 1) && ChallengeRules.MarkCleared(campaign, 2),
                "preview fixture advances cleared progress through the European opening");
            campaign.port = 2; ResetChallengeMap();
            challengeMapTab=1;
            yield return CampaignSmokeCapture("13-port-dock.png");
            CampaignSmokeCheck(ChallengeRules.IsUnlocked(campaign, 8) && ChallengeRules.IsUnlocked(campaign, 9)
                && !ChallengeRules.IsUnlocked(campaign, 3),
                "completion-through-two preview unlocks South American and African branches but keeps the royal finale locked");
            SelectOutpost(8);
            yield return CampaignSmokeCapture("07-unlocked-south-america.png");
            SelectOutpost(9);
            yield return CampaignSmokeCapture("08-unlocked-west-africa.png");
            foreach (int completed in new[] { 8, 9, 4, 6, 5, 7 })
                CampaignSmokeCheck(ChallengeRules.MarkCleared(campaign, completed),
                    "preview fixture marks outpost " + completed + " in valid prerequisite order");
            SelectOutpost(4);
            yield return CampaignSmokeCapture("14-caribbean-routes.png");
            SelectOutpost(1);
            yield return CampaignSmokeCapture("15-europe-routes.png");
            yield return CaptureRouteRegions();
            CampaignSmokeCheck(ChallengeRules.IsUnlocked(campaign, 3) && !ChallengeRules.IsCleared(campaign, 3),
                "both branch preview states unlock the royal final encounter");
            campaign.fleet = new[] { 0, 1, 2, 3, 1 }.Select(type => new Vessel(type)).ToList();
            campaign.gold = 3200; // Visual fleet fixture only; never presented as earned gameplay.
            SelectOutpost(3); BeginOutpostChallenge(3);
            CampaignSmokeCheck(overlay == "challengeBrief" && encounter.boss && encounter.escorts.Length == 4
                && encounter.gold == 1000 && encounter.CargoCount==2, "shared royal briefing displays the six-ship convoy, two merchants and doubled treasure objective");
            yield return CampaignSmokeCapture("09-royal-challenge-preview.png");
            StartBattle(); paused = true; selected = Enumerable.Range(0, 5).ToList();
            var friends = battle.ships.Where(ship => !ship.enemy).ToList();
            var enemies = battle.ships.Where(ship => ship.enemy).ToList();
            var occupied = battle.ships.SelectMany(ship => ship.cells).ToList();
            var expectedCross = new[] { new Vector2Int(26, 20), new Vector2Int(14, 32),
                new Vector2Int(38, 32), new Vector2Int(27, 32), new Vector2Int(26, 44) };
            CampaignSmokeCheck(friends.Count == 5 && enemies.Count == 6
                && expectedCross.All(head => friends.Any(ship => ship.cells[0] == head))
                && friends.Single(ship => ship.data.type == 3).cells[0] == new Vector2Int(27, 32)
                && friends.Single(ship => ship.data.type == 0).cells[0] == new Vector2Int(14, 32)
                && occupied.Count == occupied.Distinct().Count()
                && occupied.All(p => p.x > 0 && p.x < Battle.Width - 1 && p.y > 0 && p.y < Battle.Height - 1)
                && friends.Max(ship => ship.cells.Max(p => p.x)) < enemies.Min(ship => ship.cells.Min(p => p.x)),
                "normal challenge StartBattle places five player ships in the requested cross opposite six enemies, without overlaps or boundary violations");
            yield return CampaignSmokeCapture("10-normal-challenge-five-ship-cross.png");

            string scope = "PASS: campaign runtime acceptance completed.\n" + openingStatistics
                + "\nOpening interception, loot, return, saving and loading used actual shared gameplay actions."
                + "\nRetreat/defeat used controlled damage fixtures with actual outcome actions; retreat countdown screenshots use explicit 0/179.9/180-second time fixtures."
                + "\nLater branch/final-battle previews used labelled progression and fleet fixtures; they are not claimed as played victories."
                + "\nAll automatic/manual save reads and writes stayed under isolated-saves; the user's normal campaign was never loaded.\n\n";
            File.WriteAllText(Path.Combine(campaignSmokeFolder, "campaign-smoke.txt"), scope + string.Join("\n", campaignSmokeChecks));
            Debug.Log("CAMPAIGN RUNTIME SMOKE PASSED: " + campaignSmokeChecks.Count + " checks");
            yield return new WaitForSecondsRealtime(.75f);
            Application.Quit();
        }
    }
}
