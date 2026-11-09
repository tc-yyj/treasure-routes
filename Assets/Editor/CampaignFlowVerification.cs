using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using TreasureRoutes;

public static class CampaignFlowVerification
{
    static readonly List<string> reports = new List<string>();
    static void Check(bool condition, string label)
    {
        if (!condition) throw new Exception("CAMPAIGN FLOW CHECK FAILED: " + label);
        reports.Add(label); Debug.Log("PASS: " + label);
    }
    static Battle Fight(Campaign campaign, int challenge = 1)
    {
        return new Battle(campaign.fleet, ChallengeRules.EncounterFor(challenge));
    }
    public static IReadOnlyList<string> Verify()
    {
        reports.Clear();
        VerifyProgression(); VerifyObjectives(); VerifyCityVictoryLimit(); VerifyMultipleCargo(); VerifyRetreatTiming(); VerifyRetreat(); VerifyDefeat();
        Debug.Log("CAMPAIGN FLOW VERIFICATION: " + reports.Count + " PASSED");
        return reports.ToArray();
    }
    static void VerifyProgression()
    {
        var c = Campaign.New();
        Check(c.version == 3 && c.gold == 200 && c.fleet.Count == 1 && c.fleet[0].type == 1,
            "version-three challenge campaign retains the starting fleet and economy");
        Check(World.Ports.Length == 10 && World.Ports[8].name == "伯南布哥" && World.Ports[9].name == "埃尔米纳"
            && World.Routes[8].a == 4 && World.Routes[8].b == 3 && World.Routes[8].risk == 3,
            "two continental outposts append without moving the original royal route index");
        Check(ChallengeRules.IsUnlocked(c, 0) && Enumerable.Range(1, 9).All(id => !ChallengeRules.IsUnlocked(c, id))
            && !ChallengeRules.MarkCleared(c, 3),
            "a fresh campaign exposes only its tutorial and cannot clear locked final content");
        c.clearedOutposts = null;
        Check(ChallengeRules.IsUnlocked(c, 0) && !ChallengeRules.IsCleared(c, 0) && ChallengeRules.MarkCleared(c, 0),
            "old saves with missing progress initialize safely on their first clear");
        int gold = c.gold;
        Check(!ChallengeRules.MarkCleared(c, 0) && c.clearedOutposts.Count == 1 && c.gold == gold
            && ChallengeRules.IsUnlocked(c, 0) && ChallengeRules.IsUnlocked(c, 1),
            "replaying a cleared outpost remains available without duplicate progress or first-clear gold");
        Check(ChallengeRules.MarkCleared(c, 1) && ChallengeRules.MarkCleared(c, 2)
            && ChallengeRules.IsUnlocked(c, 8) && ChallengeRules.IsUnlocked(c, 9)
            && !ChallengeRules.IsUnlocked(c, 3),
            "the European opening unlocks independent South American and African branches");
        c.port = 0;
        Check(ChallengeRules.MarkCleared(c, 8) && ChallengeRules.IsUnlocked(c, 4)
            && !ChallengeRules.IsUnlocked(c, 6) && ChallengeRules.MarkCleared(c, 4)
            && ChallengeRules.IsUnlocked(c, 5) && !ChallengeRules.IsUnlocked(c, 3) && c.port == 0,
            "remote South American challenges unlock Havana and its optional side route without changing home port");
        Check(ChallengeRules.MarkCleared(c, 9) && ChallengeRules.MarkCleared(c, 6)
            && ChallengeRules.IsUnlocked(c, 7) && ChallengeRules.IsUnlocked(c, 3)
            && !ChallengeRules.IsCleared(c, 5) && !ChallengeRules.IsCleared(c, 7),
            "both main branches unlock the royal convoy without requiring optional outposts");
        Check(!ChallengeRules.IsUnlocked(c, -1) && !ChallengeRules.IsCleared(c, 10)
            && !ChallengeRules.MarkCleared(c, 10) && ChallengeRules.RequirementText(c, 10) == "无效据点",
            "invalid outpost IDs cannot alter progress");
        for (int id = 0; id < World.Ports.Length; id++)
        {
            var encounter = ChallengeRules.EncounterFor(id);
            Check(encounter.gold >= 200 && encounter.gold <= 1000 && encounter.CargoCount >= 1 && encounter.CargoCount <= 2
                && encounter.escorts.Length + encounter.CargoCount <= 6
                && encounter.escorts.All(type => type >= 0 && type <= 3) && encounter.boss == (id == 3)
                && !string.IsNullOrEmpty(ChallengeRules.Recommended(id)),
                "outpost " + id + " supplies a bounded convoy with at most two cargo ships and six hostiles");
        }
        var mutableEncounter = ChallengeRules.EncounterFor(1); mutableEncounter.escorts[0] = 3;
        Check(ChallengeRules.EncounterFor(1).escorts[0] == 0,
            "repeated challenges receive independent escort arrays");
    }
    static void VerifyObjectives()
    {
        var c = Campaign.New(); var b = Fight(c, 0); var cargo = b.ships.Last();
        cargo.escaped = true;
        Check(b.Clear && !ChallengeRules.ObjectiveComplete(b, 0),
            "a cargo escape clears hostiles but does not complete the outpost");
        cargo.escaped = false; cargo.surrendered = true;
        Check(ChallengeRules.ObjectiveComplete(b, 0),
            "forcing tutorial cargo to surrender completes its combat objective");
        cargo.searched = true;
        Check(ChallengeRules.ObjectiveComplete(b, 0),
            "searching surrendered cargo preserves objective completion");
        b = Fight(c, 1); b.ships[1].escaped = true; b.ships.Last().surrendered = true;
        Check(b.Clear && !ChallengeRules.ObjectiveComplete(b, 1),
            "an escaped escort prevents completion even after its cargo is secured");
        b.ships[1].escaped = false; b.Sink(b.ships[1]);
        Check(ChallengeRules.ObjectiveComplete(b, 1),
            "all escorts sunk and surrendered cargo satisfy a normal outpost");
        b = Fight(c, 0); b.Sink(b.ships.Last());
        Check(ChallengeRules.ObjectiveComplete(b, 0),
            "sinking cargo also satisfies the normal outpost combat objective");
        b = Fight(c, 3);
        foreach (var escort in b.ships.Where(s => s.enemy && s.data.type != 4).ToList()) b.Sink(escort);
        b.CheckSurrenders();
        Check(b.Clear && b.flagshipSunk && !ChallengeRules.ObjectiveComplete(b, 3),
            "royal outpost still requires recovered treasure after the flagship sinks");
        Check(b.CollectAllLoot() && b.Victory && ChallengeRules.ObjectiveComplete(b, 3),
            "collecting royal treasure completes the final outpost objective");
        b.Sink(b.ships[0]);
        Check(!ChallengeRules.ObjectiveComplete(b, 3),
            "mutual destruction cannot complete an outpost without a survivor");
    }
    static void VerifyRetreatTiming()
    {
        var c = Campaign.New(); c.gold = 201;
        var b = Fight(c, 1); var player = b.ships[0];
        player.loot = 37; player.hasTreasure = true; player.data.hp[0] = 19;
        string campaignBefore = JsonUtility.ToJson(c);
        foreach (float seconds in new[] { 0f, 179.9f })
        {
            b.time = seconds;
            int expectedRemaining = seconds == 0 ? 180 : 1;
            Check(!b.RetreatUnlocked && b.RetreatSecondsRemaining == expectedRemaining && !b.CanRetreat,
                "retreat remains locked at " + seconds + " simulated seconds with the correct countdown");
            Check(!b.Retreat(c) && JsonUtility.ToJson(c) == campaignBefore && !b.Settled
                && player.loot == 37 && player.hasTreasure && player.data.hp[0] == 19 && b.time == seconds,
                "rejected retreat at " + seconds + " seconds leaves treasury, progress, damage and carried rewards unchanged");
        }
        b.time = Battle.RetreatUnlockTime;
        Check(Battle.RetreatUnlockTime == 180f && b.RetreatUnlocked && b.RetreatSecondsRemaining == 0 && b.CanRetreat,
            "retreat unlocks at exactly three simulated minutes");
        Check(b.Retreat(c) && c.gold == 160 && c.retreats == 1 && b.Settled,
            "retreat accepted at the exact unlock boundary applies its ordinary loss once");

        c = Campaign.New(); b = Fight(c, 1); player = b.ships[0];
        player.cells = new List<Vector2Int> { new Vector2Int(5, 16), new Vector2Int(4, 16), new Vector2Int(3, 16) };
        player.loot = 37; campaignBefore = JsonUtility.ToJson(c);
        b.time = 179.9f;
        Check(!b.Clear && !b.CanLeave && !b.Settle(c) && JsonUtility.ToJson(c) == campaignBefore && !b.Settled,
            "reaching the map exit before three minutes cannot bypass the hostile-battle departure gate");
        b.time = 180f;
        Check(b.CanLeave,
            "the same surviving fleet at the exit may depart once three simulated minutes have elapsed");

        c = Campaign.New(); b = Fight(c, 0); b.ships.Last().surrendered = true;
        Check(b.time == 0 && !b.RetreatUnlocked && b.Clear && b.CanLeave && !b.CanRetreat
            && b.Settle(c) && c.raids == 1,
            "a cleared battle may return at zero seconds without waiting for emergency retreat to unlock");
    }
    static bool CompleteVictoryFixture(Campaign campaign,int id)
    {
        if(!ChallengeRules.CanChallenge(campaign,id))return false;
        var battle=Fight(campaign,id);
        foreach(var escort in battle.ships.Where(ship=>ship.enemy&&ship.data.type!=4).ToList())battle.Sink(escort);
        var cargo=battle.ships.Last();
        battle.Damage(cargo,0,cargo.data.MaxCompartmentHealth);
        battle.Damage(cargo,1,cargo.data.MaxCompartmentHealth);
        battle.CheckSurrenders();
        return battle.CollectAllLoot()&&ChallengeRules.ObjectiveComplete(battle,id)
            &&battle.Settle(campaign)&&ChallengeRules.RecordVictory(campaign,id);
    }
    static void VerifyCityVictoryLimit()
    {
        var campaign=Campaign.New();campaign.gold=10000; // Service regression fixture; battle earnings remain real settlement results.
        campaign.fleet[0].hp[0]*=.5f;
        string locked=JsonUtility.ToJson(campaign);
        Check(ChallengeRules.WonCount(campaign,0)==0&&ChallengeRules.CanChallenge(campaign,0)
            &&!campaign.Buy(0)&&!campaign.Repair()&&!campaign.RecruitCaptain("drake")
            &&JsonUtility.ToJson(campaign)==locked,
            "before the first city victory its battle is available but purchase, repair and recruitment cannot mutate the campaign");
        Check(CompleteVictoryFixture(campaign,0)&&ChallengeRules.WonCount(campaign,0)==1
            &&ChallengeRules.IsCleared(campaign,0)&&ChallengeRules.CanChallenge(campaign,0)
            &&GrowthRules.CanRecruitAtCurrentPort(campaign,"drake")
            &&campaign.Buy(0)&&campaign.Repair()&&campaign.RecruitCaptain("drake"),
            "first real objective settlement records one city win, unlocks its captain and enables paid purchase, repair and recruitment");
        Check(CompleteVictoryFixture(campaign,0)&&ChallengeRules.WonCount(campaign,0)==2
            &&!ChallengeRules.CanChallenge(campaign,0)&&ChallengeRules.IsCleared(campaign,0),
            "second successful objective settlement reaches the two-win cap and closes a third challenge");
        string capped=JsonUtility.ToJson(campaign);
        Check(!ChallengeRules.RecordVictory(campaign,0)&&!ChallengeRules.MarkCleared(campaign,0)
            &&!CompleteVictoryFixture(campaign,0)&&JsonUtility.ToJson(campaign)==capped,
            "third victory and duplicate first-clear requests preserve exact gold, fleet, progress and win counts");
        campaign.fleet[0].hp[0]=0;
        Check(campaign.Buy(2)&&campaign.Repair()&&campaign.fleet[0].hp[0]==campaign.fleet[0].MaxCompartmentHealth
            &&ChallengeRules.WonCount(campaign,0)==2&&!ChallengeRules.CanChallenge(campaign,0),
            "a city completed twice remains a usable shipyard and repair port without reopening its challenge");
        Check(ChallengeRules.CanChallenge(campaign,1)&&ChallengeRules.WonCount(campaign,1)==0,
            "capping the first city leaves the next unlocked city's own victory allowance untouched");
        int[] beforeWins=(int[])campaign.outpostWins.Clone();var beforeCleared=campaign.clearedOutposts.ToArray();
        var retreat=Fight(campaign,1);retreat.time=Battle.RetreatUnlockTime;
        retreat.ships[0].loot=23;
        Check(retreat.Retreat(campaign)&&campaign.outpostWins.SequenceEqual(beforeWins)
            &&campaign.clearedOutposts.SequenceEqual(beforeCleared)&&ChallengeRules.CanChallenge(campaign,1),
            "actual emergency retreat applies its battle outcome without consuming any successful-city allowance");
        var defeat=Fight(campaign,1);
        foreach(var player in defeat.ships.Where(ship=>!ship.enemy).ToList())defeat.Sink(player);
        Check(defeat.ResolveDefeat(campaign)&&campaign.outpostWins.SequenceEqual(beforeWins)
            &&campaign.clearedOutposts.SequenceEqual(beforeCleared)&&ChallengeRules.CanChallenge(campaign,1),
            "actual full defeat and recovery preserve all victory counts and allow another attempt at the unfinished city");
        Check(CompleteVictoryFixture(campaign,1)&&ChallengeRules.WonCount(campaign,1)==1
            &&ChallengeRules.WonCount(campaign,0)==2&&ChallengeRules.CanChallenge(campaign,1)
            &&CompleteVictoryFixture(campaign,1)&&ChallengeRules.WonCount(campaign,1)==2
            &&!ChallengeRules.CanChallenge(campaign,1)&&ChallengeRules.WonCount(campaign,2)==0
            &&ChallengeRules.CanChallenge(campaign,2),
            "a different city independently allows exactly two successes and unlocks its successor with an untouched zero-win allowance");
        string beforeInvalid=JsonUtility.ToJson(campaign);
        Check(!ChallengeRules.CanChallenge(campaign,-1)&&!ChallengeRules.CanChallenge(campaign,10)
            &&!ChallengeRules.RecordVictory(campaign,-1)&&!ChallengeRules.RecordVictory(campaign,10)
            &&JsonUtility.ToJson(campaign)==beforeInvalid,
            "out-of-range city challenges cannot consume or add victory counts");
    }
    static void VerifyMultipleCargo()
    {
        int[] amounts={360,500,640,1000,900,560,940,600,760,800};
        Check(Enumerable.Range(0,10).All(id=>ChallengeRules.EncounterFor(id).gold==amounts[id]),
            "all ten city convoy cargo totals are exactly doubled from their previous values");
        for(int risk=0;risk<4;risk++)
        {
            var route=new Route(0,1,risk,"cargo economy fixture");
            int[] expected=risk==0?new[]{360,440,520}:risk==1?new[]{500,570,640,710}
                :risk==2?new[]{840,920,1000}:new[]{1000};
            Check(Enumerable.Range(0,expected.Length).All(raids=>Encounter.For(route,raids).gold==expected[raids]),
                "default route risk "+risk+" retains its raid variation while doubling total cargo value");
        }
        foreach(int total in new[]{0,100,500,501,999,1000})
        {
            var encounter=new Encounter{gold=total,escorts=new int[0]};
            var battle=new Battle(Campaign.New().fleet,encounter);
            var cargo=battle.ships.Where(ship=>ship.enemy&&ship.data.type==4).ToArray();
            Check(cargo.Length==(total>500?2:1)&&encounter.CargoCount==cargo.Length
                &&cargo.Sum(ship=>ship.cargo)==total&&cargo.All(ship=>ship.cargo<=500)
                &&cargo.Max(ship=>ship.cargo)-cargo.Min(ship=>ship.cargo)<=1
                &&encounter.Composition.StartsWith("货船 ×"+cargo.Length,StringComparison.Ordinal),
                "cargo total "+total+" splits at the five-hundred boundary with exact integer conservation and matching briefing");
        }
        var royal=ChallengeRules.EncounterFor(3);
        var fleet=new[]{0,1,2,3,0}.Select(type=>new Vessel(type)).ToList();
        var deployment=new Battle(fleet,royal);
        var merchants=deployment.ships.Where(ship=>ship.enemy&&ship.data.type==4).ToArray();
        Check(deployment.ships.Count(ship=>!ship.enemy)==5&&deployment.ships.Count(ship=>ship.enemy)==6
            &&merchants.Length==2&&merchants.All(ship=>ship.cargo==500)
            &&merchants[0].treasure&&!merchants[1].treasure
            &&deployment.ships.SelectMany(ship=>ship.cells).Distinct().Count()==deployment.ships.Sum(ship=>ship.cells.Count),
            "royal deployment supports five player ships versus four escorts and two separated five-hundred-gold cargo ships with one treasure carrier");
        int escortCount=merchants[1].guards.Count;
        merchants[0].guards.RemoveAt(0);
        Check(escortCount==4&&merchants[1].guards.Count==4&&!ReferenceEquals(merchants[0].guards,merchants[1].guards),
            "each merchant owns a detached escort binding list");

        var campaign=Campaign.New();var battleForLoot=new Battle(campaign.fleet,royal);
        var cargoForLoot=battleForLoot.ships.Where(ship=>ship.data.type==4).ToArray();
        foreach(var escort in battleForLoot.ships.Where(ship=>ship.enemy&&ship.data.type!=4).ToList())battleForLoot.Sink(escort);
        battleForLoot.CheckSurrenders();
        int escortGold=royal.escorts.Sum(type=>Rules.Drop(type)),originalGold=campaign.gold;
        Check(cargoForLoot.All(ship=>ship.surrendered)&&battleForLoot.Clear&&battleForLoot.CollectAllLoot()
            &&cargoForLoot.All(ship=>ship.searched)&&battleForLoot.HeldGold==1000+escortGold
            &&battleForLoot.ships.Count(ship=>ship.hasTreasure)==1&&ChallengeRules.ObjectiveComplete(battleForLoot,3),
            "sinking shared escorts surrenders both merchants and bulk collection recovers their combined thousand gold and single royal treasure");
        Check(!battleForLoot.CollectAllLoot()&&battleForLoot.Settle(campaign)
            &&campaign.gold==originalGold+1000+escortGold&&!battleForLoot.Settle(campaign)
            &&campaign.gold==originalGold+1000+escortGold,
            "two-merchant reward is banked once without duplicating the convoy total or royal treasure");

        var partialCampaign=Campaign.New();var partial=new Battle(partialCampaign.fleet,royal);
        var split=partial.ships.Where(ship=>ship.data.type==4).ToArray();
        partial.Damage(split[0],0,999);partial.Damage(split[0],1,999);partial.CheckSurrenders();
        Check(split[0].surrendered&&!split[1].surrendered&&!partial.Clear&&!ChallengeRules.ObjectiveComplete(partial,3),
            "crippling one merchant surrenders only that vessel while the second cargo remains a live objective");
        split[1].escaped=true;
        foreach(var escort in partial.ships.Where(ship=>ship.enemy&&ship.data.type!=4).ToList())partial.Sink(escort);
        partial.CheckSurrenders();
        Check(partial.Clear&&partial.CollectAllLoot()&&partial.HeldGold==500+escortGold
            &&partial.ships.Any(ship=>!ship.enemy&&ship.hasTreasure)&&!partial.Victory&&!ChallengeRules.ObjectiveComplete(partial,3)
            &&partial.Settle(partialCampaign)&&!partialCampaign.won,
            "recovering the treasure merchant cannot complete the royal outpost when the second cargo escaped, and escaped gold is not paid");

        var sunk=new Battle(Campaign.New().fleet,royal);
        foreach(var hostile in sunk.ships.Where(ship=>ship.enemy).ToList())sunk.Sink(hostile);
        Check(sunk.chests.Count==6&&sunk.chests.Count(chest=>chest.treasure)==1
            &&sunk.chests.Sum(chest=>chest.gold)==escortGold+120&&sunk.CollectAllLoot()
            &&sunk.HeldGold==escortGold+120&&ChallengeRules.ObjectiveComplete(sunk,3),
            "sinking both cargo ships drops only their two compartment-value chests and one treasure instead of duplicating transported gold");
    }
    static void VerifyRetreat()
    {
        var c = Campaign.New(); c.gold = 201; c.port = 8; c.earned = 70; c.raids = 3;
        foreach(int id in new[] {0,1,2,8})ChallengeRules.MarkCleared(c,id);
        c.fleet.Add(new Vessel(0));
        var b = Fight(c, 9); var survivor = b.ships[0];
        survivor.data.hp[0] = 17; survivor.data.hp[1] = 0;
        survivor.loot = 77; survivor.hasTreasure = true;
        b.ships[1].loot = 18; b.Sink(b.ships[1]);
        string survivorId = survivor.data.id;
        b.time = Battle.RetreatUnlockTime; // Explicit mature-battle fixture for loss accounting.
        Check(b.RetreatCost(c) == 41 && b.Retreat(c) && c.gold == 160 && c.retreats == 1 && b.Settled,
            "emergency retreat deducts ceiling twenty percent exactly once");
        Check(c.fleet.Count == 1 && c.fleet[0].id == survivorId
            && c.fleet[0].hp.SequenceEqual(new[] { 17f, 0f, survivor.data.MaxCompartmentHealth })
            && !ReferenceEquals(c.fleet[0].hp, survivor.data.hp),
            "retreat preserves actual survivor damage in a detached fleet copy and permanently loses sunk ships");
        Check(c.port == 8 && c.earned == 70 && c.raids == 3 && !c.won
            && c.clearedOutposts.SequenceEqual(new[] { 0, 1, 2, 8 })
            && b.ships.All(s => s.loot == 0 && !s.hasTreasure),
            "retreat abandons all battle rewards and preserves departure port and campaign progress");
        Check(!b.Retreat(c) && !b.Settle(c) && !b.CollectAllLoot() && c.gold == 160 && c.retreats == 1,
            "settled retreat cannot charge again, bank abandoned loot or collect new rewards");
        c = Campaign.New(); c.gold = 0; b = Fight(c);
        b.time = Battle.RetreatUnlockTime;
        Check(b.RetreatCost(c) == 0 && b.Retreat(c) && c.gold == 0 && c.fleet.Count == 1,
            "an empty treasury permits retreat without debt or fleet deletion");
        c = Campaign.New(); b = Fight(c, 0); b.ships.Last().surrendered = true;
        Check(!b.Retreat(c) && c.gold == 200 && !b.Settled,
            "cleared battles use normal return rather than charging an emergency retreat");
        c.gold = int.MaxValue;
        Check(b.RetreatCost(c) == 429496730 && b.DefeatCost(c) == 644245095,
            "percentage penalties round upward without overflow even at maximum treasury");
    }
    static void VerifyDefeat()
    {
        var c = Campaign.New(); c.gold = 201; c.port = 9; c.earned = 50; c.raids = 2; c.won = true;
        foreach(int id in new[] {0,1,2,9})ChallengeRules.MarkCleared(c,id);
        c.fleet.Add(new Vessel(2));
        var originalIds = c.fleet.Select(s => s.id).ToArray(); var b = Fight(c, 2);
        Check(!b.ResolveDefeat(c) && c.gold == 201 && !b.Settled,
            "a surviving fleet cannot invoke defeat recovery");
        foreach (var ship in b.ships.Where(s => !s.enemy).ToList()) { ship.loot = 80; ship.hasTreasure = true; b.Sink(ship); }
        Check(!b.Retreat(c) && b.DefeatCost(c) == 61 && b.ResolveDefeat(c)
            && c.gold == 140 && c.defeats == 1 && b.Settled,
            "defeat locks retreat and deducts ceiling thirty percent exactly once");
        Check(c.fleet.Count == 1 && c.fleet[0].type == 0 && !originalIds.Contains(c.fleet[0].id)
            && c.fleet[0].hp.All(hp => hp == 25) && c.fleet[0].Health == .5f,
            "defeat loses the old fleet and creates one new half-health ranger to prevent a dead campaign");
        Check(c.port == 9 && c.earned == 50 && c.raids == 2 && c.won
            && c.clearedOutposts.SequenceEqual(new[] { 0, 1, 2, 9 })
            && b.ships.All(s => s.loot == 0 && !s.hasTreasure),
            "defeat discards battle loot while preserving all previously earned progress and departure port");
        Check(!b.ResolveDefeat(c) && !b.Settle(c) && !b.CollectAllLoot() && c.gold == 140 && c.defeats == 1,
            "resolved defeat cannot award another recovery ship or charge another penalty");
        c = Campaign.New(); c.gold = 1; b = Fight(c); b.Sink(b.ships[0]);
        Check(b.ResolveDefeat(c) && c.gold == 0 && c.fleet.Count == 1 && c.fleet[0].hp.All(h => h > 0),
            "a one-coin defeat bottoms out at zero and still leaves a usable ship");
    }
}
