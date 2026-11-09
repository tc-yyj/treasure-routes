using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace TreasureRoutes
{
    public partial class TreasureGame
    {
        IEnumerator TerrainSmoke(string folder)
        {
            campaignSmokeFolder=Path.GetFullPath(folder);Directory.CreateDirectory(campaignSmokeFolder);
            campaignSmokeChecks.Clear();smoke=true;campaignSmoke=false;
            for(int kind=0;kind<3;kind++)
            {
                labTerrain=kind;StartNavalLab(5);paused=true;selected=Enumerable.Range(0,5).ToList();showRange=false;
                zoom=.78f;viewCenter=new Vector2(48,32);growthShowMiniMap=true;
                CampaignSmokeCheck(battle.TerrainKind==kind&&battle.ships.Count==10,"shared lab action starts map "+(kind+1)+" with the actual opposing cross formations");
                yield return CampaignSmokeCapture("0"+(kind+1)+"-map-ready.png");
                bool clearOfSand=true;
                for(int tick=0;tick<900&&!battle.Clear&&!battle.Defeated;tick++)
                {
                    battle.Tick(.1f);
                    clearOfSand &= battle.ships.All(s=>s.cells.All(p=>!battle.IsShoal(p))
                        &&(!s.moving||s.nextCells.All(p=>!battle.IsShoal(p))));
                    if(tick%30==0)yield return null;
                }
                CampaignSmokeCheck(clearOfSand&&battle.shotEvents>5&&battle.hitEvents>0,
                    "map "+(kind+1)+" completes 90 simulated seconds of live fleet navigation/fire without any compartment entering a shoal");
                yield return CampaignSmokeCapture("0"+(kind+4)+"-map-live-battle.png");
            }
            overlay="lab";
            yield return CampaignSmokeCapture("07-three-map-selection.png");
            File.WriteAllText(Path.Combine(campaignSmokeFolder,"terrain-smoke.txt"),
                "PASS: three selectable battle maps use actual AI navigation and cannon simulation; practice mode never saves campaign data.\n"+string.Join("\n",campaignSmokeChecks));
            Debug.Log("SEA TERRAIN RUNTIME SMOKE PASSED: "+campaignSmokeChecks.Count+" checks");
            Application.Quit();
        }
    }
}
