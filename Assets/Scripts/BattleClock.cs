using UnityEngine;

namespace TreasureRoutes
{
    public partial class Battle
    {
        public void AdvanceRealtime(float seconds,int multiplier)
        {
            float duration=Mathf.Clamp(seconds,0,.1f);
            if(duration<=0)return;
            // Repeat identical safe substeps at every speed so movement, reload,
            // projectiles and effects stay in sync without changing combat results.
            int steps=Mathf.Max(1,Mathf.CeilToInt(duration/.025f));
            for(int i=0;i<steps*Mathf.Clamp(multiplier,1,3);i++)Tick(duration/steps);
        }
    }
}
