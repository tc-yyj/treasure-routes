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
        void GrowthDrag(Vector2 from, Vector2 to)
        {
            HandleCaptainInput(new Event { type = EventType.MouseDown, button = 0, mousePosition = from });
            HandleCaptainInput(new Event { type = EventType.MouseDrag, button = 0, mousePosition = to, delta = to - from });
            HandleCaptainInput(new Event { type = EventType.MouseUp, button = 0, mousePosition = to });
        }

        static bool SameHealthRatios(Vessel vessel, float[] expected)
        {
            return vessel.hp.Length == expected.Length && vessel.hp.Select((hp, part) =>
                Mathf.Abs(hp / vessel.MaxCompartmentHealth - expected[part]) < .0001f).All(value => value);
        }

        IEnumerator GrowthSmoke(string folder)
        {
            campaignSmoke = true;
            campaignSmokeFolder = Path.GetFullPath(folder);
            Directory.CreateDirectory(campaignSmokeFolder);
            string isolated = Path.Combine(campaignSmokeFolder, "isolated-saves");
            Directory.CreateDirectory(isolated);
            saveFile = Path.Combine(isolated, "campaign-v1.json");
            campaignSmokeChecks.Clear();
            campaign = Campaign.New();
            battle = null; mode = "map"; overlay = ""; navalLab = false; campaignBeforeLab = null;
            paused = true; sailing = -1; activeOutpost = -1; selectedPort = 0; selectedFleet = 0;
            checkpoint = null; selected.Clear(); lastSaveError = ""; captainPage = captainTavernPage = 0;
            growthShowMiniMap = false; CancelCaptainDrag(false); ResetChallengeMap();
            CampaignSmokeCheck(Path.GetFullPath(saveFile).StartsWith(campaignSmokeFolder + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase), "growth acceptance saves are isolated from the user's campaign");

            string pioneer = GrowthRules.PioneerCaptainId;
            string drake = GrowthRules.AllCaptains.Single(captain => captain.name == "德雷克").id;
            string zheng = GrowthRules.AllCaptains.Single(captain => captain.name == "郑和").id;
            var flagship = campaign.fleet[0];
            CampaignSmokeCheck(campaign.recruitedCaptains.SequenceEqual(new[] { pioneer }) && flagship.captainId == pioneer
                && Mathf.Abs(flagship.MaxCompartmentHealth - 136.5f) < .001f
                && Mathf.Abs(flagship.CruiseSpeed - 1.05f) < .0001f
                && Mathf.Abs(flagship.DamageFactor - 1.05f) < .0001f
                && Mathf.Abs(flagship.ReloadFactor - .95f) < .0001f,
                "a fresh campaign owns and appoints the gold Pioneer captain with all four five-percent bonuses");
            yield return CampaignSmokeCapture("00-initial-pioneer.png");

            campaign.gold = 6000; // Explicit economy fixture, not earnings from played battles.
            flagship.hp[0] *= .8f;
            string closedPort = CampaignSmokeSnapshot(campaign);
            CampaignSmokeCheck(campaign.fleet.Count < Rules.FleetLimit && campaign.gold >= Rules.Price[0]
                && campaign.RepairCost > 0 && !campaign.Buy(0) && !campaign.Repair() && !TryRecruitCaptain(drake)
                && closedPort == CampaignSmokeSnapshot(campaign),
                "the initial city rejects buying, needed repairs and its captain recruitment before first victory despite sufficient gold");
            challengeMapTab = 1; // Inspect the locked inventory without activating the disabled tab.
            yield return CampaignSmokeCapture("00b-port-services-locked.png");
            OpenCaptainTavern();
            yield return CampaignSmokeCapture("00c-tavern-locked-page-one.png");
            captainTavernPage = 1;
            yield return CampaignSmokeCapture("00d-tavern-locked-page-two.png");
            overlay = "";

            // City progress below is an explicit UI fixture. CampaignFlowSmoke covers played victories.
            CampaignSmokeCheck(ChallengeRules.RecordVictory(campaign, 0) && ChallengeRules.WonCount(campaign, 0) == 1
                && GrowthRules.CanRecruitAtCurrentPort(campaign, drake),
                "the explicit first-victory fixture opens its local captain and records exactly one success");
            int goldBefore = campaign.gold, repairPrice = campaign.RepairCost;
            CampaignSmokeCheck(campaign.Buy(0) && campaign.Repair()
                && campaign.gold == goldBefore - Rules.Price[0] - repairPrice
                && Mathf.Abs(flagship.hp[0] - flagship.MaxCompartmentHealth) < .001f,
                "the first-cleared local dock permits an actual purchase and repair at their displayed costs");
            Save(); challengeMapTab = 1;
            yield return CampaignSmokeCapture("00e-port-services-open.png");
            foreach (int type in new[] { 1, 2, 0 }) campaign.fleet.Add(new Vessel(type)); // Complete the five-card UI fixture.
            ResetChallengeMap();
            yield return CampaignSmokeCapture("01-zero-stars.png");

            flagship.hp[0] *= .5f; flagship.hp[1] = 0;
            float[] flagshipRatios = { .5f, 0f, 1f };
            OpenShipUpgrade(0);
            yield return CampaignSmokeCapture("01b-upgrade-preview.png");
            overlay = "";
            goldBefore = campaign.gold;
            CampaignSmokeCheck(TryUpgradeFleetShip(0) && TryUpgradeFleetShip(0) && TryUpgradeFleetShip(0)
                && flagship.stars == 3 && campaign.gold == goldBefore - 160 - 240 - 360
                && Mathf.Abs(flagship.MaxCompartmentHealth - 175.5f) < .001f && SameHealthRatios(flagship, flagshipRatios),
                "shared port upgrade action purchases exactly three stars and preserves each damaged compartment ratio");
            string fullyUpgraded = CampaignSmokeSnapshot(campaign);
            CampaignSmokeCheck(!TryUpgradeFleetShip(0) && fullyUpgraded == CampaignSmokeSnapshot(campaign),
                "the shared upgrade action rejects a fourth star without charging gold or changing the ship");
            CampaignSmokeCheck(TryUpgradeFleetShip(2) && TryUpgradeFleetShip(3) && TryUpgradeFleetShip(3),
                "different ship cards may retain independent one-, two- and three-star levels");
            yield return CampaignSmokeCapture("02-three-star-fleet.png");

            OpenCaptainTavern();
            goldBefore = campaign.gold;
            CampaignSmokeCheck(TryRecruitCaptain(drake) && campaign.gold == goldBefore - GrowthRules.RecruitCost
                && campaign.recruitedCaptains.Count == 2 && GrowthRules.Captain(drake).tier == CaptainTier.Purple,
                "the shared tavern action recruits a purple captain only at its first-cleared city for 250 gold");
            yield return CampaignSmokeCapture("03a-tavern-purple-local.png");
            overlay = "";
            foreach (int city in new[] { 1, 2, 9 })
                CampaignSmokeCheck(ChallengeRules.RecordVictory(campaign, city), "explicit first-victory UI fixture for city " + city);
            string remoteRecruit = CampaignSmokeSnapshot(campaign);
            CampaignSmokeCheck(GrowthRules.IsCaptainUnlocked(campaign, zheng) && !TryRecruitCaptain(zheng)
                && remoteRecruit == CampaignSmokeSnapshot(campaign),
                "a cleared but remote city captain cannot be recruited from the current port");
            OpenCaptainTavern(); captainTavernPage = 1;
            yield return CampaignSmokeCapture("03b-tavern-other-city.png");
            overlay = ""; DockAtCompletedOutpost(9); OpenCaptainTavern(); captainTavernPage = 1;
            goldBefore = campaign.gold;
            CampaignSmokeCheck(TryRecruitCaptain(zheng) && campaign.gold == goldBefore - GrowthRules.RecruitCost
                && campaign.recruitedCaptains.Count == 3 && GrowthRules.Captain(zheng).tier == CaptainTier.Gold,
                "docking at the captain's cleared home city permits the gold-tier recruitment for 250 gold");
            CampaignSmokeCheck(!TryRecruitCaptain(zheng) && campaign.recruitedCaptains.Count == 3,
                "a captain cannot be recruited twice");
            yield return CampaignSmokeCapture("03-tavern.png");
            overlay = "";
            yield return CampaignSmokeCapture("04-commanders-beside-fleet.png");

            Vector2 from = CaptainRosterCardRect(0).center;
            Vector2 to = FleetCaptainSlotRect(0).center;
            HandleCaptainInput(new Event { type = EventType.MouseDown, button = 0, mousePosition = from });
            HandleCaptainInput(new Event { type = EventType.MouseDrag, button = 0, mousePosition = to, delta = to - from });
            yield return CampaignSmokeCapture("05-captain-drag-preview.png");
            HandleCaptainInput(new Event { type = EventType.MouseUp, button = 0, mousePosition = to });
            CampaignSmokeCheck(flagship.captainId == drake && Mathf.Abs(flagship.CruiseSpeed - 1.1f) < .0001f
                && campaign.recruitedCaptains.Contains(pioneer) && campaign.fleet.All(vessel => vessel.captainId != pioneer)
                && SameHealthRatios(flagship, flagshipRatios),
                "actual pointer handler appoints the purple speed captain, releases Pioneer to reserve and preserves existing damage");

            campaign.fleet[1].hp[0] *= .5f;
            GrowthDrag(CaptainRosterCardRect(1).center, FleetCaptainSlotRect(1).center);
            CampaignSmokeCheck(campaign.fleet[1].captainId == zheng
                && Mathf.Abs(campaign.fleet[1].MaxCompartmentHealth - 57.5f) < .001f
                && SameHealthRatios(campaign.fleet[1], new[] { .5f, 1f }),
                "a gold health captain applies fifteen percent without repairing existing damage");
            GrowthDrag(FleetCaptainSlotRect(0).center, FleetCaptainSlotRect(1).center);
            CampaignSmokeCheck(flagship.captainId == zheng && campaign.fleet[1].captainId == drake
                && Mathf.Abs(flagship.MaxCompartmentHealth - 188.5f) < .001f
                && SameHealthRatios(flagship, flagshipRatios)
                && SameHealthRatios(campaign.fleet[1], new[] { .5f, 1f }),
                "dragging between occupied ship slots swaps commanders and preserves both hull damage ratios");
            captainPage = 1;
            GrowthDrag(CaptainRosterCardRect(0).center, FleetCaptainSlotRect(2).center);
            CampaignSmokeCheck(campaign.fleet[2].captainId == pioneer
                && Mathf.Abs(campaign.fleet[2].MaxCompartmentHealth - 69f) < .001f,
                "the second roster page can drag the waiting Pioneer captain onto another ship");
            captainPage = 0;
            yield return CampaignSmokeCapture("06-captains-swapped.png");
            yield return CampaignSmokeCapture("06b-purple-gold-pioneer-together.png");

            GrowthDrag(FleetCaptainSlotRect(0).center, CaptainRosterRect().center);
            CampaignSmokeCheck(string.IsNullOrEmpty(flagship.captainId)
                && campaign.recruitedCaptains.Contains(zheng) && SameHealthRatios(flagship, flagshipRatios),
                "dragging a commander back to the roster removes its assignment but keeps its recruitment and ship damage");
            string beforeInvalid = CampaignSmokeSnapshot(campaign);
            GrowthDrag(FleetCaptainSlotRect(1).center, new Vector2(-30, -30));
            CampaignSmokeCheck(beforeInvalid == CampaignSmokeSnapshot(campaign),
                "a drop outside the command area cancels without silently dismissing a captain");
            GrowthDrag(FleetCaptainSlotRect(1).center, FleetCaptainSlotRect(1).center);
            CampaignSmokeCheck(beforeInvalid == CampaignSmokeSnapshot(campaign),
                "dropping a captain onto its current ship does not change data or gold");
            GrowthDrag(CaptainRosterCardRect(1).center, FleetCaptainSlotRect(0).center);
            CampaignSmokeCheck(flagship.captainId == zheng, "an owned waiting captain can be reassigned without another recruitment fee");
            CampaignSmokeCheckAutosave("drag and upgrade actions save their actual roster, assignments, stars and damage");

            DockAtCompletedOutpost(0);
            CampaignSmokeCheck(ChallengeRules.RecordVictory(campaign, 0) && ChallengeRules.WonCount(campaign, 0) == 2
                && !ChallengeRules.CanChallenge(campaign, 0),
                "the explicit second-victory fixture caps a city at two successful clearances");
            SelectOutpost(0); Save();
            string cappedCity = CampaignSmokeSnapshot(campaign);
            BeginOutpostChallenge(0);
            CampaignSmokeCheck(mode == "map" && overlay == "" && activeOutpost == -1 && battle == null
                && cappedCity == CampaignSmokeSnapshot(campaign),
                "the real challenge entry refuses a third city victory attempt without starting a briefing or mutating progress");
            yield return CampaignSmokeCapture("11-city-two-wins.png");
            activeOutpost = 0; encounter = ChallengeRules.EncounterFor(0); overlay = "challengeBrief";
            StartBattle();
            CampaignSmokeCheck(mode == "map" && overlay == "" && battle == null
                && cappedCity == CampaignSmokeSnapshot(campaign),
                "a stale briefing cannot bypass the battle-start guard for a city already won twice");
            activeOutpost = -1;
            DockAtCompletedOutpost(0);
            CampaignSmokeCheck(campaign.port == 0 && challengeMapTab == 1 && campaign.RepairCost > 0
                && ChallengeRules.IsCleared(campaign, 0) && ChallengeRules.WonCount(campaign, 0) == 2,
                "a capped city still permits docking and exposes repairs for the existing damaged fleet");
            yield return CampaignSmokeCapture("12-capped-city-dock.png");
            CampaignSmokeCheck(WriteManualSave(), "manual save accepts the grown fleet and recruited captains");
            string saved = CampaignSmokeSnapshot(campaign);
            campaign.UnassignCaptain(drake);
            CampaignSmokeCheck(RestoreCampaign(ManualSaveFile) && CampaignSmokeSnapshot(campaign) == saved
                && ChallengeRules.WonCount(campaign, 0) == 2 && !ChallengeRules.CanChallenge(campaign, 0),
                "restoring the manual save exactly restores assignments, star levels and the two-win city cap");
            yield return CampaignSmokeCapture("07-restored-growth.png");

            BeginOutpostChallenge(1); StartBattle(); paused = true;
            string locked = CampaignSmokeSnapshot(campaign);
            GrowthDrag(FleetCaptainSlotRect(0).center, FleetCaptainSlotRect(1).center);
            string unrecruited = GrowthRules.AllCaptains.First(captain => !campaign.recruitedCaptains.Contains(captain.id)).id;
            CampaignSmokeCheck(!TryRecruitCaptain(unrecruited) && !TryUpgradeFleetShip(4)
                && locked == CampaignSmokeSnapshot(campaign)
                && battle.ships[0].data.stars == 3 && battle.ships[0].data.captainId == zheng,
                "battle displays copied growth but rejects captain dragging, recruiting and star purchases");
            yield return CampaignSmokeCapture("08-battle-stars-commanders.png");
            growthShowMiniMap = true;
            yield return CampaignSmokeCapture("08b-battle-minimap.png");
            growthShowMiniMap = false;
            foreach (var ship in battle.ships) { ship.autoFire = false; ship.Stop(); ship.targetId = -1; }
            var cargo = battle.ships.Single(ship => ship.data.type == 4);
            Vector2 initialCargo = cargo.Center;
            for (int tick = 0; tick < 280; tick++) battle.Tick(.05f);
            CampaignSmokeCheck(!cargo.escaped && !cargo.surrendered && !battle.RetreatUnlocked
                && Vector2.Distance(cargo.Center, initialCargo) > 1,
                "the deployed merchant actually cruises before retreat unlock instead of remaining a stationary target");
            yield return CampaignSmokeCapture("09-merchant-patrol.png");
            overlay = "help";
            yield return CampaignSmokeCapture("10-growth-help.png");
            File.WriteAllText(Path.Combine(campaignSmokeFolder, "growth-smoke.txt"),
                "PASS: P0.11 growth UI acceptance; " + campaignSmokeChecks.Count + " checks.\n"
                + "Gold, additional fleet ships and city victories were explicit UI fixtures; these are not played-battle results. "
                + "Dock purchase/repair and recruitment/upgrade used real actions; "
                + "assignment, swap, removal and invalid drops used the real captain pointer handler.\n"
                + "All save reads/writes used isolated-saves. The user's current campaign was not loaded.\n"
                + string.Join("\n", campaignSmokeChecks));
            Debug.Log("GROWTH RUNTIME SMOKE PASSED: " + campaignSmokeChecks.Count + " checks");
            yield return new WaitForSecondsRealtime(.5f); Application.Quit();
        }
    }
}
