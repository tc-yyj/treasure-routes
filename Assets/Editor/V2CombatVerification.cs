using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using TreasureRoutes;

/// <summary>Behavioural regressions for the V2 combat port. Runs without a scene or crew objects.</summary>
public static class V2CombatVerification
{
    static readonly List<string> reports = new List<string>();

    public static IReadOnlyList<string> Verify()
    {
        reports.Clear();
        var previousRandom = UnityEngine.Random.state;
        try
        {
            UnityEngine.Random.InitState(160103);
            VerifyRangeAndPursuit();
            VerifyIndependentCannons();
            VerifyCargoCannon();
            VerifyLandingCells();
            VerifyTurningAndStop();
            VerifyFleet(3);
            VerifyFleet(5);
        }
        finally { UnityEngine.Random.state = previousRandom; }
        Debug.Log("V2 COMBAT VERIFICATION: " + reports.Count + " PASSED");
        return reports.ToArray();
    }

    static void Check(bool condition, string name, Battle battle = null)
    {
        if (!condition)
            throw new Exception("V2 COMBAT CHECK FAILED: " + name + (battle == null ? "" : "\n" + Describe(battle)));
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

    static void Advance(Battle battle, float seconds)
    {
        int ticks = Mathf.CeilToInt(seconds / .02f);
        for (int i = 0; i < ticks; i++) battle.Tick(.02f);
    }

    static void VerifyRangeAndPursuit()
    {
        var player = MakeShip(0, false, 20, 10);
        var enemy = MakeShip(0, true, 20, 23);
        var battle = Arena(player, enemy);
        Check(battle.OperationalRange(player) == 8 && battle.CannonRange(player, 0) == 8,
            "V2 light ship has an eight-cell operational range");
        Check(!battle.Fire(0, 1) && battle.shotEvents == 0, "parallel light ships thirteen cells apart cannot fire");
        player.autoFire = true;
        battle.Attack(0, 1);
        battle.Tick(.05f);
        Check((player.moving || player.path.Count > 0) && !player.status.Contains("交火"),
            "thirteen-cell light-ship pursuit closes range instead of falsely stopping to exchange fire", battle);
        for (int i = 0; i < 1800 && battle.hitEvents == 0; i++) battle.Tick(.05f);
        Check(battle.shotEvents > 0 && battle.hitEvents > 0 && enemy.data.hp.Sum() < 100,
            "out-of-range attack command eventually closes range and damages the enemy", battle);

        var warship = MakeShip(1, false, 20, 10);
        battle = Arena(warship, MakeShip(3, true, 20, 20));
        Check(battle.CannonRange(warship, 1) == 11 && battle.IsHeavyCannon(warship, 1)
            && !battle.IsHeavyCannon(warship, 0) && battle.OperationalRange(warship) == 11,
            "middle heavy cannon reaches eleven cells while bow and stern remain light");
        warship.data.hp[1] = 0;
        Check(battle.OperationalRange(warship) == 8 && !battle.Fire(0, 1),
            "destroyed heavy cannon reduces effective range and cannot leave light guns firing beyond range");
    }

    static void VerifyIndependentCannons()
    {
        var player = MakeShip(3, false, 20, 10);
        var battle = Arena(player, MakeShip(3, true, 20, 17), MakeShip(3, true, 20, 3));
        Check(Mathf.Approximately(battle.CannonReloadSeconds(player, 0), 3)
            && Mathf.Approximately(battle.CannonReloadSeconds(player, 1), 5.5f),
            "V2 light and heavy cannons reload in three and five-and-a-half seconds");
        Check(battle.Fire(0, 1), "a five-compartment ship can fire without any crew objects");
        Check(Enumerable.Range(0, 5).All(part => battle.CannonReloadRemaining(player, part, 1) > 0)
            && Enumerable.Range(0, 5).All(part => battle.CannonReloadRemaining(player, part, 0) == 0),
            "one broadside starts all five individual cannon reloads and leaves the other side ready");
        Check(battle.shotEvents == 1, "V2 broadside begins with one projectile instead of one simultaneous burst");
        battle.Tick(.04f);
        Check(battle.shotEvents == 1, "second cannon waits through the first forty milliseconds");
        battle.Tick(.041f);
        Check(battle.shotEvents == 2, "second cannon launches after the eighty-millisecond salvo interval");
        Advance(battle, .26f);
        Check(battle.shotEvents == 5,
            "all five intact compartments contribute one projectile to the broadside", battle);
        Check(battle.Fire(0, 0), "opposite broadside remains usable while the first side reloads");
        Advance(battle, 2.85f);
        Check(battle.CannonReloadRemaining(player, 0, 1) <= .001f
            && battle.CannonReloadRemaining(player, 1, 1) > 2,
            "light cannons become ready while heavy cannons on the same side are still reloading");
        float heavyBefore = battle.CannonReloadRemaining(player, 1, 1);
        Check(battle.Fire(0, 1)
            && Mathf.Approximately(heavyBefore, battle.CannonReloadRemaining(player, 1, 1)),
            "a partial light-cannon salvo does not reset the unfinished heavy-cannon reload");
    }

    static void VerifyCargoCannon()
    {
        var cargo = MakeShip(4, false, 20, 10);
        var battle = Arena(cargo, MakeShip(3, true, 20, 17), MakeShip(3, true, 20, 3));
        Check(Enumerable.Range(0, 3).Count(part => battle.HasCannon(cargo, part)) == 1,
            "three-compartment cargo ship has exactly one operational cannon");
        Check(battle.Fire(0, 1) && battle.shots.Count == 1 && !battle.Fire(0, 0),
            "cargo cannon fires once and cannot fire again through the opposite side");
        Check(battle.CannonReloadRemaining(cargo, 1, 0) > 0
            && Mathf.Approximately(battle.CannonReloadRemaining(cargo, 1, 0), battle.CannonReloadRemaining(cargo, 1, 1)),
            "cargo cannon shares a single reload across both broadsides");
        Advance(battle, 3.1f);
        Check(battle.Fire(0, 0), "cargo cannon can switch sides after its shared reload completes");
        cargo.data.hp[1] = 0;
        Check(battle.OperationalRange(cargo) == 0 && !battle.Fire(0, 1),
            "destroying the cargo gun compartment removes its only cannon");
    }

    static Shot FixedShot(Vector2 origin, Vector2 aim, float duration = .3f, bool canDamage = true)
    {
        return new Shot { source = 0, sourcePart = 0, origin = origin, pos = origin, aim = aim,
            direction = (aim - origin).normalized, age = 0, duration = duration, damage = 10,
            canDamageShips = canDamage };
    }

    static void VerifyLandingCells()
    {
        var player = MakeShip(0, false, 20, 10);
        var target = MakeShip(1, true, 20, 17);
        var battle = Arena(player, target);
        battle.shots.Add(FixedShot(player.Position(), target.cells[0]));
        battle.Tick(.1f);
        Check(target.data.hp[0] == 60 && battle.hitEvents == 0,
            "cannon animation in flight does not apply damage early");
        Advance(battle, .25f);
        Check(target.data.hp[0] == 50 && battle.hitEvents == 1
            && battle.effects.Any(effect => effect.kind == NavalEffectKind.HullHit),
            "shot landing damages the compartment occupying its fixed target cell");

        target = MakeShip(1, true, 20, 17);
        battle = Arena(MakeShip(0, false, 20, 10), target);
        battle.shots.Add(FixedShot(new Vector2(20, 10), target.cells[0]));
        for (int i = 0; i < target.cells.Count; i++) target.cells[i] += Vector2Int.right * 4;
        Advance(battle, .4f);
        Check(target.data.hp.Sum() == 180 && battle.hitEvents == 0 && battle.shots.Count == 0
            && battle.effects.Any(effect => effect.kind == NavalEffectKind.Splash),
            "a ship that leaves the fixed landing cell evades the shot instead of taking target-locked damage");

        target = MakeShip(1, true, 24, 17);
        var replacement = MakeShip(0, true, 20, 17, 1);
        battle = Arena(MakeShip(0, false, 20, 10), target, replacement);
        battle.shots.Add(FixedShot(new Vector2(20, 10), new Vector2(20, 17)));
        Advance(battle, .4f);
        Check(target.data.hp.Sum() == 180 && replacement.data.hp[0] == 40,
            "impact resolves against the ship actually occupying the cell, not an earlier target reference");

        target = MakeShip(1, true, 20, 17);
        battle = Arena(MakeShip(0, false, 20, 10), target);
        battle.shots.Add(FixedShot(new Vector2(20, 10), target.cells[0], .3f, false));
        Advance(battle, .4f);
        Check(target.data.hp.Sum() == 180 && battle.hitEvents == 0
            && battle.effects.Any(effect => effect.kind == NavalEffectKind.Splash),
            "an explicit V2 miss produces no damage even when its landing cell contains a ship");

        target = MakeShip(1, true, 20, 17);
        battle = Arena(MakeShip(0, false, 20, 10), target);
        battle.shots.Add(FixedShot(new Vector2(20, 10), new Vector2(20, 21), 1));
        Advance(battle, 1.1f);
        Check(target.data.hp.Sum() == 180 && battle.hitEvents == 0,
            "visual flight across a hull does not substitute collision damage for the V2 landing-cell rule");
    }

    static void VerifyTurningAndStop()
    {
        var player = MakeShip(1, false, 20, 10);
        var battle = Arena(player, MakeShip(1, true, 27, 12, 1));
        player.path = new Queue<Vector2Int>(new[] { new Vector2Int(20, 11), new Vector2Int(20, 12) });
        battle.Tick(.1f);
        Check(player.Turning && Mathf.Approximately(player.Speed, Rules.Speed[player.data.type] * .5f),
            "a real grid turn reduces travel speed to exactly half");
        Check(!battle.Fire(0, 0) && !battle.Fire(0, 1) && battle.shots.Count == 0,
            "a bent hull cannot fire either broadside even with loaded guns");
        player.Stop();
        Advance(battle, 10);
        Check(!player.Turning && !player.moving && player.path.Count == 0
            && Mathf.Approximately(player.Speed, Rules.Speed[player.data.type]),
            "stopping during a turn first straightens the hull and then restores normal speed", battle);
        Check(battle.Fire(0, 0), "guns recover after a turn-and-stop instead of remaining permanently disabled", battle);
    }

    static void VerifyFleet(int count)
    {
        UnityEngine.Random.InitState(160100 + count);
        var ships = new List<Ship>();
        for (int i = 0; i < count; i++) ships.Add(MakeShip(i % 3, false, 11, 6 + i * 5));
        for (int i = 0; i < count; i++) ships.Add(MakeShip(i % 3, true, 48, 7 + i * 5, 2));
        var battle = Arena(ships.ToArray());
        foreach (var ship in ships) { ship.autoFire = true; ship.aiClock = 0; }
        for (int i = 0; i < count; i++) battle.Attack(i, i + count);
        bool overlap = false;
        for (int tick = 0; tick < 3000 && !battle.Clear && !battle.Defeated; tick++)
        {
            for (int i = 0; i < count; i++)
            {
                var ship = battle.ships[i];
                if (!ship.Fighting || (ship.targetId >= 0 && battle.ships[ship.targetId].Fighting)) continue;
                int target = Enumerable.Range(count, count).Where(j => battle.ships[j].Fighting)
                    .OrderBy(j => Vector2.Distance(ship.Center, battle.ships[j].Center)).DefaultIfEmpty(-1).First();
                if (target >= 0) battle.Attack(i, target);
            }
            battle.Tick(.05f);
            if (HasOverlappingReservations(battle)) { overlap = true; break; }
        }
        Check(!overlap, count + "v" + count + " fleet pursuit never overlaps another hull or reserved next cells", battle);
        Check(battle.shotEvents >= count && battle.hitEvents >= count,
            count + "v" + count + " automatic fleet engagement produces multiple actual hits", battle);
        Check(ships.Where(ship => ship.enemy).Any(ship => ship.data.Health < 1)
            && ships.Where(ship => !ship.enemy).Any(ship => ship.data.Health < 1),
            count + "v" + count + " engagement damages both fleets", battle);
    }

    static bool HasOverlappingReservations(Battle battle)
    {
        var owners = new Dictionary<Vector2Int, int>();
        for (int index = 0; index < battle.ships.Count; index++)
        {
            var ship = battle.ships[index];
            if (!ship.Active) continue;
            var cells = new HashSet<Vector2Int>(ship.cells);
            if (ship.moving && ship.nextCells != null) cells.UnionWith(ship.nextCells);
            foreach (var cell in cells)
            {
                int other;
                if (owners.TryGetValue(cell, out other) && other != index) return true;
                owners[cell] = index;
            }
        }
        return false;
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
