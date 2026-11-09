using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using TreasureRoutes;

public static class MerchantPatrolVerification
{
    static readonly List<string> reports = new List<string>();
    static void Check(bool ok, string description)
    {
        if (!ok) throw new Exception("MERCHANT PATROL CHECK FAILED: " + description);
        reports.Add(description); Debug.Log("PASS: " + description);
    }

    static Battle Create(bool large, out Ship cargo, bool guarded = false)
    {
        var battle = new Battle(new List<Vessel>(), new Encounter { gold = 200, escorts = guarded ? new[] { 0 } : new int[0] });
        cargo = battle.ships.Last();
        if (large)
        {
            cargo.heading = 2; cargo.cells.Clear();
            for (int part = 0; part < cargo.data.hp.Length; part++) cargo.cells.Add(new Vector2Int(81 + part, 32));
            cargo.cargoWaypoint = 1; battle.fleetExercise = true;
        }
        foreach (var ship in battle.ships)
        {
            ship.autoFire = false;
            if (ship.data.type != 4) ship.aiClock = 100000;
        }
        return battle;
    }

    static bool InsidePatrol(Ship cargo)
    {
        return cargo.CargoPatrolInitialized && cargo.cells.All(cell => cargo.CargoPatrolBounds.Contains(cell))
            && (!cargo.moving || cargo.nextCells.All(cell => cargo.CargoPatrolBounds.Contains(cell)));
    }

    public static IReadOnlyList<string> Verify()
    {
        reports.Clear();
        VerifyDeployment(false); VerifyDeployment(true);
        VerifyBlockedCourse(); VerifyBlockedTurn(); VerifyTurnTransition(); VerifySurrender(); VerifyClockEquivalence();
        Debug.Log("MERCHANT PATROL VERIFICATION: " + reports.Count + " PASSED");
        return reports.ToArray();
    }

    static void VerifyDeployment(bool large)
    {
        string label = large ? "large convoy deployment" : "opening convoy deployment";
        Ship cargo; var battle = Create(large, out cargo);
        Vector2Int expectedCenter = Vector2Int.RoundToInt(cargo.Center);
        int escapeWaypoint = cargo.cargoWaypoint;
        Check(!cargo.CargoPatrolInitialized, label + " leaves patrol initialization until the first actual cargo decision");
        var visited = new HashSet<Vector2Int>();
        bool bounded = true, turned = false, straight = false, correctSpeed = true;
        float idle = 0, longestIdle = 0;
        for (int tick = 0; tick < 3590; tick++)
        {
            Vector2 before = cargo.Position(); battle.Tick(.05f);
            bounded &= InsidePatrol(cargo) && !cargo.escaped && !cargo.CargoEscaping && cargo.cargoWaypoint == escapeWaypoint;
            visited.Add(cargo.cells[0]);
            if (cargo.moving)
            {
                turned |= cargo.Turning; straight |= !cargo.Turning;
                correctSpeed &= Mathf.Abs(cargo.Speed - Rules.Speed[4] * (cargo.Turning ? .5f : 1f)) < .0001f;
            }
            idle = Vector2.Distance(before, cargo.Position()) < .00001f ? idle + .05f : 0;
            longestIdle = Mathf.Max(longestIdle, idle);
        }
        Check(cargo.CargoPatrolCenter == expectedCenter && bounded && visited.Count > 30 && turned && straight && correctSpeed,
            label + " moves around its real initial location, turns at half speed and remains inside a bounded circuit before 180 seconds");
        Check(longestIdle < 2 && cargo.status.Contains("巡航"),
            label + " keeps circulating instead of becoming a stationary target between waypoints");
        bool continuous = true;
        for (int tick = 0; tick < 50 && !cargo.CargoEscaping; tick++)
        {
            Vector2[] before = Enumerable.Range(0, cargo.cells.Count).Select(cargo.Position).ToArray();
            battle.Tick(.05f);
            for (int part = 0; part < before.Length; part++)
                continuous &= Vector2.Distance(before[part], cargo.Position(part)) <= .06f;
        }
        Check(battle.RetreatUnlocked && cargo.CargoEscaping && continuous && !cargo.escaped,
            label + " switches to escape at 180 seconds without teleporting any compartment");
        bool valid = true;
        for (int tick = 0; tick < 6500 && !cargo.escaped; tick++)
        {
            battle.Tick(.1f);
            valid &= cargo.cells.All(cell => cell.x > 0 && cell.x < Battle.Width - 1 && cell.y > 0 && cell.y < Battle.Height - 1);
        }
        Check(cargo.escaped && !cargo.surrendered && valid && cargo.cells[0] == new Vector2Int(Battle.Width - 2, Battle.Height - 4),
            label + " completes the original eastern exit route from its current patrol position");
    }

    static void VerifyBlockedCourse()
    {
        Ship cargo; var battle = Create(false, out cargo);
        battle.Tick(.05f);
        // The initial route is already reserved toward top-right. Place a
        // stationary friendly escort across that future station after planning,
        // so the merchant must react to a newly obstructed course.
        RectInt bounds = cargo.CargoPatrolBounds;
        var escort = new Ship(new Vessel(1), true, new Vector2Int(bounds.xMax - 1, bounds.yMin), 0)
        { autoFire = false, aiClock = 100000 };
        battle.ships.Add(escort);
        bool noOverlap = true, bounded = true;
        float idle = 0, longestIdle = 0;
        var visited = new HashSet<Vector2Int>();
        for (int tick = 0; tick < 2400; tick++)
        {
            Vector2 before = cargo.Position(); battle.Tick(.05f);
            noOverlap &= !cargo.cells.Intersect(escort.cells).Any()
                && (!cargo.moving || !cargo.nextCells.Intersect(escort.cells).Any());
            bounded &= InsidePatrol(cargo) && !cargo.CargoEscaping;
            visited.Add(cargo.cells[0]);
            idle = Vector2.Distance(before, cargo.Position()) < .00001f ? idle + .05f : 0;
            longestIdle = Mathf.Max(longestIdle, idle);
        }
        Check(noOverlap && bounded && visited.Count > 25 && longestIdle < 3,
            "a stationary escort blocking the already-planned corner makes cargo reroute without collision or an indefinite stall");
    }

    static void VerifyBlockedTurn()
    {
        Ship cargo; var battle = Create(false, out cargo);
        for (int tick = 0; tick < 1500; tick++)
        {
            battle.Tick(.05f);
            if (cargo.Turning && cargo.moving && cargo.progress >= .3f && cargo.progress <= .6f) break;
        }
        Check(cargo.Turning && cargo.moving, "blocked-turn sample first reaches a real moving patrol bend");
        Vector2Int blockedCell = cargo.nextCells[0] + Rules.Dirs[cargo.heading];
        int guardHeading = (cargo.heading + 1) % 4;
        var escort = new Ship(new Vessel(0), true, blockedCell, guardHeading)
        { autoFire = false, aiClock = 100000, targetId = -1 };
        cargo.guards.Add(battle.ships.Count); battle.ships.Add(escort);
        Vector2 guardStart = escort.Center;
        bool noOverlap = true, cargoResumed = false, escortYielded = false;
        for (int tick = 0; tick < 500; tick++)
        {
            battle.Tick(.05f);
            noOverlap &= !cargo.cells.Intersect(escort.cells).Any()
                && (!cargo.moving || !cargo.nextCells.Intersect(escort.cells).Any());
            escortYielded |= Vector2.Distance(guardStart, escort.Center) > 1;
            cargoResumed |= cargo.cells[0] == blockedCell;
        }
        Check(noOverlap && escortYielded && cargoResumed && !cargo.escaped && InsidePatrol(cargo),
            "a bound NPC escort blocking an already-started turn gives way and lets cargo straighten without collision or teleportation");
    }

    static void VerifyTurnTransition()
    {
        Ship cargo; var battle = Create(false, out cargo);
        for (int tick = 0; tick < 1500; tick++)
        {
            battle.Tick(.05f);
            if (cargo.Turning && cargo.moving && cargo.progress >= .3f && cargo.progress <= .6f) break;
        }
        Check(cargo.Turning && cargo.moving, "escape-transition sample uses an actual ongoing patrol turn");
        var current = cargo.cells.ToArray(); var reserved = cargo.nextCells.ToArray();
        float progress = cargo.progress; int remainingTurn = cargo.turnLeft, heading = cargo.heading;
        battle.time = Battle.RetreatUnlockTime - .02f; // Time fixture around a real bent hull.
        battle.Tick(.05f);
        Check(cargo.CargoEscaping && cargo.Turning && cargo.heading == heading && cargo.turnLeft == remainingTurn
            && cargo.cells.SequenceEqual(current) && cargo.nextCells.SequenceEqual(reserved) && cargo.progress > progress,
            "the 180-second transition preserves a turn's current cell reservation, heading and progress instead of snapping the hull");
        for (int tick = 0; tick < 500 && cargo.Turning; tick++) battle.Tick(.05f);
        Check(!cargo.Turning && cargo.CargoEscaping && !cargo.escaped,
            "cargo finishes straightening its current turn before planning the escape route");
    }

    static void VerifySurrender()
    {
        Ship cargo; var battle = Create(false, out cargo, true);
        for (int tick = 0; tick < 300; tick++) battle.Tick(.05f);
        Check(cargo.CargoPatrolInitialized && cargo.cells[0] != new Vector2Int(43, 17),
            "surrender sample first moves cargo through its real patrol");
        battle.Sink(battle.ships[0]); battle.CheckSurrenders();
        Vector2[] stopped = Enumerable.Range(0, cargo.cells.Count).Select(cargo.Position).ToArray();
        battle.time = Battle.RetreatUnlockTime;
        for (int tick = 0; tick < 200; tick++) battle.Tick(.05f);
        Check(cargo.surrendered && !cargo.escaped && !cargo.moving && cargo.path.Count == 0
            && Enumerable.Range(0, cargo.cells.Count).All(part => cargo.Position(part) == stopped[part]),
            "patrolling cargo whose bound escort sinks stops on surrender and remains stopped after the escape deadline");
    }

    static void VerifyClockEquivalence()
    {
        var battles = new Battle[3]; var merchants = new Ship[3];
        for (int i = 0; i < 3; i++) battles[i] = Create(true, out merchants[i]);
        for (int speed = 1; speed <= 3; speed++)
            for (int frame = 0; frame < 1200 / speed; frame++) battles[speed - 1].AdvanceRealtime(.1f, speed);
        Check(merchants.All(ship => !ship.CargoEscaping && InsidePatrol(ship)) && SameCargo(merchants[0], merchants[1])
            && SameCargo(merchants[0], merchants[2]),
            "1x, 2x and 3x produce identical moving patrol positions, turns and remaining routes at 120 simulated seconds");
        for (int speed = 1; speed <= 3; speed++)
            for (int frame = 0; frame < 660 / speed; frame++) battles[speed - 1].AdvanceRealtime(.1f, speed);
        Check(merchants.All(ship => ship.CargoEscaping && !ship.escaped) && SameCargo(merchants[0], merchants[1])
            && SameCargo(merchants[0], merchants[2]),
            "1x, 2x and 3x preserve identical cargo state after transitioning from patrol to escape");
    }

    static bool SameCargo(Ship a, Ship b)
    {
        return a.cells.SequenceEqual(b.cells) && a.path.SequenceEqual(b.path) && a.heading == b.heading
            && a.turnLeft == b.turnLeft && a.moving == b.moving && Mathf.Abs(a.progress - b.progress) < .0001f
            && a.cargoWaypoint == b.cargoWaypoint && a.CargoPatrolCenter == b.CargoPatrolCenter
            && a.CargoPatrolBounds.Equals(b.CargoPatrolBounds)
            && Enumerable.Range(0, a.cells.Count).All(part => Vector2.Distance(a.Position(part), b.Position(part)) < .0001f);
    }
}
