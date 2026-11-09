using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using TreasureRoutes;

public static class ScenarioVariationVerification
{
    public static void Run()
    {
        var checks = new List<string>();
        checks.AddRange(SeaTerrainVerification.Verify());
        checks.AddRange(Verify());
        checks.AddRange(MultiMerchantPatrolVerification.Verify());
        Directory.CreateDirectory("Builds");
        File.WriteAllLines("Builds/scenario-terrain-verification.txt", checks);
        Debug.Log("SCENARIO TERRAIN COMBINED VERIFICATION: " + checks.Count + " PASSED");
    }

    public static IReadOnlyList<string> Verify()
    {
        var checks = new List<string>();
        Action<bool, string> check = (ok, label) =>
        {
            if (!ok) throw new Exception("SCENARIO VARIATION FAILED: " + label);
            checks.Add(label); Debug.Log("PASS: " + label);
        };
        for (int city = 0; city < World.Ports.Length; city++)
        {
            var campaign = Campaign.New();
            Encounter first = ChallengeRules.EncounterFor(campaign, city);
            campaign.clearedOutposts.Add(city); campaign.outpostWins[city] = 1;
            Encounter second = ChallengeRules.EncounterFor(campaign, city);
            check(first.challengeVariant == 0 && second.challengeVariant == 1
                && first.gold == second.gold && first.terrain == second.terrain
                && first.escorts.SequenceEqual(second.escorts) && first.boss == second.boss,
                "city " + city + " rematch changes scenario without adding health, escorts or treasure");
            var battle = new Battle(campaign.fleet, second);
            CheckSpatial(battle);
            var cargo = battle.ships.Where(ship => ship.data.type == 4 && ship.enemy).ToArray();
            check(cargo.All(ship => ship.cells[0].x == 82)
                && cargo[0].cells[0].y == (cargo.Length == 1 ? 49 : 15),
                "city " + city + " rematch has a different off-shoal merchant deployment even without UI formation");
            check(ChallengeRules.VariantLabel(campaign, city).Contains("再战")
                && ChallengeRules.VariantDescription(campaign, city).Contains("3:00"),
                "city " + city + " preview discloses its second encounter route and unchanged departure time");
        }

        var wings = EmptySea(1);
        var emperor = new Ship(new Vessel(3), false, new Vector2Int(28, 32), 0)
            { autoFire = false, aiClock = 100000 };
        wings.ships.Add(emperor);
        check(wings.Navigate(0, new Vector2Int(70, 32), 0)
            && emperor.path.Any(cell => cell.y < wings.Shoals.Min(sand => sand.y)
                || cell.y > wings.Shoals.Max(sand => sand.y)),
            "map two sends an imperial hull through one of the two wings instead of an unchanged straight centre lane");

        var crossSand = EmptySea(1);
        var shooter = new Ship(Vessel.CreatePioneer(), false, new Vector2Int(41, 32), 3)
            { autoFire = false, aiClock = 100000 };
        var target = new Ship(new Vessel(3), true, new Vector2Int(55, 32), 3)
            { autoFire = false, aiClock = 100000 };
        crossSand.ships.Add(shooter); crossSand.ships.Add(target);
        check(crossSand.IsShoal(new Vector2Int(48, 33))
            && (crossSand.HasFiringSolution(shooter, target, 0) || crossSand.HasFiringSolution(shooter, target, 1)),
            "map two central sandbank obstructs movement but does not block a legal cross-bank broadside");

        for (int terrain = 0; terrain < 3; terrain++)
            VerifyEscape(terrain, true, check);
        VerifyEscape(0, false, check);
        Debug.Log("SCENARIO VARIATION VERIFICATION: " + checks.Count + " PASSED");
        return checks;
    }

    static Battle EmptySea(int terrain)
    {
        var battle = new Battle(new List<Vessel>(), new Encounter
            { gold = 0, escorts = new int[0], terrain = terrain });
        battle.ships.Clear(); return battle;
    }

    static void VerifyEscape(int terrain, bool twoMerchants, Action<bool, string> check)
    {
        var encounter = new Encounter { gold = twoMerchants ? 1000 : 360,
            escorts = twoMerchants ? new[] { 3, 2, 1, 0 } : new int[0],
            terrain = terrain, challengeVariant = 1 };
        var battle = new Battle(new List<Vessel>(), encounter);
        var merchants = battle.ships.Where(ship => ship.data.type == 4).ToArray();
        foreach (var ship in battle.ships)
        { ship.autoFire = false; if (ship.data.type != 4) ship.aiClock = 100000; }
        var visited = merchants.Select(ship => new HashSet<Vector2Int>()).ToArray();
        bool stayedInPatrol = true, leftEarly = false;
        while (battle.time < 179.5f)
        {
            battle.Tick(.05f); CheckSpatial(battle);
            for (int index = 0; index < merchants.Length; index++)
            {
                var cargo = merchants[index]; visited[index].Add(cargo.cells[0]);
                leftEarly |= cargo.escaped || cargo.CargoEscaping;
                stayedInPatrol &= cargo.CargoPatrolInitialized && cargo.cells.All(cargo.CargoPatrolBounds.Contains)
                    && (!cargo.moving || cargo.nextCells.All(cargo.CargoPatrolBounds.Contains));
            }
        }
        string label = "rematch terrain " + terrain + (twoMerchants ? " dual merchant" : " Plymouth single merchant");
        check(!leftEarly && stayedInPatrol && visited.All(cells => cells.Count > 30),
            label + " keeps every merchant genuinely patrolling until the existing 180-second deadline");
        while (battle.time < 600 && !merchants.All(ship => ship.escaped))
        { battle.Tick(.05f); CheckSpatial(battle); }
        check(merchants.All(ship => ship.escaped && !ship.surrendered && !ship.sunk
                && ship.cells[0] == ship.CargoEscapeExit)
            && (!twoMerchants || merchants[0].CargoEscapeExit != merchants[1].CargoEscapeExit),
            label + " reaches its disclosed separated exit without collision, teleportation or early departure");
        check(battle.shotEvents == 0 && battle.hitEvents == 0
            && battle.ships.Where(ship => ship.data.type != 4).All(ship => ship.Fighting),
            label + " route works without damaging or deleting escort ships");
    }

    static void CheckSpatial(Battle battle)
    {
        var occupied = new Dictionary<Vector2Int, int>();
        for (int index = 0; index < battle.ships.Count; index++)
        {
            var ship = battle.ships[index]; if (!ship.Active) continue;
            var cells = new HashSet<Vector2Int>(ship.cells);
            if (ship.moving) cells.UnionWith(ship.nextCells);
            foreach (var cell in cells)
            {
                int other;
                if (cell.x < 1 || cell.x >= Battle.Width - 1 || cell.y < 1 || cell.y >= Battle.Height - 1
                    || battle.IsShoal(cell) || (occupied.TryGetValue(cell, out other) && other != index))
                    throw new Exception("Scenario hull/reservation overlap or invalid cell at " + battle.time
                        + ": ship " + index + " cell " + cell + " status " + ship.status);
                occupied[cell] = index;
            }
        }
    }
}
