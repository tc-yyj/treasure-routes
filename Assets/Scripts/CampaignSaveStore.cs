using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace TreasureRoutes
{
    /// <summary>
    /// Validated, atomic campaign storage. Loading is read-only, including legacy
    /// migration and backup recovery. The caller chooses the automatic/manual slot.
    /// </summary>
    public static class CampaignSaveStore
    {
        const long MaximumSaveBytes = 1024 * 1024;
        static readonly object SaveGate = new object();
        static readonly string[] LegacyNames = { "雨燕级轻船", "远航级战船", "堡垒级重船", "皇家旗舰" };

        public static bool TrySave(string path, Campaign campaign, out string error)
        {
            error = "";
            Campaign normalized;
            if (!TryNormalize(campaign, out normalized, out error)) return false;
            string temporary = null;
            lock (SaveGate)
            {
                try
                {
                    if (string.IsNullOrWhiteSpace(path)) { error = "没有指定存档位置。"; return false; }
                    path = Path.GetFullPath(path);
                    if (File.Exists(path))
                    {
                        Campaign existing; string previousError;
                        if (!TryRead(path, out existing, out previousError))
                        {
                            error = "现有存档无法读取，已保留原文件并停止覆盖。" + previousError;
                            return false;
                        }
                    }
                    string directory = Path.GetDirectoryName(path);
                    if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                    temporary = path + ".tmp-" + Guid.NewGuid().ToString("N");
                    string json = JsonUtility.ToJson(normalized, true);
                    using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
                    {
                        writer.Write(json);
                        writer.Flush();
                        stream.Flush(true);
                    }
                    Campaign verified; string validationError;
                    if (!TryRead(temporary, out verified, out validationError))
                    {
                        error = "新存档校验失败，原存档未改变。" + validationError;
                        return false;
                    }
                    // Source, destination and backup share a directory/volume.
                    // Never delete a live slot to emulate replacement: a failed
                    // atomic replace must leave the existing campaign available.
                    if (File.Exists(path)) File.Replace(temporary, path, path + ".bak", true);
                    else File.Move(temporary, path);
                    temporary = null;
                    return true;
                }
                catch (Exception exception)
                {
                    error = "存档未完成，原存档已保留：" + exception.Message;
                    return false;
                }
                finally
                {
                    if (!string.IsNullOrEmpty(temporary))
                    {
                        try { if (File.Exists(temporary)) File.Delete(temporary); }
                        catch { /* A failed temp cleanup must never touch either valid slot. */ }
                    }
                }
            }
        }

        public static bool TryLoad(string path, out Campaign campaign, out string error)
        {
            campaign = null; error = "";
            if (string.IsNullOrWhiteSpace(path)) { error = "没有指定存档位置。"; return false; }
            try
            {
                path = Path.GetFullPath(path);
                string primaryError;
                if (TryRead(path, out campaign, out primaryError)) return true;
                string backupError;
                if (TryRead(path + ".bak", out campaign, out backupError))
                {
                    error = "主存档无法读取，已读取上一份有效备份；原文件未修改。";
                    return true;
                }
                error = "无法读取存档：" + primaryError;
                if (File.Exists(path + ".bak")) error += " 备份也无法读取：" + backupError;
                return false;
            }
            catch (Exception exception)
            {
                campaign = null; error = "无法读取存档：" + exception.Message;
                return false;
            }
        }

        static bool TryRead(string path, out Campaign campaign, out string error)
        {
            campaign = null; error = "";
            try
            {
                if (!File.Exists(path)) { error = "该位置还没有存档。"; return false; }
                long length = new FileInfo(path).Length;
                if (length <= 0 || length > MaximumSaveBytes) { error = "存档文件大小无效。"; return false; }
                string json = File.ReadAllText(path, Encoding.UTF8).Trim();
                if (!json.StartsWith("{", StringComparison.Ordinal) || !json.EndsWith("}", StringComparison.Ordinal))
                { error = "存档内容不完整。"; return false; }
                return TryNormalize(JsonUtility.FromJson<Campaign>(json), out campaign, out error);
            }
            catch (Exception exception) { error = "存档内容无效：" + exception.Message; return false; }
        }

        static bool TryNormalize(Campaign source, out Campaign result, out string error)
        {
            result = null; error = "";
            if (source == null) { error = "存档中没有战役数据。"; return false; }
            if (source.version < 1 || source.version > 3) { error = "该存档版本暂不支持。"; return false; }
            bool legacyGrowth = source.version < 3;
            if (source.gold < 0 || source.earned < 0 || source.raids < 0 || source.retreats < 0 || source.defeats < 0)
            { error = "金币或战役记录无效。"; return false; }
            if (source.port < 0 || source.port >= World.Ports.Length) { error = "存档中的港口不存在。"; return false; }
            if (source.fleet == null || source.fleet.Count < 1 || source.fleet.Count > Rules.FleetLimit)
            { error = "存档舰队必须有1至5艘船。"; return false; }
            var recruited = source.recruitedCaptains ?? new List<string>();
            var ownedCaptains = new HashSet<string>(StringComparer.Ordinal);
            foreach (string captainId in recruited)
                if (GrowthRules.Captain(captainId) == null || !ownedCaptains.Add(captainId))
                { error = "已招募指挥官名单无效或重复。"; return false; }
            var normalizedFleet = new List<Vessel>();
            var identifiers = new HashSet<string>(StringComparer.Ordinal);
            var appointedCaptains = new HashSet<string>(StringComparer.Ordinal);
            int pioneerCount = 0;
            foreach (var vessel in source.fleet)
            {
                if (vessel == null || vessel.type < 0 || vessel.type > 3)
                { error = "存档中包含无效的玩家船型。"; return false; }
                if (vessel.pioneer && vessel.type != 1)
                { error = "开拓号身份只能用于三舱近卫船体。"; return false; }
                if (vessel.stars < 0 || vessel.stars > 3)
                { error = "船只星级必须在零至三星之间。"; return false; }
                if (!string.IsNullOrEmpty(vessel.captainId) && (GrowthRules.Captain(vessel.captainId) == null
                    || !ownedCaptains.Contains(vessel.captainId) || !appointedCaptains.Add(vessel.captainId)))
                { error = "指挥官任命无效、尚未招募或重复指挥多艘船。"; return false; }
                if (string.IsNullOrWhiteSpace(vessel.id) || vessel.id.Length > 80 || vessel.id.Any(char.IsControl) || vessel.id.Any(char.IsWhiteSpace)
                    || !identifiers.Add(vessel.id))
                { error = "存档中的船只编号无效或重复。"; return false; }
                if (string.IsNullOrWhiteSpace(vessel.name) || vessel.name.Length > 48 || vessel.name.Any(char.IsControl))
                { error = "存档中的船名无效。"; return false; }
                if (vessel.hp == null || vessel.hp.Length != Rules.Length[vessel.type])
                { error = "存档中的船舱数量不符合船型。"; return false; }
                string name = vessel.name.Trim();
                // Before the identity field existed, only the starting brig used
                // this name. Do not strengthen ordinary guards or vessels merely
                // named after the new flagship. Validate old HP before scaling.
                bool legacyPioneer = !vessel.pioneer && vessel.type == 1 && name == "晨星号";
                bool pioneer = vessel.pioneer || legacyPioneer;
                if (pioneer && ++pioneerCount > 1)
                { error = "存档舰队不能包含多艘开拓号。"; return false; }
                float sourceMaximum = legacyGrowth ? GrowthRules.LegacyCompartmentHealth(vessel) : vessel.MaxCompartmentHealth;
                float total = 0;
                foreach (float health in vessel.hp)
                {
                    if (float.IsNaN(health) || float.IsInfinity(health) || health < 0 || health > sourceMaximum)
                    { error = "存档中的船舱耐久无效。"; return false; }
                    total += health;
                }
                if (total <= 0) { error = "已经沉没的船不能留在港口舰队中。"; return false; }
                if (name == LegacyNames[vessel.type]) name = Rules.Names[vessel.type];
                if (pioneer && name == "晨星号") name = "开拓号";
                var normalized = new Vessel(vessel.type, name)
                { id = vessel.id, pioneer = pioneer, stars = vessel.stars, captainId = string.IsNullOrEmpty(vessel.captainId) ? null : vessel.captainId,
                    hp = (float[])vessel.hp.Clone() };
                if ((legacyPioneer || legacyGrowth) && sourceMaximum != normalized.MaxCompartmentHealth)
                    for (int part = 0; part < normalized.hp.Length; part++)
                        normalized.hp[part] = vessel.hp[part] == 0 ? 0 : vessel.hp[part] / sourceMaximum * normalized.MaxCompartmentHealth;
                normalizedFleet.Add(normalized);
            }
            var cleared = source.clearedOutposts ?? new List<int>();
            if (cleared.Any(port => port < 0 || port >= World.Ports.Length))
            { error = "已攻克据点的编号无效。"; return false; }
            int[] wins;
            if (legacyGrowth)
            {
                wins = new int[World.Ports.Length];
                foreach (int port in cleared) wins[port] = 1;
            }
            else
            {
                if (source.outpostWins == null || source.outpostWins.Length != World.Ports.Length
                    || source.outpostWins.Any(count => count < 0 || count > 2)
                    || cleared.Any(port => source.outpostWins[port] < 1)
                    || Enumerable.Range(0, source.outpostWins.Length).Any(port => source.outpostWins[port] > 0 && !cleared.Contains(port)))
                { error = "城市成功通关记录无效，每城应为零至两次并与已攻克据点一致。"; return false; }
                wins = (int[])source.outpostWins.Clone();
            }
            result = new Campaign
            {
                version = 3, gold = source.gold, port = source.port, raids = source.raids,
                earned = source.earned, won = source.won, retreats = source.retreats, defeats = source.defeats,
                fleet = normalizedFleet, clearedOutposts = cleared.Distinct().OrderBy(port => port).ToList(),
                recruitedCaptains = recruited.ToList(), outpostWins = wins, tutorialCompleted = source.tutorialCompleted
            };
            if (legacyGrowth) GrowthRules.GrantPioneerCaptain(result, true);
            GrowthRules.GrantUnlockedCaptains(result);
            return true;
        }
    }
}
