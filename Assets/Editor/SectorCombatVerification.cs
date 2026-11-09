using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using TreasureRoutes;

/// <summary>Behavioural checks for the P0.4 per-cannon circular broadside sectors.</summary>
public static class SectorCombatVerification
{
    static readonly List<string> reports = new List<string>();

    public static IReadOnlyList<string> Verify()
    {
        reports.Clear();
        VerifyRotatedBroadsides();
        VerifySectorEdges();
        VerifyRealCannonRanges();
        VerifyOnlyEligibleCompartmentIsAimedAt();
        VerifyMovingPositions();
        VerifyDestroyedCannon();
        VerifyAttackFromOutsideSector();
        Debug.Log("SECTOR COMBAT VERIFICATION: " + reports.Count + " PASSED");
        return reports.ToArray();
    }

    static void Check(bool condition, string name, Battle battle = null)
    {
        if (!condition)
            throw new Exception("SECTOR COMBAT CHECK FAILED: " + name + (battle == null ? "" : "\n" + Describe(battle)));
        reports.Add(name);
        Debug.Log("PASS: " + name);
    }

    static Ship MakeShip(int type, bool enemy, int x, int y, int heading = 0)
    {
        return new Ship(new Vessel(type), enemy, new Vector2Int(x, y), heading)
        { autoFire = false, aiClock = 10000 };
    }

    static Battle Arena(params Ship[] ships)
    {
        var battle = new Battle(new List<Vessel>(), new Encounter { gold = 180, escorts = new int[0] });
        battle.ships.Clear();
        battle.ships.AddRange(ships);
        return battle;
    }

    static void KeepOnly(Ship ship, int part)
    {
        for (int i = 0; i < ship.data.hp.Length; i++)
            if (i != part) ship.data.hp[i] = 0;
    }

    static void Advance(Battle battle, float seconds)
    {
        int ticks = Mathf.CeilToInt(seconds / .02f);
        for (int i = 0; i < ticks; i++) battle.Tick(.02f);
    }

    static void VerifyRotatedBroadsides()
    {
        // Explicit screen-space expectations: headings are east, south, west, north.
        Vector2Int[] portOffsets = { new Vector2Int(0, -5), new Vector2Int(5, 0),
            new Vector2Int(0, 5), new Vector2Int(-5, 0) };
        Vector2Int[] starboardOffsets = { new Vector2Int(0, 5), new Vector2Int(-5, 0),
            new Vector2Int(0, -5), new Vector2Int(5, 0) };
        for (int heading = 0; heading < 4; heading++)
        {
            for (int side = 0; side < 2; side++)
            {
                var source = MakeShip(0, false, 30, 18, heading);
                KeepOnly(source, 0);
                Vector2Int offset = side == 0 ? portOffsets[heading] : starboardOffsets[heading];
                var target = MakeShip(0, true, 30 + offset.x, 18 + offset.y);
                KeepOnly(target, 0);
                var battle = Arena(source, target);
                Check(battle.CanCannonShoot(source, 0, target, side)
                    && !battle.CanCannonShoot(source, 0, target, 1 - side),
                    "heading " + heading + " side " + side + " accepts its broadside and rejects the opposite side");
                Check(!battle.Fire(0, 1 - side) && battle.Fire(0, side)
                    && battle.shotEvents == 1 && battle.shots[0].sourcePart == 0,
                    "heading " + heading + " side " + side + " launches only the correct physical cannon");
            }
        }
    }

    static void VerifySectorEdges()
    {
        var origin = new Vector2(20, 15);
        var east = Vector2.right;
        Check(Battle.SectorContains(origin, east, 1, 8, new Vector2(25, 20))
            && Battle.SectorContains(origin, east, 1, 8, new Vector2(15, 20)),
            "both positive and negative 45-degree starboard boundaries are included");
        Check(Battle.SectorContains(origin, east, 1, 8, new Vector2(24.99f, 20))
            && Battle.SectorContains(origin, east, 1, 8, new Vector2(15.01f, 20))
            && !Battle.SectorContains(origin, east, 1, 8, new Vector2(25.01f, 20))
            && !Battle.SectorContains(origin, east, 1, 8, new Vector2(14.99f, 20)),
            "both angular edges admit a point just inside and reject a point just outside");
        Check(Battle.SectorContains(origin, east, 0, 8, new Vector2(25, 10))
            && Battle.SectorContains(origin, east, 0, 8, new Vector2(15, 10))
            && !Battle.SectorContains(origin, east, 0, 8, new Vector2(25.01f, 10))
            && !Battle.SectorContains(origin, east, 0, 8, new Vector2(14.99f, 10)),
            "port sector has the same inclusive 90-degree aperture");
        foreach (float range in new[] { 8f, 11f })
        {
            Check(Battle.SectorContains(origin, east, 1, range, origin + new Vector2(0, range))
                && Battle.SectorContains(origin, east, 1, range, origin + new Vector2(0, range - .01f))
                && !Battle.SectorContains(origin, east, 1, range, origin + new Vector2(0, range + .01f)),
                range + "-cell radius includes its edge and rejects points just beyond it");
        }
        Check(!Battle.SectorContains(origin, east, 0, 11, origin)
            && !Battle.SectorContains(origin, east, 1, 11, origin)
            && !Battle.SectorContains(origin, east, 0, 11, origin + new Vector2(5, 0))
            && !Battle.SectorContains(origin, east, 1, 11, origin - new Vector2(5, 0)),
            "own cannon point and fore/aft blind directions are not broadside targets");
    }

    static void VerifyRealCannonRanges()
    {
        foreach (int type in new[] { 0, 1 })
        {
            int part = type == 0 ? 0 : 1;
            int radius = type == 0 ? 8 : 11;
            var source = MakeShip(type, false, 30 + part, 12);
            KeepOnly(source, part);
            var target = MakeShip(0, true, 30, 12 + radius);
            KeepOnly(target, 0);
            var battle = Arena(source, target);
            Check(battle.CanCannonShoot(source, part, target, 1) && battle.Fire(0, 1)
                && battle.shots.Count == 1 && battle.shots[0].sourcePart == part,
                "an actual " + radius + "-cell cannon fires at its circular range boundary");

            source = MakeShip(type, false, 30 + part, 12);
            KeepOnly(source, part);
            target = MakeShip(0, true, type == 0 ? 32 : 34, 12 + radius);
            KeepOnly(target, 0);
            battle = Arena(source, target);
            Check(!battle.HasFiringSolution(source, target, 1) && !battle.Fire(0, 1)
                && battle.shotEvents == 0 && battle.CannonReloadRemaining(source, part, 1) == 0,
                "the former rectangular far corner is outside the " + radius + "-cell circular range and consumes no reload");
        }
    }

    static void VerifyOnlyEligibleCompartmentIsAimedAt()
    {
        var source = MakeShip(0, false, 20, 10);
        KeepOnly(source, 0);
        // The nearest enemy bow at (24,13) is outside 45 degrees;
        // only its farther middle/stern at (24,14)/(24,15) enter the sector.
        var target = MakeShip(1, true, 24, 13, 3);
        var battle = Arena(source, target);
        int aimedPart;
        Check(battle.TryGetCannonAim(source, 0, target, 1, out aimedPart) && aimedPart == 1,
            "partial target overlap selects the eligible middle compartment, not the nearer bow outside the sector");
        for (int attempt = 0; attempt < 18 && battle.hitEvents == 0; attempt++)
        {
            battle.Fire(0, 1);
            Advance(battle, 3.1f);
        }
        Check(battle.shotEvents > 0 && battle.hitEvents > 0
            && target.data.hp[0] == 60 && target.data.hp[1] < 60 && target.data.hp[2] == 60,
            "actual salvos damage the eligible target compartment and preserve the nearer bow outside the sector", battle);
        target.data.hp[1] = 0;
        Check(battle.TryGetCannonAim(source, 0, target, 1, out aimedPart) && aimedPart == 2,
            "aim skips a destroyed eligible compartment and selects the remaining live stern");
        target.data.hp[2] = 0;
        Check(!battle.TryGetCannonAim(source, 0, target, 1, out aimedPart)
            && !battle.HasFiringSolution(source, target, 1),
            "destroyed compartments within a sector do not make a live bow outside it targetable");
    }

    static void SetHalfCellForward(Ship ship)
    {
        ship.nextCells = ship.cells.Select(cell => cell + Rules.Dirs[ship.heading]).ToList();
        ship.moving = true;
        ship.progress = .5f;
    }

    static void VerifyMovingPositions()
    {
        var source = MakeShip(0, false, 20, 10);
        KeepOnly(source, 0);
        SetHalfCellForward(source);
        var target = MakeShip(0, true, 15, 15);
        KeepOnly(target, 0);
        var battle = Arena(source, target);
        Check(Vector2.Distance(battle.CannonOrigin(source, 0), new Vector2(20.5f, 10)) < .0001f
            && !battle.CanCannonShoot(source, 0, target, 1) && !battle.Fire(0, 1),
            "a half-cell moving cannon uses its visible position and rejects the old-cell angular boundary");
        target.cells = new List<Vector2Int> { new Vector2Int(16, 15), new Vector2Int(15, 15) };
        Check(battle.Fire(0, 1) && battle.shots.Count == 1
            && Mathf.Abs(battle.shots[0].origin.x - 20.5f) < .0001f,
            "a moving ship launches its projectile from its interpolated cannon position");

        source = MakeShip(0, false, 20, 10);
        KeepOnly(source, 0);
        target = MakeShip(0, true, 25, 15);
        KeepOnly(target, 0);
        SetHalfCellForward(target);
        battle = Arena(source, target);
        Check(!battle.CanCannonShoot(source, 0, target, 1) && !battle.Fire(0, 1),
            "a target that has visibly crossed the angular edge is rejected before its grid step completes");
    }

    static void VerifyDestroyedCannon()
    {
        var source = MakeShip(1, false, 30, 12);
        source.data.hp[1] = 0;
        var target = MakeShip(0, true, 29, 22);
        KeepOnly(target, 0);
        var battle = Arena(source, target);
        Check(battle.OperationalRange(source) == 8
            && !battle.CanCannonShoot(source, 1, target, 1)
            && !battle.HasFiringSolution(source, target, 1)
            && !battle.Fire(0, 1) && battle.shotEvents == 0,
            "a destroyed heavy cannon cannot supply an eleven-cell firing solution to surviving light guns");

        source = MakeShip(3, false, 30, 12);
        target = MakeShip(3, true, 30, 19);
        battle = Arena(source, target);
        battle.Fire(0, 1);
        source.data.hp[2] = 0;
        Advance(battle, .4f);
        Check(battle.shotEvents == 4 && battle.shots.All(shot => shot.sourcePart != 2),
            "a cannon destroyed during the staggered salvo never launches its queued projectile", battle);
    }

    static void VerifyAttackFromOutsideSector()
    {
        var source = MakeShip(0, false, 20, 14);
        var target = MakeShip(0, true, 24, 17, 2);
        var battle = Arena(source, target);
        Check(!battle.HasFiringSolution(source, target, 0)
            && !battle.HasFiringSolution(source, target, 1) && !battle.Fire(0, 1),
            "an enemy closer than maximum range but ahead of both 45-degree edges cannot be fired on");
        source.autoFire = true;
        battle.Attack(0, 1);
        bool maneuvered = false;
        for (int tick = 0; tick < 3000 && battle.hitEvents == 0; tick++)
        {
            battle.Tick(.05f);
            maneuvered |= source.moving || source.heading != 0;
        }
        Check(maneuvered && battle.shotEvents > 0 && battle.hitEvents > 0 && target.data.hp.Sum() < 100,
            "attack AI maneuvers into a valid circular sector, launches real salvos, and damages the target", battle);
    }

    static string Describe(Battle battle)
    {
        return "time=" + battle.time.ToString("F2") + " shots=" + battle.shotEvents + " hits=" + battle.hitEvents
            + " | " + string.Join(" | ", battle.ships.Select((ship, index) => index + ":" + ship.data.name
                + " head=" + ship.cells[0] + " heading=" + ship.heading + " turn=" + ship.turnLeft
                + " moving=" + ship.moving + " path=" + ship.path.Count + " hp=" + ship.data.hp.Sum()
                + " target=" + ship.targetId + " status=" + ship.status));
    }
}
