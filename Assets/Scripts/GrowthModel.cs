using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace TreasureRoutes
{
    public enum CaptainTrait { Speed, Damage, Reload, Health, All }
    public enum CaptainTier { Purple=1, Gold=2 }

    public sealed class CaptainProfile
    {
        public readonly string id, name, role;
        public readonly CaptainTrait trait;
        public readonly CaptainTier tier;
        public readonly int unlockPort;
        public readonly bool isPioneer;
        public CaptainProfile(string id,string name,CaptainTrait trait,string role,CaptainTier tier,int unlockPort,bool isPioneer=false)
        { this.id=id;this.name=name;this.trait=trait;this.role=role;this.tier=tier;this.unlockPort=unlockPort;this.isPioneer=isPioneer; }
        public float Bonus { get { return isPioneer?GrowthRules.PioneerBonus:tier==CaptainTier.Gold?GrowthRules.GoldBonus:GrowthRules.PurpleBonus; } }
        public string bonusLabel
        {
            get
            {
                if(isPioneer)return "航速/火力/耐久 +5% · 装填 -5%";
                string amount=(Bonus*100).ToString("0")+"%";
                return trait==CaptainTrait.Speed?"航速 +"+amount:trait==CaptainTrait.Damage?"炮击伤害 +"+amount
                    :trait==CaptainTrait.Reload?"装填时间 -"+amount:"船舱耐久 +"+amount;
            }
        }
    }

    public static class GrowthRules
    {
        public const int RecruitCost=250;
        public const string PioneerCaptainId="pioneer";
        public const float PurpleBonus=.10f,GoldBonus=.15f,PioneerBonus=.05f;
        // Unlock progression and the 250-gold recruitment price are separate.
        public const bool UnlockGrantsCaptain=false;
        public static readonly CaptainProfile[] AllCaptains={
            new CaptainProfile("drake","德雷克",CaptainTrait.Speed,"航速指挥官",CaptainTier.Purple,0),
            new CaptainProfile("magellan","麦哲伦",CaptainTrait.Speed,"航速指挥官",CaptainTier.Gold,8),
            new CaptainProfile("morgan","摩根",CaptainTrait.Damage,"火力指挥官",CaptainTier.Purple,4),
            new CaptainProfile("blackbeard","黑胡子",CaptainTrait.Damage,"火力指挥官",CaptainTier.Gold,3),
            new CaptainProfile("kidd","基德",CaptainTrait.Reload,"装填指挥官",CaptainTier.Purple,1),
            new CaptainProfile("hawkins","霍金斯",CaptainTrait.Reload,"装填指挥官",CaptainTier.Gold,6),
            new CaptainProfile("zhenghe","郑和",CaptainTrait.Health,"耐久指挥官",CaptainTier.Gold,9),
            new CaptainProfile("columbus","哥伦布",CaptainTrait.Health,"耐久指挥官",CaptainTier.Purple,2),
            new CaptainProfile("cabral","卡布拉尔",CaptainTrait.Health,"耐久指挥官",CaptainTier.Purple,5),
            new CaptainProfile("roberts","罗伯茨",CaptainTrait.Damage,"火力指挥官",CaptainTier.Gold,7),
            new CaptainProfile(PioneerCaptainId,"开拓者",CaptainTrait.All,"全能指挥官",CaptainTier.Gold,-1,true)
        };
        static readonly int[][] UpgradePrices={new[]{80,120,180},new[]{160,240,360},new[]{280,420,630},new[]{400,600,900}};

        public static CaptainProfile Captain(string id)
        { return string.IsNullOrEmpty(id)?null:AllCaptains.FirstOrDefault(value=>string.Equals(value.id,id,StringComparison.Ordinal)); }
        public static bool HasTrait(Vessel vessel,CaptainTrait trait)
        { return Bonus(vessel,trait)>0; }
        public static float Bonus(Vessel vessel,CaptainTrait trait)
        {
            var captain=vessel==null?null:Captain(vessel.captainId);
            return captain!=null&&(captain.isPioneer||captain.trait==trait)?captain.Bonus:0;
        }
        public static CaptainProfile CaptainForPort(int port)
        { return AllCaptains.FirstOrDefault(captain=>!captain.isPioneer&&captain.unlockPort==port); }
        public static bool IsCaptainUnlocked(Campaign campaign,string id)
        {
            var captain=Captain(id);
            return campaign!=null&&captain!=null&&(captain.isPioneer
                ||(campaign.recruitedCaptains!=null&&campaign.recruitedCaptains.Contains(id))
                ||ChallengeRules.IsCleared(campaign,captain.unlockPort));
        }
        public static bool CanRecruitAtCurrentPort(Campaign campaign,string id)
        {
            var captain=Captain(id);
            return campaign!=null&&captain!=null&&!captain.isPioneer&&campaign.port==captain.unlockPort
                &&ChallengeRules.IsCleared(campaign,captain.unlockPort)
                &&(campaign.recruitedCaptains==null||!campaign.recruitedCaptains.Contains(id));
        }
        public static string UnlockDescription(Campaign campaign,string id)
        {
            var captain=Captain(id);
            if(captain==null)return "未知指挥官";
            if(captain.isPioneer)return "开局加入舰队";
            return IsCaptainUnlocked(campaign,id)?"已解锁":"首次攻下"+World.Ports[captain.unlockPort].name+"后解锁";
        }
        public static int RecruitAfterUnlockCost(CaptainProfile captain)
        { return captain==null||captain.isPioneer||UnlockGrantsCaptain?0:RecruitCost; }
        public static List<CaptainProfile> GrantUnlockedCaptains(Campaign campaign)
        {
            var granted=new List<CaptainProfile>();
            if(campaign==null||!UnlockGrantsCaptain)return granted;
            if(campaign.recruitedCaptains==null)campaign.recruitedCaptains=new List<string>();
            foreach(var captain in AllCaptains)
                if(!captain.isPioneer&&IsCaptainUnlocked(campaign,captain.id)&&!campaign.recruitedCaptains.Contains(captain.id))
                {campaign.recruitedCaptains.Add(captain.id);granted.Add(captain);}
            return granted;
        }
        internal static void GrantPioneerCaptain(Campaign campaign,bool appointToEmptyPioneer)
        {
            if(campaign.recruitedCaptains==null)campaign.recruitedCaptains=new List<string>();
            if(!campaign.recruitedCaptains.Contains(PioneerCaptainId))campaign.recruitedCaptains.Add(PioneerCaptainId);
            if(!appointToEmptyPioneer||campaign.fleet==null||campaign.fleet.Any(v=>v.captainId==PioneerCaptainId))return;
            int index=campaign.fleet.FindIndex(v=>v.IsPioneer&&string.IsNullOrEmpty(v.captainId));
            if(index>=0)campaign.AssignCaptain(PioneerCaptainId,index);
        }
        internal static float LegacyCompartmentHealth(Vessel vessel)
        {
            // Versions 1/2 used a flat ten-percent health bonus for Zheng He and
            // Columbus. Evaluate that exact old cap before validating/migrating HP.
            bool health=vessel.captainId=="zhenghe"||vessel.captainId=="columbus";
            return vessel.BaseCompartmentHealth*(1+vessel.stars*.1f+(health?.1f:0));
        }
        public static int UpgradeCost(Vessel vessel)
        {
            return vessel==null||vessel.type<0||vessel.type>=UpgradePrices.Length||vessel.stars<0||vessel.stars>=3
                ?0:UpgradePrices[vessel.type][vessel.stars];
        }

        internal static bool ValidVessel(Vessel vessel)
        {
            if(vessel==null||vessel.type<0||vessel.type>3||vessel.stars<0||vessel.stars>3
                ||vessel.hp==null||vessel.hp.Length!=Rules.Length[vessel.type])return false;
            float maximum=vessel.MaxCompartmentHealth;
            return vessel.hp.Any(hp=>hp>0)&&vessel.hp.All(hp=>!float.IsNaN(hp)&&!float.IsInfinity(hp)&&hp>=0&&hp<=maximum);
        }

        internal static void PreserveHealthRatio(Vessel vessel,float previousMaximum)
        {
            float maximum=vessel.MaxCompartmentHealth;
            for(int part=0;part<vessel.hp.Length;part++)
                vessel.hp[part]=vessel.hp[part]<=0?0:Mathf.Clamp01(vessel.hp[part]/previousMaximum)*maximum;
        }
    }

    public partial class Campaign
    {
        // Ownership is separate from ship appointments, so sinking or selling a
        // vessel naturally leaves its recruited captain available at the tavern.
        public List<string> recruitedCaptains=new List<string>();

        public bool RecruitCaptain(string id)
        {
            var captain=GrowthRules.Captain(id);
            int price=GrowthRules.RecruitAfterUnlockCost(captain);
            if(captain==null||!GrowthRules.CanRecruitAtCurrentPort(this,id)||gold<price
                ||(recruitedCaptains!=null&&recruitedCaptains.Contains(id)))return false;
            if(recruitedCaptains==null)recruitedCaptains=new List<string>();
            gold-=price;recruitedCaptains.Add(id);return true;
        }

        public bool UpgradeShip(int index)
        {
            if(fleet==null||index<0||index>=fleet.Count||!GrowthRules.ValidVessel(fleet[index]))return false;
            var vessel=fleet[index];int cost=GrowthRules.UpgradeCost(vessel);
            if(cost<=0||gold<cost)return false;
            float previousMaximum=vessel.MaxCompartmentHealth;
            gold-=cost;vessel.stars++;GrowthRules.PreserveHealthRatio(vessel,previousMaximum);return true;
        }

        public bool AssignCaptain(string id,int index)
        {
            if(GrowthRules.Captain(id)==null||recruitedCaptains==null||!recruitedCaptains.Contains(id)
                ||fleet==null||index<0||index>=fleet.Count||!GrowthRules.ValidVessel(fleet[index]))return false;
            var target=fleet[index];
            if(target.captainId==id)return false;
            if(!string.IsNullOrEmpty(target.captainId)
                &&(GrowthRules.Captain(target.captainId)==null||!recruitedCaptains.Contains(target.captainId)))return false;
            var sources=fleet.Where(vessel=>vessel!=null&&vessel.captainId==id).ToList();
            if(sources.Count>1||sources.Any(vessel=>!GrowthRules.ValidVessel(vessel)))return false;
            var source=sources.FirstOrDefault();
            float targetMaximum=target.MaxCompartmentHealth,sourceMaximum=source==null?0:source.MaxCompartmentHealth;
            string outgoing=target.captainId;
            target.captainId=id;
            if(source!=null)source.captainId=outgoing;
            GrowthRules.PreserveHealthRatio(target,targetMaximum);
            if(source!=null)GrowthRules.PreserveHealthRatio(source,sourceMaximum);
            return true;
        }

        public bool UnassignCaptain(string id)
        {
            if(GrowthRules.Captain(id)==null||recruitedCaptains==null||!recruitedCaptains.Contains(id)||fleet==null)return false;
            var sources=fleet.Where(vessel=>vessel!=null&&vessel.captainId==id).ToList();
            if(sources.Count!=1||!GrowthRules.ValidVessel(sources[0]))return false;
            var vessel=sources[0];float previousMaximum=vessel.MaxCompartmentHealth;
            vessel.captainId=null;GrowthRules.PreserveHealthRatio(vessel,previousMaximum);return true;
        }
    }
}
