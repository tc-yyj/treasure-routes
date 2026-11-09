using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using TreasureRoutes;

/// <summary>Exercises two live merchants sharing the eastern departure corridor on all three sea maps.</summary>
public static class MultiMerchantPatrolVerification
{
    static readonly List<string> reports=new List<string>();
    static readonly List<string> measurements=new List<string>();

    public static void Run()
    {
        try
        {
            Verify();
            Directory.CreateDirectory("Builds");
            File.WriteAllLines("Builds/multi-merchant-patrol-verification.txt",reports.Concat(measurements));
        }
        catch(Exception exception)
        {
            Directory.CreateDirectory("Builds");
            File.WriteAllLines("Builds/multi-merchant-patrol-verification.txt",reports.Concat(measurements).Concat(new[]{exception.ToString()}));
            throw;
        }
    }

    public static IReadOnlyList<string> Verify()
    {
        reports.Clear();measurements.Clear();
        for(int terrain=0;terrain<3;terrain++)VerifyTerrain(terrain);
        Debug.Log("MULTI MERCHANT PATROL VERIFICATION: "+reports.Count+" PASSED");
        return reports.ToArray();
    }

    static void Check(bool value,string label,Battle battle)
    {
        if(!value)throw new Exception("MULTI MERCHANT CHECK FAILED: "+label+"\n"+Describe(battle));
        reports.Add(label);Debug.Log("PASS: "+label);
    }

    static void Place(Ship ship,Vector2Int head,int heading)
    {
        ship.heading=heading;ship.cells.Clear();
        for(int part=0;part<ship.data.hp.Length;part++)ship.cells.Add(head-Rules.Dirs[heading]*part);
    }

    static Battle Create(int terrain)
    {
        var battle=new Battle(new List<Vessel>(),new Encounter{gold=1000,escorts=new[]{3,2,1,0},boss=true,terrain=terrain});
        // Match PrepareChallengeFleet's actual wide two-merchant deployment,
        // including open water, before the first AI decision initializes patrols.
        Vector2Int[] stations={new Vector2Int(68,32),new Vector2Int(57,32),new Vector2Int(69,20),new Vector2Int(69,44)};
        var guards=battle.ships.Where(ship=>ship.data.type!=4).ToArray();
        for(int index=0;index<guards.Length;index++)Place(guards[index],stations[index],2);
        var cargo=battle.ships.Where(ship=>ship.data.type==4).ToArray();
        for(int index=0;index<cargo.Length;index++)
        {Place(cargo[index],new Vector2Int(81,22+index*20),2);cargo[index].cargoWaypoint=1;}
        foreach(var ship in battle.ships)
        {ship.autoFire=false;if(ship.data.type!=4)ship.aiClock=100000;}
        return battle;
    }

    static void VerifyTerrain(int terrain)
    {
        var battle=Create(terrain);var merchants=battle.ships.Where(ship=>ship.data.type==4).ToArray();
        string label="terrain "+terrain+" two-merchants";
        Check(merchants.Length==2&&merchants.Sum(ship=>ship.cargo)==1000&&battle.ships.Count==6
            &&battle.ships.All(ship=>ship.enemy&&ship.Fighting)&&merchants.All(ship=>ship.guards.Count==4),
            label+" starts with two cargo ships and four surviving escorts without a combat opponent",battle);
        CheckSpatial(battle);
        var visited=new[]{new HashSet<Vector2Int>(),new HashSet<Vector2Int>()};
        bool bounded=true,earlyEscape=false;
        while(battle.time<179.5f)
        {
            battle.Tick(.05f);CheckSpatial(battle);
            for(int index=0;index<merchants.Length;index++)
            {
                var cargo=merchants[index];visited[index].Add(cargo.cells[0]);
                earlyEscape|=cargo.CargoEscaping||cargo.escaped;
                bounded&=cargo.CargoPatrolInitialized&&cargo.cells.All(cargo.CargoPatrolBounds.Contains)
                    &&(!cargo.moving||cargo.nextCells.All(cargo.CargoPatrolBounds.Contains));
            }
        }
        Check(!earlyEscape&&bounded&&visited.All(cells=>cells.Count>30)&&battle.shotEvents==0,
            label+" both actually patrol inside their own bounds before 180 seconds without combat or early departure",battle);
        while(!battle.RetreatUnlocked)
        {battle.Tick(.05f);CheckSpatial(battle);}
        Check(merchants.All(cargo=>cargo.CargoEscaping&&!cargo.escaped),
            label+" both switch from patrol to departure at the real 180-second boundary",battle);

        float[] escapedAt={-1,-1};bool[] usedEasternCorridor={false,false};
        bool simultaneousCorridor=false;
        while(battle.time<900&&!merchants.All(cargo=>cargo.escaped))
        {
            battle.Tick(.05f);CheckSpatial(battle);
            int inside=0;
            for(int index=0;index<merchants.Length;index++)
            {
                var cargo=merchants[index];
                if(cargo.cells.Any(cell=>cell.x>=90))usedEasternCorridor[index]=true;
                if(!cargo.escaped&&cargo.cells.Any(cell=>cell.x>=90))inside++;
                if(cargo.escaped&&escapedAt[index]<0)escapedAt[index]=battle.time;
            }
            simultaneousCorridor|=inside==2;
        }
        string row=label+": escapedAt="+string.Join(",",escapedAt.Select(seconds=>seconds.ToString("F2")))
            +"; sharedEasternCorridor="+simultaneousCorridor+"; patrolCells="+string.Join(",",visited.Select(cells=>cells.Count));
        measurements.Add(row);Debug.Log("MULTI MERCHANT MEASUREMENT: "+row);
        Check(merchants.All(cargo=>cargo.escaped&&!cargo.surrendered&&!cargo.sunk)
            &&usedEasternCorridor.All(value=>value)
            &&merchants.All(cargo=>cargo.cells[0]==new Vector2Int(Battle.Width-2,Battle.Height-4)),
            label+" both traverse the shared eastern corridor and reach the real exit without deadlocking",battle);
        Check(battle.ships.Where(ship=>ship.data.type!=4).All(ship=>ship.Fighting)
            &&battle.shotEvents==0&&battle.hitEvents==0&&battle.sinkEvents==0,
            label+" completes without removing escorts, teleporting merchants or using combat to clear the route",battle);
    }

    static void CheckSpatial(Battle battle)
    {
        var occupied=new Dictionary<Vector2Int,int>();
        for(int index=0;index<battle.ships.Count;index++)
        {
            var ship=battle.ships[index];if(!ship.Active)continue;
            var all=new HashSet<Vector2Int>(ship.cells);
            if(ship.moving)
            {
                if(ship.nextCells==null||ship.nextCells.Count!=ship.cells.Count)
                    throw new Exception("Missing active cell reservation at "+battle.time+"\n"+Describe(battle));
                all.UnionWith(ship.nextCells);
            }
            foreach(var cell in all)
            {
                if(cell.x<1||cell.x>=Battle.Width-1||cell.y<1||cell.y>=Battle.Height-1||battle.IsShoal(cell))
                    throw new Exception("Invalid hull/reserved cell "+cell+" for ship "+index+" at "+battle.time+"\n"+Describe(battle));
                int other;
                if(occupied.TryGetValue(cell,out other)&&other!=index)
                    throw new Exception("Hull/reservation overlap "+cell+" ships "+other+"/"+index+" at "+battle.time+"\n"+Describe(battle));
                occupied[cell]=index;
            }
        }
    }

    static string Describe(Battle battle)
    {
        return "terrain="+battle.TerrainKind+" time="+battle.time.ToString("F3")+"\n"
            +string.Join("\n",battle.ships.Select((ship,index)=>index+" "+ship.data.name+" head="+ship.cells[0]
                +" heading="+ship.heading+" turn="+ship.turnLeft+" moving="+ship.moving+" progress="+ship.progress
                +" path="+ship.path.Count+" waypoint="+ship.cargoWaypoint+" escaped="+ship.escaped+" status="+ship.status));
    }
}
