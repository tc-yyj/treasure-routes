using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using TreasureRoutes;

/// <summary>Behavioural checks for the expanded P0.6 sea and unchanged movement rules.</summary>
public static class BattleSpaceVerification
{
    public static IReadOnlyList<string> Verify()
    {
        var reports = new List<string>();
        Action<bool, string> check = (condition, name) =>
        {
            if (!condition) throw new Exception("BATTLE SPACE CHECK FAILED: " + name);
            reports.Add(name);
            Debug.Log("PASS: " + name);
        };

        check(Battle.Width == 96 && Battle.Height == 64,
            "expanded sea provides 96 by 64 logical cells");

        var battle = new Battle(new List<Vessel>(), new Encounter { gold = 200, escorts = new int[0] });
        battle.ships.Clear();
        var ship = new Ship(new Vessel(3), false, new Vector2Int(12, 10), 0)
        { autoFire = false, aiClock = 10000 };
        battle.ships.Add(ship);
        var destination = new Vector2Int(88, 56);
        var route = battle.FindPath(0, destination, 1);
        check(route != null && route.Count > 0 && route[route.Count - 1] == destination
            && route.All(p => p.x >= 1 && p.y >= 1 && p.x < Battle.Width - 1 && p.y < Battle.Height - 1),
            "a five-compartment ship can plan into the expanded southeast sea within the bounded path search");
        check(battle.FindPath(0, new Vector2Int(Battle.Width - 1, 30)) == null
            && battle.FindPath(0, new Vector2Int(30, Battle.Height - 1)) == null,
            "expanded sea retains its impassable outside boundary");

        check(battle.Navigate(0, new Vector2Int(70, 10)),
            "player movement can target water beyond the former right map edge");
        for (int tick = 0; tick < 1300 && (ship.path.Count > 0 || ship.moving); tick++) battle.Tick(.1f);
        check(ship.cells[0] == new Vector2Int(70, 10) && !ship.moving,
            "a direct player order actually reaches the newly available sea");

        ship.turnLeft = 0;
        float straightSpeed = ship.Speed;
        ship.turnLeft = ship.cells.Count - 1;
        check(Mathf.Abs(straightSpeed - Rules.Speed[3]) < .0001f
            && Mathf.Abs(ship.Speed - straightSpeed * .5f) < .0001f,
            "larger sea preserves class fixed speed and half-speed turns");

        // An unescorted, undamaged cargo ship must still have a reachable exit.
        // This runs its actual decision/movement sequence, not a handcrafted route.
        battle = new Battle(new List<Vessel>(), new Encounter { gold = 200, escorts = new int[0] });
        var cargo = battle.ships.Single();
        var initialCargoCells = cargo.cells.ToArray();
        bool stayedOnPatrol = true, patrolTurned = false;
        var patrolCells = new HashSet<Vector2Int>();
        for (int tick = 0; tick < 1799; tick++)
        {
            battle.Tick(.1f);
            stayedOnPatrol &= cargo.CargoPatrolInitialized && cargo.cells.All(p => cargo.CargoPatrolBounds.Contains(p))
                && !cargo.CargoEscaping && !cargo.escaped && cargo.cargoWaypoint == 0;
            patrolCells.Add(cargo.cells[0]); patrolTurned |= cargo.Turning;
        }
        check(battle.time > 179.8f && battle.time < 180f && stayedOnPatrol && patrolTurned
            && patrolCells.Count > 20 && !battle.RetreatUnlocked,
            "cargo actually moves and turns within its patrol circuit for 179.9 seconds without beginning its exit route");
        // Float accumulation need not land on an exact decimal. Crossing the
        // threshold through real Tick calls must begin the normal escape sequence.
        for (int tick = 0; tick < 6 && !battle.RetreatUnlocked; tick++) battle.Tick(.05f);
        check(battle.RetreatUnlocked && cargo.CargoEscaping && !cargo.escaped,
            "cargo changes from bounded patrol to escape only after the three-minute threshold is crossed");
        bool stayedInside = true;
        for (int tick = 0; tick < 6000 && !cargo.escaped; tick++)
        {
            battle.Tick(.1f);
            stayedInside &= cargo.cells.All(p => p.x >= 1 && p.y >= 1
                && p.x < Battle.Width - 1 && p.y < Battle.Height - 1);
        }
        check(cargo.escaped && !cargo.surrendered && stayedInside
            && cargo.cells[0].x == Battle.Width - 2 && cargo.cells[0].y == Battle.Height - 4,
            "cargo follows the larger sea perimeter and escapes from its new far exit without leaving bounds");

        battle = new Battle(new List<Vessel>(), new Encounter { gold = 200, escorts = new[] { 0 } });
        cargo = battle.ships.Last(); initialCargoCells = cargo.cells.ToArray();
        battle.Sink(battle.ships[0]); battle.CheckSurrenders();
        battle.time = Battle.RetreatUnlockTime;
        for (int tick = 0; tick < 20; tick++) battle.Tick(.05f);
        check(cargo.surrendered && !cargo.escaped && !cargo.moving && cargo.path.Count == 0
            && cargo.cells.SequenceEqual(initialCargoCells),
            "cargo whose escorts sink still surrenders and does not resume flight at three minutes");

        // AdvanceRealtime is the same clock used by the in-game 1x/2x switch.
        // Disable player orders and all shooting so elapsed simulation time is
        // the only cause of the cargo and retreat state changing here.
        var normal = new Battle(new List<Vessel> { new Vessel(1) },
            new Encounter { gold = 200, escorts = new int[0] });
        var doubled = new Battle(new List<Vessel> { new Vessel(1) },
            new Encounter { gold = 200, escorts = new int[0] });
        foreach (var clockBattle in new[] { normal, doubled })
            foreach (var vessel in clockBattle.ships)
            {
                vessel.autoFire = false;
                if (!vessel.enemy) vessel.aiClock = 100000;
            }
        for (int frame = 0; frame < 895; frame++)
        { normal.AdvanceRealtime(.1f, 1); doubled.AdvanceRealtime(.1f, 2); }
        check(!normal.RetreatUnlocked && !doubled.RetreatUnlocked
            && !normal.ships.Last().CargoEscaping && !doubled.ships.Last().CargoEscaping
            && normal.ships.Last().cells.All(p => normal.ships.Last().CargoPatrolBounds.Contains(p))
            && doubled.ships.Last().cells.All(p => doubled.ships.Last().CargoPatrolBounds.Contains(p)),
            "both 1x and 2x keep cargo on bounded patrol until their simulation clock reaches three minutes");
        for (int frame = 0; frame < 10; frame++)
        { normal.AdvanceRealtime(.1f, 1); doubled.AdvanceRealtime(.1f, 2); }
        check(!normal.CanRetreat && doubled.CanRetreat && normal.time < 91 && doubled.time > 180
            && !normal.ships.Last().CargoEscaping && doubled.ships.Last().CargoEscaping,
            "at about ninety real-time seconds only the 2x clock has unlocked retreat and changed cargo patrol into flight");
        for (int frame = 0; frame < 905; frame++) normal.AdvanceRealtime(.1f, 1);
        check(Mathf.Abs(normal.time - doubled.time) < .001f && normal.CanRetreat && doubled.CanRetreat
            && Vector2.Distance(normal.ships.Last().Position(), doubled.ships.Last().Position()) < .001f,
            "1x and 2x produce identical retreat and cargo state when compared at the same simulated time");

        Debug.Log("BATTLE SPACE VERIFICATION: " + reports.Count + " PASSED");
        return reports;
    }
}
