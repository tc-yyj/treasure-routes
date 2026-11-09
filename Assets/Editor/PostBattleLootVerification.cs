using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using TreasureRoutes;

/// <summary>Checks that post-battle collection never creates or prematurely banks rewards.</summary>
public static class PostBattleLootVerification
{
    static readonly List<string> reports = new List<string>();

    static void Check(bool condition, string name)
    {
        if (!condition) throw new Exception("POST-BATTLE LOOT CHECK FAILED: " + name);
        reports.Add(name);
        Debug.Log("PASS: " + name);
    }

    static Ship Make(int type, bool enemy, int x)
    {
        return new Ship(new Vessel(type), enemy, new Vector2Int(x, 20), 0)
        { autoFire = false, aiClock = 10000 };
    }

    static Battle Arena(params Ship[] ships)
    {
        var battle = new Battle(new List<Vessel>(), new Encounter { gold = 0, escorts = new int[0] });
        battle.ships.Clear();
        battle.ships.AddRange(ships);
        return battle;
    }

    public static IReadOnlyList<string> Verify()
    {
        reports.Clear();
        var carrier = Make(1, false, 10);
        var hostile = Make(0, true, 70);
        var battle = Arena(carrier, hostile);
        var chest = new Chest { pos = new Vector2(60, 55), gold = 40, treasure = true };
        battle.chests.Add(chest);
        Check(battle.HasCollectibleLoot && !battle.CanCollectAllLoot && !battle.CollectAllLoot()
            && !chest.collected && carrier.loot == 0 && !carrier.hasTreasure,
            "active hostile ships lock bulk collection without moving any gold or treasure");

        var campaign = Campaign.New();
        carrier = Make(1, false, 10);
        carrier.loot = 25;
        carrier.pickupClock = 1.9f;
        carrier.pickupId = 0;
        var lostCarrier = Make(0, false, 16);
        lostCarrier.loot = 20;
        var flagship = Make(3, true, 65);
        flagship.flagship = true;
        var cargo = Make(4, true, 75);
        cargo.cargo = 250;
        cargo.surrendered = true;
        cargo.treasure = true;
        var escapedCargo = Make(4, true, 85);
        escapedCargo.cargo = 500;
        escapedCargo.escaped = true;
        escapedCargo.surrendered = true;
        escapedCargo.treasure = true;
        battle = Arena(carrier, lostCarrier, flagship, cargo, escapedCargo);
        battle.boss = true;
        battle.Sink(lostCarrier);
        battle.Sink(flagship);
        battle.chests.Add(new Chest { pos = new Vector2(90, 60), gold = 35 });
        battle.chests.Add(new Chest { pos = new Vector2(91, 60), gold = 999, collected = true });
        Check(battle.Clear && battle.CanCollectAllLoot && !battle.Victory,
            "a cleared battle permits remote collection with surrendered and escaped cargo present");
        Check(battle.CollectAllLoot() && carrier.loot == 430 && carrier.hasTreasure
            && cargo.searched && battle.chests.All(c => c.collected) && !battle.Victory,
            "bulk collection combines available loot and royal treasure exactly once but escaped cargo still blocks final victory");
        Check(!escapedCargo.searched && escapedCargo.cargo == 500,
            "escaped cargo and its gold cannot be recovered by bulk collection");
        Check(battle.ships.All(s => s.pickupClock == 0 && s.pickupId == -1),
            "bulk collection resets unfinished proximity pickups for every ship");
        Check(campaign.gold == 200 && campaign.earned == 0 && !campaign.won && !battle.Settled,
            "bulk collection keeps rewards aboard and does not mutate campaign gold or victory before returning");
        Check(!battle.HasCollectibleLoot && !battle.CanCollectAllLoot && !battle.CollectAllLoot()
            && carrier.loot == 430,
            "repeated bulk collection after everything was recovered has no effect");
        Check(battle.Settle(campaign) && campaign.gold == 630 && campaign.earned == 430
            && !campaign.won && campaign.fleet.Count == 1,
            "normal return banks the exact carried total while escaped cargo blocks campaign victory and only survivors remain");
        battle.chests.Add(new Chest { pos = Vector2.zero, gold = 10 });
        Check(!battle.CanCollectAllLoot && !battle.CollectAllLoot() && !battle.Settle(campaign)
            && campaign.gold == 630 && !battle.chests.Last().collected,
            "a settled battle rejects both additional collection and repeated settlement");

        carrier = Make(0, false, 10);
        battle = Arena(carrier);
        battle.chests.Add(new Chest { pos = new Vector2(70, 50), gold = 0, treasure = true });
        Check(battle.Unclaimed == 0 && battle.CanCollectAllLoot && battle.CollectAllLoot()
            && carrier.loot == 0 && carrier.hasTreasure,
            "a treasure-only chest is collectible even when its gold value is zero");

        carrier = Make(0, false, 10);
        carrier.loot = 60;
        battle = Arena(carrier);
        battle.Sink(carrier);
        Check(battle.Clear && battle.Defeated && battle.HasCollectibleLoot
            && !battle.CanCollectAllLoot && !battle.CollectAllLoot() && !battle.chests[0].collected,
            "a defeated fleet cannot recover its dropped loot without a surviving carrier");

        Debug.Log("POST-BATTLE LOOT VERIFICATION: " + reports.Count + " PASSED");
        return reports.ToArray();
    }
}
