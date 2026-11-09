using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using TreasureRoutes;

/// <summary>Checks the unique starting ship and reports actual AI duels without demanding a perfect win rate.</summary>
public static class PioneerVerification
{
    static readonly List<string> reports = new List<string>();
    static readonly List<string> balance = new List<string>();

    static void Check(bool condition, string description)
    {
        if (!condition) throw new Exception("PIONEER CHECK FAILED: " + description);
        reports.Add(description); Debug.Log("PASS: " + description);
    }

    static Ship Make(Vessel vessel, bool enemy, int x, int y, int heading = 0)
    {
        return new Ship(vessel, enemy, new Vector2Int(x, y), heading)
        { autoFire = false, aiClock = 100000 };
    }

    static Battle Arena(params Ship[] ships)
    {
        var battle = new Battle(new List<Vessel>(), new Encounter { gold = 0, escorts = new int[0] });
        battle.ships.Clear(); battle.ships.AddRange(ships);
        return battle;
    }

    static void OnlyPart(Ship ship, int part)
    {
        for (int i = 0; i < ship.data.hp.Length; i++) if (i != part) ship.data.hp[i] = 0;
    }

    static void Advance(Battle battle, float seconds)
    {
        for (int tick = 0; tick < Mathf.CeilToInt(seconds / .02f); tick++) battle.Tick(.02f);
    }

    public static IReadOnlyList<string> Verify()
    {
        reports.Clear(); balance.Clear();
        VerifyIdentityAndRepair(); VerifyGuns();
        balance.Add("开拓号对帝王：真实模型 AI 单挑观测；固定战斗随机种子，不代表全部玩家操作或随机分布。");
        balance.Add("开拓号：3舱×130耐久；轻炮28伤害/12格/3秒，重炮45伤害/14格/4秒。");
        balance.Add("帝王：5舱×80耐久；轻炮18伤害/8格/3秒，重炮30伤害/11格/5.5秒。");
        balance.Add("前四局初始双方均有可用侧舷射界，避免仅凭更远射程造成无还手比较；后两局为对向接敌。");
        int wins = 0;
        wins += Duel("公平侧舷·开拓先处理", new Vector2Int(40, 24), 0, new Vector2Int(40, 31), 0, true, false);
        wins += Duel("公平侧舷·帝王先处理", new Vector2Int(40, 24), 0, new Vector2Int(40, 31), 0, true, true);
        wins += Duel("公平侧舷·左右镜像", new Vector2Int(55, 24), 2, new Vector2Int(55, 31), 2, true, false);
        wins += Duel("公平侧舷·船首反向", new Vector2Int(40, 24), 0, new Vector2Int(36, 31), 2, true, true);
        wins += Duel("对向接敌·开拓在左", new Vector2Int(28, 32), 0, new Vector2Int(67, 32), 2, false, false);
        wins += Duel("对向接敌·开拓在右", new Vector2Int(67, 32), 2, new Vector2Int(28, 32), 0, false, true);
        balance.Add("观测胜场：开拓号 " + wins + " / 6。未要求全胜；请结合双方伤害、剩余耐久及接敌方式判断抗衡程度。");
        Directory.CreateDirectory("Builds");
        File.WriteAllText(Path.Combine("Builds", "pioneer-balance.txt"), string.Join("\n", balance));
        foreach (string line in balance) Debug.Log("PIONEER BALANCE: " + line);
        Debug.Log("PIONEER VERIFICATION: " + reports.Count + " PASSED");
        return reports.ToArray();
    }

    static void VerifyIdentityAndRepair()
    {
        var campaign = Campaign.New(); var pioneer = campaign.fleet.Single();
        Check(pioneer.name == "开拓号" && pioneer.IsPioneer && pioneer.type == 1
            && Mathf.Abs(pioneer.MaxCompartmentHealth-136.5f)<.001f && pioneer.hp.Length == 3 && pioneer.hp.All(hp => Mathf.Abs(hp-136.5f)<.001f)
            && pioneer.captainId==GrowthRules.PioneerCaptainId
            && pioneer.Health == 1 && pioneer.Damaged == 0 && campaign.gold == 200,
            "new campaign starts with the unique intact three-compartment Pioneer and unchanged two-hundred gold");
        var copy = pioneer.Copy(); copy.hp[1] = 0;
        Check(copy.IsPioneer && copy.name == pioneer.name && copy.id == pioneer.id
            && Mathf.Abs(copy.MaxCompartmentHealth-136.5f)<.001f && !ReferenceEquals(copy.hp, pioneer.hp) && Mathf.Abs(pioneer.hp[1]-136.5f)<.001f,
            "copying Pioneer preserves its identity and special health while detaching mutable compartment health");
        var renamedCopy = pioneer.Copy(); renamedCopy.name = "试验改名";
        var ordinary = new Vessel(1);
        Check(renamedCopy.IsPioneer && !ordinary.IsPioneer && ordinary.MaxCompartmentHealth == 60
            && ordinary.hp.All(hp => hp == 60) && !new Vessel(1, "开拓号").IsPioneer,
            "Pioneer identity survives renaming and cannot be acquired by an ordinary Guard through its name");

        campaign.fleet.Add(ordinary); campaign.gold = 10000;
        campaign.clearedOutposts.Add(campaign.port);campaign.outpostWins[campaign.port]=1;
        pioneer.hp[0] = 5; pioneer.hp[1] = 0; pioneer.hp[2] = 129; ordinary.hp[0] = 3;
        Check(campaign.RepairCost == 40 && campaign.Repair() && campaign.gold == 9960
            && pioneer.hp.All(hp => Mathf.Abs(hp-136.5f)<.001f) && Mathf.Abs(pioneer.Health-1)<.001f && pioneer.Damaged == 0
            && ordinary.hp.All(hp => hp == 60) && ordinary.Health == 1,
            "port repair restores Pioneer to its exclusive health cap while ordinary Guards remain at sixty per compartment");
        var ship = Make(pioneer, false, 40, 20); var guard = Make(ordinary, false, 50, 20);
        var battle = Arena(ship, guard);
        Check(battle.CannonRange(guard, 0) == 8 && battle.CannonRange(guard, 1) == 11
            && battle.CannonDamage(guard, 0) == 18 && battle.CannonDamage(guard, 1) == 30
            && battle.CannonReloadSeconds(guard, 0) == 3 && battle.CannonReloadSeconds(guard, 1) == 5.5f,
            "ordinary Guard cannons retain their prior range, damage and reload values");
    }

    static void VerifyGuns()
    {
        foreach (var weapon in new[] { new { part = 0, range = 12, damage = 28, reload = 3f },
            new { part = 1, range = 14, damage = 45, reload = 4f } })
        {
            string label = weapon.part == 0 ? "Pioneer light cannon" : "Pioneer heavy cannon";
            var source = Make(Vessel.CreatePioneer(), false, 40, 20); OnlyPart(source, weapon.part);
            Vector2Int origin = source.cells[weapon.part];
            var target = Make(new Vessel(3), true, origin.x, origin.y + weapon.range); OnlyPart(target, 0);
            var battle = Arena(source, target);
            Check(battle.CannonRange(source, weapon.part) == weapon.range
                && battle.CannonDamage(source, weapon.part) == weapon.damage
                && battle.CannonReloadSeconds(source, weapon.part) == weapon.reload
                && battle.CanCannonShoot(source, weapon.part, target, 1) && battle.Fire(0, 1)
                && battle.shots.Count == 1 && battle.shots[0].damage == weapon.damage,
                label + " launches its real projectile at the exact enhanced radial boundary with its declared damage");
            Check(battle.CannonReloadRemaining(source, weapon.part, 1) == weapon.reload
                && battle.CannonReloadRemaining(source, weapon.part, 0) == 0,
                label + " starts only the fired side's exclusive reload duration");

            source = Make(Vessel.CreatePioneer(), false, 40, 20); OnlyPart(source, weapon.part);
            target = Make(new Vessel(3), true, origin.x, origin.y + weapon.range + 1); OnlyPart(target, 0);
            battle = Arena(source, target);
            Check(!battle.CanCannonShoot(source, weapon.part, target, 1) && !battle.Fire(0, 1)
                && battle.CannonReloadRemaining(source, weapon.part, 1) == 0,
                label + " rejects a point outside its actual enhanced radius without spending reload");
            int diagonal = weapon.range / 2;
            target.cells[0] = origin + new Vector2Int(diagonal, diagonal);
            bool edgeIncluded = battle.CanCannonShoot(source, weapon.part, target, 1);
            target.cells[0] += Vector2Int.right;
            Check(edgeIncluded && !battle.CanCannonShoot(source, weapon.part, target, 1),
                label + " preserves its ninety-degree sector edge despite the extra range");

            source = Make(Vessel.CreatePioneer(), false, 40, 20); OnlyPart(source, weapon.part);
            target = Make(new Vessel(3), true, origin.x, origin.y + 5); OnlyPart(target, 0);
            battle = Arena(source, target);
            float initialHealth = target.data.hp[0];
            for (int attempt = 0; attempt < 12 && target.data.hp[0] == initialHealth; attempt++)
            {
                battle.Fire(0, 1); Advance(battle, 1);
                if (target.data.hp[0] == initialHealth) Advance(battle, weapon.reload);
            }
            Check(battle.hitEvents > 0 && initialHealth - target.data.hp[0] == weapon.damage,
                label + " causes the exact enhanced damage through a real projectile impact");

            source = Make(Vessel.CreatePioneer(), false, 40, 20); OnlyPart(source, weapon.part);
            target = Make(new Vessel(3), true, origin.x, origin.y + 5); OnlyPart(target, 0);
            battle = Arena(source, target); battle.Fire(0, 1);
            Advance(battle, weapon.reload - .1f);
            bool lockedBeforeReady = battle.CannonReloadRemaining(source, weapon.part, 1) > 0 && !battle.Fire(0, 1);
            Advance(battle, .15f);
            Check(lockedBeforeReady && battle.CannonReloadRemaining(source, weapon.part, 1) == 0 && battle.Fire(0, 1),
                label + " refuses early reuse and becomes available after its actual timed reload");
        }
    }

    static int Duel(string label, Vector2Int pioneerHead, int pioneerHeading,
        Vector2Int emperorHead, int emperorHeading, bool mutualInitialFire, bool emperorFirst)
    {
        var pioneer = Make(Vessel.CreatePioneer(), false, pioneerHead.x, pioneerHead.y, pioneerHeading);
        var emperor = Make(new Vessel(3), true, emperorHead.x, emperorHead.y, emperorHeading);
        var battle = emperorFirst ? Arena(emperor, pioneer) : Arena(pioneer, emperor);
        int pioneerIndex = battle.ships.IndexOf(pioneer), emperorIndex = battle.ships.IndexOf(emperor);
        if (mutualInitialFire)
            Check((battle.HasFiringSolution(pioneer, emperor, 0) || battle.HasFiringSolution(pioneer, emperor, 1))
                && (battle.HasFiringSolution(emperor, pioneer, 0) || battle.HasFiringSolution(emperor, pioneer, 1)),
                label + " begins with both sides already able to return broadside fire");
        foreach (var ship in battle.ships) { ship.autoFire = true; ship.aiClock = 0; }
        battle.Attack(pioneerIndex, emperorIndex); battle.Attack(emperorIndex, pioneerIndex);
        float pioneerInitial = pioneer.data.hp.Sum(), emperorInitial = emperor.data.hp.Sum();
        int pioneerShots = 0, emperorShots = 0;
        var seen = new HashSet<Shot>();
        for (int tick = 0; tick < 6000 && !battle.Clear && !battle.Defeated; tick++)
        {
            battle.Tick(.05f);
            foreach (var shot in battle.shots)
                if (seen.Add(shot))
                {
                    if (shot.source == pioneerIndex) pioneerShots++;
                    if (shot.source == emperorIndex) emperorShots++;
                }
        }
        float pioneerRemaining = pioneer.data.hp.Sum(), emperorRemaining = emperor.data.hp.Sum();
        bool won = emperor.sunk && !pioneer.sunk;
        string outcome = won ? "开拓号胜" : pioneer.sunk && !emperor.sunk ? "帝王胜"
            : pioneer.sunk && emperor.sunk ? "同归于尽" : "300秒未分胜负";
        string row = label + "：" + outcome + "；" + battle.time.ToString("F2") + "秒；剩余耐久 开拓 "
            + pioneerRemaining.ToString("F0") + "/" + pioneerInitial.ToString("F0") + "，帝王 "
            + emperorRemaining.ToString("F0") + "/" + emperorInitial.ToString("F0")
            + "；发炮 开拓 " + pioneerShots + " / 帝王 " + emperorShots
            + "；实际造成伤害 开拓 " + (emperorInitial - emperorRemaining).ToString("F0")
            + " / 帝王 " + (pioneerInitial - pioneerRemaining).ToString("F0");
        balance.Add(row);
        if (mutualInitialFire)
            Check(pioneerShots > 0 && emperorShots > 0 && pioneerRemaining < pioneerInitial && emperorRemaining < emperorInitial,
                label + " records actual shots and hull damage from both sides, not a one-sided range demonstration");
        else Check(pioneerShots + emperorShots > 0 && battle.hitEvents > 0,
            label + " closes from an encounter and exchanges real combat damage");
        return won ? 1 : 0;
    }
}
