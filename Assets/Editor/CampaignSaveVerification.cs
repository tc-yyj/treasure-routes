using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using TreasureRoutes;

public static class CampaignSaveVerification
{
    static void Check(List<string> reports, bool condition, string name)
    {
        if (!condition) throw new Exception("CAMPAIGN SAVE CHECK FAILED: " + name);
        reports.Add("campaign save: " + name);
        Debug.Log("PASS: campaign save: " + name);
    }

    public static List<string> Verify()
    {
        var reports = new List<string>();
        string temporaryRoot = Path.GetFullPath(Path.GetTempPath());
        string directory = Path.Combine(temporaryRoot, "treasure-save-check-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            string slot = Path.Combine(directory, "manual-slot.json");
            string automatic = Path.Combine(directory, "campaign-v1.json");
            string error; Campaign loaded;
            Action<Campaign,string> recruitFixture = (value,id) => {
                int port=GrowthRules.Captain(id).unlockPort;value.port=port;
                if(!value.clearedOutposts.Contains(port))value.clearedOutposts.Add(port);
                value.outpostWins[port]=1;
                if(!value.RecruitCaptain(id))throw new Exception("Cannot arrange recruited-captain save fixture: "+id);
            };
            var original = Campaign.New();
            original.gold = 932; original.earned = 1740; original.port = 9;
            original.raids = 8; original.retreats = 2; original.defeats = 1; original.won = true;
            original.clearedOutposts = new List<int> { 9, 0, 9, 2 };
            original.outpostWins[0]=1;original.outpostWins[2]=2;original.outpostWins[9]=1;
            original.fleet[0].hp[0] = 0; original.fleet[0].hp[1] = 19.5f;
            original.fleet.Add(new Vessel(3, "皇家旗舰") { hp = new[] { 80f, 20f, 0f, 17.5f, 80f } });
            string originalObject = JsonUtility.ToJson(original);
            Check(reports, CampaignSaveStore.TrySave(slot, original, out error), "first manual save succeeds: " + error);
            Check(reports, JsonUtility.ToJson(original) == originalObject, "saving does not mutate original campaign or vessel names");
            Check(reports, CampaignSaveStore.TryLoad(slot, out loaded, out error) && error == "", "valid manual slot loads without warning");
            Check(reports, loaded.port == 9 && loaded.gold == 932 && loaded.earned == 1740 && loaded.raids == 8 && loaded.retreats == 2 && loaded.defeats == 1 && loaded.won,
                "economy, tenth port, outcome counters and victory survive round trip");
            Check(reports, loaded.fleet.Count == 2 && loaded.fleet[1].type == 3 && loaded.fleet[1].name == "帝王" && loaded.fleet[1].id == original.fleet[1].id
                && loaded.fleet[0].hp.SequenceEqual(original.fleet[0].hp) && loaded.fleet[1].hp.SequenceEqual(original.fleet[1].hp),
                "emperor, ship identity, destroyed compartments and fractional damage survive round trip");
            Check(reports, loaded.fleet[0].pioneer && loaded.fleet[0].IsPioneer && loaded.fleet[0].name == "开拓号"
                && Mathf.Abs(loaded.fleet[0].MaxCompartmentHealth-136.5f)<.001f && !loaded.fleet[1].pioneer,
                "starting pioneer identity and enhanced compartment maximum persist independently from emperor");
            Check(reports, loaded.clearedOutposts.SequenceEqual(new[] { 0, 2, 9 }), "outposts are deduplicated while preserving valid progress");
            Check(reports, loaded.version==3&&loaded.outpostWins.SequenceEqual(original.outpostWins),
                "version-three city victories preserve exact one- and two-win counts");
            loaded.fleet[0].hp[0] = 15;
            Check(reports, original.fleet[0].hp[0] == 0, "loaded health arrays do not alias active campaign");
            string firstBytes = File.ReadAllText(slot);
            original.gold = 1032;
            Check(reports, CampaignSaveStore.TrySave(slot, original, out error) && File.Exists(slot + ".bak"), "atomic replacement creates previous-generation backup");
            Check(reports, File.ReadAllText(slot + ".bak") == firstBytes && CampaignSaveStore.TryLoad(slot, out loaded, out error) && loaded.gold == 1032,
                "new slot and exact prior backup coexist after replacement");
            Check(reports, Directory.GetFiles(directory, "*.tmp-*").Length == 0, "successful save leaves no temporary files");
            Check(reports, CampaignSaveStore.TrySave(automatic, Campaign.New(), out error) && File.ReadAllText(slot) != File.ReadAllText(automatic),
                "automatic and manual slots remain independent");

            string validBytes = File.ReadAllText(slot), backupBytes = File.ReadAllText(slot + ".bak");
            Action<string, Action<Campaign>> reject = (name, change) =>
            {
                var invalid = Campaign.New(); change(invalid); string failure;
                bool rejected = !CampaignSaveStore.TrySave(slot, invalid, out failure);
                Check(reports, rejected && !string.IsNullOrEmpty(failure) && File.ReadAllText(slot) == validBytes && File.ReadAllText(slot + ".bak") == backupBytes,
                    name + " rejected without changing valid slot or backup");
            };
            reject("unknown version", value => value.version = 99);
            reject("negative gold", value => value.gold = -1);
            reject("negative earned total", value => value.earned = -1);
            reject("negative raid counter", value => value.raids = -1);
            reject("negative retreat counter", value => value.retreats = -1);
            reject("negative defeat counter", value => value.defeats = -1);
            reject("negative port", value => value.port = -1);
            reject("out-of-world port", value => value.port = World.Ports.Length);
            reject("empty fleet", value => value.fleet.Clear());
            reject("over-capacity fleet", value => { while (value.fleet.Count <= Rules.FleetLimit) value.fleet.Add(new Vessel(0)); });
            reject("null vessel", value => value.fleet[0] = null);
            reject("negative vessel type", value => value.fleet[0].type = -1);
            reject("cargo vessel in player fleet", value => value.fleet[0] = new Vessel(4));
            reject("mismatched compartment count", value => value.fleet[0].hp = new[] { 50f, 50f });
            reject("NaN health", value => value.fleet[0].hp[0] = float.NaN);
            reject("infinite health", value => value.fleet[0].hp[0] = float.PositiveInfinity);
            reject("negative health", value => value.fleet[0].hp[0] = -1);
            reject("over-max health", value => value.fleet[0].hp[0] = value.fleet[0].MaxCompartmentHealth + 1);
            reject("negative star level", value => value.fleet[0].stars = -1);
            reject("star level above three", value => value.fleet[0].stars = 4);
            reject("unknown recruited captain", value => value.recruitedCaptains.Add("unknown"));
            reject("null recruited captain", value => value.recruitedCaptains.Add(null));
            reject("empty recruited captain", value => value.recruitedCaptains.Add(""));
            reject("duplicate recruited captain", value => value.recruitedCaptains.AddRange(new[] { "drake", "drake" }));
            reject("unknown appointed captain", value => value.fleet[0].captainId = "unknown");
            reject("unrecruited appointed captain", value => value.fleet[0].captainId = "drake");
            reject("captain appointed to two ships", value => {
                value.recruitedCaptains.Add("drake"); value.fleet[0].captainId = "drake";
                value.fleet.Add(new Vessel(0) { captainId = "drake" });
            });
            reject("grown ship above its actual maximum", value => {
                value.fleet[0].stars = 3; value.recruitedCaptains.Add("zhenghe"); value.fleet[0].captainId = "zhenghe";
                value.fleet[0].hp[0] = value.fleet[0].MaxCompartmentHealth + 1;
            });
            reject("pioneer identity on wrong hull", value => value.fleet[0] = new Vessel(0) { pioneer = true });
            reject("duplicate pioneer identities", value => value.fleet.Add(Vessel.CreatePioneer()));
            reject("legacy starter alongside existing pioneer", value => value.fleet.Add(new Vessel(1, "晨星号")));
            reject("ordinary guard over its unchanged maximum", value => value.fleet[0] = new Vessel(1) { hp = new[] { 61f, 60f, 60f } });
            reject("legacy starter exceeds old maximum", value => value.fleet[0] = new Vessel(1, "晨星号") { hp = new[] { 61f, 60f, 60f } });
            reject("sunken harbour vessel", value => value.fleet[0].hp = new float[3]);
            reject("duplicate vessel IDs", value => value.fleet.Add(value.fleet[0].Copy()));
            reject("missing vessel ID", value => value.fleet[0].id = "");
            reject("oversized vessel ID", value => value.fleet[0].id = new string('a', 81));
            reject("whitespace in vessel ID", value => value.fleet[0].id = "ship one");
            reject("missing vessel name", value => value.fleet[0].name = " ");
            reject("control character in vessel name", value => value.fleet[0].name = "晨星\n号");
            reject("oversized vessel name", value => value.fleet[0].name = new string('船', 49));
            reject("negative cleared outpost", value => value.clearedOutposts = new List<int> { -1 });
            reject("out-of-world cleared outpost", value => value.clearedOutposts = new List<int> { World.Ports.Length });
            reject("missing city victory array", value => value.outpostWins = null);
            reject("wrong city victory array length", value => value.outpostWins = new int[9]);
            reject("negative city victory count", value => value.outpostWins[0] = -1);
            reject("more than two city victories", value => value.outpostWins[0] = 3);
            reject("cleared city without a victory", value => value.clearedOutposts.Add(0));
            reject("victory without cleared city progress", value => value.outpostWins[0] = 1);
            Check(reports, !CampaignSaveStore.TrySave(slot, null, out error) && File.ReadAllText(slot) == validBytes, "null campaign cannot overwrite valid slot");

            string legacyPath = Path.Combine(directory, "legacy.json");
            string legacy = "{\"version\":1,\"gold\":620,\"port\":7,\"raids\":3,\"earned\":420,\"won\":false,\"fleet\":["
                + "{\"id\":\"legacy-player-ship\",\"name\":\"雨燕级轻船\",\"type\":0,\"hp\":[25,50]}]}";
            File.WriteAllText(legacyPath, legacy, new UTF8Encoding(false));
            Check(reports, CampaignSaveStore.TryLoad(legacyPath, out loaded, out error) && loaded.fleet[0].name == "游骑兵"
                && loaded.clearedOutposts.Count == 0 && loaded.retreats == 0 && loaded.defeats == 0 && loaded.fleet[0].hp[0] == 25,
                "legacy direct campaign JSON migrates names and missing progress fields");
            Check(reports, File.ReadAllText(legacyPath) == legacy && !File.Exists(legacyPath + ".bak"), "legacy loading never rewrites source or creates a backup");
            Check(reports, loaded.recruitedCaptains.SequenceEqual(new[]{GrowthRules.PioneerCaptainId})
                && loaded.fleet.All(vessel => vessel.stars == 0 && string.IsNullOrEmpty(vessel.captainId))
                && loaded.outpostWins.All(count=>count==0),
                "pre-growth JSON receives zero stars, the free standby Pioneer captain and zero city victories without appointing it to an ordinary hull");

            string legacyStarterPath = Path.Combine(directory, "legacy-starting-fleet.json");
            string legacyStarter = "{\"version\":1,\"gold\":876,\"port\":2,\"raids\":7,\"earned\":1400,\"won\":false,\"retreats\":1,\"defeats\":0,\"clearedOutposts\":[0,2],\"fleet\":["
                + "{\"id\":\"original-starter-id\",\"name\":\"晨星号\",\"type\":1,\"hp\":[0,15,60]},"
                + "{\"id\":\"ordinary-guard-id\",\"name\":\"近卫\",\"type\":1,\"hp\":[60,30,0]},"
                + "{\"id\":\"old-name-guard-id\",\"name\":\"远航级战船\",\"type\":1,\"hp\":[60,21,6]},"
                + "{\"id\":\"same-name-ranger-id\",\"name\":\"晨星号\",\"type\":0,\"hp\":[50,20]},"
                + "{\"id\":\"display-name-only-id\",\"name\":\"开拓号\",\"type\":1,\"pioneer\":false,\"hp\":[60,45,30]}]}";
            File.WriteAllText(legacyStarterPath, legacyStarter, new UTF8Encoding(false));
            Check(reports, CampaignSaveStore.TryLoad(legacyStarterPath, out loaded, out error) && error == ""
                && loaded.fleet[0].pioneer && loaded.fleet[0].IsPioneer && loaded.fleet[0].name == "开拓号"
                && loaded.fleet[0].id == "original-starter-id" && loaded.fleet[0].hp.SequenceEqual(new[] { 0f, 34.125f, 136.5f })
                && loaded.fleet[0].captainId==GrowthRules.PioneerCaptainId,
                "old starting brig migrates proportionally to Pioneer hull and free starting captain with broken compartment and ID preserved");
            Check(reports, loaded.gold == 876 && loaded.port == 2 && loaded.raids == 7 && loaded.earned == 1400
                && loaded.retreats == 1 && loaded.defeats == 0 && !loaded.won && loaded.clearedOutposts.SequenceEqual(new[] { 0, 2 }),
                "pioneer migration preserves treasury, progress, location and outcome history");
            Check(reports, loaded.version==3&&loaded.outpostWins[0]==1&&loaded.outpostWins[2]==1&&loaded.outpostWins.Sum()==2,
                "legacy cleared cities receive one successful victory each while all uncleared cities stay at zero");
            Check(reports, !loaded.fleet[1].pioneer && loaded.fleet[1].MaxCompartmentHealth == 60
                && loaded.fleet[1].hp.SequenceEqual(new[] { 60f, 30f, 0f })
                && !loaded.fleet[2].pioneer && loaded.fleet[2].name == "近卫" && loaded.fleet[2].hp.SequenceEqual(new[] { 60f, 21f, 6f }),
                "ordinary and legacy-named guards keep their old sixty HP maximum and exact damage");
            Check(reports, !loaded.fleet[3].pioneer && loaded.fleet[3].name == "晨星号" && loaded.fleet[3].type == 0
                && loaded.fleet[3].hp.SequenceEqual(new[] { 50f, 20f })
                && !loaded.fleet[4].pioneer && loaded.fleet[4].name == "开拓号" && loaded.fleet[4].MaxCompartmentHealth == 60,
                "matching name on a ranger or the new display name alone never grants pioneer identity");
            Check(reports, File.ReadAllText(legacyStarterPath) == legacyStarter && !File.Exists(legacyStarterPath + ".bak"),
                "pioneer migration is read-only for the old source file");
            var migrated = loaded;
            string migratedSnapshot = JsonUtility.ToJson(migrated);
            string migratedPath = Path.Combine(directory, "migrated-pioneer.json");
            Check(reports, CampaignSaveStore.TrySave(migratedPath, migrated, out error)
                && CampaignSaveStore.TryLoad(migratedPath, out loaded, out error)
                && JsonUtility.ToJson(loaded) == migratedSnapshot,
                "migrated pioneer saves and reloads without a second health increase");
            Check(reports, CampaignSaveStore.TrySave(migratedPath, loaded, out error)
                && CampaignSaveStore.TryLoad(migratedPath, out loaded, out error)
                && JsonUtility.ToJson(loaded) == migratedSnapshot && loaded.fleet[0].hp[0] == 0,
                "repeated new-format saves are idempotent and never repair a destroyed pioneer compartment");
            var oldInMemory = JsonUtility.FromJson<Campaign>(legacyStarter);
            string oldInMemorySnapshot = JsonUtility.ToJson(oldInMemory);
            string migratedDirectSave = Path.Combine(directory, "legacy-direct-save.json");
            Check(reports, CampaignSaveStore.TrySave(migratedDirectSave, oldInMemory, out error)
                && JsonUtility.ToJson(oldInMemory) == oldInMemorySnapshot
                && CampaignSaveStore.TryLoad(migratedDirectSave, out loaded, out error)
                && JsonUtility.ToJson(loaded) == migratedSnapshot,
                "saving an old in-memory campaign migrates a copy once without altering live data or ordinary guards");

            var grown = Campaign.New(); grown.gold = 10000; grown.earned = 930; grown.raids = 4;
            grown.clearedOutposts = new List<int> { 2, 9 }; grown.outpostWins[2]=2;grown.outpostWins[9]=1;grown.fleet.Add(new Vessel(3));
            recruitFixture(grown,"zhenghe"); recruitFixture(grown,"kidd"); recruitFixture(grown,"drake");
            grown.port=9;grown.clearedOutposts.Sort();
            grown.AssignCaptain("zhenghe", 0); grown.AssignCaptain("kidd", 1);
            for (int star = 0; star < 3; star++) { grown.UpgradeShip(0); grown.UpgradeShip(1); }
            grown.fleet[0].hp[0] = 0; grown.fleet[0].hp[1] = grown.fleet[0].MaxCompartmentHealth * .25f;
            grown.fleet[1].hp[0] = 0; grown.fleet[1].hp[1] = grown.fleet[1].MaxCompartmentHealth * .375f;
            string growthPath = Path.Combine(directory, "grown-fleet.json"), growthSnapshot = JsonUtility.ToJson(grown);
            Check(reports, CampaignSaveStore.TrySave(growthPath, grown, out error)
                && CampaignSaveStore.TryLoad(growthPath, out loaded, out error) && error == ""
                && JsonUtility.ToJson(loaded) == growthSnapshot && JsonUtility.ToJson(grown) == growthSnapshot,
                "grown Pioneer, Emperor, stars, assigned and standby captains, exact battle damage and campaign progress round trip without mutation");
            Check(reports, loaded.fleet[0].stars == 3 && loaded.fleet[0].IsPioneer && loaded.fleet[0].captainId == "zhenghe"
                && Mathf.Abs(loaded.fleet[0].MaxCompartmentHealth - 188.5f) < .001f
                && loaded.fleet[1].stars == 3 && loaded.fleet[1].captainId == "kidd"
                && Mathf.Abs(loaded.fleet[1].ReloadFactor - .75f) < .001f
                && loaded.recruitedCaptains.Contains("drake") && loaded.fleet.All(vessel => vessel.captainId != "drake"),
                "load recomputes additive health and reload bonuses while preserving standby captain ownership");
            Check(reports, CampaignSaveStore.TrySave(growthPath, loaded, out error)
                && CampaignSaveStore.TryLoad(growthPath, out loaded, out error)
                && JsonUtility.ToJson(loaded) == growthSnapshot && loaded.fleet.All(vessel => vessel.hp[0] == 0),
                "repeated grown saves are idempotent and never heal broken compartments");
            loaded.recruitedCaptains.Remove("drake"); loaded.fleet[0].hp[1] = 1;
            Check(reports, grown.recruitedCaptains.Contains("drake") && grown.fleet[0].hp[1] != 1,
                "loaded growth roster and health arrays do not alias the original campaign");
            string invalidGrowthPath = Path.Combine(directory, "invalid-growth.json");
            var invalidGrowth = Campaign.New(); invalidGrowth.fleet[0].stars = 4;
            string invalidGrowthJson = JsonUtility.ToJson(invalidGrowth);
            File.WriteAllText(invalidGrowthPath, invalidGrowthJson, new UTF8Encoding(false));
            Check(reports, !CampaignSaveStore.TryLoad(invalidGrowthPath, out loaded, out error) && loaded == null
                && !string.IsNullOrEmpty(error) && File.ReadAllText(invalidGrowthPath) == invalidGrowthJson,
                "invalid growth on disk is rejected read-only rather than silently normalized or reset");

            var oldGoldCaptain = new Campaign { version=2,gold=777,earned=1234,raids=5,port=0,
                fleet=new List<Vessel>{Vessel.CreatePioneer(),new Vessel(1)},
                recruitedCaptains=new List<string>{"zhenghe","columbus"},clearedOutposts=new List<int>{0} };
            oldGoldCaptain.fleet[0].stars=3;oldGoldCaptain.fleet[0].captainId="zhenghe";
            oldGoldCaptain.fleet[0].hp=new[]{0f,45.5f,182f}; // Old flat 10% + three stars.
            oldGoldCaptain.fleet[1].stars=2;oldGoldCaptain.fleet[1].captainId="columbus";
            oldGoldCaptain.fleet[1].hp=new[]{0f,19.5f,78f};
            string oldGoldPath=Path.Combine(directory,"old-gold-captain.json");
            string oldGoldBytes=JsonUtility.ToJson(oldGoldCaptain);
            File.WriteAllText(oldGoldPath,oldGoldBytes,new UTF8Encoding(false));
            Check(reports,CampaignSaveStore.TryLoad(oldGoldPath,out loaded,out error)&&error==""
                &&loaded.fleet[0].captainId=="zhenghe"&&loaded.fleet[0].stars==3
                &&loaded.fleet[0].hp[0]==0&&Mathf.Abs(loaded.fleet[0].hp[1]-47.125f)<.001f
                &&Mathf.Abs(loaded.fleet[0].hp[2]-188.5f)<.001f
                &&loaded.fleet[1].captainId=="columbus"&&loaded.fleet[1].hp.SequenceEqual(new[]{0f,19.5f,78f}),
                "old gold health captain migrates ten to fifteen percent while purple health captain stays unchanged and every compartment damage ratio is preserved");
            Check(reports,loaded.recruitedCaptains.Contains(GrowthRules.PioneerCaptainId)
                &&loaded.fleet.All(v=>v.captainId!=GrowthRules.PioneerCaptainId)
                &&loaded.gold==777&&loaded.earned==1234&&loaded.raids==5&&loaded.fleet[0].id==oldGoldCaptain.fleet[0].id
                &&GrowthRules.IsCaptainUnlocked(loaded,"zhenghe")&&!loaded.clearedOutposts.Contains(9)
                &&File.ReadAllText(oldGoldPath)==oldGoldBytes&&JsonUtility.ToJson(oldGoldCaptain)==oldGoldBytes,
                "legacy existing captain is never displaced, grandfathered ownership survives new city locks and free Pioneer remains standby without changing source bytes or economy");
            string goldMigrationSnapshot=JsonUtility.ToJson(loaded),goldMigratedPath=Path.Combine(directory,"new-gold-captain.json");
            Check(reports,CampaignSaveStore.TrySave(goldMigratedPath,loaded,out error)
                &&CampaignSaveStore.TryLoad(goldMigratedPath,out loaded,out error)
                &&JsonUtility.ToJson(loaded)==goldMigrationSnapshot,
                "version-three gold captain migration is idempotent without repeated fifteen-percent health scaling");
            oldGoldCaptain.fleet[0].hp[2]=182.5f;
            string overflowingOldPath=Path.Combine(directory,"old-gold-overflow.json");
            File.WriteAllText(overflowingOldPath,JsonUtility.ToJson(oldGoldCaptain),new UTF8Encoding(false));
            Check(reports,!CampaignSaveStore.TryLoad(overflowingOldPath,out loaded,out error)&&loaded==null,
                "old health is validated against its old ten-percent cap before migration even when below the new fifteen-percent cap");
            Check(reports,CampaignSaveStore.TryLoad(migratedPath,out loaded,out error)&&loaded.UnassignCaptain(GrowthRules.PioneerCaptainId),
                "migrated free Pioneer captain can be deliberately unassigned");
            string unassignedSnapshot=JsonUtility.ToJson(loaded),unassignedPath=Path.Combine(directory,"pioneer-deliberately-unassigned.json");
            Check(reports,CampaignSaveStore.TrySave(unassignedPath,loaded,out error)
                &&CampaignSaveStore.TryLoad(unassignedPath,out loaded,out error)
                &&JsonUtility.ToJson(loaded)==unassignedSnapshot&&loaded.fleet.All(v=>v.captainId!=GrowthRules.PioneerCaptainId),
                "new-format reload respects a deliberately empty Pioneer slot instead of automatically reappointing its captain");

            string versionTwo = Path.Combine(directory, "version-two.json");
            var supportedTwo = new Campaign { version=2,fleet=new List<Vessel>{Vessel.CreatePioneer()} };
            Check(reports, CampaignSaveStore.TrySave(versionTwo, supportedTwo, out error) && CampaignSaveStore.TryLoad(versionTwo, out loaded, out error) && loaded.version == 3
                &&loaded.fleet[0].captainId==GrowthRules.PioneerCaptainId,
                "supported version two migrates once to version three and the free starting captain");
            var recoveryFleet = Campaign.New(); recoveryFleet.gold = 0; recoveryFleet.fleet = new List<Vessel> { new Vessel(0) { hp = new[] { 25f, 25f } } };
            string recoveryPath = Path.Combine(directory, "defeat-recovery.json");
            Check(reports, CampaignSaveStore.TrySave(recoveryPath, recoveryFleet, out error) && CampaignSaveStore.TryLoad(recoveryPath, out loaded, out error) && loaded.gold == 0 && loaded.fleet[0].Health == .5f,
                "zero-gold defeat recovery fleet is a valid campaign");

            File.WriteAllText(slot, "{broken-json", new UTF8Encoding(false));
            Check(reports, CampaignSaveStore.TryLoad(slot, out loaded, out error) && loaded.gold == 932 && !string.IsNullOrEmpty(error),
                "corrupt primary loads validated prior backup with explicit warning");
            Check(reports, File.ReadAllText(slot) == "{broken-json" && File.ReadAllText(slot + ".bak") == backupBytes,
                "backup recovery is read-only and preserves corrupt primary for diagnosis");
            Check(reports, !CampaignSaveStore.TrySave(slot, Campaign.New(), out error) && File.ReadAllText(slot) == "{broken-json" && File.ReadAllText(slot + ".bak") == backupBytes,
                "saving refuses to overwrite an existing corrupt primary or its valid backup");
            File.WriteAllText(slot + ".bak", "{}", new UTF8Encoding(false));
            Check(reports, !CampaignSaveStore.TryLoad(slot, out loaded, out error) && loaded == null && !string.IsNullOrEmpty(error),
                "corrupt primary and backup report failure instead of creating a new campaign");
            Check(reports, !CampaignSaveStore.TryLoad(Path.Combine(directory, "absent.json"), out loaded, out error) && loaded == null,
                "missing save reports failure without creating a new campaign");
            string missingPrimary = Path.Combine(directory, "missing-primary.json");
            File.WriteAllText(missingPrimary + ".bak", firstBytes, new UTF8Encoding(false));
            Check(reports, CampaignSaveStore.TryLoad(missingPrimary, out loaded, out error) && loaded.gold == 932 && !string.IsNullOrEmpty(error) && !File.Exists(missingPrimary),
                "missing primary can recover valid backup without recreating primary");
            string malformedPath = Path.Combine(directory, "malformed.json");
            foreach (string invalid in new[] { "{}", "[]", "{\"version\":99}", "", "{\"version\":1,\"fleet\":[null]}" })
            {
                File.WriteAllText(malformedPath, invalid, new UTF8Encoding(false));
                Check(reports, !CampaignSaveStore.TryLoad(malformedPath, out loaded, out error) && loaded == null && File.ReadAllText(malformedPath) == invalid,
                    "malformed JSON or incomplete data rejected read-only: " + (invalid == "" ? "empty" : invalid));
            }
            Check(reports, Directory.GetFiles(directory, "*.tmp-*").Length == 0, "validation failures leave no temporary write residue");
            Debug.Log("CAMPAIGN SAVE VERIFICATION: " + reports.Count + " PASSED");
            return reports;
        }
        finally
        {
            string resolved = Path.GetFullPath(directory);
            if (resolved.StartsWith(temporaryRoot, StringComparison.OrdinalIgnoreCase)
                && Path.GetFileName(resolved).StartsWith("treasure-save-check-", StringComparison.Ordinal)
                && Directory.Exists(resolved)) Directory.Delete(resolved, true);
        }
    }
}
