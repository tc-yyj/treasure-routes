using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using TreasureRoutes;

/// <summary>Verifies paid growth, captain ownership and its effect on the actual battle model.</summary>
public static class GrowthVerification
{
    static readonly List<string> reports=new List<string>();
    static bool Near(float a,float b) { return Mathf.Abs(a-b)<.0005f; }
    static void Check(bool value,string description)
    {
        if(!value)throw new Exception("GROWTH CHECK FAILED: "+description);
        reports.Add(description);Debug.Log("PASS: growth: "+description);
    }
    static Campaign Fleet(params Vessel[] vessels)
    {
        // Growth-only fixtures have completed ports; separate progression checks
        // below verify the actual city gates before any services are available.
        return new Campaign{gold=10000,fleet=vessels.ToList(),clearedOutposts=Enumerable.Range(0,10).ToList(),outpostWins=Enumerable.Repeat(1,10).ToArray()};
    }
    static bool Recruit(Campaign campaign,string id)
    { campaign.port=GrowthRules.Captain(id).unlockPort;return campaign.RecruitCaptain(id); }
    static Ship Make(Vessel vessel,bool enemy,int x,int y)
    { return new Ship(vessel,enemy,new Vector2Int(x,y),0){autoFire=false,aiClock=100000}; }
    static Battle Arena(params Ship[] ships)
    {
        var battle=new Battle(new List<Vessel>(),new Encounter{gold=0,escorts=new int[0]});
        battle.ships.Clear();battle.ships.AddRange(ships);return battle;
    }
    static void OnlyPart(Ship ship,int part)
    { for(int index=0;index<ship.data.hp.Length;index++)if(index!=part)ship.data.hp[index]=0; }
    static void Advance(Battle battle,float seconds)
    { for(int tick=0;tick<Mathf.CeilToInt(seconds/.02f);tick++)battle.Tick(.02f); }

    public static List<string> Verify()
    {
        reports.Clear();VerifyProgression();VerifyBaselineAndUpgrades();VerifyAppointments();VerifyOwnershipAfterLoss();VerifyMovement();VerifyWeapons();VerifyTierCombat();
        Debug.Log("GROWTH VERIFICATION: "+reports.Count+" PASSED");return new List<string>(reports);
    }

    static void VerifyProgression()
    {
        var campaign=Campaign.New();var vessel=campaign.fleet.Single();
        Check(campaign.version==3&&campaign.recruitedCaptains.SequenceEqual(new[]{GrowthRules.PioneerCaptainId})
            &&vessel.captainId==GrowthRules.PioneerCaptainId&&GrowthRules.Captain(vessel.captainId).tier==CaptainTier.Gold
            &&Near(vessel.MaxCompartmentHealth,136.5f)&&vessel.hp.All(hp=>Near(hp,136.5f))
            &&Near(vessel.CruiseSpeed,1.05f)&&Near(vessel.DamageFactor,1.05f)&&Near(vessel.ReloadFactor,.95f),
            "new campaign owns the gold-equivalent Pioneer captain with all four five-percent bonuses on its starting ship");
        campaign.gold=10000;vessel.hp[0]*=.5f;string blocked=JsonUtility.ToJson(campaign);
        Check(!campaign.Buy(0)&&!campaign.Repair()&&!campaign.RecruitCaptain("drake")&&JsonUtility.ToJson(campaign)==blocked,
            "uncleared current city blocks ship purchase, repair and captain recruitment without charging gold");
        campaign.clearedOutposts.Add(0);campaign.outpostWins[0]=1;
        Check(campaign.Buy(0)&&campaign.Repair()&&campaign.RecruitCaptain("drake")&&campaign.gold==9440,
            "clearing the current city enables its normal purchase, repair and paid captain services");
        foreach(var captain in GrowthRules.AllCaptains.Where(c=>!c.isPioneer))
        {
            var fixture=Campaign.New();fixture.gold=1000;fixture.port=captain.unlockPort;
            Check(!GrowthRules.IsCaptainUnlocked(fixture,captain.id)&&!fixture.RecruitCaptain(captain.id),
                captain.name+" remains locked until its own city's first successful challenge");
            fixture.clearedOutposts.Add(captain.unlockPort);fixture.outpostWins[captain.unlockPort]=1;
            fixture.port=(captain.unlockPort+1)%10;
            bool wrongPort=!GrowthRules.CanRecruitAtCurrentPort(fixture,captain.id)&&!fixture.RecruitCaptain(captain.id);
            fixture.port=captain.unlockPort;
            Check(wrongPort&&GrowthRules.IsCaptainUnlocked(fixture,captain.id)&&GrowthRules.CanRecruitAtCurrentPort(fixture,captain.id)
                &&fixture.RecruitCaptain(captain.id)&&fixture.gold==750&&!fixture.RecruitCaptain(captain.id),
                captain.name+" unlocks after victory but costs 250 exactly once at its own cleared port");
        }
        campaign=Campaign.New();campaign.clearedOutposts.Add(0);campaign.outpostWins[0]=1;
        Check(GrowthRules.GrantUnlockedCaptains(campaign).Count==0&&!campaign.recruitedCaptains.Contains("drake"),
            "first city victory unlocks its captain without bypassing paid recruitment");
        campaign=Campaign.New();campaign.recruitedCaptains.Add("zhenghe");int gold=campaign.gold;
        Check(GrowthRules.IsCaptainUnlocked(campaign,"zhenghe")&&campaign.AssignCaptain("zhenghe",0)
            &&campaign.gold==gold&&campaign.clearedOutposts.Count==0,
            "legacy owned captains remain assignable even before their new city requirement is completed");
    }

    static void VerifyBaselineAndUpgrades()
    {
        Check(GrowthRules.AllCaptains.Length==11&&GrowthRules.AllCaptains.Select(c=>c.id).Distinct().Count()==11
            &&GrowthRules.AllCaptains.Count(c=>!c.isPioneer&&c.tier==CaptainTier.Purple)==5
            &&GrowthRules.AllCaptains.Count(c=>!c.isPioneer&&c.tier==CaptainTier.Gold)==5
            &&Enumerable.Range(0,10).All(port=>GrowthRules.AllCaptains.Count(c=>c.unlockPort==port)==1)
            &&GrowthRules.Captain(null)==null&&GrowthRules.Captain("unknown")==null,
            "ten distinct city captains divide into five purple and five gold, plus the unique starting Pioneer captain");
        int[][] costs={new[]{80,120,180},new[]{160,240,360},new[]{280,420,630},new[]{400,600,900}};
        for(int type=0;type<5;type++)
        {
            var vessel=new Vessel(type);var ship=Make(vessel,false,40,20);var battle=Arena(ship);
            Check(vessel.stars==0&&string.IsNullOrEmpty(vessel.captainId)&&vessel.BaseCompartmentHealth==Rules.Health[type]
                &&vessel.MaxCompartmentHealth==Rules.Health[type]&&vessel.CruiseSpeed==Rules.Speed[type]
                &&vessel.ReloadFactor==1&&vessel.DamageFactor==1
                &&battle.CannonDamage(ship,0)==18&&battle.CannonReloadSeconds(ship,0)==3,
                "zero-star hull "+type+" retains its existing health, speed and light cannon baseline");
            if(type==4)continue;
            var campaign=Fleet(vessel);vessel.hp[0]=0;vessel.hp[1]=vessel.MaxCompartmentHealth*.25f;
            for(int star=0;star<3;star++)
            {
                int before=campaign.gold;
                Check(GrowthRules.UpgradeCost(vessel)==costs[type][star]&&campaign.UpgradeShip(0)
                    &&campaign.gold==before-costs[type][star]&&vessel.stars==star+1
                    &&Near(vessel.MaxCompartmentHealth,Rules.Health[type]*(1+.1f*(star+1)))
                    &&Near(vessel.ReloadFactor,1-.05f*(star+1))&&vessel.hp[0]==0
                    &&Near(vessel.hp[1]/vessel.MaxCompartmentHealth,.25f),
                    "hull "+type+" upgrade "+(star+1)+" charges exact cost and preserves damage ratio and broken compartment");
            }
            int treasury=campaign.gold;
            Check(GrowthRules.UpgradeCost(vessel)==0&&!campaign.UpgradeShip(0)&&campaign.gold==treasury,
                "hull "+type+" cannot be charged beyond three stars");
        }
        var poor=Fleet(new Vessel(0));poor.gold=79;string snapshot=JsonUtility.ToJson(poor);
        Check(!poor.UpgradeShip(0)&&!poor.UpgradeShip(-1)&&!poor.UpgradeShip(9)&&JsonUtility.ToJson(poor)==snapshot,
            "insufficient funds and invalid upgrade index leave campaign unchanged");
        var pioneer=Vessel.CreatePioneer();var special=Fleet(pioneer);
        Recruit(special,"zhenghe");special.AssignCaptain("zhenghe",0);
        special.UpgradeShip(0);special.UpgradeShip(0);special.UpgradeShip(0);
        Check(Near(pioneer.BaseCompartmentHealth,130)&&Near(pioneer.MaxCompartmentHealth,188.5f)
            &&Near(pioneer.ReloadFactor,.85f)&&pioneer.hp.All(hp=>Near(hp,188.5f))
            &&special.gold==10000-250-160-240-360,
            "Pioneer uses Guard upgrade prices and additive three-star plus gold health-captain maximum of 188.5 per compartment");
        var copy=pioneer.Copy();copy.hp[0]=0;copy.stars=0;copy.captainId=null;
        Check(copy.pioneer&&copy.id==pioneer.id&&pioneer.stars==3&&pioneer.captainId=="zhenghe"
            &&Near(pioneer.hp[0],188.5f)&&!ReferenceEquals(copy.hp,pioneer.hp),
            "growth preview copy retains identity and independently owns its mutable compartment array");
        pioneer.hp[0]=0;pioneer.hp[1]=pioneer.MaxCompartmentHealth*.2f;
        Check(special.RepairCost==20&&special.Repair()&&pioneer.hp.All(hp=>Near(hp,188.5f)),
            "paid harbour repair restores the grown health maximum, including broken compartments");
    }

    static void VerifyAppointments()
    {
        var first=new Vessel(1);var second=new Vessel(2);var campaign=Fleet(first,second);
        campaign.gold=249;string poor=JsonUtility.ToJson(campaign);
        Check(!campaign.RecruitCaptain("drake")&&!campaign.RecruitCaptain("unknown")&&JsonUtility.ToJson(campaign)==poor,
            "unaffordable or unknown captain recruitment changes neither roster nor treasury");
        campaign.gold=10000;
        Check(Recruit(campaign,"zhenghe")&&Recruit(campaign,"drake")&&Recruit(campaign,"morgan")
            &&campaign.gold==9250&&!campaign.RecruitCaptain("drake")&&campaign.gold==9250&&campaign.recruitedCaptains.Count==3,
            "each captain costs 250 once and cannot be recruited twice");
        first.hp[0]=0;first.hp[1]=30;second.hp[0]=0;second.hp[1]=17.5f;
        Check(campaign.AssignCaptain("zhenghe",0)&&campaign.AssignCaptain("drake",1)
            &&Near(first.MaxCompartmentHealth,69)&&Near(first.hp[1],34.5f)&&first.hp[0]==0,
            "appointing a health captain preserves half-damaged and broken compartments");
        int before=campaign.gold;
        Check(campaign.AssignCaptain("zhenghe",1)&&first.captainId=="drake"&&second.captainId=="zhenghe"
            &&Near(first.hp[1],30)&&Near(second.hp[1],20.125f)&&first.hp[0]==0&&second.hp[0]==0
            &&campaign.gold==before,
            "dragging an assigned captain to an occupied ship swaps appointments and preserves both damage ratios without charge");
        Check(campaign.AssignCaptain("morgan",1)&&second.captainId=="morgan"
            &&!campaign.fleet.Any(v=>v.captainId=="zhenghe")&&Near(second.hp[1],17.5f)
            &&campaign.recruitedCaptains.Contains("zhenghe")&&campaign.gold==before,
            "standby captain replaces an appointment while outgoing captain remains recruited and standby");
        Check(campaign.AssignCaptain("zhenghe",0)&&campaign.UnassignCaptain("zhenghe")
            &&string.IsNullOrEmpty(first.captainId)&&Near(first.hp[1],30)&&first.hp[0]==0&&campaign.gold==before,
            "unassignment removes health bonus proportionally and leaves broken compartments unchanged");
        string unchanged=JsonUtility.ToJson(campaign);
        Check(!campaign.AssignCaptain("kidd",0)&&!campaign.AssignCaptain("morgan",-1)
            &&!campaign.AssignCaptain("morgan",1)&&!campaign.UnassignCaptain("zhenghe")
            &&JsonUtility.ToJson(campaign)==unchanged,
            "unrecruited, invalid, repeated and standby appointment operations have no side effects");
        var upgraded=Fleet(new Vessel(1));Recruit(upgraded,"kidd");upgraded.AssignCaptain("kidd",0);
        upgraded.UpgradeShip(0);upgraded.UpgradeShip(0);upgraded.UpgradeShip(0);
        Check(Near(upgraded.fleet[0].ReloadFactor,.75f)&&Near(upgraded.fleet[0].MaxCompartmentHealth,78),
            "three stars and reload captain combine additively to 75 percent reload duration");
    }

    static void VerifyOwnershipAfterLoss()
    {
        var campaign=Fleet(new Vessel(0),new Vessel(1));Recruit(campaign,"drake");campaign.AssignCaptain("drake",0);
        Check(campaign.Sell(0)&&campaign.recruitedCaptains.Contains("drake")&&!campaign.fleet.Any(v=>v.captainId=="drake"),
            "selling a ship releases its captain to the retained recruited roster");
        int before=campaign.gold;
        Check(campaign.AssignCaptain("drake",0)&&campaign.gold==before&&!campaign.RecruitCaptain("drake"),
            "a sold ship's captain can command another ship without a second recruitment payment");
        campaign=Fleet(new Vessel(0),new Vessel(1));Recruit(campaign,"zhenghe");campaign.AssignCaptain("zhenghe",0);
        var source=Make(campaign.fleet[0].Copy(),false,20,20);var survivor=Make(campaign.fleet[1].Copy(),false,40,20);
        var battle=Arena(source,survivor);battle.Sink(source);
        Check(battle.Settle(campaign)&&campaign.fleet.Count==1&&campaign.recruitedCaptains.Contains("zhenghe")
            &&campaign.fleet.All(v=>v.captainId!="zhenghe"),
            "actual sinking and victory settlement preserve captain ownership while removing the lost appointment");
        before=campaign.gold;
        Check(campaign.AssignCaptain("zhenghe",0)&&campaign.gold==before,
            "a sunken ship's captain can be reassigned for free");
        battle=Arena(Make(campaign.fleet[0].Copy(),false,40,20));battle.Sink(battle.ships[0]);
        Check(battle.ResolveDefeat(campaign)&&campaign.recruitedCaptains.Contains("zhenghe")
            &&string.IsNullOrEmpty(campaign.fleet[0].captainId)&&campaign.AssignCaptain("zhenghe",0)
            &&Near(campaign.fleet[0].Health,.5f),
            "full defeat retains recruitment and lets the captain join the recovery ship without healing its fifty-percent damage");
    }

    static void VerifyMovement()
    {
        for(int type=0;type<4;type++)
        {
            var regular=Make(new Vessel(type),false,30,20);
            var fast=Make(new Vessel(type){stars=3,captainId="drake"},false,30,40);
            var battle=Arena(regular,fast);
            regular.path.Enqueue(regular.cells[0]+Vector2Int.right);fast.path.Enqueue(fast.cells[0]+Vector2Int.right);
            battle.Tick(.1f);
            Check(Near(regular.progress,.1f*Rules.Speed[type])&&Near(fast.progress,.11f*Rules.Speed[type])
                &&Near(fast.Speed,Rules.Speed[type]*1.1f),
                "hull "+type+" actual straight movement integrates ten-percent captain speed with no star speed bonus");
            regular=Make(new Vessel(type),false,30,20);fast=Make(new Vessel(type){captainId="magellan"},false,30,40);
            battle=Arena(regular,fast);
            regular.path.Enqueue(regular.cells[0]+Vector2Int.up);fast.path.Enqueue(fast.cells[0]+Vector2Int.up);
            battle.Tick(.1f);
            Check(regular.Turning&&fast.Turning&&Near(regular.progress,.05f*Rules.Speed[type])
                &&Near(fast.progress,.0575f*Rules.Speed[type])&&Near(fast.Speed,fast.data.CruiseSpeed*.5f),
                "hull "+type+" actual turn advances at exactly half its own final cruise speed");
        }
    }

    static void VerifyWeapons()
    {
        foreach(bool pioneer in new[]{false,true})
        foreach(int part in new[]{0,1})
        {
            var vessel=pioneer?Vessel.CreatePioneer():new Vessel(1);vessel.captainId="morgan";
            var source=Make(vessel,false,40,20);OnlyPart(source,part);
            var target=Make(new Vessel(3),true,source.cells[part].x,25);OnlyPart(target,0);
            var battle=Arena(source,target);float expected=(pioneer?(part==0?28:45):(part==0?18:30))*1.1f;
            string label=(pioneer?"Pioneer":"Guard")+(part==0?" light":" heavy");
            Check(battle.Fire(0,1)&&battle.shots.Count==1&&Near(battle.shots[0].damage,expected)
                &&battle.CannonRange(source,part)==(pioneer?(part==0?12:14):(part==0?8:11)),
                label+" projectile carries ten-percent damage bonus without altering range");
            float initial=target.data.hp[0];Advance(battle,1);
            for(int attempt=0;attempt<12&&Near(target.data.hp[0],initial);attempt++)
            { Advance(battle,battle.CannonReloadSeconds(source,part));battle.Fire(0,1);Advance(battle,1); }
            Check(battle.hitEvents>0&&Near(initial-target.data.hp[0],expected),
                label+" real impact applies fractional boosted damage to the target hull");

            vessel=pioneer?Vessel.CreatePioneer():new Vessel(1);vessel.stars=3;vessel.captainId="kidd";
            source=Make(vessel,false,40,20);OnlyPart(source,part);
            target=Make(new Vessel(3),true,source.cells[part].x,25);OnlyPart(target,0);
            battle=Arena(source,target);float duration=(part==0?3:(pioneer?4:5.5f))*.75f;
            Check(battle.Fire(0,1)&&Near(battle.CannonReloadRemaining(source,part,1),duration)
                &&battle.CannonReloadRemaining(source,part,0)==0,
                label+" starts the real additive three-star and captain cooldown on the fired side only");
            Advance(battle,duration-.1f);bool blocked=battle.CannonReloadRemaining(source,part,1)>0&&!battle.Fire(0,1);
            Advance(battle,.15f);
            Check(blocked&&battle.CannonReloadRemaining(source,part,1)==0&&battle.Fire(0,1),
                label+" actual reload timer rejects early fire and unlocks after the reduced duration");
        }
    }

    static void VerifyTierCombat()
    {
        foreach(bool special in new[]{false,true})
        {
            string damageCaptain=special?GrowthRules.PioneerCaptainId:"blackbeard";
            var vessel=special?Vessel.CreatePioneer():new Vessel(1);vessel.captainId=damageCaptain;
            var source=Make(vessel,false,40,20);OnlyPart(source,1);
            var target=Make(new Vessel(3),true,source.cells[1].x,25);OnlyPart(target,0);
            var battle=Arena(source,target);float damage=(special?45f:30f)*(special?1.05f:1.15f);
            Check(battle.Fire(0,1)&&battle.shots.Count==1&&Near(battle.shots[0].damage,damage),
                damageCaptain+" launches a real projectile with its exact tier-specific damage bonus");
            float initial=target.data.hp[0];Advance(battle,1);
            for(int attempt=0;attempt<12&&Near(target.data.hp[0],initial);attempt++)
            {Advance(battle,battle.CannonReloadSeconds(source,1));battle.Fire(0,1);Advance(battle,1);}
            Check(battle.hitEvents>0&&Near(initial-target.data.hp[0],damage),
                damageCaptain+" real impact preserves its fractional fifteen- or five-percent damage increase");
            vessel=special?Vessel.CreatePioneer():new Vessel(1);vessel.stars=3;
            vessel.captainId=special?GrowthRules.PioneerCaptainId:"hawkins";
            source=Make(vessel,false,40,20);OnlyPart(source,1);
            target=Make(new Vessel(3),true,source.cells[1].x,25);OnlyPart(target,0);battle=Arena(source,target);
            float duration=(special?4f:5.5f)*(special?.8f:.7f);
            bool started=battle.Fire(0,1)&&Near(battle.CannonReloadRemaining(source,1,1),duration);
            Advance(battle,duration-.1f);bool early=!battle.Fire(0,1)&&battle.CannonReloadRemaining(source,1,1)>0;
            Advance(battle,.15f);
            Check(started&&early&&battle.CannonReloadRemaining(source,1,1)==0&&battle.Fire(0,1),
                vessel.captainId+" combines additively with three stars in the actual reload timer");
        }
        var pioneer=Make(Campaign.New().fleet[0],false,30,20);var arena=Arena(pioneer);
        pioneer.path.Enqueue(pioneer.cells[0]+Vector2Int.up);arena.Tick(.1f);
        Check(pioneer.Turning&&Near(pioneer.progress,.0525f)&&Near(pioneer.Speed,.525f),
            "starting Pioneer captain's five-percent speed boost still halves during a real turn");
    }
}
