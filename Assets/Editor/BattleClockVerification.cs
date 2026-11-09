using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using TreasureRoutes;

public static class BattleClockVerification
{
    static bool SameShips(Battle left,Battle right)
    {
        if(left.ships.Count!=right.ships.Count)return false;
        for(int i=0;i<left.ships.Count;i++)
        {
            var a=left.ships[i];var b=right.ships[i];
            if(Vector2.Distance(a.Position(),b.Position())>.001f||a.heading!=b.heading||a.turnLeft!=b.turnLeft
                ||a.moving!=b.moving||a.sunk!=b.sunk||a.escaped!=b.escaped||a.surrendered!=b.surrendered
                ||Mathf.Abs(a.progress-b.progress)>.001f||!a.cells.SequenceEqual(b.cells)||!a.path.SequenceEqual(b.path))return false;
            if((a.nextCells==null)!=(b.nextCells==null)||(a.nextCells!=null&&!a.nextCells.SequenceEqual(b.nextCells)))return false;
            for(int part=0;part<a.data.hp.Length;part++)
                if(Vector2.Distance(a.Position(part),b.Position(part))>.001f
                    ||Mathf.Abs(a.data.hp[part]-b.data.hp[part])>.001f
                    ||Mathf.Abs(a.cannonLoads[part,0]-b.cannonLoads[part,0])>.001f
                    ||Mathf.Abs(a.cannonLoads[part,1]-b.cannonLoads[part,1])>.001f)return false;
        }
        return left.shotEvents==right.shotEvents&&left.hitEvents==right.hitEvents&&left.sinkEvents==right.sinkEvents;
    }

    static bool SameProjectilesAndEffects(Battle left,Battle right)
    {
        if(left.shots.Count!=right.shots.Count||left.effects.Count!=right.effects.Count)return false;
        for(int i=0;i<left.shots.Count;i++)
        {
            var a=left.shots[i];var b=right.shots[i];
            if(a.source!=b.source||a.sourcePart!=b.sourcePart||a.heavy!=b.heavy||a.canDamageShips!=b.canDamageShips
                ||Mathf.Abs(a.damage-b.damage)>.001f||Mathf.Abs(a.age-b.age)>.001f
                ||Mathf.Abs(a.duration-b.duration)>.001f||Vector2.Distance(a.pos,b.pos)>.001f
                ||Vector2.Distance(a.origin,b.origin)>.001f||Vector2.Distance(a.aim,b.aim)>.001f)return false;
        }
        for(int i=0;i<left.effects.Count;i++)
        {
            var a=left.effects[i];var b=right.effects[i];
            if(a.kind!=b.kind||a.side!=b.side||Mathf.Abs(a.age-b.age)>.001f||Mathf.Abs(a.duration-b.duration)>.001f
                ||Vector2.Distance(a.position,b.position)>.001f||Vector2.Distance(a.direction,b.direction)>.001f)return false;
        }
        return true;
    }

    static Battle BroadsideClockArena()
    {
        var battle=new Battle(new List<Vessel>(),new Encounter{gold=200,escorts=new int[0]});
        battle.ships.Clear();
        battle.ships.Add(new Ship(new Vessel(3),false,new Vector2Int(48,25),0){aiClock=100000});
        battle.ships.Add(new Ship(new Vessel(3),true,new Vector2Int(48,32),0){aiClock=100000});
        return battle;
    }

    public static IReadOnlyList<string> Verify()
    {
        var reports=new List<string>();
        Action<bool,string> check=(ok,name)=>{if(!ok)throw new Exception("CLOCK CHECK FAILED: "+name);reports.Add(name);Debug.Log("PASS: "+name);};
        var fleets=new[]{NavalLabScenario.Create(3),NavalLabScenario.Create(3),NavalLabScenario.Create(3)};
        for(int speed=1;speed<=3;speed++)
            for(int frame=0;frame<3600/speed;frame++)fleets[speed-1].AdvanceRealtime(1f/60,speed);
        check(fleets[0].shotEvents>0&&fleets[0].hitEvents>0,
            "clock comparison includes an actual three-versus-three engagement with shots and damage");
        for(int speed=2;speed<=3;speed++)
        {
            check(Mathf.Abs(fleets[0].time-fleets[speed-1].time)<.001f,
                speed+"x reaches the same simulated fleet time in one-"+speed+"th the real duration");
            check(SameShips(fleets[0],fleets[speed-1]),
                speed+"x preserves every compartment position, movement order, turn, damage, reload and volley outcome at equal simulated time");
            check(SameProjectilesAndEffects(fleets[0],fleets[speed-1]),
                speed+"x preserves the detailed live projectile and visual-effect state of the fleet battle");
        }

        // Observe live shots early in a salvo, so empty projectile arrays cannot
        // accidentally make the projectile/animation comparison pass.
        var salvos=new[]{BroadsideClockArena(),BroadsideClockArena(),BroadsideClockArena()};
        for(int speed=1;speed<=3;speed++)
            for(int frame=0;frame<12/speed;frame++)salvos[speed-1].AdvanceRealtime(1f/60,speed);
        check(salvos[0].shots.Count>0&&salvos[0].effects.Count>0,
            "the equal-time early-salvo sample contains real flying cannonballs and active effects");
        for(int speed=2;speed<=3;speed++)
            check(SameShips(salvos[0],salvos[speed-1])&&SameProjectilesAndEffects(salvos[0],salvos[speed-1]),
                speed+"x matches actual in-flight positions, launch origins, aim points, ages, damage and effect lifetimes");
        for(int speed=1;speed<=3;speed++)
            for(int frame=0;frame<60/speed;frame++)salvos[speed-1].AdvanceRealtime(1f/60,speed);
        check(salvos[0].hitEvents>0&&salvos[0].ships.Any(ship=>ship.data.hp.Any(hp=>hp<ship.data.MaxCompartmentHealth)),
            "the later equal-time salvo sample includes actual hull impacts and health loss");
        for(int speed=2;speed<=3;speed++)
            check(SameShips(salvos[0],salvos[speed-1])&&SameProjectilesAndEffects(salvos[0],salvos[speed-1]),
                speed+"x preserves real impacts, health loss, remaining reload and post-impact effects");

        for(int speed=1;speed<=3;speed++)
        {
            var longFrame=BroadsideClockArena();longFrame.AdvanceRealtime(.1f,speed);
            check(Mathf.Abs(longFrame.time-.1f*speed)<.0001f,
                speed+"x long frame retains its complete multiplied duration through equal safe substeps");
            float before=longFrame.time;
            var shotAges=longFrame.shots.Select(shot=>shot.age).ToArray();
            var effectAges=longFrame.effects.Select(effect=>effect.age).ToArray();
            var loads=longFrame.ships.Select(ship=>ship.cannonLoads[0,1]).ToArray();
            longFrame.AdvanceRealtime(0,speed);
            check(before==longFrame.time&&shotAges.SequenceEqual(longFrame.shots.Select(shot=>shot.age))
                &&effectAges.SequenceEqual(longFrame.effects.Select(effect=>effect.age))
                &&loads.SequenceEqual(longFrame.ships.Select(ship=>ship.cannonLoads[0,1])),
                speed+"x paused zero-time frame does not advance battle, projectiles, effects or cannon reload");
        }

        var retreatBattle=new Battle(new List<Vessel>{new Vessel(1)},new Encounter{gold=200,escorts=new int[0]});
        foreach(var ship in retreatBattle.ships){ship.autoFire=false;if(!ship.enemy)ship.aiClock=100000;}
        var cargo=retreatBattle.ships.Last();var initialCargoCells=cargo.cells.ToArray();
        bool boundedPatrol=true;var patrolPositions=new HashSet<Vector2Int>();
        for(int frame=0;frame<599;frame++)
        {
            retreatBattle.AdvanceRealtime(.1f,3);
            boundedPatrol &= cargo.CargoPatrolInitialized&&cargo.cells.All(p=>cargo.CargoPatrolBounds.Contains(p))
                &&!cargo.CargoEscaping&&!cargo.escaped;
            patrolPositions.Add(cargo.cells[0]);
        }
        check(retreatBattle.time>179.5f&&retreatBattle.time<180&&!retreatBattle.RetreatUnlocked
            &&!retreatBattle.CanRetreat&&retreatBattle.RetreatSecondsRemaining==1&&boundedPatrol&&patrolPositions.Count>20,
            "3x still locks retreat while cargo actually patrols its bounded circuit at 59.9 real seconds, before 180 simulated seconds");
        int boundaryFrames=0;
        while(!retreatBattle.RetreatUnlocked&&boundaryFrames++<3)retreatBattle.AdvanceRealtime(.1f,3);
        check(retreatBattle.RetreatUnlocked&&retreatBattle.CanRetreat&&retreatBattle.RetreatSecondsRemaining==0
            &&retreatBattle.time>=Battle.RetreatUnlockTime&&retreatBattle.time<180.35f
            &&boundaryFrames<=2&&cargo.CargoEscaping&&!cargo.escaped,
            "3x unlocks retreat and switches cargo from patrol to flight at about sixty real seconds on crossing the 180-second simulation threshold");
        for(int frame=0;frame<2000&&!cargo.escaped;frame++)retreatBattle.AdvanceRealtime(.1f,3);
        check(cargo.escaped&&!cargo.surrendered&&cargo.cells[0]==new Vector2Int(Battle.Width-2,Battle.Height-4),
            "after its three-minute patrol, cargo at 3x actually follows the ordinary route through the original exit");
        Debug.Log("BATTLE CLOCK VERIFICATION: "+reports.Count+" PASSED");
        return reports;
    }
}
