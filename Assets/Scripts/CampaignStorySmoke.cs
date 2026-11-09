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
        string storySmokeFolder;
        readonly List<string> storySmokeChecks = new List<string>();

        void StorySmokeCheck(bool passed, string description)
        {
            string entry = (passed ? "PASS: " : "FAIL: ") + description;
            storySmokeChecks.Add(entry);
            Debug.Log("STORY SMOKE " + entry);
            if (passed) return;
            File.WriteAllText(Path.Combine(storySmokeFolder, "story-smoke.txt"),
                string.Join("\n", storySmokeChecks) + "\nmode=" + mode + " overlay=" + overlay
                + " title=" + showTitleScreen + " continue=" + hasContinueGame
                + " won=" + campaign.won + " gold=" + campaign.gold
                + (battle == null ? "" : " clear=" + battle.Clear + " defeated=" + battle.Defeated
                    + " settled=" + battle.Settled + " held=" + battle.HeldGold));
            throw new Exception("CAMPAIGN STORY SMOKE " + entry);
        }

        IEnumerator StorySmokeCapture(string file)
        {
            yield return null;
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(storySmokeFolder, file));
            yield return null;
            yield return new WaitForEndOfFrame();
            storySmokeChecks.Add("CAPTURE: " + file);
        }

        void StorySmokeBattleFixture(bool royal)
        {
            // These are explicitly labelled branch fixtures, not a played route.
            // Progress opens the final port, but won is never assigned: only the
            // real loot and settlement APIs can award the campaign ending.
            campaign = Campaign.New(); campaign.tutorialCompleted = true; campaign.gold = 2000;
            campaign.fleet = new[] { 1, 0, 2, 2, 1 }.Select(type => new Vessel(type)).ToList();
            foreach (int port in new[] { 0, 1, 2, 8, 9, 4, 6 }) ChallengeRules.MarkCleared(campaign, port);
            activeOutpost = royal ? 3 : 1;
            encounter = ChallengeRules.EncounterFor(activeOutpost);
            if (!royal) encounter.escorts = new[] { 3, 0 }; // An emperor outside the royal mission must not trigger its story.
            battle = new Battle(campaign.fleet, encounter);
            PrepareChallengeFleet();
            foreach (var ship in battle.ships) { ship.autoFire = false; ship.aiClock = 100000; }
            navalLab = false; campaignBeforeLab = null; returnToTitleAfterLab = false;
            showTitleScreen = false; hasContinueGame = true; mode = "battle"; overlay = "";
            paused = true; sailing = -1; battleSpeed = 1; checkpoint = JsonUtility.ToJson(campaign);
            selected = new List<int> { 0 }; selectedFleet = 0; selectedPort = campaign.port;
            ordering = dragging = panning = false; ResetFirstBattleTutorial();
            zoom = .85f; viewCenter = new Vector2(48, 32);
        }

        void StorySmokeSinkEscorts()
        {
            foreach (var ship in battle.ships.Where(ship => ship.enemy && ship.data.type != 4 && !ship.sunk).ToList())
                battle.Sink(ship);
            battle.CheckSurrenders();
        }

        IEnumerator CampaignStorySmoke(string folder)
        {
            storySmokeFolder = Path.GetFullPath(folder); Directory.CreateDirectory(storySmokeFolder);
            storySmokeChecks.Clear(); smoke = true; campaignSmoke = true; storySmoke = true;
            string isolated = Path.Combine(storySmokeFolder, "isolated-saves", "run-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(isolated); saveFile = Path.Combine(isolated, "campaign-v1.json");
            campaign = Campaign.New(); battle = null; navalLab = false; campaignBeforeLab = null;
            mode = "map"; overlay = ""; paused = true; sailing = -1; activeOutpost = -1; checkpoint = null;
            selectedPort = 0; selectedFleet = 0; selected.Clear(); lastSaveError = ""; notice = "";
            showTitleScreen = true; hasContinueGame = false; returnToTitleAfterLab = false;
            ResetFirstBattleTutorial(); ResetChallengeMap();
            StorySmokeCheck(Path.GetFullPath(saveFile).StartsWith(storySmokeFolder + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase) && !File.Exists(saveFile),
                "all story, automatic and manual saves use a new isolated fixture directory");
            string fresh = JsonUtility.ToJson(campaign);
            ContinueFromTitle();
            StorySmokeCheck(showTitleScreen && !hasContinueGame && JsonUtility.ToJson(campaign) == fresh,
                "fresh title does not continue or invent an existing voyage");
            yield return StorySmokeCapture("01-title-fresh.png");
            OpenTitleSaveMenu();
            StorySmokeCheck(overlay == "saveMenu" && !CanWriteManualSave
                && manualSlotInfos.Length == 3 && manualSlotInfos.All(info => !info.exists)
                && !WriteManualSave(1) && !File.Exists(ManualSavePath(1)),
                "fresh title exposes three read-only slots and blocks saving a placeholder campaign");
            CloseSaveMenu();
            StorySmokeCheck(showTitleScreen && overlay == "", "closing the fresh slot picker returns to the title");

            OpenTitlePractice(); StartNavalLab(5);
            StorySmokeCheck(navalLab && !showTitleScreen && returnToTitleAfterLab && !hasContinueGame,
                "fresh-title practice enters an isolated sea exercise without enabling Continue");
            foreach (var opponent in battle.ships.Where(ship => ship.enemy).ToList()) battle.Sink(opponent);
            UpdateRoyalStory();
            StorySmokeCheck(overlay != "royalFleetDefeated" && overlay != "royalVoyageComplete",
                "clearing a practice fleet never starts royal-convoy story or ending");
            LeaveNavalLab();
            StorySmokeCheck(showTitleScreen && !hasContinueGame && !navalLab && battle == null
                && JsonUtility.ToJson(campaign) == fresh && !File.Exists(saveFile),
                "return from fresh-title practice restores the original campaign and creates no save");

            RequestNewVoyage();
            StorySmokeCheck(overlay == "prologue" && showTitleScreen && JsonUtility.ToJson(campaign) == fresh
                && !File.Exists(saveFile), "new-voyage request shows the prologue before creating or saving a voyage");
            yield return StorySmokeCapture("02-voyage-prologue.png");
            CancelStoryVoyage();
            StorySmokeCheck(showTitleScreen && overlay == "" && JsonUtility.ToJson(campaign) == fresh
                && !File.Exists(saveFile), "canceling the fresh prologue leaves campaign and disk unchanged");
            RequestNewVoyage(); StartStoryVoyage();
            StorySmokeCheck(!showTitleScreen && hasContinueGame && mode == "map" && overlay == ""
                && File.Exists(saveFile) && FirstBattleLesson.Eligible(campaign, 0)
                && campaign.fleet.Count == 1 && campaign.fleet[0].IsPioneer && campaign.gold == 200,
                "explicit embark starts and saves the genuine initial voyage with first-battle teaching eligible");
            tutorialSmoke = true; BeginOutpostChallenge(0); StartBattle();
            StorySmokeCheck(tutorialStep == 1 && paused && mode == "battle" && !battle.ships[0].autoFire,
                "the first challenge after the prologue opens the actual movement-and-pause lesson");
            yield return StorySmokeCapture("03-prologue-to-first-battle-lesson.png");
            tutorialSmoke = false;
            StorySmokeCheck(RestoreCampaign(saveFile), "isolated first-battle autosave restores through the normal read action");

            campaign.gold = 640; campaign.fleet.Add(new Vessel(0)); campaign.tutorialCompleted = true;
            ChallengeRules.MarkCleared(campaign, 0); Save();
            StorySmokeCheck(WriteManualSave(1), "slot one records a labelled continued-voyage fixture");
            campaign.gold = 840; ChallengeRules.MarkCleared(campaign, 1); campaign.port = 1; Save();
            StorySmokeCheck(WriteManualSave(2), "slot two records a distinct continued-voyage fixture");
            File.WriteAllText(ManualSavePath(3), "{invalid-story-fixture");
            string continued = JsonUtility.ToJson(campaign);
            byte[] automatic = File.ReadAllBytes(saveFile);
            string[] slotPaths = Enumerable.Range(1, 3).Select(ManualSavePath).ToArray();
            byte[][] slotBytes = slotPaths.Select(File.ReadAllBytes).ToArray();
            ReturnToTitleScreen();
            StorySmokeCheck(showTitleScreen && hasContinueGame && File.ReadAllBytes(saveFile).SequenceEqual(automatic)
                && JsonUtility.ToJson(campaign) == continued, "returning to title retains the voyage and does not write an extra autosave");
            yield return StorySmokeCapture("04-title-existing-voyage.png");
            OpenTitleSaveMenu();
            StorySmokeCheck(overlay == "saveMenu" && !CanWriteManualSave && manualSlotInfos.Length == 3
                && manualSlotInfos[0].readable && manualSlotInfos[1].readable && !manualSlotInfos[2].readable
                && Enumerable.Range(1, 3).All(slot => !WriteManualSave(slot))
                && slotPaths.Select((path, index) => File.ReadAllBytes(path).SequenceEqual(slotBytes[index])).All(same => same),
                "title picker shows three existing slots, reports the damaged one and blocks all three save actions");
            yield return StorySmokeCapture("05-title-three-slot-picker.png");
            RequestSlotLoad(1); CancelSaveConfirmation();
            StorySmokeCheck(showTitleScreen && overlay == "saveMenu" && JsonUtility.ToJson(campaign) == continued,
                "canceling a title load confirmation returns to the picker without replacing the voyage");
            CloseSaveMenu(); RequestNewVoyage();
            StorySmokeCheck(showTitleScreen && overlay == "restart" && JsonUtility.ToJson(campaign) == continued
                && File.ReadAllBytes(saveFile).SequenceEqual(automatic), "existing-voyage restart confirmation makes no changes");
            ShowVoyagePrologue(); CancelStoryVoyage();
            StorySmokeCheck(showTitleScreen && overlay == "" && JsonUtility.ToJson(campaign) == continued
                && File.ReadAllBytes(saveFile).SequenceEqual(automatic),
                "canceling the prologue after restart confirmation preserves the previous voyage and automatic save");
            ContinueFromTitle();
            StorySmokeCheck(!showTitleScreen && mode == "map" && overlay == "" && JsonUtility.ToJson(campaign) == continued
                && File.ReadAllBytes(saveFile).SequenceEqual(automatic), "Continue opens the existing map directly without replaying the prologue or writing progress");
            ReturnToTitleScreen(); OpenTitleSaveMenu(); RequestSlotLoad(3); ConfirmSlotLoad();
            StorySmokeCheck(showTitleScreen && overlay == "saveMenu" && notice.StartsWith("读取失败")
                && JsonUtility.ToJson(campaign) == continued && File.ReadAllText(ManualSavePath(3)) == "{invalid-story-fixture",
                "failed title load keeps the title, current voyage and invalid file intact");
            yield return StorySmokeCapture("06-title-load-failure.png");
            CloseSaveMenu();
            StorySmokeCheck(showTitleScreen && overlay == "", "closing a failed-load picker still returns to title");
            OpenTitleSaveMenu(); RequestSlotLoad(1); ConfirmSlotLoad();
            StorySmokeCheck(!showTitleScreen && mode == "map" && overlay == "" && campaign.gold == 640
                && campaign.port == 0 && campaign.fleet.Count == 2 && File.ReadAllBytes(saveFile).SequenceEqual(automatic),
                "successful title load hides the title and restores the selected slot without overwriting automatic progress");
            string beforePractice = JsonUtility.ToJson(campaign);
            ReturnToTitleScreen(); OpenTitlePractice(); StartNavalLab(3); LeaveNavalLab();
            StorySmokeCheck(showTitleScreen && hasContinueGame && !navalLab && battle == null
                && JsonUtility.ToJson(campaign) == beforePractice && File.ReadAllBytes(saveFile).SequenceEqual(automatic),
                "existing-voyage title practice returns to title with its prior campaign and automatic save unchanged");

            StorySmokeBattleFixture(false); StorySmokeSinkEscorts(); UpdateRoyalStory();
            StorySmokeCheck(battle.Clear && battle.flagshipSunk && !battle.boss && overlay == "" && !campaign.won,
                "sinking an emperor in a normal convoy does not trigger the royal fleet notice");
            StorySmokeBattleFixture(true); StorySmokeSinkEscorts();
            foreach (var friend in battle.ships.Where(ship => !ship.enemy).ToList()) battle.Sink(friend);
            UpdateRoyalStory();
            StorySmokeCheck(battle.Clear && battle.Defeated && overlay != "royalFleetDefeated" && !campaign.won,
                "simultaneous royal escort destruction and total friendly defeat never celebrates victory");

            StorySmokeBattleFixture(true);
            foreach (var cargo in battle.ships.Where(ship => ship.enemy && ship.data.type == 4)) cargo.escaped = true;
            StorySmokeSinkEscorts(); UpdateRoyalStory();
            StorySmokeCheck(overlay == "royalFleetDefeated" && RoyalFleetMessage.Contains("逃脱")
                && !battle.Victory && !campaign.won, "escaped royal cargo produces an explicit failed-treasure notice, not campaign completion");
            yield return StorySmokeCapture("08-royal-cargo-escaped-notice.png");
            DismissRoyalFleetNotice(); battle.CollectAllLoot(); CompleteReturn();
            StorySmokeCheck(mode == "map" && !campaign.won && overlay != "royalVoyageComplete"
                && !ChallengeRules.IsCleared(campaign, 3), "searching remaining chests and returning after cargo escapes does not award the ending or clear the royal port");

            StorySmokeBattleFixture(true);
            var flagship = battle.ships.First(ship => ship.enemy && ship.flagship);
            battle.Sink(flagship); UpdateRoyalStory();
            StorySmokeCheck(battle.flagshipSunk && !battle.Clear && overlay == "" && !campaign.won,
                "royal flagship loss alone waits for the remaining hostile convoy to stop fighting");
            StorySmokeSinkEscorts();
            storySmoke = false; UpdateRoyalStory();
            StorySmokeCheck(overlay == "", "royal story hooks remain disabled for all other isolated smoke modes");
            storySmoke = true; UpdateRoyalStory();
            int goldBeforeLoot = campaign.gold;
            StorySmokeCheck(overlay == "royalFleetDefeated" && battle.Clear && !battle.Defeated
                && !battle.Settled && battle.HeldGold == 0 && !campaign.won && battle.HasCollectibleLoot,
                "real escort sinking and cargo surrender show the royal-fleet notice before searching or settlement");
            yield return StorySmokeCapture("07-royal-fleet-defeated-before-search.png");
            DismissRoyalFleetNotice(); UpdateRoyalStory(); UpdateRoyalStory();
            StorySmokeCheck(overlay == "" && !battle.Settled && campaign.gold == goldBeforeLoot && !campaign.won,
                "dismissing the fleet notice neither settles loot nor repeats the same notice");
            StorySmokeCheck(battle.CollectAllLoot() && battle.HeldGold > 0 && battle.Victory
                && battle.ships.Any(ship => !ship.enemy && ship.hasTreasure) && !campaign.won && campaign.gold == goldBeforeLoot,
                "normal one-click search places treasure aboard a survivor while the campaign remains unfinished");
            UpdateRoyalStory();
            StorySmokeCheck(overlay == "" && RoyalFleetMessage.Contains("已装船"),
                "searching after dismissal does not reopen the fleet notice and updates the return instruction");
            int carried = battle.HeldGold, raidsBefore = campaign.raids;
            CompleteReturn();
            StorySmokeCheck(campaign.won && battle.Settled && mode == "map" && overlay == "royalVoyageComplete"
                && campaign.gold == goldBeforeLoot + carried && campaign.raids == raidsBefore + 1
                && ChallengeRules.IsCleared(campaign, 3), "only normal treasure return changes won from false to true, credits loot once and opens the ending");
            yield return StorySmokeCapture("09-royal-voyage-complete.png");
            int settledGold = campaign.gold; automatic = File.ReadAllBytes(saveFile);
            overlay = ""; CompleteReturn(); UpdateRoyalStory();
            StorySmokeCheck(overlay == "" && campaign.gold == settledGold && campaign.raids == raidsBefore + 1
                && File.ReadAllBytes(saveFile).SequenceEqual(automatic), "repeated return after ending dismissal cannot replay the ending, settle twice or rewrite its save");
            StorySmokeCheck(WriteManualSave(2), "the genuinely completed voyage is stored in a valid slot for the old-winning-save reload test; the damaged slot stays untouched");
            Campaign storedWinner; string winnerReadError;
            StorySmokeCheck(CampaignSaveStore.TryLoad(ManualSavePath(2), out storedWinner, out winnerReadError) && storedWinner.won,
                "the final-voyage slot contains a valid normalized winning campaign");
            string winningSnapshot = JsonUtility.ToJson(storedWinner);

            overlay = ""; BeginOutpostChallenge(0); StartBattle(); paused = true;
            foreach (var opponent in battle.ships.Where(ship => ship.enemy).ToList()) battle.Sink(opponent);
            battle.CheckSurrenders(); UpdateRoyalStory();
            StorySmokeCheck(overlay != "royalFleetDefeated" && campaign.won,
                "an ordinary city challenge after winning does not replay royal-fleet story");
            battle.CollectAllLoot(); CompleteReturn();
            StorySmokeCheck(campaign.won && overlay == "result", "post-ending ordinary settlement uses its normal result instead of replaying the campaign ending");
            overlay = ""; ReturnToTitleScreen(); OpenTitleSaveMenu(); RequestSlotLoad(2); ConfirmSlotLoad(); UpdateRoyalStory();
            StorySmokeCheck(campaign.won && !showTitleScreen && mode == "map" && overlay == "" && battle == null
                && JsonUtility.ToJson(campaign) == winningSnapshot, "loading an already-won saved voyage restores it without prologue, fleet notice or ending replay");
            ReturnToTitleScreen();
            yield return StorySmokeCapture("10-title-completed-voyage.png");
            ContinueFromTitle(); UpdateRoyalStory();
            StorySmokeCheck(!showTitleScreen && campaign.won && overlay == "", "Continue from a completed-voyage title also avoids replaying either story overlay");

            File.WriteAllText(Path.Combine(storySmokeFolder, "story-smoke.txt"),
                "PASS: title, prologue, isolated three-slot recovery, practice return and royal-convoy story transitions use shared game actions.\n"
                + "Scope: later convoy/progression states are explicit fixtures, not a claim of completing the entire campaign by play.\n"
                + "Escort destruction uses Battle.Sink; surrender, loot collection and final completion use their real APIs. Campaign.won is never assigned by this harness.\n"
                + "All save reads and writes stayed under this run's isolated-saves folder; no user save was opened or modified.\n\n"
                + string.Join("\n", storySmokeChecks));
            Debug.Log("CAMPAIGN STORY RUNTIME SMOKE PASSED: " + storySmokeChecks.Count(entry => entry.StartsWith("PASS:")) + " checks");
            yield return new WaitForSecondsRealtime(.5f);
            Application.Quit();
        }
    }
}
