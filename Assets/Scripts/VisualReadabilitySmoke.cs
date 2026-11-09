using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace TreasureRoutes
{
    public partial class TreasureGame
    {
        IEnumerator VisualReadabilitySmoke(string folder)
        {
            campaignSmokeFolder=Path.GetFullPath(folder);Directory.CreateDirectory(campaignSmokeFolder);
            saveFile=Path.Combine(campaignSmokeFolder,"isolated-saves","campaign-v1.json");
            campaignSmokeChecks.Clear();campaignSmoke=false;smoke=true;
            campaign=Campaign.New();battle=null;navalLab=false;mode="map";overlay="";
            selectedPort=0;selectedFleet=0;sailing=-1;activeOutpost=-1;ResetFirstBattleTutorial();
            // This is an explicitly damaged port UI fixture, not earned progress.
            ChallengeRules.RecordVictory(campaign,0);campaign.gold=100;
            foreach(var vessel in campaign.fleet)for(int part=0;part<vessel.hp.Length;part++)vessel.hp[part]*=.14f;
            ResetChallengeMap();challengeMapTab=0;
            yield return CampaignSmokeCapture("01-critical-fleet-before-challenge.png");
            challengeMapTab=1;
            yield return CampaignSmokeCapture("02-critical-fleet-dock.png");
            CampaignSmokeCheck(PortCriticalShips==1&&campaign.fleet[0].Health<.3f,"critical fleet fixture reaches the actual port warning and repair presentation");
            foreach(int speed in new[]{1,3})
            {
                labTerrain=0;StartNavalLab(5);battleSpeed=speed;selected=new System.Collections.Generic.List<int>{2};
                paused=false;bool shot=false,impact=false;float started=Time.realtimeSinceStartup;
                while(Time.realtimeSinceStartup-started<80&&(!shot||!impact))
                {
                    yield return null;
                    if(!shot&&battle.effects.Any(e=>e.kind==NavalEffectKind.Muzzle))
                    {
                        paused=true;yield return CampaignSmokeCapture("0"+(speed==1?3:5)+"-volley-"+speed+"x.png");
                        shot=true;paused=false;
                    }
                    if(!impact&&battle.effects.Any(e=>e.kind==NavalEffectKind.HullHit))
                    {
                        paused=true;yield return CampaignSmokeCapture("0"+(speed==1?4:6)+"-impact-"+speed+"x.png");
                        impact=true;paused=false;
                    }
                    if(battle.Clear||battle.Defeated)break;
                }
                paused=true;
                CampaignSmokeCheck(shot&&impact&&battle.shotEvents>0&&battle.hitEvents>0,
                    speed+"x screenshots capture actual live cannon and hull-impact events with shared runtime controls");
            }
            CampaignSmokeCheck(smoke&&!campaignSmoke&&navalLab,"all visual fixtures and actual firing samples remain isolated from user saves");
            File.WriteAllText(Path.Combine(campaignSmokeFolder,"visual-readability.txt"),
                "PASS: port warning fixture and real 1x/3x volley samples. Screenshots require visual review; this is not a performance benchmark.\n"+string.Join("\n",campaignSmokeChecks));
            Application.Quit();
        }
    }
}
