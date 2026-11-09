using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using TreasureRoutes;

public static class HullGeometryVerification
{
    static float Cross(Vector2 a,Vector2 b) { return a.x*b.y-a.y*b.x; }
    static HullGeometry Shape(Ship ship,float scale=32)
    { return HullGeometry.Build(Enumerable.Range(0,ship.cells.Count).Select(k=>ship.Position(k)*scale).ToArray(),scale,ship.data.type==4,ship.data.type); }
    static bool ValidStrip(HullGeometry shape)
    {
        for(int k=0;k<shape.centres.Length;k++)
        {
            foreach(Vector2 p in new[]{shape.centres[k],shape.left[k],shape.right[k],shape.tangents[k]})
                if(float.IsNaN(p.x)||float.IsNaN(p.y)||float.IsInfinity(p.x)||float.IsInfinity(p.y))return false;
            if(k==shape.centres.Length-1)continue;
            Vector2 a=shape.left[k],b=shape.right[k],c=shape.right[k+1],d=shape.left[k+1];
            // Positive winding means neither side of the curved ribbon folds
            // through the other or reverses the source art at a tight corner.
            if(Cross(b-a,c-a)<=.0001f||Cross(c-a,d-a)<=.0001f)return false;
        }
        return true;
    }
    static bool SameShape(HullGeometry a,HullGeometry b)
    {
        if(a.centres.Length!=b.centres.Length)return false;
        for(int k=0;k<a.centres.Length;k++)
            if(Vector2.Distance(a.centres[k],b.centres[k])>.001f||Vector2.Distance(a.left[k],b.left[k])>.001f
                ||Vector2.Distance(a.right[k],b.right[k])>.001f)return false;
        return true;
    }
    static Battle TurnArena(int type,string captain=null)
    {
        var battle=new Battle(new List<Vessel>(),new Encounter{gold=0,escorts=new int[0]});battle.ships.Clear();
        var vessel=new Vessel(type){captainId=captain};
        battle.ships.Add(new Ship(vessel,false,new Vector2Int(48,32),0){autoFire=false,aiClock=100000});
        if(!battle.Navigate(0,new Vector2Int(48,23),3))throw new Exception("Hull turn fixture could not navigate.");
        return battle;
    }
    struct SourceEdge
    {
        public int first,last,count;
        public float Centre { get { return (first+last)*.5f; } }
        public float Width { get { return last-first+1; } }
    }
    static SourceEdge ReadSourceEdge(Color32[] pixels,int imageWidth,int imageHeight,Rect crop,int sourceY)
    {
        // PNG crop coordinates start at the top; GetPixels32 starts at the bottom.
        var edge=new SourceEdge{first=int.MaxValue,last=-1};
        int row=(imageHeight-1-sourceY)*imageWidth;
        for(int x=Mathf.RoundToInt(crop.xMin);x<Mathf.RoundToInt(crop.xMax);x++)
            if(pixels[row+x].a>200)
            {
                edge.first=Mathf.Min(edge.first,x);edge.last=Mathf.Max(edge.last,x);edge.count++;
            }
        return edge;
    }
    static void VerifySourceSeams(Action<bool,string> check)
    {
        var alignedEdges=new List<Vector2>();
        string[] names={"Bow","Middle","Stern"},states={"Intact","Damaged","Destroyed"};
        for(int part=0;part<names.Length;part++)for(int state=0;state<states.Length;state++)
        {
            string label=names[part]+" "+states[state];
            string path=Path.Combine(Application.dataPath,"Resources","Ships","Ship_"+names[part]+"_"+states[state]+".png");
            // Decode the authored PNG into a disposable readable texture. Imported
            // texture readability, compression and platform settings stay untouched.
            var source=new Texture2D(2,2,TextureFormat.RGBA32,false);
            try
            {
                check(source.LoadImage(File.ReadAllBytes(path)),label+" source PNG decodes for an independent seam check");
                Rect crop=NavalArt.HullSourceCrop(part,state);
                bool integral=new[]{crop.x,crop.y,crop.width,crop.height}.All(v=>Mathf.Abs(v-Mathf.Round(v))<.001f);
                check(integral&&crop.width>0&&crop.height>2&&crop.xMin>=0&&crop.yMin>=0
                    &&crop.xMax<=source.width&&crop.yMax<=source.height,
                    label+" crop stays on legal source-pixel boundaries");
                Color32[] pixels=source.GetPixels32();Vector4 joins=NavalArt.HullSourceJoins(part,state);
                // Bow tips and stern transoms are exterior ends and may taper to
                // transparency. Only the ends that meet another section must join.
                for(int end=0;end<2;end++)
                {
                    if((part==0&&end==0)||(part==2&&end==1))continue;
                    string edgeLabel=label+(end==0?" top join":" bottom join");
                    int sourceY=end==0?Mathf.RoundToInt(crop.yMin):Mathf.RoundToInt(crop.yMax)-1;
                    SourceEdge edge=ReadSourceEdge(pixels,source.width,source.height,crop,sourceY);
                    bool timber=edge.count>0;
                    // Include the next two inward rows so a stray border fleck
                    // cannot conceal the transparent band from the original bug.
                    for(int inward=1;inward<=2;inward++)
                        timber&=ReadSourceEdge(pixels,source.width,source.height,crop,sourceY+(end==0?inward:-inward)).count>0;
                    check(timber,edgeLabel+" retains opaque source timber instead of a fully transparent horizontal gap");
                    float centre=end==0?joins.x:joins.z,width=end==0?joins.y:joins.w;
                    check(width>0&&!float.IsNaN(centre)&&!float.IsNaN(width)
                        &&centre-width/(2*.76f)>=0&&centre+width/(2*.76f)<=source.width,
                        edgeLabel+" alignment samples within the source image");
                    if(state<2)
                    {
                        // Compare against measured artwork, not a second list of
                        // expected crop constants. Half-pixel coverage includes
                        // both outer pixel centres in the apparent timber width.
                        float projectedCentre=.5f+(edge.Centre-centre)*.76f/width;
                        float projectedWidth=edge.Width*.76f/width;
                        check(Mathf.Abs(edge.Centre-centre)<=2&&Mathf.Abs(edge.Width-width)<=4
                            &&Mathf.Abs(projectedCentre-.5f)<.01f&&Mathf.Abs(projectedWidth-.76f)<.02f,
                            edgeLabel+" measured timber aligns to the centred 76 percent hull interface");
                        alignedEdges.Add(new Vector2(projectedCentre-projectedWidth*.5f,projectedCentre+projectedWidth*.5f));
                    }
                    else
                    {
                        Vector4 intact=NavalArt.HullSourceJoins(part,0);
                        float referenceCentre=end==0?intact.x:intact.z,referenceWidth=end==0?intact.y:intact.w;
                        check(Mathf.Abs(centre-referenceCentre)<.001f&&Mathf.Abs(width-referenceWidth)<.001f,
                            edgeLabel+" uses the intact hull envelope instead of stretching surviving wreck fragments to full width");
                    }
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(source); }
        }
        check(alignedEdges.Max(e=>e.x)-alignedEdges.Min(e=>e.x)<.02f
            &&alignedEdges.Max(e=>e.y)-alignedEdges.Min(e=>e.y)<.02f,
            "intact and damaged bow, middle and stern interfaces share both visible edges in mixed-damage hulls");
    }
    public static IReadOnlyList<string> Verify()
    {
        var reports=new List<string>();
        Action<bool,string> check=(ok,name)=>{if(!ok)throw new Exception("HULL GEOMETRY CHECK FAILED: "+name);reports.Add(name);Debug.Log("PASS: "+name);};
        bool centres=true,directions=true,winding=true,unchanged=true;
        for(int type=0;type<5;type++)for(int heading=0;heading<4;heading++)
        {
            var ship=new Ship(new Vessel(type),false,new Vector2Int(40,30),heading);
            var before=ship.cells.ToArray();var health=(float[])ship.data.hp.Clone();var shape=Shape(ship);
            for(int part=0;part<ship.cells.Count;part++)
            {
                centres&=Vector2.Distance(shape.SectionCentre(part),ship.Position(part)*32)<.001f;
                directions&=Vector2.Dot(shape.SectionForward(part),Rules.Dirs[heading])>.999f;
            }
            directions&=Vector2.Dot(shape.centres[0]-shape.SectionCentre(0),Rules.Dirs[heading])>0
                &&Vector2.Dot(shape.centres[shape.centres.Length-1]-shape.SectionCentre(ship.cells.Count-1),Rules.Dirs[heading])<0;
            winding&=ValidStrip(shape);
            // Rendering another view at a different scale cannot consume a clock
            // or mutate the first view, the navigation cells, or battle damage.
            Shape(ship,61);unchanged&=SameShape(shape,Shape(ship))&&before.SequenceEqual(ship.cells)&&health.SequenceEqual(ship.data.hp);
        }
        check(centres,"all five hull classes keep every visible compartment centred on the actual combat position in four headings");
        check(directions,"bow, stern and texture left/right follow all four headings without a reversed ship or mirrored deck");
        check(winding,"straight hull meshes have finite, consistently wound strips for every ship class");
        check(unchanged,"repeated sea/inspection views do not alter pose, simulation cells or health and have no render-order clock");

        foreach(string captain in new[]{(string)null,"drake","magellan"})
        {
            bool valid=true,exact=true,sawTurn=false,sawBent=false;int samples=0;
            for(int type=0;type<5;type++)
            {
                var battle=TurnArena(type,captain);var ship=battle.ships[0];
                for(int tick=0;tick<1000;tick++)
                {
                    battle.Tick(.05f);var shape=Shape(ship);valid&=ValidStrip(shape);samples++;
                    for(int part=0;part<ship.cells.Count;part++)exact&=Vector2.Distance(shape.SectionCentre(part),ship.Position(part)*32)<.002f;
                    sawTurn|=ship.Turning&&ship.moving;
                    sawBent|=ship.Turning&&ship.cells.Count>2&&Mathf.Abs(Cross(ship.Position(0)-ship.Position(1),ship.Position(1)-ship.Position(2)))>.01f;
                    if(!ship.moving&&ship.path.Count==0&&tick>20)break;
                }
            }
            check(valid&&exact&&sawTurn&&sawBent,"real turns for all ship lengths with "+(captain??"no captain")+" retain continuous finite hull strips and exact compartment anchors ("+samples+" poses)");
        }

        var clocks=new[]{TurnArena(3,"magellan"),TurnArena(3,"magellan"),TurnArena(3,"magellan")};
        for(int speed=1;speed<=3;speed++)for(int frame=0;frame<480/speed;frame++)clocks[speed-1].AdvanceRealtime(1f/60,speed);
        check(clocks[0].ships[0].Turning&&clocks[0].ships[0].moving,"equal-time visual comparison samples a moving, curved emperor with a speed captain");
        check(SameShape(Shape(clocks[0].ships[0]),Shape(clocks[1].ships[0]))&&SameShape(Shape(clocks[0].ships[0]),Shape(clocks[2].ships[0])),
            "1x, 2x and 3x produce identical hull geometry at the same simulation time without angle smoothing lag");
        var paused=Shape(clocks[0].ships[0]);clocks[0].AdvanceRealtime(0,3);
        check(SameShape(paused,Shape(clocks[0].ships[0])),"a paused turn keeps exactly the current pose instead of waiting for a hidden visual rotation to catch up");

        var damageArena=TurnArena(1);var damaged=damageArena.ships[0];float damageTime=damageArena.time;
        damageArena.Damage(damaged,0,damaged.data.MaxCompartmentHealth*.5f);
        check(NavalArt.HullDamageState(damaged.data,0)==1&&damageArena.time==damageTime,"paused hull damage immediately selects the damaged art without advancing time");
        damageArena.Damage(damaged,0,999);
        check(NavalArt.HullDamageState(damaged.data,0)==2&&NavalArt.HullDamageState(damaged.data,1)==0,
            "paused ruptures immediately select destroyed art only for the struck compartment");
        var upgraded=Vessel.CreatePioneer();upgraded.stars=3;upgraded.captainId="zhenghe";
        upgraded.hp[0]=upgraded.MaxCompartmentHealth*.7f;upgraded.hp[1]=upgraded.MaxCompartmentHealth*.55f;
        check(NavalArt.HullDamageState(upgraded,0)==0&&NavalArt.HullDamageState(upgraded,1)==1,
            "damage art uses each upgraded and captain-enhanced hull's actual maximum health");

        var atlas=Resources.Load<Texture2D>("Ships/Merchant_Atlas_P011");
        check(atlas!=null&&atlas.width==1536&&atlas.height==1024,"merchant atlas loads at its authored 1536 x 1024 size without power-of-two stretching");
        var frames=NavalArt.MerchantFrames;
        check(frames.Length==3&&frames.All(r=>r.xMin>=0&&r.xMax<=1&&r.yMin>=0&&r.yMax<=1)
            &&frames.All(r=>Mathf.Abs(r.width*1536-408)<.001f&&Mathf.Abs(r.height*1024-978)<.001f)
            &&frames.All(r=>Mathf.Abs(r.yMin-frames[0].yMin)<.000001f)
            &&frames[0].xMax<frames[1].xMin&&frames[1].xMax<frames[2].xMin,
            "merchant damage frames use equal aligned crop dimensions and cannot sample a neighbouring ship");
        VerifySourceSeams(check);
        return reports;
    }
}
