using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TreasureRoutes;
using UnityEngine;

public static class ManualSaveSlotsVerification
{
    static void Check(List<string> reports, bool condition, string label)
    {
        if (!condition) throw new Exception("MANUAL SLOT CHECK FAILED: " + label);
        reports.Add("manual slots: " + label); Debug.Log("PASS: manual slots: " + label);
    }

    public static IReadOnlyList<string> Verify()
    {
        var reports = new List<string>();
        string temporaryRoot = Path.GetFullPath(Path.GetTempPath());
        string directory = Path.Combine(temporaryRoot, "treasure-slots-check-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            string automatic = Path.Combine(directory, "campaign-v1.json");
            string[] paths = Enumerable.Range(1, ManualSaveSlots.Count).Select(slot => ManualSaveSlots.PathFor(automatic, slot)).ToArray();
            Check(reports, paths.Length == 3 && paths.Distinct().Count() == 3 && !paths.Contains(automatic)
                && paths[0] == Path.Combine(directory, "manual-slot.json"), "three manual paths are distinct from automatic and slot one retains its legacy path");
            bool rejectedLow = false, rejectedHigh = false;
            try { ManualSaveSlots.PathFor(automatic, 0); } catch (ArgumentOutOfRangeException) { rejectedLow = true; }
            try { ManualSaveSlots.PathFor(automatic, 4); } catch (ArgumentOutOfRangeException) { rejectedHigh = true; }
            Check(reports, rejectedLow && rejectedHigh, "invalid manual slot indices cannot select automatic or extra paths");
            var empty = ManualSaveSlots.ReadInfo(paths[0]);
            Check(reports, !empty.exists && !empty.readable && empty.details == "尚无存档", "missing slots produce an explicit empty state without creating files");
            string error;
            var initial = Campaign.New(); initial.gold = 333;
            Check(reports, CampaignSaveStore.TrySave(automatic, initial, out error), "automatic fixture saves independently: " + error);
            byte[] autoBefore = File.ReadAllBytes(automatic);
            for (int index = 0; index < paths.Length; index++)
            {
                var fixture = Campaign.New(); fixture.gold = 500 + index * 111; fixture.port = index;
                for (int port = 0; port <= index; port++) ChallengeRules.MarkCleared(fixture, port);
                fixture.fleet[0].stars = index;
                Check(reports, CampaignSaveStore.TrySave(paths[index], fixture, out error), "manual slot " + (index + 1) + " saves a distinct campaign: " + error);
                File.SetLastWriteTime(paths[index], new DateTime(2026, 9, 20, 12, 30, index));
            }
            byte[][] manualBefore = paths.Select(File.ReadAllBytes).ToArray();
            for (int index = 0; index < paths.Length; index++)
            {
                Campaign restored;
                bool loaded = CampaignSaveStore.TryLoad(paths[index], out restored, out error);
                var info = ManualSaveSlots.ReadInfo(paths[index]);
                Check(reports, loaded && restored.gold == 500 + index * 111 && restored.port == index && restored.fleet[0].stars == index,
                    "slot " + (index + 1) + " independently restores its gold, port and growth");
                Check(reports, info.exists && info.readable && !info.recoveredFromBackup
                    && info.timeLabel == "2026-09-20 12:30:0" + index
                    && info.details.Contains(World.Ports[index].name) && info.details.Contains((500 + index * 111) + " 金")
                    && info.details.Contains("1 艘") && info.details.Contains((index + 1) + "/10")
                    && File.ReadAllBytes(paths[index]).SequenceEqual(manualBefore[index]),
                    "slot " + (index + 1) + " read-only summary shows timestamp, port, treasury, fleet and city progress");
            }
            Check(reports, File.ReadAllBytes(automatic).SequenceEqual(autoBefore), "creating and inspecting all manual slots leaves automatic bytes unchanged");
            var replacement = Campaign.New(); replacement.gold = 999;
            Check(reports, CampaignSaveStore.TrySave(paths[1], replacement, out error)
                && File.ReadAllBytes(paths[1] + ".bak").SequenceEqual(manualBefore[1]), "overwriting slot two preserves only its own previous contents as backup");
            Check(reports, File.ReadAllBytes(paths[0]).SequenceEqual(manualBefore[0])
                && File.ReadAllBytes(paths[2]).SequenceEqual(manualBefore[2]) && File.ReadAllBytes(automatic).SequenceEqual(autoBefore),
                "overwriting a selected slot leaves both other slots and automatic untouched");
            manualBefore = paths.Select(File.ReadAllBytes).ToArray();
            initial.gold = 444;
            Check(reports, CampaignSaveStore.TrySave(automatic, initial, out error)
                && paths.Select((path, index) => File.ReadAllBytes(path).SequenceEqual(manualBefore[index])).All(same => same),
                "normal automatic progression never overwrites any manual slot");
            File.WriteAllText(paths[1], "{broken");
            var recovered = ManualSaveSlots.ReadInfo(paths[1]);
            Check(reports, recovered.readable && recovered.recoveredFromBackup && recovered.details.Contains("611 金")
                && recovered.details.Contains("使用备份") && File.ReadAllText(paths[1]) == "{broken",
                "a broken primary is explicitly described using the valid previous backup without repairing or replacing files");
            File.WriteAllText(paths[2], "{broken");
            var broken = ManualSaveSlots.ReadInfo(paths[2]);
            Check(reports, broken.exists && !broken.readable && broken.details.Contains("无法读取")
                && !CampaignSaveStore.TrySave(paths[2], replacement, out error) && File.ReadAllText(paths[2]) == "{broken",
                "an unreadable slot remains visible and cannot be silently overwritten");
        }
        finally
        {
            string resolved = Path.GetFullPath(directory);
            if (resolved.StartsWith(temporaryRoot.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase) && Path.GetFileName(resolved).StartsWith("treasure-slots-check-"))
                Directory.Delete(resolved, true);
        }
        return reports;
    }
}
