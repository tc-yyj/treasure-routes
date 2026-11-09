using System;
using System.Collections.Generic;
using System.Linq;

namespace TreasureRoutes
{
    public partial class Campaign
    {
        // Missing fields in older version-one saves are treated as fresh progress.
        public List<int> clearedOutposts = new List<int>();
        public int[] outpostWins = new int[10];
        public int retreats, defeats;
    }

    public static class ChallengeRules
    {
        // IDs follow World.Ports and deliberately preserve the original eight ports.
        // The two Atlantic branches must both be secured before the royal convoy.
        static readonly int[][] requirements = {
            new int[0], new[] { 0 }, new[] { 1 }, new[] { 4, 6 }, new[] { 8 },
            new[] { 4 }, new[] { 9 }, new[] { 6 }, new[] { 2 }, new[] { 2 }
        };
        static readonly int[][] escorts = {
            new int[0], new[] { 0 }, new[] { 1, 0 }, new[] { 3, 2, 1, 0 }, new[] { 2, 1, 0 },
            new[] { 0, 0 }, new[] { 2, 1, 1 }, new[] { 1, 0 }, new[] { 1, 1 }, new[] { 2, 0 }
        };
        static readonly int[] cargoGold = { 360, 500, 640, 1000, 900, 560, 940, 600, 760, 800 };
        static readonly int[] terrainTypes = { 0, 1, 0, 0, 2, 1, 2, 2, 1, 1 };
        static readonly string[] titles = {
            "普利茅斯 · 初次截获", "北海轻型护航队", "里斯本远洋船队", "皇家珍宝船队",
            "哈瓦那集结舰队", "韦拉克鲁斯运金队", "卡塔赫纳重装护航队", "波托韦洛转运队",
            "伯南布哥大西洋船队", "埃尔米纳黄金护航队"
        };
        static readonly string[] recommendations = {
            "建议 1 艘近卫", "建议 近卫 + 游骑兵", "建议 3 艘：近卫×2、游骑兵×1",
            "建议 5 艘满编，以近卫与具装为主", "建议 4 艘，至少含 1 艘具装",
            "建议 3 艘轻中型战舰", "建议 4—5 艘，至少含 1 艘具装",
            "建议 3 艘，至少含 1 艘近卫", "建议 3 艘，至少含 2 艘近卫",
            "建议 3 艘，至少含 1 艘具装"
        };

        static bool Valid(int id) { return id >= 0 && id < requirements.Length && id < World.Ports.Length; }
        public const int MaxWins = 2;
        public static int WonCount(Campaign campaign, int id)
        {
            if (campaign == null || !Valid(id)) return 0;
            if (campaign.outpostWins != null && id < campaign.outpostWins.Length)
                return Math.Max(campaign.outpostWins[id], IsCleared(campaign, id) ? 1 : 0);
            return IsCleared(campaign, id) ? 1 : 0;
        }
        public static bool CanChallenge(Campaign campaign, int id)
        { return IsUnlocked(campaign, id) && WonCount(campaign, id) < MaxWins; }
        static void EnsureWins(Campaign campaign)
        {
            if (campaign.outpostWins != null && campaign.outpostWins.Length == World.Ports.Length) return;
            campaign.outpostWins = new int[World.Ports.Length];
            for (int i = 0; i < campaign.outpostWins.Length; i++)
                if (IsCleared(campaign, i)) campaign.outpostWins[i] = 1;
        }
        public static bool RecordVictory(Campaign campaign, int id)
        {
            if (!CanChallenge(campaign, id)) return false;
            if (!IsCleared(campaign, id)) return MarkCleared(campaign, id);
            EnsureWins(campaign);
            campaign.outpostWins[id] = WonCount(campaign, id) + 1;
            return true;
        }
        public static bool IsCleared(Campaign campaign, int id)
        {
            return campaign != null && Valid(id) && campaign.clearedOutposts != null
                && campaign.clearedOutposts.Contains(id);
        }
        public static bool IsUnlocked(Campaign campaign, int id)
        {
            return campaign != null && Valid(id)
                && (IsCleared(campaign, id) || requirements[id].All(prerequisite => IsCleared(campaign, prerequisite)));
        }
        public static string RequirementText(Campaign campaign, int id)
        {
            if (!Valid(id)) return "无效据点";
            if (IsCleared(campaign, id)) return WonCount(campaign, id) >= MaxWins
                ? "已胜2/2 · 挑战完成，可停靠补给" : "已胜1/2 · 还可成功挑战一次";
            if (IsUnlocked(campaign, id)) return "已解锁 · 可直接挑战";
            return "需先完成：" + string.Join("、", requirements[id]
                .Where(prerequisite => !IsCleared(campaign, prerequisite)).Select(prerequisite => World.Ports[prerequisite].name));
        }
        public static Encounter EncounterFor(int id)
        {
            if (!Valid(id)) throw new ArgumentOutOfRangeException("id", "不存在的据点编号。");
            return new Encounter { title = titles[id], gold = cargoGold[id], terrain = terrainTypes[id],
                escorts = (int[])escorts[id].Clone(), boss = id == 3 };
        }
        public static Encounter EncounterFor(Campaign campaign, int id)
        {
            Encounter encounter = EncounterFor(id);
            encounter.challengeVariant = WonCount(campaign, id) > 0 ? 1 : 0;
            if (encounter.challengeVariant > 0)
                encounter.title = (id == 0 ? "普利茅斯转运船" : titles[id]) + " · 再战";
            return encounter;
        }
        public static string VariantLabel(Campaign campaign, int id)
        {
            if (!Valid(id)) return "";
            return WonCount(campaign, id) > 0
                ? (cargoGold[id] > 500 ? "再战 · 分路突围" : "再战 · 侧翼转运")
                : "首战 · 常规护航";
        }
        public static string VariantDescription(Campaign campaign, int id)
        {
            if (!Valid(id)) return "";
            if (WonCount(campaign, id) == 0)
                return "货船在护航区巡航，3:00后沿东侧航道撤离。";
            return cargoGold[id] > 500
                ? "护卫分守两翼；3:00后两艘货船分别向东北、东南出口突围。"
                : "货船改在南翼巡航；3:00后直接驶向东南出口，提前截住侧翼。";
        }
        public static string Recommended(int id)
        {
            return Valid(id) ? recommendations[id] : "";
        }
        public static bool MarkCleared(Campaign campaign, int id)
        {
            if (!IsUnlocked(campaign, id) || IsCleared(campaign, id)) return false;
            if (campaign.clearedOutposts == null) campaign.clearedOutposts = new List<int>();
            campaign.clearedOutposts.Add(id);
            EnsureWins(campaign);
            campaign.outpostWins[id] = 1;
            return true;
        }
        public static bool ObjectiveComplete(Battle battle, int id)
        {
            if (battle == null || !Valid(id) || !battle.Clear || battle.Defeated) return false;
            var opponents = battle.ships.Where(ship => ship.enemy).ToList();
            var cargo = opponents.Where(ship => ship.data.type == 4).ToList();
            if (cargo.Count == 0 || opponents.Where(ship => ship.data.type != 4).Any(ship => !ship.sunk)) return false;
            if (cargo.Any(ship => ship.escaped || !(ship.surrendered || ship.searched || ship.sunk))) return false;
            return id != 3 || (battle.boss && battle.Victory);
        }
    }
}
