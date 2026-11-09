using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace TreasureRoutes
{
    public partial class TreasureGame
    {
        IEnumerator ManualSlotsSmoke(string folder)
        {
            campaignSmokeFolder = Path.GetFullPath(folder); Directory.CreateDirectory(campaignSmokeFolder);
            campaignSmokeChecks.Clear(); smoke = true; campaignSmoke = true;
            string isolated = Path.Combine(campaignSmokeFolder, "isolated-saves", "run-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(isolated); saveFile = Path.Combine(isolated, "campaign-v1.json");
            campaign = Campaign.New(); campaign.tutorialCompleted = true;
            battle = null; navalLab = false; campaignBeforeLab = null; mode = "map"; overlay = "";
            paused = true; sailing = -1; activeOutpost = -1; lastSaveError = ""; checkpoint = null;
            selectedFleet = 0; selected.Clear(); ResetFirstBattleTutorial(); ResetChallengeMap();
            CampaignSmokeCheck(Path.GetFullPath(saveFile).StartsWith(campaignSmokeFolder + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase), "all slot runtime writes stay in a fresh isolated test directory");
            Save(); OpenSaveMenu();
            CampaignSmokeCheck(overlay == "saveMenu" && manualSlotInfos.All(info => !info.exists)
                && automaticSlotInfo.readable && CanWriteManualSave, "port menu presents three empty manual slots and separate automatic progress");
            yield return CampaignSmokeCapture("01-three-empty-slots.png");

            RequestManualSave(1);
            CampaignSmokeCheck(File.Exists(ManualSaveFile) && ManualSaveFile == Path.Combine(isolated, "manual-slot.json"),
                "first manual slot preserves legacy filename and saves through the shared menu action");
            ChallengeRules.MarkCleared(campaign, 0); campaign.gold = 620; campaign.fleet.Add(new Vessel(0));
            RequestManualSave(2);
            ChallengeRules.MarkCleared(campaign, 1); ChallengeRules.MarkCleared(campaign, 2);
            campaign.port = 2; campaign.gold = 830; campaign.fleet[0].stars = 2;
            RequestManualSave(3);
            string slotThreeSnapshot = CampaignSmokeSnapshot(campaign);
            CampaignSmokeCheck(manualSlotInfos.All(info => info.readable)
                && manualSlotInfos[0].details.Contains("200 金") && manualSlotInfos[1].details.Contains("620 金")
                && manualSlotInfos[2].details.Contains("830 金") && manualSlotInfos[2].details.Contains("里斯本")
                && manualSlotInfos[2].details.Contains("3/10") && manualSlotInfos.All(info => !string.IsNullOrEmpty(info.timeLabel)),
                "three rows show their distinct timestamps, ports, gold, fleets and city progress");
            yield return CampaignSmokeCapture("02-three-populated-slots.png");
            string[] paths = Enumerable.Range(1, 3).Select(ManualSavePath).ToArray();
            byte[][] original = paths.Select(File.ReadAllBytes).ToArray();
            byte[] automaticBefore = File.ReadAllBytes(saveFile);
            campaign.gold = 940; RequestManualSave(2);
            CampaignSmokeCheck(overlay == "saveOverwrite" && pendingManualSlot == 2 && pendingSavePath == paths[1]
                && pendingSaveLabel == "手动槽 2" && File.ReadAllBytes(paths[1]).SequenceEqual(original[1]),
                "existing-slot save first confirms the exact slot without changing its bytes");
            yield return CampaignSmokeCapture("03-confirm-overwrite-slot-two.png");
            CancelSaveConfirmation();
            CampaignSmokeCheck(overlay == "saveMenu" && File.ReadAllBytes(paths[1]).SequenceEqual(original[1]),
                "canceling overwrite returns to the slot picker and preserves its previous campaign");
            RequestManualSave(2); ConfirmManualOverwrite();
            CampaignSmokeCheck(overlay == "saveMenu" && ManualSaveSlots.ReadInfo(paths[1]).details.Contains("940 金")
                && File.ReadAllBytes(paths[1] + ".bak").SequenceEqual(original[1])
                && File.ReadAllBytes(paths[0]).SequenceEqual(original[0]) && File.ReadAllBytes(paths[2]).SequenceEqual(original[2])
                && File.ReadAllBytes(saveFile).SequenceEqual(automaticBefore),
                "confirming overwrite changes only slot two and keeps its backup, both other slots and automatic independent");

            CloseSaveMenu(); overlay = ""; BeginOutpostChallenge(0); StartBattle(); paused = true;
            OpenSaveMenu(); original = paths.Select(File.ReadAllBytes).ToArray();
            CampaignSmokeCheck(mode == "battle" && overlay == "saveMenu" && !CanWriteManualSave
                && !WriteManualSave(1) && !WriteManualSave(2) && !WriteManualSave(3)
                && paths.Select((path, index) => File.ReadAllBytes(path).SequenceEqual(original[index])).All(same => same),
                "during combat every save action is blocked while the three-slot picker remains available to load");
            yield return CampaignSmokeCapture("04-combat-read-only-menu.png");
            RequestSlotLoad(2); CancelSaveConfirmation();
            CampaignSmokeCheck(mode == "battle" && overlay == "saveMenu" && battle != null,
                "canceling an in-combat read confirmation returns to the slot picker without changing the battle");
            CloseSaveMenu();
            CampaignSmokeCheck(mode == "battle" && overlay == "", "closing the battle slot picker returns to its original sea view");
            foreach (var ship in battle.ships.Where(ship => !ship.enemy).ToList()) battle.Sink(ship);
            overlay = "defeat"; OpenSaveMenu(); RequestSlotLoad(3);
            CampaignSmokeCheck(overlay == "loadConfirm" && pendingSavePath == paths[2],
                "defeat opens all three slots and can choose slot three rather than forcing legacy slot one");
            yield return CampaignSmokeCapture("05-defeat-load-slot-three.png");
            CancelSaveConfirmation();
            CampaignSmokeCheck(overlay == "defeat" && battle.Defeated,
                "canceling a load confirmation entered from defeat returns to the defeat screen");
            OpenSaveMenu(); CloseSaveMenu();
            CampaignSmokeCheck(overlay == "defeat", "closing the defeat slot picker also returns to defeat");
            automaticBefore = File.ReadAllBytes(saveFile);
            OpenSaveMenu(); RequestSlotLoad(3); ConfirmSlotLoad();
            CampaignSmokeCheck(mode == "map" && overlay == "" && battle == null && campaign.port == 2
                && CampaignSmokeSnapshot(campaign) == slotThreeSnapshot && File.ReadAllBytes(saveFile).SequenceEqual(automaticBefore),
                "loading chosen slot three recovers its exact campaign at port and leaves automatic progress unchanged until the next save action");
            yield return CampaignSmokeCapture("06-restored-slot-three-port.png");
            OpenSaveMenu(); RequestSlotLoad(0); CancelSaveConfirmation();
            CampaignSmokeCheck(overlay == "saveMenu" && campaign.gold == 830,
                "canceling automatic-progress load follows the same picker flow without replacing the current campaign");

            CloseSaveMenu(); overlay = ""; BeginOutpostChallenge(0); StartBattle(); paused = true;
            foreach (var ship in battle.ships.Where(ship => !ship.enemy).ToList()) battle.Sink(ship);
            overlay = "defeat"; File.WriteAllText(paths[2], "{invalid-fixture");
            OpenSaveMenu(); RequestSlotLoad(3); ConfirmSlotLoad();
            CampaignSmokeCheck(overlay == "defeat" && battle.Defeated && notice.StartsWith("读取失败")
                && File.ReadAllText(paths[2]) == "{invalid-fixture", "unreadable selected slot reports failure and returns to defeat without replacing its file or current state");
            OpenSaveMenu(); RequestSlotLoad(1); ConfirmSlotLoad();
            CampaignSmokeCheck(mode == "map" && battle == null && campaign.gold == 200 && campaign.port == 0
                && campaign.fleet.Count == 1, "a different valid slot remains loadable after one slot fails");
            OpenSaveMenu(); yield return CampaignSmokeCapture("07-invalid-slot-remains-visible.png");
            File.WriteAllText(Path.Combine(campaignSmokeFolder, "manual-slots-smoke.txt"),
                "PASS: three manual save slots, independent automatic progress, target-specific overwrite, combat load and defeat cancel/restore use shared game actions.\n"
                + "All campaigns and failure states are explicit isolated fixtures; no user save was opened or changed.\n" + string.Join("\n", campaignSmokeChecks));
            Debug.Log("MANUAL SAVE SLOTS RUNTIME SMOKE PASSED: " + campaignSmokeChecks.Count + " checks");
            Application.Quit();
        }
    }
}
