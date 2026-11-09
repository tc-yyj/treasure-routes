using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using TreasureRoutes;

public static class SeaTerrainVerification
{
    public static IReadOnlyList<string> Verify()
    {
        var checks=new List<string>();
        Action<bool,string> check=(ok,label)=>{if(!ok)throw new Exception("SEA TERRAIN FAILED: "+label);checks.Add(label);Debug.Log("PASS: "+label);};
        int previous=0;
        for(int terrain=0;terrain<3;terrain++)
        {
            var lab=NavalLabScenario.Create(5,terrain);
            check(terrain==0?lab.Shoals.Count==0:lab.Shoals.Count>previous,"terrain "+terrain+" has the intended increasing obstacle density");
            previous=lab.Shoals.Count;
            check(lab.ships.SelectMany(s=>s.cells).All(p=>!lab.IsShoal(p)),"terrain "+terrain+" keeps the actual ten-ship exercise deployment clear");
            check(lab.Shoals.All(p=>p.x>6&&p.x<72&&p.y>3&&p.y<60),"terrain "+terrain+" leaves player withdrawal, merchant patrol and eastern exit corridors open");
            if(terrain==0)continue;
            var convoy=new Battle(new List<Vessel>{new Vessel(1)},new Encounter{gold=1000,escorts=new[]{3,2,1,0},terrain=terrain});
            check(convoy.ships.SelectMany(s=>s.cells).All(p=>!convoy.IsShoal(p))
                &&convoy.ships.SelectMany(s=>s.cells).Distinct().Count()==convoy.ships.Sum(s=>s.cells.Count),
                "terrain "+terrain+" default constructor keeps the six-ship merchant convoy afloat and separate before any UI deployment");
            foreach(int type in new[]{0,1,2,3})
            {
                var battle=new Battle(new List<Vessel>(),new Encounter{gold=0,escorts=new int[0],terrain=terrain});
                battle.ships.Clear();
                var ship=new Ship(new Vessel(type),false,new Vector2Int(28,32),0){autoFire=false,aiClock=100000};
                battle.ships.Add(ship);
                Vector2Int destination=new Vector2Int(70,32);
                check(battle.Navigate(0,destination,0),"terrain "+terrain+" plans a navigable crossing for hull "+type);
                bool dry=true;
                for(int tick=0;tick<8000&&(ship.cells[0]!=destination||ship.moving||ship.path.Count>0||ship.Turning);tick++)
                {
                    battle.Tick(.05f);
                    dry &= ship.cells.All(p=>!battle.IsShoal(p))&&(!ship.moving||ship.nextCells.All(p=>!battle.IsShoal(p)));
                }
                check(dry&&ship.cells[0]==destination&&!ship.Turning&&!ship.moving,
                    "terrain "+terrain+" physically routes every compartment of hull "+type+" around shoals and arrives straight");
                check(!battle.Navigate(0,battle.Shoals[0]),"terrain "+terrain+" rejects a destination on sand for hull "+type);
            }
        }
        check(Enumerable.Range(0,World.Ports.Length).Select(id=>ChallengeRules.EncounterFor(id).terrain).Distinct().Count()==3,
            "campaign outposts use all three terrain maps");
        Debug.Log("SEA TERRAIN VERIFICATION: "+checks.Count+" PASSED");
        return checks;
    }
}
