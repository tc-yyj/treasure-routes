using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using TreasureRoutes;
using Debug = UnityEngine.Debug;

/// <summary>Runs the same left/right fleet deployments as the playable naval lab to a real result.</summary>
public static class FleetBattleVerification
{
    static readonly List<string> reports = new List<string>();
    static readonly List<string> measurements = new List<string>();

    public static void Run()
    {
        var result = Verify();
        Directory.CreateDirectory("Builds");
        File.WriteAllLines("Builds/full-match-verification.txt", result.Concat(measurements));
    }

    public static IReadOnlyList<string> Verify()
    {
        reports.Clear();
        measurements.Clear();
        VerifyRetargeting();
        foreach (int count in new[] { 1, 3, 5 }) VerifyFullMatch(count);
        Debug.Log("FLEET BATTLE VERIFICATION: " + reports.Count + " PASSED");
        return reports.ToArray();
    }

    static void Check(bool condition, string name, Battle battle = null)
    {
        if (!condition) throw new Exception("FLEET BATTLE CHECK FAILED: " + name
            + (battle == null ? "" : "\n" + Describe(battle)));
        reports.Add(name);
        Debug.Log("PASS: " + name);
    }

    static void VerifyRetargeting()
    {
        var battle = NavalLabScenario.Create(3);
        var player = battle.ships[0];
        int initial = player.targetId;
        battle.Sink(battle.ships[initial]);
        player.aiClock = 0;
        battle.Tick(.05f);
        Check(player.targetId >= 0 && player.targetId != initial
            && battle.ships[player.targetId].Fighting && battle.ships[player.targetId].enemy,
            "exercise attack order chooses another live opponent when its target sinks", battle);

        player.Stop();
        player.aiClock = 0;
        battle.Tick(.05f);
        Check(player.targetId == -1,
            "exercise stop order remains under player control instead of reacquiring a target", battle);

        battle = NavalLabScenario.Create(3);
        battle.fleetExercise = false;
        player = battle.ships[0];
        battle.Sink(battle.ships[player.targetId]);
        player.aiClock = 0;
        battle.Tick(.05f);
        Check(player.targetId == -1, "campaign target loss preserves the existing manual-order behaviour", battle);
    }

    static void VerifyFullMatch(int count)
    {
        var battle = NavalLabScenario.Create(count);
        string label = count + "v" + count;
        var left = battle.ships.Where(s => !s.enemy).ToArray();
        var right = battle.ships.Where(s => s.enemy).ToArray();
        Check(battle.time == 0 && battle.shotEvents == 0 && battle.ships.All(s => !s.moving),
            label + " opening route preview does not advance time, move a hull or fire a cannon", battle);
        Check(battle.ships.All(s => s.path.Count > 0),
            label + " each opening attack order has an actual planned route before unpausing", battle);
        Check(left.Length == count && right.Length == count
            && left.Max(s => s.cells.Max(p => p.x)) < right.Min(s => s.cells.Min(p => p.x)),
            label + " starts as separate left/right fleets", battle);
        Check(battle.ships.SelectMany(s => s.cells).Distinct().Count()
            == battle.ships.Sum(s => s.cells.Count), label + " deployment has no overlapping hull cells", battle);
        Check(Enumerable.Range(0, count).All(i => left[i].data.type == right[i].data.type
            && left[i].heading == 0 && right[i].heading == 2
            && left[i].cells[0].x + right[i].cells[0].x == Battle.Width - 1
            && left[i].cells[0].y == right[i].cells[0].y),
            label + " mirrored fleets initially face toward each other across the sea", battle);
        Check(left.All(s => right.All(t => !battle.HasFiringSolution(s, t, 0) && !battle.HasFiringSolution(s, t, 1)))
            && right.All(s => left.All(t => !battle.HasFiringSolution(s, t, 0) && !battle.HasFiringSolution(s, t, 1))),
            label + " begins before contact with no prearranged broadside firing solution", battle);
        Check(battle.ships.SelectMany(s => s.cells).All(p => p.x >= 1 && p.y >= 1
            && p.x < Battle.Width - 1 && p.y < Battle.Height - 1),
            label + " all starting hull compartments remain inside the navigable sea", battle);
        if (count > 1)
            Check(left.Select(s => s.cells[0].x).Distinct().Count() >= 2
                && right.Select(s => s.cells[0].x).Distinct().Count() >= 2,
                label + " each fleet has forward and rear depth", battle);
        if (count == 5)
        {
            foreach (var fleet in new[] { left, right })
            {
                Vector2 centre = fleet.Single(s => s.data.type == 3).Center;
                Vector2 forward = fleet[0].enemy ? Vector2.left : Vector2.right;
                var expected = new[] { centre, centre + forward * 12, centre - forward * 12,
                    centre + Vector2.up * 12, centre + Vector2.down * 12 };
                string team = fleet[0].enemy ? "enemy" : "player";
                Check(expected.All(p => fleet.Any(s => Vector2.Distance(s.Center, p) <= .5001f))
                    && Vector2.Distance(fleet.Single(s => s.data.type == 2).Center, centre + forward * 12) <= .5001f
                    && Vector2.Distance(fleet.Single(s => s.data.type == 0).Center, centre - forward * 12) <= .5001f,
                    "5v5 " + team + " actual hull centres form a twelve-cell cross, within half a cell, with emperor centre, heavy forward and ranger aft", battle);
                Check(fleet.All(s => fleet.All(t => ReferenceEquals(s, t) || Vector2.Distance(s.Center, t.Center) >= 11.4999f)),
                    "5v5 " + team + " starting ships have physical manoeuvring room between all five hull centres", battle);
            }
        }

        const float step = .05f;
        var startingHeads = battle.ships.Select(s => s.cells[0]).ToArray();
        bool leftMoved = false, rightMoved = false, manoeuvredBeforeFire = false, allHullCellsInside = true;
        var watch = Stopwatch.StartNew();
        var ticks = new List<double>();
        for (int tick = 0; tick < 12000 && !battle.Clear && !battle.Defeated; tick++)
        {
            long started = Stopwatch.GetTimestamp();
            battle.Tick(step);
            ticks.Add((Stopwatch.GetTimestamp() - started) * 1000d / Stopwatch.Frequency);
            allHullCellsInside &= battle.ships.Where(s => s.Active).All(s =>
                s.cells.All(p => p.x >= 1 && p.y >= 1 && p.x < Battle.Width - 1 && p.y < Battle.Height - 1)
                && (!s.moving || s.nextCells.All(p => p.x >= 1 && p.y >= 1 && p.x < Battle.Width - 1 && p.y < Battle.Height - 1)));
            for (int index = 0; index < battle.ships.Count; index++)
                if (battle.ships[index].cells[0] != startingHeads[index])
                {
                    if (battle.ships[index].enemy) rightMoved = true;
                    else leftMoved = true;
                }
            if (battle.shotEvents == 0 && leftMoved && rightMoved) manoeuvredBeforeFire = true;
        }
        watch.Stop();
        Check(battle.Clear || battle.Defeated,
            label + " reaches a genuine fleet victory/defeat within 600 simulated seconds", battle);
        Check(manoeuvredBeforeFire, label + " both fleets manoeuvre from their opening formation before the first shot", battle);
        Check(allHullCellsInside, label + " complete hulls and reserved movement cells remain inside the expanded sea throughout combat", battle);
        Check(battle.shotEvents > 0 && battle.hitEvents > 0 && battle.sinkEvents >= count,
            label + " completes through actual cannon damage and ship sinking", battle);
        Check(battle.ships.All(s => s.data.hp.All(h => h >= 0 && h <= Rules.Health[s.data.type])),
            label + " compartment health stays within its valid range", battle);
        int enemyDrops = battle.ships.Where(s => s.enemy && s.sunk).Sum(s => s.cells.Count * 20);
        int droppedAgain = battle.ships.Count(s => !s.enemy && s.sunk && (s.loot > 0 || s.hasTreasure));
        Check(battle.chests.Count == battle.ships.Count(s => s.enemy && s.sunk) + droppedAgain
            && battle.Unclaimed + battle.HeldGold == enemyDrops,
            label + " enemy loot and any re-dropped player loot preserve the expected chest count and total gold", battle);

        ticks.Sort();
        string result = label + " full match: result=" + (battle.Clear ? "player wins" : "enemy wins")
            + ", simulated=" + battle.time.ToString("F2", CultureInfo.InvariantCulture) + "s"
            + ", shots=" + battle.shotEvents + ", hits=" + battle.hitEvents + ", sunk=" + battle.sinkEvents
            + ", headless wall=" + watch.Elapsed.TotalMilliseconds.ToString("F1", CultureInfo.InvariantCulture) + "ms"
            + ", tick mean=" + ticks.Average().ToString("F3", CultureInfo.InvariantCulture) + "ms"
            + ", p95=" + ticks[(int)((ticks.Count - 1) * .95)].ToString("F3", CultureInfo.InvariantCulture) + "ms"
            + ", max=" + ticks[ticks.Count - 1].ToString("F3", CultureInfo.InvariantCulture) + "ms";
        measurements.Add(result);
        Debug.Log(result);

        for (int tick = 0; tick < 220; tick++) battle.Tick(step);
        Check(battle.shots.Count == 0 && battle.effects.Count == 0,
            label + " projectiles and effects drain after combat ends", battle);
    }

    static string Describe(Battle battle)
    {
        return "time=" + battle.time + " shots=" + battle.shotEvents + " hits=" + battle.hitEvents
            + " | " + string.Join(" | ", battle.ships.Select(s => (s.enemy ? "right " : "left ")
                + s.data.name + " hp=" + string.Join(",", s.data.hp) + " pos=" + s.cells[0]
                + " heading=" + s.heading + " turn=" + s.turnLeft + " path=" + s.path.Count
                + " target=" + s.targetId + " sunk=" + s.sunk));
    }
}
