using System;
using System.Collections.Generic;
using UnityEngine;

namespace TreasureRoutes
{
    // A presentation mesh through the actual compartment centres. Every shared
    // section edge is stored once: neighbouring textures cannot rotate apart.
    public sealed class HullGeometry
    {
        public const int StripsPerSection=4;
        public readonly Vector2[] centres,left,right,tangents;
        public readonly int SectionCount,VesselType;
        HullGeometry(int sections,int vesselType=-1)
        {
            SectionCount=sections;VesselType=vesselType;int count=sections*StripsPerSection+1;
            centres=new Vector2[count];left=new Vector2[count];right=new Vector2[count];tangents=new Vector2[count];
        }
        public Vector2 SectionCentre(int section) { return centres[section*StripsPerSection+StripsPerSection/2]; }
        public Vector2 SectionForward(int section) { return -tangents[section*StripsPerSection+StripsPerSection/2]; }
        static Vector2 Direction(Vector2 delta,Vector2 fallback)
        { return delta.sqrMagnitude>.000001f?delta.normalized:fallback; }
        public static HullGeometry Build(IList<Vector2> compartments,float unit,bool merchant=false,int vesselType=-1)
        {
            if(compartments==null||compartments.Count<2)throw new ArgumentException("A hull requires at least two compartment centres.");
            int count=compartments.Count;var shape=new HullGeometry(count,vesselType);
            var anchors=new Vector2[count*2+1];var directions=new Vector2[anchors.Length];
            var portEdges=new Vector2[anchors.Length];var starboardEdges=new Vector2[anchors.Length];
            Vector2 head=Direction(compartments[0]-compartments[1],Vector2.up);
            Vector2 stern=Direction(compartments[count-2]-compartments[count-1],head);
            // Keep the source bow/stern proportions; middles retain a one-cell
            // longitudinal span. Cargo uses a complete sprite over three cells.
            anchors[0]=compartments[0]+head*unit*(merchant?.5f:.8362963f);
            for(int k=0;k<count;k++)
            {
                anchors[k*2+1]=compartments[k];
                if(k<count-1)anchors[k*2+2]=(compartments[k]+compartments[k+1])*.5f;
            }
            anchors[anchors.Length-1]=compartments[count-1]-stern*unit*(merchant?.5f:.4321481f);
            for(int k=0;k<anchors.Length;k++)
            {
                Vector2 incoming=Direction(k>0?anchors[k]-anchors[k-1]:anchors[1]-anchors[0],-head);
                Vector2 outgoing=Direction(k<anchors.Length-1?anchors[k+1]-anchors[k]:incoming,incoming);
                directions[k]=Direction(incoming+outgoing,incoming);
                Vector2 across=new Vector2(-directions[k].y,directions[k].x);
                float join=Mathf.Max(.5f,Vector2.Dot(across,new Vector2(-incoming.y,incoming.x)));
                // A shared miter keeps both hull edges continuous. A generic
                // centreline spline can fold the inner edge at a grid corner
                // because these 0.88-cell hulls are wider than its turn radius.
                float profile=BeamProfile(vesselType,k/(float)(anchors.Length-1));
                Vector2 offset=across*(unit*.44f*profile/join);
                portEdges[k]=anchors[k]+offset;starboardEdges[k]=anchors[k]-offset;
            }
            // Subdivide the shared strip without introducing delayed rotation or
            // overshooting the real centreline. All anchors remain exact.
            for(int span=0;span<anchors.Length-1;span++)
            {
                for(int step=0;step<=2;step++)
                {
                    int ix=span*2+step;float t=step*.5f;
                    shape.centres[ix]=Vector2.Lerp(anchors[span],anchors[span+1],t);
                    shape.tangents[ix]=Direction(Vector2.Lerp(directions[span],directions[span+1],t),directions[span]);
                    shape.left[ix]=Vector2.Lerp(portEdges[span],portEdges[span+1],t);
                    shape.right[ix]=Vector2.Lerp(starboardEdges[span],starboardEdges[span+1],t);
                }
            }
            return shape;
        }
        // Profiles change only artwork around the real compartment centres.
        // Even the imperial hull stays under one cell wide (0.968 cells).
        public static float BeamProfile(int type,float along)
        {
            if(type==0)return Mathf.Lerp(.70f,.82f,Mathf.Sin(along*Mathf.PI));
            if(type==1)return Mathf.Lerp(.87f,.96f,Mathf.Sin(along*Mathf.PI));
            if(type==2)return Mathf.Lerp(.98f,1.06f,Mathf.Sin(along*Mathf.PI));
            if(type==3)return Mathf.Lerp(1.01f,1.10f,Mathf.Clamp01(along*2));
            return 1;
        }
    }

    public static class NavalArt
    {
        public static Texture2D parchment, ocean, disc;
        public static Matrix4x4 ScreenMatrix;
        public static Vector2 DrawOffset;
        public static Rect? DrawClip;
        static Material material,hullMaterial;
        static Texture2D[,] parts = new Texture2D[3,3];
        public static Texture2D MerchantAtlas { get; private set; }
        // Atlas frames use Unity's bottom-left normalized UV convention. These
        // fixed rectangles are shared by every slice of the corresponding hull.
        public static readonly Rect[] MerchantFrames={
            new Rect(64f/1536,22f/1024,408f/1536,978f/1024),
            new Rect(564f/1536,22f/1024,408f/1536,978f/1024),
            new Rect(1064f/1536,22f/1024,408f/1536,978f/1024)};
        // The source damage drawings have different blank end margins. Sharing
        // the intact crop left a full transparent band across a damaged hull.
        // Trim at open timber, retaining interior holes and the real bow/stern.
        static readonly Rect[,] partCrop={
            {new Rect(110,0,270,385),new Rect(110,0,270,375),new Rect(110,0,270,355)},
            {new Rect(70,110,270,275),new Rect(70,110,270,265),new Rect(70,110,270,250)},
            {new Rect(21,140,270,286),new Rect(21,140,270,266),new Rect(21,140,270,254)}};
        // End cross-sections measured in source pixels: centre and outer timber
        // width. A common 0.76 frame width removes the pinched joins between the
        // separately authored parts. Wrecks use the intact envelope, never the
        // bounds of loose debris, so holes are not filled or stretched closed.
        static readonly Vector4[,] partJoins={
            {new Vector4(245,0,244,205),new Vector4(245,0,245,195)},
            {new Vector4(204,191,204,229),new Vector4(203,207,204.5f,224)},
            {new Vector4(156,169,156,0),new Vector4(159,181,159,0)}};
        public static Rect HullSourceCrop(int part,int state) { return partCrop[part,state]; }
        public static Vector4 HullSourceJoins(int part,int state) { return partJoins[part,state==1?1:0]; }
        const float ShipSourceWidth=410f, ShipSourceHeight=426f;
        static Rect ShipUV(Rect pixels)
        {
            // Crop coordinates describe the original PNG, never the GPU import size.
            // This stays valid if a platform later rescales the imported texture.
            return new Rect(pixels.x/ShipSourceWidth,1-pixels.yMax/ShipSourceHeight,
                pixels.width/ShipSourceWidth,pixels.height/ShipSourceHeight);
        }
        public static Color Ink = Hex("403b2c"), Gold = Hex("d2b575"), Paper = Hex("e6d4a7"), Deep = Hex("10262b"), Blue = Hex("73b7b5"), Red = Hex("d97d66");
        public static Color Hex(string s) { Color c; ColorUtility.TryParseHtmlString("#" + s, out c); return c; }
        public static float ScreenScale
        { get { float scale=new Vector2(ScreenMatrix.m00,ScreenMatrix.m10).magnitude;return scale>.01f?scale:1; } }
        public static float Pixels(float value) { return value/ScreenScale; }
        public static void Init()
        {
            if (parchment != null) return;
            material=new Material(Resources.Load<Shader>("NavalOverlay"));
            var hullShader=Resources.Load<Shader>("NavalHullOverlay");
            hullMaterial=new Material(hullShader!=null?hullShader:Resources.Load<Shader>("NavalOverlay"));
            parchment = Resources.Load<Texture2D>("Charts/Atlantic1601"); ocean = MakeOcean();
            disc = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
                disc.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(31.5f - Vector2.Distance(new Vector2(x, y), new Vector2(31.5f,31.5f)))));
            disc.Apply();
            for(int p=0;p<3;p++) for(int state=0;state<3;state++)
                parts[p,state]=Resources.Load<Texture2D>("Ships/Ship_"+new[]{"Bow","Middle","Stern"}[p]+"_"+new[]{"Intact","Damaged","Destroyed"}[state]);
            MerchantAtlas=Resources.Load<Texture2D>("Ships/Merchant_Atlas_P011");
        }
        static Texture2D MakeOcean()
        {
            var t = new Texture2D(512, 512, TextureFormat.RGB24, false); var a = Hex("1b3e47"); var b = Hex("29525a");
            for (int y = 0; y < 512; y++) for (int x = 0; x < 512; x++)
            {
                float n = Mathf.PerlinNoise(x * .017f, y * .021f) * .6f + Mathf.PerlinNoise(x * .06f, y * .2f) * .25f;
                t.SetPixel(x, y, Color.Lerp(a,b,n));
            }
            t.wrapMode = TextureWrapMode.Repeat; t.Apply(); return t;
        }
        public static Matrix4x4 Rotation(Matrix4x4 parent, Vector2 pivot, float degrees)
        {
            return parent * Matrix4x4.Translate(new Vector3(pivot.x,pivot.y,0))
                * Matrix4x4.Rotate(Quaternion.Euler(0,0,degrees))
                * Matrix4x4.Translate(new Vector3(-pivot.x,-pivot.y,0));
        }
        public static void ShipTexture(Rect r,int part,int state,bool merchant,float angle,Vector2 pivot,Color? tint=null)
        {
            var texture=parts[part,state]; if(texture==null)return;
            float cell=r.width/.88f;
            if(merchant&&part==1)
            {
                var b=new Rect(152,100,100,310);
                TextureQuad(r,texture,ShipUV(b),tint??Color.white,angle,pivot);
                return;
            }
            Rect crop=partCrop[part,state];
            float width=cell*.88f,height=cell*1.15f;
            TextureQuad(new Rect(pivot.x-width*.5f,pivot.y-height*.5f,width,height),texture,
                ShipUV(crop),tint??Color.white,angle,pivot);
        }
        public static void DeckJoin(Vector2 a,Vector2 b,float width,Color tint)
        {
            float distance=Vector2.Distance(a,b);if(distance<.001f)return;
            float angle=Mathf.Atan2(b.y-a.y,b.x-a.x)*Mathf.Rad2Deg;
            TextureQuad(new Rect(a.x,a.y-width*.5f,distance,width),parts[1,0],new Rect(152f/410,106f/426,95f/410,140f/426),tint,angle,a);
        }
        public static int HullDamageState(Vessel vessel,int compartment)
        {
            float health=vessel.hp[compartment]/vessel.MaxCompartmentHealth;
            return health<=0?2:health<=.6f?1:0;
        }
        public static void ShipSection(HullGeometry shape,int section,int state,bool merchant,Color tint,Vector2 offset=default(Vector2))
        {
            int part=section==0?0:section==shape.SectionCount-1?2:1;
            Texture texture=parts[part,state];Rect uv=ShipUV(partCrop[part,state]);
            if(merchant&&MerchantAtlas!=null)
            {
                texture=MerchantAtlas;Rect frame=MerchantFrames[state];float height=frame.height/shape.SectionCount;
                uv=new Rect(frame.x,frame.y+frame.height-(section+1)*height,frame.width,height);
            }
            if(texture==null)return;
            if(!merchant&&hullMaterial!=null)
            {
                Color rail=shape.VesselType==1?Hex("365968"):shape.VesselType==2?Hex("87908e"):shape.VesselType==3?Hex("994f42"):Color.clear;
                rail.a=shape.VesselType<1||shape.VesselType>3||state==2?0:state==1?.37f:.82f;
                hullMaterial.SetColor("_RailColor",rail);
                hullMaterial.SetVector("_HullCrop",new Vector4(uv.x,uv.y,uv.width,uv.height));
                Vector4 joins=HullSourceJoins(part,state);
                hullMaterial.SetVector("_HullJoin",new Vector4(joins.x/ShipSourceWidth,joins.y/(ShipSourceWidth*.76f),
                    joins.z/ShipSourceWidth,joins.w/(ShipSourceWidth*.76f)));
            }
            HullStrip(shape,section*HullGeometry.StripsPerSection,HullGeometry.StripsPerSection,texture,uv,tint,1,offset,merchant?null:hullMaterial);
        }
        public static void HullSilhouette(HullGeometry shape,Color tint,float widthScale=1,Vector2 offset=default(Vector2))
        { HullStrip(shape,0,shape.centres.Length-1,Texture2D.whiteTexture,new Rect(0,0,1,1),tint,widthScale,offset); }
        static void HullStrip(HullGeometry shape,int first,int count,Texture texture,Rect uv,Color tint,float widthScale=1,Vector2 offset=default(Vector2),Material renderingMaterial=null)
        {
            var polygons=new List<List<Vertex>>(count);float length=0;
            for(int k=first;k<first+count;k++)length+=Vector2.Distance(shape.centres[k],shape.centres[k+1]);
            float distance=0;
            for(int k=first;k<first+count;k++)
            {
                float start=length>.00001f?distance/length:0;distance+=Vector2.Distance(shape.centres[k],shape.centres[k+1]);
                float end=length>.00001f?distance/length:1;
                Vector2 a=shape.centres[k],b=shape.centres[k+1];
                polygons.Add(new List<Vertex>{
                    new Vertex(a+(shape.left[k]-a)*widthScale+offset,new Vector2(uv.x,Mathf.Lerp(uv.yMax,uv.y,start))),
                    new Vertex(a+(shape.right[k]-a)*widthScale+offset,new Vector2(uv.xMax,Mathf.Lerp(uv.yMax,uv.y,start))),
                    new Vertex(b+(shape.right[k+1]-b)*widthScale+offset,new Vector2(uv.xMax,Mathf.Lerp(uv.yMax,uv.y,end))),
                    new Vertex(b+(shape.left[k+1]-b)*widthScale+offset,new Vector2(uv.x,Mathf.Lerp(uv.yMax,uv.y,end)))});
            }
            Polygons(polygons,texture,tint,renderingMaterial);
        }
        public static void Sector(Vector2 origin,Vector2 axis,float radius,float halfAngle,Color fill,Color stroke)
        {
            if(Event.current.type!=EventType.Repaint)return;
            float centre=Mathf.Atan2(axis.y,axis.x)*Mathf.Rad2Deg;
            int steps=Mathf.CeilToInt(halfAngle*2/3);var vertices=new List<Vertex>{new Vertex(origin,Vector2.zero)};
            for(int i=0;i<=steps;i++)
            {
                float angle=(centre-halfAngle+i*(halfAngle*2)/steps)*Mathf.Deg2Rad;
                vertices.Add(new Vertex(origin+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*radius,Vector2.one));
            }
            Polygon(vertices,Texture2D.whiteTexture,fill);
            for(int i=1;i<vertices.Count-1;i++)Line(vertices[i].p,vertices[i+1].p,stroke,1.1f);
            Line(origin,vertices[1].p,stroke,1);Line(origin,vertices[vertices.Count-1].p,stroke,1);
        }

        public static void Box(Rect r,Color c) { var old=GUI.color;GUI.color=c;GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=old; }
        public static void Circle(Vector2 p,float radius,Color c) { var old=GUI.color;GUI.color=c;GUI.DrawTexture(new Rect(p.x-radius,p.y-radius,radius*2,radius*2),disc);GUI.color=old; }
        public static void Triangle(Vector2 a,Vector2 b,Vector2 c,Color tint)
        { Polygon(new List<Vertex>{new Vertex(a,Vector2.zero),new Vertex(b,Vector2.right),new Vertex(c,Vector2.up)},Texture2D.whiteTexture,tint); }
        struct Vertex
        {
            public Vector2 p,uv;
            public Vertex(Vector2 position,Vector2 tex){p=position;uv=tex;}
        }
        static Vector2 RotatePoint(Vector2 p,Vector2 pivot,float angle)
        {float a=angle*Mathf.Deg2Rad,c=Mathf.Cos(a),s=Mathf.Sin(a);p-=pivot;return pivot+new Vector2(p.x*c-p.y*s,p.x*s+p.y*c);}
        public static void TextureQuad(Rect r,Texture texture,Rect uv,Color color,float angle,Vector2 pivot)
        {
            var vertices=new List<Vertex>{
                new Vertex(RotatePoint(new Vector2(r.x,r.y),pivot,angle),new Vector2(uv.x,uv.yMax)),
                new Vertex(RotatePoint(new Vector2(r.xMax,r.y),pivot,angle),new Vector2(uv.xMax,uv.yMax)),
                new Vertex(RotatePoint(new Vector2(r.xMax,r.yMax),pivot,angle),new Vector2(uv.xMax,uv.y)),
                new Vertex(RotatePoint(new Vector2(r.x,r.yMax),pivot,angle),new Vector2(uv.x,uv.y))};
            Polygon(vertices,texture,color);
        }
        public static void RotatedBox(Rect r,Color c,float angle,Vector2 pivot)
        {TextureQuad(r,Texture2D.whiteTexture,new Rect(0,0,1,1),c,angle,pivot);}
        static void Polygon(List<Vertex> vertices,Texture texture,Color color)
        { Polygons(new[]{vertices},texture,color); }
        static void Polygons(IEnumerable<List<Vertex>> polygons,Texture texture,Color color,Material renderingMaterial=null)
        {
            if(Event.current.type!=EventType.Repaint)return;
            var activeMaterial=renderingMaterial??material;
            activeMaterial.mainTexture=texture;activeMaterial.SetPass(0);GL.PushMatrix();GL.LoadPixelMatrix(0,Screen.width,Screen.height,0);
            GL.Begin(GL.TRIANGLES);GL.Color(color);
            foreach(var polygon in polygons)
            {
                var vertices=polygon;
                // Clip in design coordinates before converting to screen pixels.
                if(DrawClip.HasValue)
                {
                    Rect r=DrawClip.Value;
                    for(int edge=0;edge<4&&vertices.Count>0;edge++)
                    {
                        var result=new List<Vertex>();var prev=vertices[vertices.Count-1];
                        foreach(var cur in vertices)
                        {
                            float a=edge==0?prev.p.x-r.x:edge==1?r.xMax-prev.p.x:edge==2?prev.p.y-r.y:r.yMax-prev.p.y;
                            float b=edge==0?cur.p.x-r.x:edge==1?r.xMax-cur.p.x:edge==2?cur.p.y-r.y:r.yMax-cur.p.y;
                            if((a>=0)!=(b>=0)){float t=a/(a-b);result.Add(new Vertex(Vector2.Lerp(prev.p,cur.p,t),Vector2.Lerp(prev.uv,cur.uv,t)));}
                            if(b>=0)result.Add(cur);prev=cur;
                        }
                        vertices=result;
                    }
                }
                for(int i=1;i<vertices.Count-1;i++)foreach(int ix in new[]{0,i,i+1})
                {var v=vertices[ix];GL.TexCoord2(v.uv.x,v.uv.y);GL.Vertex(ScreenMatrix.MultiplyPoint3x4(v.p+DrawOffset));}
            }
            GL.End();GL.PopMatrix();
        }
        public static void Line(Vector2 a,Vector2 b,Color color,float width=1)
        {
            if((b-a).sqrMagnitude<.001f)return;
            Vector2 d=(b-a).normalized,n=new Vector2(-d.y,d.x)*width*.5f;
            Polygon(new List<Vertex>{new Vertex(a-n,Vector2.zero),new Vertex(b-n,Vector2.right),new Vertex(b+n,Vector2.one),new Vertex(a+n,Vector2.up)},Texture2D.whiteTexture,color);
        }
        public static void Dashed(Vector2 a,Vector2 b,Color c,float width=2)
        {float d=Vector2.Distance(a,b);for(float x=0;x<d;x+=13)Line(Vector2.Lerp(a,b,x/d),Vector2.Lerp(a,b,Mathf.Min(d,x+7)/d),c,width);}
        public static void Outline(Rect r,Color c,float w=1) {Box(new Rect(r.x,r.y,r.width,w),c);Box(new Rect(r.x,r.yMax-w,r.width,w),c);Box(new Rect(r.x,r.y,w,r.height),c);Box(new Rect(r.xMax-w,r.y,w,r.height),c);}
        public static void Compass(Vector2 p,float r,Color c)
        {
            for(int i=0;i<48;i++) {float a=i*Mathf.PI/24;Circle(p+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*r,1,c);}
            for(int i=0;i<8;i++)
            {float a=i*Mathf.PI/4;var d=new Vector2(Mathf.Cos(a),Mathf.Sin(a));var n=new Vector2(-d.y,d.x);var tip=p+d*r*(i%2==0?1.2f:.75f);Line(tip,p+n*5,c,1);Line(tip,p-n*5,c,1);Line(p,tip,c,2);}
            Circle(p,4,c);
        }
    }
}
