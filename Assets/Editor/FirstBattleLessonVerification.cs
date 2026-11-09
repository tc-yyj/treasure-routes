using System;
using System.Collections.Generic;
using System.IO;
using TreasureRoutes;

public static class FirstBattleLessonVerification
{
    public static List<string> Verify()
    {
        var results=new List<string>();
        Action<bool,string> check=(ok,label)=>{if(!ok)throw new Exception("Tutorial: "+label);results.Add("tutorial: "+label);};
        var c=Campaign.New();
        check(FirstBattleLesson.Eligible(c,0)&&!FirstBattleLesson.Eligible(c,1),"new campaign only teaches the opening city");
        c.tutorialCompleted=true;check(!FirstBattleLesson.Eligible(c,0),"completed or skipped lesson does not repeat");
        string dir=Path.Combine(Path.GetTempPath(),"treasure-tutorial-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string path=Path.Combine(dir,"slot.json"),error;Campaign loaded;
            check(CampaignSaveStore.TrySave(path,c,out error)&&CampaignSaveStore.TryLoad(path,out loaded,out error)&&loaded.tutorialCompleted,
                "manual and automatic storage preserve tutorial completion");
            c=Campaign.New();ChallengeRules.MarkCleared(c,0);
            check(!FirstBattleLesson.Eligible(c,0),"existing first-city victories skip teaching even without a legacy completion flag");
        }
        finally{Directory.Delete(dir,true);}
        return results;
    }
}
