using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using TreasureRoutes;

// Regressions use real movement and projectile ticks rather than pre-setting outcomes.
public static class CombatPolishVerification
{
    static readonly List<string> reports=new List<string>();
    public static void Run()
    {
        MerchantPatrolVerification.Verify();
        Verify();
        Debug.Log("COMBAT POLISH TARGETED RUN PASSED");
    }
    public static IReadOnlyList<string> Verify()
    {
        reports.Clear();
        VerifyBlockedOrders();
        VerifyCrossingOrders();
        VerifyBroadsideStations();
        VerifyEscortAssignments();
        VerifyMovingImpacts();
        Debug.Log("COMBAT POLISH VERIFICATION: "+reports.Count+" PASSED");
        return reports.ToArray();
    }
    static void Check(bool condition,string description)
    {
        if(!condition)throw new Exception("COMBAT POLISH CHECK FAILED: "+description);
        reports.Add(description); Debug.Log("PASS: "+description);
    }
    static Ship Make(int type,bool enemy,int x,int y,int heading=0)
    { return new Ship(new Vessel(type),enemy,new Vector2Int(x,y),heading){autoFire=false,aiClock=10000}; }
    static Battle Arena(params Ship[] ships)
    {
        var battle=new Battle(new List<Vessel>(),new Encounter{gold=100,escorts=new int[0]});
        battle.ships.Clear();battle.ships.AddRange(ships);return battle;
    }
    static void Advance(Battle battle,float duration)
    { for(int tick=0;tick<Mathf.CeilToInt(duration/.05f);tick++)battle.Tick(.05f); }
    static void Place(Ship ship,int x,int y)
    {
        for(int part=0;part<ship.cells.Count;part++)ship.cells[part]=new Vector2Int(x,y)-Rules.Dirs[ship.heading]*part;
    }
    static bool NonOverlapping(Battle battle)
    {
        var occupied=new HashSet<Vector2Int>();
        foreach(var ship in battle.ships.Where(s=>s.Active))
        {
            var body=new HashSet<Vector2Int>(ship.cells);
            if(ship.moving)body.UnionWith(ship.nextCells);
            foreach(var cell in body)if(!occupied.Add(cell))return false;
        }
        return true;
    }
    static Battle BlockAfterOrder(out Ship ship)
    {
        ship=Make(0,false,10,10);var blocker=Make(0,false,15,20);
        var battle=Arena(ship,blocker);
        Check(battle.Navigate(0,new Vector2Int(25,10)),"manual order initially has a valid route");
        Place(blocker,15,10);
        for(int tick=0;tick<200&&!ship.status.Contains("等待让航");tick++)battle.Tick(.05f);
        return battle;
    }
    static void VerifyBlockedOrders()
    {
        Ship ship;var battle=BlockAfterOrder(out ship);
        Check(ship.hasNavigationGoal&&ship.navigationGoal==new Vector2Int(25,10)&&ship.path.Count>0,
            "temporary occupied cell preserves the manual destination and remaining order");
        Advance(battle,50);
        Check(ship.cells[0]==new Vector2Int(25,10)&&!ship.moving&&!ship.hasNavigationGoal&&ship.targetId<0
            &&battle.NavigationReplans>0&&battle.NavigationReplans<12&&NonOverlapping(battle),
            "blocked manual order resumes around a stationary ally and reaches its original goal without overlaps");

        battle=BlockAfterOrder(out ship);var stoppedAt=ship.cells[0];int searches=battle.NavigationReplans;
        ship.Stop();Advance(battle,8);
        Check(ship.cells[0]==stoppedAt&&!ship.hasNavigationGoal&&ship.path.Count==0&&battle.NavigationReplans==searches,
            "explicit stop cancels deferred navigation and cannot resurrect the previous route");

        ship=Make(0,false,10,10);battle=Arena(ship);
        battle.Navigate(0,new Vector2Int(25,10));
        for(int y=1;y<Battle.Height-1;y++)battle.ships.Add(Make(0,false,15,y));
        Advance(battle,12);
        Check(ship.hasNavigationGoal&&ship.navigationGoal==new Vector2Int(25,10)
            &&battle.NavigationReplans>0&&battle.NavigationReplans<=5,
            "fully blocked sea lane retains the order with bounded retry backoff instead of searching each frame");
    }
    static void VerifyCrossingOrders()
    {
        var first=Make(0,false,20,24);var second=Make(0,false,34,24,2);
        var battle=Arena(first,second);
        Check(battle.Navigate(0,new Vector2Int(45,24))&&battle.Navigate(1,new Vector2Int(10,24)),
            "opposing allied routes are accepted before their passage intersects");
        bool clear=true;
        for(int tick=0;tick<1600;tick++){battle.Tick(.05f);clear&=NonOverlapping(battle);}
        Check(clear&&first.cells[0]==new Vector2Int(45,24)&&second.cells[0]==new Vector2Int(10,24),
            "opposing allied routes yield or detour to both destinations without a permanent head-on stop");
    }
    static int Guns(Battle battle,Ship shooter,Ship target)
    {
        return Enumerable.Range(0,2).Max(side=>Enumerable.Range(0,shooter.cells.Count)
            .Count(part=>battle.CanCannonShoot(shooter,part,target,side)));
    }
    static void VerifyBroadsideStations()
    {
        var shooter=Make(3,false,20,20);var target=Make(0,true,26,29);
        var battle=Arena(shooter,target);
        Check(Guns(battle,shooter,target)==1,"partial broadside fixture initially exposes exactly one heavy cannon");
        battle.Attack(0,1);battle.Tick(.05f);
        Check(shooter.path.Count>0||shooter.moving,"one-cannon contact continues seeking a useful broadside station");
        Advance(battle,70);
        Check(!shooter.Turning&&Guns(battle,shooter,target)>=3,
            "attack manoeuvre reaches a stable position exposing several guns instead of settling for one cannon");

        shooter=Make(2,false,20,20);target=Make(3,true,20,26);battle=Arena(shooter,target);
        var initial=shooter.cells[0];battle.Attack(0,1);Advance(battle,8);
        Check(shooter.cells[0]==initial&&!shooter.moving&&Guns(battle,shooter,target)==4,
            "already complete broadside stays in place rather than oscillating between candidate stations");
    }
    static void VerifyEscortAssignments()
    {
        var encounter=new Encounter{gold=1000,escorts=new[]{3,2,1,0}};
        var battle=new Battle(new List<Vessel>(),encounter);
        var cargo=battle.ships.Where(s=>s.data.type==4).ToArray();
        var guards=battle.ships.Where(s=>s.data.type!=4).ToArray();
        Check(cargo.Length==2&&cargo.All(c=>guards.Count(g=>g.escortCargoId==battle.ships.IndexOf(c))==2),
            "two merchants receive two separately assigned escorts each");
        Check(cargo.All(c=>c.guards.Count==4),"merchant surrender still depends on the complete convoy escort list");
        cargo[0].surrendered=true;
        foreach(var ship in battle.ships){ship.autoFire=false;ship.aiClock=0;}
        battle.Tick(.05f);
        Check(guards.All(g=>g.escortCargoId==battle.ships.IndexOf(cargo[1])),
            "escorts of a lost merchant reassign to the remaining active merchant");

        battle=new Battle(new List<Vessel>(),encounter);
        guards=battle.ships.Where(s=>s.data.type!=4).ToArray();
        foreach(var guard in guards)battle.Sink(guard);
        battle.CheckSurrenders();
        Check(battle.ships.Where(s=>s.data.type==4).All(s=>s.surrendered),
            "both merchants still surrender when all convoy escorts sink");
    }
    static Shot Landing(Vector2 point,bool hit=true)
    {
        return new Shot{source=0,sourcePart=0,origin=new Vector2(20,10),aim=point,pos=point,
            duration=.02f,damage=10,canDamageShips=hit};
    }
    static void VerifyMovingImpacts()
    {
        var source=Make(0,false,20,10);var target=Make(0,true,20,17,1);
        target.moving=true;target.progress=.75f;
        target.nextCells=new List<Vector2Int>{new Vector2Int(20,18),new Vector2Int(20,17)};
        var battle=Arena(source,target);battle.shots.Add(Landing(new Vector2(20,17.774f)));battle.Tick(.02f);
        Check(target.data.hp[0]==40&&source.hitsScored==1&&source.lastImpactHit&&source.lastHitTime>=0,
            "projectile landing on an interpolated moving bow damages the visible compartment and credits its shooter");

        source=Make(0,false,20,10);target=Make(0,true,20,17);
        target.moving=true;target.progress=.8f;
        target.nextCells=new List<Vector2Int>{new Vector2Int(21,17),new Vector2Int(20,17)};
        battle=Arena(source,target);battle.shots.Add(Landing(new Vector2(19,17)));battle.Tick(.02f);
        Check(target.data.hp.Sum()==100&&!source.lastImpactHit&&source.hitsScored==0&&source.lastImpactTime>=0,
            "shot at a vacated integer cell splashes instead of damaging an invisible previous hull position");

        source=Make(0,false,20,10);target=Make(0,true,20,17);
        battle=Arena(source,target);battle.shots.Add(Landing(target.Position(),false));battle.Tick(.02f);
        Check(target.data.hp.Sum()==100&&source.hitsScored==0&&!source.lastImpactHit,
            "V2 explicit dispersion miss remains a miss even when its fixed endpoint overlaps a hull");
        battle.Fire(0,1);Advance(battle,.2f);
        Check(source.shotsFired==battle.shotEvents&&source.shotsFired>0,
            "per-ship launch statistics count actually launched cannons for the tutorial");
    }
}
