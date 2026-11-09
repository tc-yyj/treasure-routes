using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace TreasureRoutes
{
    public partial class Ship
    {
        public bool hasNavigationGoal;
        public Vector2Int navigationGoal;
        public int navigationHeading = -1;
        public int escortCargoId = -1;
        public bool WaitingForPassage { get { return navigationBlockedSince>=0; } }
        internal float navigationBlockedSince = -1, navigationRetryAt;
        internal int navigationFailedReplans;
        internal float tacticalCommitUntil, nextStationReview;

        public void ClearNavigationGoal()
        {
            hasNavigationGoal = false; navigationHeading = -1;
            navigationBlockedSince = -1; navigationRetryAt = 0; navigationFailedReplans = 0;
        }
        public void SetNavigationGoal(Vector2Int destination, int arrivalHeading)
        {
            ClearNavigationGoal();
            hasNavigationGoal = true; navigationGoal = destination; navigationHeading = arrivalHeading;
        }
    }

    public partial class Battle
    {
        float nextBlockedReplan;
        public int NavigationReplans { get; private set; }

        void WaitForNavigation(int index)
        {
            var ship = ships[index];
            if (!ship.hasNavigationGoal)
            {
                var remaining = ship.path.ToArray();
                int finalHeading = remaining.Length > 1
                    ? Array.IndexOf(Rules.Dirs, remaining[remaining.Length-1]-remaining[remaining.Length-2]) : ship.heading;
                ship.SetNavigationGoal(remaining[remaining.Length-1],finalHeading);
            }
            if (ship.navigationBlockedSince < 0)
            {
                ship.navigationBlockedSince=time;
                ship.navigationRetryAt=time+.7f+index*.05f;
            }
            ship.status="等待让航 · 保留目的地";
            if(time<ship.navigationRetryAt || time<nextBlockedReplan)return;
            // Only one obstruction search per simulation interval. Failed searches
            // back off, while the original next cell is still checked every tick.
            nextBlockedReplan=time+.15f;
            NavigationReplans++;
            // A patrol corner is an interchangeable NPC station, unlike a
            // player's destination or an escape exit. Pick another bounded
            // corner when this station becomes occupied after route planning.
            if(ship.data.type==4&&!RetreatUnlocked&&!ship.Turning)
            {
                ship.ClearNavigationGoal();ship.path.Clear();
                PlanCargoPatrol(index);
                return;
            }
            var route=FindPath(index,ship.navigationGoal,ship.navigationHeading);
            if(route!=null && route.Count>0)
            {
                ship.path=new Queue<Vector2Int>(route);
                ship.navigationBlockedSince=-1; ship.navigationFailedReplans=0;
                ship.status="绕行 · 继续原航点";
            }
            else
            {
                ship.navigationFailedReplans++;
                ship.navigationRetryAt=time+Mathf.Min(4f,1f+ship.navigationFailedReplans*.75f)+index*.05f;
                ship.status="航道暂时拥堵 · 等待通行";
            }
        }

        void AssignEscortWards()
        {
            var cargoIds=Enumerable.Range(0,ships.Count).Where(i=>ships[i].enemy&&ships[i].data.type==4).ToArray();
            if(cargoIds.Length==0)return;
            int slot=0;
            for(int index=0;index<ships.Count;index++)
                if(ships[index].enemy&&ships[index].data.type!=4)
                    ships[index].escortCargoId=cargoIds[slot++%cargoIds.Length];
        }

        Ship EscortWard(int index)
        {
            var escort=ships[index];
            if(escort.escortCargoId>=0 && escort.escortCargoId<ships.Count)
            {
                var assigned=ships[escort.escortCargoId];
                if(assigned.Fighting&&assigned.data.type==4&&assigned.enemy==escort.enemy)return assigned;
            }
            var candidates=Enumerable.Range(0,ships.Count)
                .Where(i=>ships[i].Fighting&&ships[i].data.type==4&&ships[i].guards.Contains(index))
                .OrderBy(i=>ships.Count(guard=>guard.Fighting&&guard.escortCargoId==i))
                .ThenBy(i=>Vector2.Distance(ships[i].Center,escort.Center)).ToArray();
            escort.escortCargoId=candidates.Length>0?candidates[0]:-1;
            return escort.escortCargoId>=0?ships[escort.escortCargoId]:null;
        }

        float CannonWeight(Ship ship,int part) { return IsHeavyCannon(ship,part)?1.65f:1f; }
        float TotalCannonWeight(Ship ship)
        {
            float sum=0;
            for(int part=0;part<ship.cells.Count;part++)if(HasCannon(ship,part))sum+=CannonWeight(ship,part);
            return sum;
        }
        float FiringWeight(Ship ship,Ship target)
        {
            float best=0;
            for(int side=0;side<2;side++)
            {
                float sum=0;
                for(int part=0;part<ship.cells.Count;part++)
                    if(CanCannonShoot(ship,part,target,side))sum+=CannonWeight(ship,part);
                best=Mathf.Max(best,sum);
            }
            return best;
        }
        float FiringWeightAt(Ship ship,Ship target,Vector2 head,int heading,Vector2 targetOffset)
        {
            float best=0;
            for(int side=0;side<2;side++)
            {
                float sum=0;
                for(int part=0;part<ship.cells.Count;part++)
                {
                    if(!HasCannon(ship,part))continue;
                    Vector2 origin=head-(Vector2)Rules.Dirs[heading]*part;
                    for(int aim=0;aim<target.cells.Count;aim++)
                    {
                        if(target.data.hp[aim]<=0)continue;
                        if(!SectorContains(origin,Rules.Dirs[heading],side,CannonRange(ship,part),target.Position(aim)+targetOffset))continue;
                        sum+=CannonWeight(ship,part); break;
                    }
                }
                best=Mathf.Max(best,sum);
            }
            return best;
        }
    }
}
