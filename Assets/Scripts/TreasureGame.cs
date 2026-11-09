using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using static TreasureRoutes.NavalArt;

namespace TreasureRoutes
{
    public partial class TreasureGame : MonoBehaviour
    {
        public Campaign campaign;
        public Battle battle;
        int selectedPort, selectedRoute = -1, selectedFleet, destination;
        string mode = "map", overlay = "", notice = "从普利茅斯入门挑战开始，逐步解锁大西洋据点。";
        Encounter encounter;
        List<int> selected = new List<int>();
        Font font;
        Dictionary<string,GUIStyle> styles = new Dictionary<string,GUIStyle>();
        Rect map = new Rect(32,144,1120,660), sea = new Rect(32,154,1120,630);
        float sailing = -1;
        bool paused, showRange = true, muted, dragging, smoke;
        int battleSpeed=1;
        Vector2 dragStart, dragEnd;
        float zoom=1.2f;
        Vector2 viewCenter=new Vector2(32,18);
        bool panning, ordering;
        Vector2Int orderPoint;
        Vector2 orderMouse;
        readonly Rect chartCrop=new Rect(.02f,.015f,.82f,.644f);
        static readonly Vector2[] PortLabels={new Vector2(-176,-60),new Vector2(-80,-48),new Vector2(20,-24),new Vector2(18,20),new Vector2(-58,-47),new Vector2(-25,27),new Vector2(28,-12),new Vector2(-68,38)};
        AudioSource audioSource;
        AudioClip cannon, hit, sink;
        int oldShots,oldHits,oldSinks;
        string saveFile, checkpoint, result;
        float cell { get { return sea.width / 64f * zoom; } }
        static readonly Color Muted = Hex("a4b4ac"), LineColor = Hex("375154");
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        { if (FindObjectOfType<TreasureGame>() == null) new GameObject("Treasure Routes").AddComponent<TreasureGame>(); }
        void Awake()
        {
            Application.targetFrameRate=60;Application.runInBackground=true;
            if(Camera.main==null){var cam=new GameObject("Sea Camera").AddComponent<Camera>();cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=Deep;cam.gameObject.AddComponent<AudioListener>();}
            NavalArt.Init();font=Resources.Load<Font>("Chinese");
            audioSource=gameObject.AddComponent<AudioSource>();audioSource.volume=.22f;
            cannon=Resources.Load<AudioClip>("NavalAudio/Cannon_Fire_01");hit=Resources.Load<AudioClip>("NavalAudio/Hull_Hit");sink=Resources.Load<AudioClip>("NavalAudio/Ship_Sink");
            smoke=Environment.GetCommandLineArgs().Contains("-prototype-smoke")||Environment.GetCommandLineArgs().Contains("-naval-smoke")||Environment.GetCommandLineArgs().Contains("-naval-performance")||Environment.GetCommandLineArgs().Contains("-campaign-smoke")||Environment.GetCommandLineArgs().Contains("-hull-smoke")||Environment.GetCommandLineArgs().Contains("-growth-smoke")||Environment.GetCommandLineArgs().Contains("-terrain-smoke")||Environment.GetCommandLineArgs().Contains("-tutorial-smoke")||Environment.GetCommandLineArgs().Contains("-save-slots-smoke")||Environment.GetCommandLineArgs().Contains("-journey-smoke");
            saveFile=Path.Combine(Application.persistentDataPath,"campaign-v1.json");
            smoke=smoke||Environment.GetCommandLineArgs().Contains("-art-smoke")||Environment.GetCommandLineArgs().Contains("-story-smoke")||Environment.GetCommandLineArgs().Contains("-music-smoke");
            campaign=Campaign.New();
            if(!smoke) Load();
            selectedPort=campaign.port;
            if(!smoke&&Environment.GetCommandLineArgs().Contains("-naval-lab"))StartNavalLab(5);
            else if(!smoke)showTitleScreen=true;
            InitMusic();
        }
        IEnumerator Start()
        {
            var musicArgs=Environment.GetCommandLineArgs();int musicArg=Array.IndexOf(musicArgs,"-music-smoke");
            if(musicArg>=0){yield return MusicSmoke(musicArgs[musicArg+1]);yield break;}
            var command=Environment.GetCommandLineArgs();int tutorialArg=Array.IndexOf(command,"-tutorial-smoke");
            int storyArg=Array.IndexOf(command,"-story-smoke");
            if(storyArg>=0){yield return CampaignStorySmoke(command[storyArg+1]);yield break;}
            int artArg=Array.IndexOf(command,"-art-smoke");
            if(artArg>=0){yield return VisualReadabilitySmoke(command[artArg+1]);yield break;}
            if(tutorialArg>=0){yield return TutorialSmoke(command[tutorialArg+1]);yield break;}
            int slotsArg=Array.IndexOf(command,"-save-slots-smoke");
            if(slotsArg>=0){yield return ManualSlotsSmoke(command[slotsArg+1]);yield break;}
            int journeyArg=Array.IndexOf(command,"-journey-smoke");
            if(journeyArg>=0){yield return JourneySmoke(command[journeyArg+1]);yield break;}
            int hullArg=Array.IndexOf(command,"-hull-smoke");
            if(hullArg>=0){yield return HullPresentationSmoke(command[hullArg+1]);yield break;}
            int growthArg=Array.IndexOf(command,"-growth-smoke");
            if(growthArg>=0){yield return GrowthSmoke(command[growthArg+1]);yield break;}
            int terrainArg=Array.IndexOf(command,"-terrain-smoke");
            if(terrainArg>=0){yield return TerrainSmoke(command[terrainArg+1]);yield break;}
            int navalArg=Array.IndexOf(command,"-naval-smoke");
            int campaignArg=Array.IndexOf(command,"-campaign-smoke");
            if(campaignArg>=0){yield return CampaignSmoke(command[campaignArg+1]);yield break;}
            int performanceArg=Array.IndexOf(command,"-naval-performance");
            if(performanceArg>=0){yield return NavalPerformance(command[performanceArg+1]);yield break;}
            if(navalArg>=0){yield return NavalSmoke(command[navalArg+1]);yield break;}
            if(!smoke)yield break;
            string[] args=Environment.GetCommandLineArgs();int k=Array.IndexOf(args,"-prototype-smoke");string folder=k+1<args.Length?args[k+1]:Application.persistentDataPath;Directory.CreateDirectory(folder);
            yield return new WaitForSecondsRealtime(2);ScreenCapture.CaptureScreenshot(Path.Combine(folder,"01-map.png"));yield return new WaitForEndOfFrame();
            yield return new WaitForSecondsRealtime(1);PickPort(1);overlay="encounter";encounter=Encounter.For(World.Routes[0],0);
            yield return new WaitForSecondsRealtime(1);ScreenCapture.CaptureScreenshot(Path.Combine(folder,"02-encounter.png"));yield return new WaitForEndOfFrame();
            yield return new WaitForSecondsRealtime(1);destination=1;StartBattle();
            yield return new WaitForSecondsRealtime(1);ScreenCapture.CaptureScreenshot(Path.Combine(folder,"03-battle.png"));yield return new WaitForEndOfFrame();yield return null;
            battle.Attack(0,battle.ships.Count-1);
            for(int i=0;i<5000&&!battle.Clear&&!battle.Defeated;i++)battle.Tick(.05f);
            paused=true;
            yield return new WaitForSecondsRealtime(1);ScreenCapture.CaptureScreenshot(Path.Combine(folder,"04-combat-result.png"));yield return new WaitForEndOfFrame();
            if(battle.ships.Last().surrendered)
            {
                ApproachLoot(battle.ships.Last().Center,true);
                for(int i=0;i<3200&&battle.HeldGold==0;i++)battle.Tick(.05f);
                if(battle.HeldGold!=encounter.gold)throw new Exception("Runtime smoke failed: approach and search did not transfer cargo gold");
                yield return null;ScreenCapture.CaptureScreenshot(Path.Combine(folder,"05-loot.png"));yield return new WaitForEndOfFrame();
                if(!battle.Settle(campaign)||campaign.gold!=200+encounter.gold)throw new Exception("Runtime smoke failed: settlement");
                Arrive();
                // Legacy route smoke uses an explicit completed-port fixture for the dock check.
                if(!campaign.clearedOutposts.Contains(campaign.port))campaign.clearedOutposts.Add(campaign.port);
                campaign.outpostWins[campaign.port]=1;
                if(!campaign.Buy(0)||campaign.fleet.Count!=2)throw new Exception("Runtime smoke failed: purchase after battle");
                yield return null;ScreenCapture.CaptureScreenshot(Path.Combine(folder,"06-return-and-purchase.png"));yield return new WaitForEndOfFrame();
            }
            File.WriteAllText(Path.Combine(folder,"runtime-smoke.json"),"{\"clear\":"+battle.Clear.ToString().ToLower()+",\"defeated\":"+battle.Defeated.ToString().ToLower()+",\"shots\":"+battle.shotEvents+",\"seconds\":"+battle.time.ToString(System.Globalization.CultureInfo.InvariantCulture)+"}");
            campaign.fleet=new[]{1,0,0,1,2}.Select(t=>new Vessel(t)).ToList();encounter=Encounter.For(World.Routes[8],0);StartBattle();paused=true;
            selected=Enumerable.Range(0,5).ToList();yield return null;
            ScreenCapture.CaptureScreenshot(Path.Combine(folder,"07-five-ship-fleet.png"));yield return new WaitForEndOfFrame();
            selected=new List<int>{0};FocusSelected();yield return null;
            ScreenCapture.CaptureScreenshot(Path.Combine(folder,"08-focused-ship.png"));yield return new WaitForEndOfFrame();
            zoom=1;viewCenter=new Vector2(32,18);var anchor=SeaPoint(new Vector2(24,18));
            HandleSeaInput(new Event{type=EventType.MouseDown,button=1,mousePosition=anchor});
            HandleSeaInput(new Event{type=EventType.MouseDrag,button=1,mousePosition=anchor+new Vector2(0,70)});
            yield return null;ScreenCapture.CaptureScreenshot(Path.Combine(folder,"09-heading-order.png"));yield return new WaitForEndOfFrame();
            HandleSeaInput(new Event{type=EventType.MouseUp,button=1,mousePosition=anchor+new Vector2(0,70)});
            if(battle.ships[0].path.Count==0)throw new Exception("Runtime input: drag-order failed");
            var pointer=sea.center;var beforeWorld=SeaWorld(pointer);
            HandleSeaInput(new Event{type=EventType.ScrollWheel,mousePosition=pointer,delta=new Vector2(0,-3)});
            if(zoom<=1||Vector2.Distance(beforeWorld,SeaWorld(pointer))>.01f)throw new Exception("Runtime input: zoom anchor drift");
            var originalCenter=viewCenter;
            HandleSeaInput(new Event{type=EventType.MouseDown,button=2,mousePosition=pointer});
            HandleSeaInput(new Event{type=EventType.MouseDrag,button=2,mousePosition=pointer+new Vector2(40,0),delta=new Vector2(40,0)});
            HandleSeaInput(new Event{type=EventType.MouseUp,button=2,mousePosition=pointer});
            if(viewCenter==originalCenter)throw new Exception("Runtime input: pan failed");
            foreach(var v in new[]{new Vector2(10,12),new Vector2(43,17)})if(Vector2.Distance(SeaWorld(SeaPoint(v)),v)>.001f)throw new Exception("Runtime input: viewport conversion mismatch");
            File.WriteAllText(Path.Combine(folder,"input-checks.txt"),"PASS: right-drag order, zoom under pointer, pan, world-screen coordinates, focus screenshot");
            yield return new WaitForSecondsRealtime(2);Application.Quit();
        }
        void Load()
        {
            if(!File.Exists(saveFile)&&!File.Exists(saveFile+".bak"))return;
            Campaign saved;string error;
            if(CampaignSaveStore.TryLoad(saveFile,out saved,out error))
            {campaign=saved;hasContinueGame=true;notice="已继续上次航程。"+error;}
            else notice="存档未能读取，原文件已保留。"+error;
        }
        void Save()
        {
            if((smoke&&!campaignSmoke)||navalLab)return;
            string error;
            lastSaveError=CampaignSaveStore.TrySave(saveFile,campaign,out error)?"":"自动保存失败："+error;
            if(lastSaveError=="")hasContinueGame=true;
            if(lastSaveError!="")notice=lastSaveError;
        }
        void Update()
        {
            UpdateMusicContext();
            if(Input.GetKeyDown(KeyCode.Escape)&&overlay=="audioSettings"){CloseSoundSettings();return;}
            if(showTitleScreen)
            {
                if(Input.GetKeyDown(KeyCode.H)&&overlay=="")overlay="help";
                if(Input.GetKeyDown(KeyCode.Escape)&&overlay=="help")overlay="";
                return;
            }
            if(sailing>=0)
            {sailing+=Time.unscaledDeltaTime/3;if(sailing>=1){sailing=-1;overlay="encounter";}}
            if(mode=="battle"&&battle!=null&&!paused&&overlay=="")
            {
                TickBattle(Time.deltaTime);
                if(!muted){if(battle.shotEvents>oldShots)for(int i=0;i<Mathf.Min(5,battle.shotEvents-oldShots);i++)audioSource.PlayOneShot(cannon,.65f);if(battle.hitEvents>oldHits)audioSource.PlayOneShot(hit);if(battle.sinkEvents>oldSinks)audioSource.PlayOneShot(sink);}
                oldShots=battle.shotEvents;oldHits=battle.hitEvents;oldSinks=battle.sinkEvents;
                if(navalLab&&(battle.Clear||battle.Defeated))
                {
                    float lastSink=battle.ships.Where(v=>v.sunk).Select(v=>v.sunkAt).DefaultIfEmpty(0).Max();
                    if(battle.time-lastSink>3.5f)overlay="labEnd";
                }
                else if(battle.Defeated)overlay="defeat";
            }
            MaintainBattleSelection();UpdateFirstBattleTutorial();UpdateRoyalStory();
            if(Input.GetKeyDown(KeyCode.H)&&(overlay==""||overlay=="help"))overlay=overlay=="help"?"":"help";
            if(Input.GetKeyDown(KeyCode.Escape)&&overlay=="help")overlay="";
            if(mode!="battle"||overlay!="")return;
            if(Input.GetKeyDown(KeyCode.Space))paused=!paused;
            if(Input.GetKeyDown(KeyCode.A))selected=Enumerable.Range(0,battle.ships.Count).Where(i=>!battle.ships[i].enemy&&battle.ships[i].Active).ToList();
            for(int i=0;i<5;i++)if(Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1+i))&&i<campaign.fleet.Count&&battle.ships[i].Active)selected=new List<int>{i};
            if(Input.GetKeyDown(KeyCode.F))FocusSelected();
            if(Input.GetKeyDown(KeyCode.Home)){zoom=MinimumZoom;viewCenter=new Vector2(Battle.Width*.5f,Battle.Height*.5f);ClampView();}
            if(Input.GetKeyDown(KeyCode.X))foreach(int i in selected)battle.ships[i].Stop();
            if(Input.GetKeyDown(KeyCode.Q))IssueFire(0);
            if(Input.GetKeyDown(KeyCode.E))IssueFire(1);
            if(Input.GetKeyDown(KeyCode.Z))TurnSelected(-1);
            if(Input.GetKeyDown(KeyCode.C))TurnSelected(1);
            if(Input.GetKeyDown(KeyCode.T))foreach(int i in selected)battle.ships[i].autoFire=!battle.ships[i].autoFire;
            if(Input.GetKeyDown(KeyCode.B))CycleBattleSpeed();
        }
        void CycleBattleSpeed() { battleSpeed=battleSpeed%3+1; }
        GUIStyle Style(int size,Color c,bool bold=false,TextAnchor anchor=TextAnchor.UpperLeft)
        {
            string key=size+"/"+c+"/"+bold+"/"+anchor;GUIStyle s;
            if(styles.TryGetValue(key,out s))return s;
            // The bundled Chinese font has no clean synthetic bold face.
            // Use size and colour for emphasis instead of muddy doubled strokes.
            s=new GUIStyle(GUI.skin.label){font=font,fontSize=size+(bold?1:0),fontStyle=FontStyle.Normal,alignment=anchor,wordWrap=true,padding=new RectOffset(0,0,0,0),richText=false};s.normal.textColor=c;styles[key]=s;return s;
        }
        void Text(Rect r,string text,int size=18,Color? c=null,bool bold=false,TextAnchor anchor=TextAnchor.UpperLeft)
        {GUI.Label(r,text,Style(size,c??Paper,bold,anchor));}
        bool Button(Rect r,string title,bool enabled=true,bool primary=false)
        {
            bool hover=r.Contains(DesignMouse());Color bg=primary?(hover?Hex("e3c582"):Gold):(hover?Hex("324c4e"):Hex("243c40"));
            if(!enabled)bg=Hex("192e33");Box(r,bg);Outline(r,enabled&&primary?Gold:LineColor);
            if(enabled)Line(new Vector2(r.x+1,r.y+1),new Vector2(r.xMax-1,r.y+1),new Color(1,1,1,primary?.12f:.055f));
            Text(r,title,r.height<=29?15:18,enabled?(primary?Deep:Paper):Hex("87968e"),primary,TextAnchor.MiddleCenter);
            var old=GUI.enabled;GUI.enabled=enabled&&old;bool clicked=GUI.Button(r,"",GUIStyle.none);GUI.enabled=old;return clicked;
        }
        void OnGUI()
        {
            if(campaign==null)return;
            float scale=Mathf.Min(Screen.width/1600f,Screen.height/1000f);
            GUI.matrix=Matrix4x4.TRS(new Vector3((Screen.width-1600*scale)*.5f,(Screen.height-1000*scale)*.5f),Quaternion.identity,new Vector3(scale,scale,1));
            NavalArt.ScreenMatrix=GUI.matrix;NavalArt.DrawOffset=Vector2.zero;NavalArt.DrawClip=null;
            if(showTitleScreen)
            {
                DrawTitleScreen();
                if(overlay!="")DrawOverlay();
                GUI.matrix=Matrix4x4.identity;return;
            }
            Box(new Rect(0,0,1600,1000),Hex("0b1c21"));
            Box(new Rect(0,0,1600,108),Deep);Text(new Rect(32,21,420,42),"珍 宝 航 线",34,Paper,true);
            Text(new Rect(335,41,135,22),"P"+Application.version,14,Muted);
            Text(new Rect(34,68,580,26),mode=="map"?"TREASURE ROUTES   /   大西洋据点挑战 · 1600":"NAVAL ENGAGEMENT   /   "+encounter.title,15,Muted);
            Text(new Rect(990,25,198,30),navalLab?"海战试航":"金库  "+campaign.gold.ToString("N0"),24,Gold,true,TextAnchor.MiddleRight);
            bool toolbarEnabled=GUI.enabled;GUI.enabled=overlay=="";
            if(Button(new Rect(635,30,155,42),mode=="battle"?"读取存档":"保存 / 读取",!navalLab&&overlay==""))OpenSaveMenu();
            if(Button(new Rect(805,30,155,42),"海战试航",mode=="map"||navalLab))overlay="lab";
            if(QuietButton(new Rect(1220,30,100,42),"声音设置"))OpenSoundSettings();
            if(QuietButton(new Rect(1334,30,100,42),"玩法 H"))overlay="help";
            if(QuietButton(new Rect(1448,30,120,42),mode=="map"?"主界面":"重新开始"))
            {if(mode=="map")ReturnToTitleScreen();else if(navalLab)StartNavalLab(labSize);else overlay="restart";}
            GUI.enabled=toolbarEnabled;
            Line(new Vector2(32,103),new Vector2(1568,103),new Color(Gold.r,Gold.g,Gold.b,.28f));
            bool old=GUI.enabled;GUI.enabled=overlay==""&&sailing<0;
            if(mode=="map"){if(smoke&&routeReviewRegion.HasValue)DrawRouteReview();else DrawChallengeMap();}else DrawBattle();
            DrawFleet();
            GUI.enabled=old;
            DrawFirstBattleTutorial();
            if(overlay!="")DrawOverlay();
            GUI.matrix=Matrix4x4.identity;
        }
        Vector2 MapPoint(Vector2 p){return new Vector2(map.x+(p.x-chartCrop.x)/chartCrop.width*map.width,map.y+(p.y-chartCrop.y)/chartCrop.height*map.height);}
        List<Vector2> RoutePoints(Route r)
        {var p=new List<Vector2>{MapPoint(World.Ports[r.a].pos)};p.AddRange(r.bends.Select(MapPoint));p.Add(MapPoint(World.Ports[r.b].pos));return p;}
        void DrawMap()
        {
            GUI.DrawTextureWithTexCoords(map,parchment,new Rect(chartCrop.x,1-chartCrop.yMax,chartCrop.width,chartCrop.height));
            Outline(map,Gold);
            Text(new Rect(48,115,900,22),"航海图  /  真实1601年海图 · 点击相邻港口选择固定航线",16,Muted);
            Box(new Rect(456,488,308,94),new Color(.93f,.87f,.70f,.80f));
            Text(new Rect(460,499,300,37),"大  西  洋",31,Ink,false,TextAnchor.MiddleCenter);
            Text(new Rect(460,545,300,23),"OCEANUS ATLANTICUS",15,Ink,false,TextAnchor.MiddleCenter);
            Box(new Rect(667,757,471,35),new Color(.93f,.87f,.70f,.93f));
            Text(new Rect(679,765,447,23),"Levasseur · 1601  /  BnF  /  港口、航线为游戏标注",13,Ink);
            for(int i=0;i<World.Routes.Length;i++)
            {
                var r=World.Routes[i];var pts=RoutePoints(r);bool active=i==selectedRoute;
                Color c=active?Hex("22696b"):r.risk==3?Hex("943d29"):new Color(.22f,.30f,.28f,r.Connects(campaign.port)?.9f:.53f);
                for(int j=0;j<pts.Count-1;j++)Dashed(pts[j],pts[j+1],c,active?3:1.5f);
                if(r.risk==3){var p=pts[3];Box(new Rect(p.x-72,p.y-30,152,27),new Color(.93f,.87f,.7f,.95f));Text(new Rect(p.x-64,p.y-27,144,24),"珍宝船队航线",16,Hex("95472f"));}
            }
            for(int i=0;i<World.Ports.Length;i++)
            {
                var p=MapPoint(World.Ports[i].pos);bool here=i==campaign.port,chosen=i==selectedPort;
                Circle(p,chosen?12:9,Ink);Circle(p,chosen?9:6,here?Hex("387575"):Paper);if(here)Circle(p,3,Ink);
                Rect label=new Rect(p+PortLabels[i],new Vector2(128,31));
                Vector2 anchor=new Vector2(Mathf.Clamp(p.x,label.x+8,label.xMax-8),Mathf.Clamp(p.y,label.y+5,label.yMax-5));
                Line(p,anchor,Ink,1.2f);
                Box(label,here?Hex("285f60"):new Color(.94f,.88f,.71f,.96f));Outline(label,chosen?Hex("285f60"):Hex("897454"));
                Text(label,World.Ports[i].name,16,here?Paper:Ink,false,TextAnchor.MiddleCenter);
                if(GUI.Button(new Rect(p.x-17,p.y-17,34,34),"",GUIStyle.none)||GUI.Button(label,"",GUIStyle.none))PickPort(i);
            }
            if(sailing>=0)
            {
                var pts=RoutePoints(World.Routes[selectedRoute]);if(World.Routes[selectedRoute].b==campaign.port)pts.Reverse();
                float step=sailing*(pts.Count-1);int ix=Mathf.Min(pts.Count-2,(int)step);var p=Vector2.Lerp(pts[ix],pts[ix+1],step-ix);
                Circle(p,10,Deep);Compass(p,14,Ink);Text(new Rect(55,760,700,25),"舰队正在驶向 "+World.Ports[destination].name+"……",18,Ink,true);
            }
            DrawPort();Text(new Rect(34,808,1110,24),notice,16,Gold);
        }
        void PickPort(int p)
        {
            selectedPort=p;selectedRoute=Array.FindIndex(World.Routes,r=>r.Connects(campaign.port)&&r.Other(campaign.port)==p);
            notice=p==campaign.port?"当前港口：可购买、维修或回收舰船。":selectedRoute>=0?"已选定固定航线。启航后可选择接战或避战。":"此港口没有直达航线，请沿相邻港口逐段航行。";
        }
        void DrawPort()
        {
            Rect panel=new Rect(1180,116,388,712);Box(panel,Deep);Outline(panel,LineColor);
            var p=World.Ports[selectedPort];bool here=selectedPort==campaign.port;
            Text(new Rect(1202,138,336,25),here?"当前停泊":"目的港",15,Gold);
            Text(new Rect(1202,176,340,43),p.name,29,Paper,true);
            Text(new Rect(1202,228,340,26),p.nation+"  /  "+(here?"船坞开放":"港口情报"),17,Muted);
            Text(new Rect(1202,272,338,54),p.note,18);
            if(here)
            {
                Text(new Rect(1202,345,336,26),"船坞库存",18,Gold,true);
                int y=388;foreach(int t in p.stock)
                {
                    Text(new Rect(1202,y,215,27),Rules.Names[t],19);
                    Text(new Rect(1202,y+32,230,25),Rules.Length[t]+"舱  /  航速 "+Rules.Speed[t].ToString("0.00"),15,Muted);
                    if(Button(new Rect(1440,y+3,104,45),Rules.Price[t]+" 金",campaign.gold>=Rules.Price[t]&&campaign.fleet.Count<5,true))
                    {campaign.Buy(t);Save();notice="新舰入列。舰队 "+campaign.fleet.Count+" / 5 艘。";}
                    y+=88;
                }
                if(Button(new Rect(1202,688,342,46),"修复全舰队  ·  "+campaign.RepairCost+" 金",campaign.RepairCost>0&&campaign.gold>=campaign.RepairCost)) {campaign.Repair();Save();notice="所有受损舱位已修复。";}
                if(Button(new Rect(1202,748,342,42),"回收选中舰船  ·  售价60%",campaign.fleet.Count>1))overlay="sell";
            }
            else
            {
                Text(new Rect(1202,352,338,27),"航线情报",19,Gold,true);
                if(selectedRoute>=0)
                {
                    var r=World.Routes[selectedRoute];var e=Encounter.For(r,campaign.raids);
                    Text(new Rect(1202,399,338,36),r.name,22);
                    Text(new Rect(1202,454,330,28),new[]{"低风险 · 无护卫","较低风险 · 轻型护卫","高风险 · 混合编成","决战 · 珍宝船队"}[r.risk],18,r.risk>1?Red:Blue);
                    Text(new Rect(1202,506,334,90),e.Composition+"\n货船载金 "+e.gold+" 黄金",18);
                    Text(new Rect(1202,617,334,48),"可避开交战直接入港。\n战前展示编成，不生成第三海盗。",16,Muted);
                    if(Button(new Rect(1202,723,342,60),"沿航线启航",true,true))
                    {destination=selectedPort;encounter=e;checkpoint=JsonUtility.ToJson(campaign);sailing=0;}
                }
                else Text(new Rect(1202,404,330,140),"这里没有直达航线。\n先选择当前港口周围的连线。",19,Muted);
            }
        }
        Vector2 SeaPoint(Vector2 p){return sea.center+(p-viewCenter)*cell;}
        Vector2 SeaWorld(Vector2 p){return viewCenter+(p-sea.center)/cell;}
        Vector2Int ToCell(Vector2 p){return Vector2Int.RoundToInt(SeaWorld(p));}
        void ClampView()
        {
            float hw=sea.width*.5f/cell,hh=sea.height*.5f/cell;
            viewCenter=new Vector2(hw>=Battle.Width*.5f?Battle.Width*.5f:Mathf.Clamp(viewCenter.x,hw,Battle.Width-hw),
                hh>=Battle.Height*.5f?Battle.Height*.5f:Mathf.Clamp(viewCenter.y,hh,Battle.Height-hh));
        }
        void FocusSelected()
        {
            var ids=selected.Where(i=>i<battle.ships.Count&&battle.ships[i].Active).ToList();if(ids.Count==0)return;
            viewCenter=ids.Select(i=>battle.ships[i].Center).Aggregate(Vector2.zero,(a,b)=>a+b)/ids.Count;
            if(ids.Count==1)zoom=2.6f;
            else
            {
                float spanX=ids.Max(i=>battle.ships[i].Center.x)-ids.Min(i=>battle.ships[i].Center.x)+12;
                float spanY=ids.Max(i=>battle.ships[i].Center.y)-ids.Min(i=>battle.ships[i].Center.y)+12;
                zoom=Mathf.Clamp(Mathf.Min(64/spanX,36/spanY),MinimumZoom,1.8f);
            }
            ClampView();
        }
        void StartBattle()
        {
            if(activeOutpost>=0&&!ChallengeRules.CanChallenge(campaign,activeOutpost))
            {notice=ChallengeRules.RequirementText(campaign,activeOutpost);overlay="";return;}
            if(checkpoint==null)checkpoint=JsonUtility.ToJson(campaign);battle=new Battle(campaign.fleet,encounter);battleSpeed=1;zoom=campaign.fleet.Count>=4?1.05f:1.2f;viewCenter=new Vector2(32,18);ordering=dragging=panning=false;mode="battle";overlay="";paused=false;selected=new List<int>{0};oldShots=oldHits=oldSinks=0;
            if(activeOutpost>=0)
            {
                PrepareChallengeFleet();
                paused=true;
                int target=battle.ships.FindIndex(v=>v.enemy&&v.Fighting&&v.data.type!=4);
                if(target<0)target=battle.ships.FindIndex(v=>v.enemy&&v.Fighting);
                for(int i=0;i<campaign.fleet.Count;i++)if(target>=0)battle.Attack(i,target);
                battle.PreviewOrders();battle.message="据点挑战：空格开始。货船前3分钟在护卫海域巡航，满180秒（3:00）开始逃离；届时可付费撤退。";
            }
            BeginFirstBattleTutorial();
        }
        void DrawBattle()
        {
            Rect viewport=sea;GUI.BeginGroup(viewport);sea=new Rect(0,0,viewport.width,viewport.height);NavalArt.DrawOffset=viewport.position;NavalArt.DrawClip=sea;
            DrawOceanSurface();Outline(sea,LineColor);
            DrawBattleGrid();DrawBattleTerrain();shipNameLabels.Clear();
            int primary=selected.Count>0?selected[0]:-1;if(inspectedShip!=primary)inspectedShip=primary;
            Text(new Rect(12,10,760,23),"滚轮缩放   中键拖动   F 聚焦   Home 全景",15,Muted);
            DrawAlliedRoutes();
            Text(new Rect(12,58,800,23),SeaTerrain.Name(battle.TerrainKind)+(battle.TerrainKind>0?" · 沙洲不可通航":""),15,Muted);
            if(!navalLab&&!battle.Clear&&battle.ships.Any(v=>v.enemy&&v.data.type==4&&v.Fighting))
                Text(new Rect(12,34,780,21),battle.RetreatUnlocked?"战斗已满180秒：货船开始逃离，可付费撤退。"
                    :"货船在护卫海域巡航 · "+RetreatCountdownText()+" 后开始逃离并开放撤退",14,Muted);
            foreach(int ix in selected)
            {
                if(ix>=battle.ships.Count)continue;var s=battle.ships[ix];if(!s.Active)continue;
                if(showRange&&ix==selected[0])DrawGunneryRange(s,ix);
            }
            foreach(var c in battle.chests)
            {
                if(c.collected)continue;var p=SeaPoint(c.pos);float pulse=1+Mathf.Sin(Time.unscaledTime*3)*.12f;Circle(p,14*pulse,new Color(Gold.r,Gold.g,Gold.b,.13f));
                Box(new Rect(p.x-7,p.y-5,14,11),Gold);Outline(new Rect(p.x-7,p.y-5,14,11),Ink,2);Line(p+new Vector2(0,-5),p+new Vector2(0,6),Ink,2);
                Text(new Rect(p.x-45,p.y+12,90,25),(c.treasure?"珍宝 + ":"")+c.gold,14,Gold,true,TextAnchor.MiddleCenter);
            }
            for(int i=0;i<battle.ships.Count;i++)DrawShip(battle.ships[i],i);
            V2NavalVisuals.Draw(battle,SeaPoint,cell);
            DrawSelectedBattleFeedback();DrawTutorialSeaMarker();
            if(ordering)
            {
                var a=SeaPoint(orderPoint);var b=SeaPoint(orderMouse);Line(a,b,Gold,3);Circle(a,6,Gold);
                Vector2 delta=b-a;if(delta.magnitude>12){Vector2 dir=delta.normalized;Line(b,b-dir*14+new Vector2(-dir.y,dir.x)*7,Gold,3);Line(b,b-dir*14-new Vector2(-dir.y,dir.x)*7,Gold,3);}
                Text(new Rect(a.x+12,a.y+10,220,27),"松开右键：抵达并转向",15,Gold);
            }
            DrawGridScale();
            GUI.EndGroup();sea=viewport;NavalArt.DrawOffset=Vector2.zero;NavalArt.DrawClip=null;
            Text(new Rect(959,755,175,23),"视野 "+Mathf.RoundToInt(zoom*100)+"%",14,Muted,false,TextAnchor.MiddleRight);
            Text(new Rect(52,115,940,27),navalLab?"海战试航  ·  空格开始 / 暂停  ·  Q / E 齐射  ·  Z / C 转向":battle.boss?"目标：击沉皇家旗舰 · 取得珍宝 · 安全带离":"目标：击沉护卫或迫降货船 · 靠近拾取 · 安全带离",19,Gold);
            Text(new Rect(958,115,194,26),paused?"战术暂停":"交战  "+Mathf.FloorToInt(battle.time/60)+":"+((int)battle.time%60).ToString("00"),19,paused?Gold:Muted,false,TextAnchor.MiddleRight);

            Text(new Rect(34,794,1114,45),battle.message,16,Gold);
            DrawBattlePanel();HandleSeaInput();
            if(dragging){var r=DragRect();Box(r,new Color(.5f,.8f,.7f,.1f));Outline(r,Blue);}
        }
        void DrawShip(Ship s,int index)
        {
            if(!s.Active&&!(s.sunk&&battle.time-s.sunkAt<3.4f))return;Color color=s.enemy?Red:RouteColor(index);if(s.surrendered)color=Paper;
            DrawHullDetails(s,k=>SeaPoint(s.Position(k)),cell,color,selected.Contains(index));
            if(s.sunk)return;
            Vector2 c=SeaPoint(s.Center);float width=Mathf.Clamp(s.data.hp.Length*10,28,54);float top=Enumerable.Range(0,s.cells.Count).Min(k=>SeaPoint(s.Position(k)).y)-cell*.55f;
            bool emphasized=ShipEmphasized(index),detail=emphasized||zoom>=1.6f;
            string shipName=detail?(s.enemy?"":(index+1)+" ")+s.data.name:s.enemy?(s.data.type==4?"商":Rules.Names[s.data.type].Substring(0,1)):(index+1).ToString();
            float nameWidth=Mathf.Max(28,Style(16,color,emphasized,TextAnchor.MiddleCenter).CalcSize(new GUIContent(shipName)).x+10);
            Rect nameRect=new Rect(c.x-nameWidth*.5f,top-29,nameWidth,24);
            for(int avoid=0;avoid<5&&shipNameLabels.Any(r=>r.Overlaps(nameRect));avoid++)nameRect.y-=24;
            shipNameLabels.Add(nameRect);
            if(nameRect.y<top-32)Line(new Vector2(c.x,top),new Vector2(c.x,nameRect.yMax),new Color(color.r,color.g,color.b,.4f));
            Text(nameRect,shipName,16,color,emphasized,TextAnchor.MiddleCenter);
            Box(new Rect(c.x-width/2,top-5,width,4),Deep);Box(new Rect(c.x-width/2,top-5,width*s.data.Health,4),s.data.Health<.3f?Red:color);
            if(s.surrendered){Line(c+new Vector2(5,-10),c+new Vector2(5,-36),Paper,2);Box(new Rect(c.x+5,c.y-36,15,10),Paper);Text(new Rect(c.x-60,c.y+16,120,24),"白旗 · "+s.cargo+" 金",14,Paper,false,TextAnchor.MiddleCenter);}
            else if(s.Turning)
            {
                DrawTurnGlyph(new Vector2(c.x+width*.5f+10,top-1),Gold);
            }
            if(s.pickupClock>0){Box(new Rect(c.x-30,c.y+37,60,4),Deep);Box(new Rect(c.x-30,c.y+37,s.pickupClock/2*60,4),Gold);}
        }
        void DrawBattlePanel()
        {
            NauticalPanel(new Rect(1180,116,388,712));
            var ids=selected.Where(i=>i<battle.ships.Count&&battle.ships[i].Active).ToList();Ship s=ids.Count>0?battle.ships[ids[0]]:null;
            string shipTitle=ids.Count>1?"选中 "+ids.Count+" 艘 · 舰队指挥":s==null?"舰队指挥":s.data.name+(s.data.IsPioneer?" · 初始强化":"");
            Text(new Rect(1202,135,344,29),shipTitle,23,Paper,true);
            if(ids.Count>1)DrawFleetSelectionSummary(ids);
            else if(s!=null)
            {
                DrawShipInspection(s,ids[0]);
                Text(new Rect(1202,270,340,26),s.Turning?"转弯半速 · 拉直后开火":s.status,18,s.Turning?Gold:Blue);
                Text(new Rect(1202,299,340,22),s.data.IsPioneer?
                    "强化初始舰 · "+s.data.MaxCompartmentHealth.ToString("0")+"耐久/舱 · 左右舷装填":
                    "分舱耐久 · 下方为左 / 右舷装填进度",15,s.data.IsPioneer?Gold:Muted);
                float boxWidth=Mathf.Min(62,298f/s.cells.Count);
                for(int k=0;k<s.cells.Count;k++)
                {
                    int display=s.cells.Count-1-k;var r=new Rect(1373-s.cells.Count*boxWidth*.5f+display*boxWidth,327,boxWidth-5,35);
                    Box(r,Hex("243c40"));
                    Box(new Rect(r.x,r.yMax-3,r.width*Mathf.Clamp01(s.data.hp[k]/s.data.MaxCompartmentHealth),3),s.data.hp[k]<=0?Red:Blue);
                    Text(r,Mathf.CeilToInt(s.data.hp[k]).ToString(),19,Paper,false,TextAnchor.MiddleCenter);
                    for(int side=0;side<2;side++)
                    {
                        float remaining=battle.CannonReloadRemaining(s,k,side);
                        float ready=battle.HasCannon(s,k)?Mathf.Clamp01(1-remaining/Mathf.Max(.1f,battle.CannonReloadSeconds(s,k))):0;
                        Rect load=new Rect(r.x,367+side*5,r.width,3);
                        Box(load,LineColor);Box(new Rect(load.x,load.y,load.width*ready,load.height),side==0?Blue:Gold);
                    }
                }
                Text(new Rect(1202,389,342,32),"左舷："+battle.ShotStatus(ids[0],0),16,Blue);
                Text(new Rect(1202,423,342,32),"右舷："+battle.ShotStatus(ids[0],1),16,Gold);
            }
            if(Button(new Rect(1202,465,165,42),"左舷齐射 Q",s!=null,s!=null&&CompactBroadside(s,0).Contains("可射")))IssueFire(0);
            if(Button(new Rect(1379,465,165,42),"右舷齐射 E",s!=null,s!=null&&CompactBroadside(s,1).Contains("可射")))IssueFire(1);
            if(Button(new Rect(1202,516,106,36),"左转 Z",s!=null))TurnSelected(-1);
            if(Button(new Rect(1320,516,106,36),"停船 X",s!=null))foreach(var i in ids)battle.ships[i].Stop();
            if(Button(new Rect(1438,516,106,36),"右转 C",s!=null))TurnSelected(1);
            if(Button(new Rect(1202,563,165,36),s!=null&&s.autoFire?"自动齐射 开 T":"自动齐射 关 T",s!=null)){bool v=!s.autoFire;foreach(var i in ids)battle.ships[i].autoFire=v;}
            if(Button(new Rect(1379,563,165,36),showRange?"整船射界 开":"整船射界 关"))showRange=!showRange;
            if(Button(new Rect(1202,638,165,45),paused?"继续 · 空格":"暂停 · 空格",true,paused))paused=!paused;
            if(Button(new Rect(1379,638,165,45),battleSpeed+" × 速度 · B",true,battleSpeed>1))CycleBattleSpeed();
            string rangeTitle=s!=null&&s.data.IsPioneer?"强化射程":"炮击射程";
            string rangeText=s==null?"轻炮8格 / 重炮11格":"轻炮"+battle.CannonRange(s,0)+"格";
            if(s!=null&&s.data.type!=4&&s.data.hp.Length>2)rangeText+=" / 重炮"+battle.CannonRange(s,1)+"格";
            Text(new Rect(1202,607,342,23),rangeTitle+" · "+rangeText,15,s!=null&&s.data.IsPioneer?Gold:Muted);
            if(navalLab)
            {
                if(Button(new Rect(1202,696,342,41),"更换演练 · 1 / 3 / 5 艘"))overlay="lab";
                if(Button(new Rect(1202,750,342,48),battle.Clear?"敌舰已清除 · 再试一轮":"重新开始本轮海战",true,battle.Clear))StartNavalLab(labSize);
            }
            else
            {
                Text(new Rect(1202,686,342,22),"已携带 "+battle.HeldGold+" 金 / 待搜取 "+battle.Unclaimed+" 金",14,Gold);
                if(battle.Clear)
                {if(Button(new Rect(1202,717,342,32),battle.HasCollectibleLoot?"一键搜取全部 · "+battle.Unclaimed+" 金":"战利品已搜取",battle.CanCollectAllLoot))battle.CollectAllLoot();}
                else
                {
                    string retreatTitle=battle.RetreatUnlocked?"撤退 · 费用 "+battle.RetreatCost(campaign)+" 金"
                        :"撤退未开放 · 剩余 "+RetreatCountdownText();
                    if(Button(new Rect(1202,717,342,32),retreatTitle,battle.CanRetreat))Retreat();
                }
                string returnTitle=battle.Clear?"结束战斗 · 带战利品返航":battle.RetreatUnlocked?"战斗中 · 可付费撤退":"战斗未满3:00 · 请继续交战";
                if(Button(new Rect(1202,761,342,37),returnTitle,battle.Clear&&!battle.Defeated,true))overlay="leave";
            }
        }
        Rect DragRect(){return Rect.MinMaxRect(Mathf.Min(dragStart.x,dragEnd.x),Mathf.Min(dragStart.y,dragEnd.y),Mathf.Max(dragStart.x,dragEnd.x),Mathf.Max(dragStart.y,dragEnd.y));}
        Vector2 DesignMouse()
        {return NavalArt.ScreenMatrix.inverse.MultiplyPoint3x4(new Vector3(Input.mousePosition.x,Screen.height-Input.mousePosition.y,0));}
        void HandleSeaInput()
        {
            var original=Event.current;var input=new Event(original);
            input.mousePosition=DesignMouse();
            // Mouse motion is measured in screen pixels; wheel steps are independent of scale.
            if(input.type==EventType.MouseDrag)input.delta/=Mathf.Min(Screen.width/1600f,Screen.height/1000f);
            HandleSeaInput(input);if(input.type==EventType.Used&&original.type!=EventType.Used)original.Use();
        }
        void HandleSeaInput(Event e)
        {
            if(overlay!="")return;
            if(TutorialConsumesPointer(e.mousePosition))return;
            if(e.type==EventType.ScrollWheel&&sea.Contains(e.mousePosition))
            {var before=SeaWorld(e.mousePosition);zoom=Mathf.Clamp(zoom*Mathf.Pow(1.12f,-e.delta.y),MinimumZoom,3.6f);viewCenter+=before-SeaWorld(e.mousePosition);ClampView();e.Use();}
            if(e.type==EventType.MouseDown&&sea.Contains(e.mousePosition))
            {
                if(e.button==2){panning=true;e.Use();}
                else if(e.button==0){dragStart=dragEnd=e.mousePosition;dragging=true;e.Use();}
                else if(e.button==1)
                {
                    int target=ShipUnder(e.mousePosition);
                    if(target>=0&&battle.ships[target].enemy)
                    {if(battle.ships[target].surrendered)ApproachLoot(battle.ships[target].Center,true);else {foreach(int i in selected)battle.Attack(i,target);battle.message="攻击 "+battle.ships[target].data.name+"：舰船将寻找侧舷射击位置。";}}
                    else
                    {
                        Chest chest=battle.chests.FirstOrDefault(c=>!c.collected&&Vector2.Distance(SeaPoint(c.pos),e.mousePosition)<23);
                        if(chest!=null)ApproachLoot(chest.pos,false);
                        else {orderPoint=ToCell(e.mousePosition);orderMouse=SeaWorld(e.mousePosition);ordering=true;}
                    }
                    e.Use();
                }
            }
            if(panning&&e.type==EventType.MouseDrag){viewCenter-=e.delta/cell;ClampView();e.Use();}
            if(e.type==EventType.MouseUp&&e.button==2){panning=false;}
            if(ordering&&e.type==EventType.MouseDrag){orderMouse=SeaWorld(e.mousePosition);e.Use();}
            if(ordering&&e.type==EventType.MouseUp&&e.button==1)
            {
                Vector2 delta=SeaWorld(e.mousePosition)-(Vector2)orderPoint;int heading=-1;
                if(delta.magnitude*cell>18)heading=Mathf.Abs(delta.x)>Mathf.Abs(delta.y)?(delta.x>0?0:2):(delta.y>0?1:3);
                var ids=selected.Where(i=>battle.ships[i].Fighting).ToList();int accepted=0;
                Vector2 formationCenter=ids.Count>0?ids.Select(i=>battle.ships[i].Position()).Aggregate(Vector2.zero,(a,b)=>a+b)/ids.Count:Vector2.zero;
                for(int k=0;k<ids.Count;k++)
                {
                    int dir=heading<0?battle.ships[ids[k]].heading:heading;
                    Vector2 spacing=battle.ships[ids[k]].Position()-formationCenter;
                    if(heading>=0)for(int turn=0;turn<(dir-battle.ships[ids[0]].heading+4)%4;turn++)spacing=new Vector2(-spacing.y,spacing.x);
                    var offset=Vector2Int.RoundToInt(spacing);
                    if(battle.Navigate(ids[k],orderPoint+offset,heading))accepted++;
                }
                battle.message=accepted==0?"该处无法抵达，请在海面内重新指定航点。":accepted+"艘船收到指令"+(heading<0?"；右键拖动可指定抵达朝向。":"；抵达后按箭头方向摆出侧舷。")+(accepted<ids.Count?" 部分舰船航路受阻。":"");
                ordering=false;e.Use();
            }
            if(dragging&&e.type==EventType.MouseDrag){dragEnd=e.mousePosition;e.Use();}
            if(dragging&&e.type==EventType.MouseUp&&e.button==0)
            {
                dragEnd=e.mousePosition;var ids=new List<int>();
                if(Vector2.Distance(dragStart,dragEnd)<8){int ix=ShipUnder(e.mousePosition);if(ix>=0&&!battle.ships[ix].enemy)ids.Add(ix);}
                else for(int i=0;i<battle.ships.Count;i++)if(!battle.ships[i].enemy&&battle.ships[i].Active&&DragRect().Contains(SeaPoint(battle.ships[i].Center)))ids.Add(i);
                if(e.shift)selected=selected.Union(ids).ToList();else selected=ids;dragging=false;e.Use();
            }
        }
        int ShipUnder(Vector2 p)
        {for(int i=0;i<battle.ships.Count;i++)if(battle.ships[i].Active&&Enumerable.Range(0,battle.ships[i].data.hp.Length).Any(k=>Vector2.Distance(SeaPoint(battle.ships[i].Position(k)),p)<Mathf.Max(15,cell*.52f)))return i;return -1;}
        void ApproachLoot(Vector2 point,bool whiteFlag)
        {
            if(selected.Count==0)return;
            foreach(int index in selected.Where(i=>battle.ships[i].Fighting).OrderBy(i=>Vector2.Distance(battle.ships[i].Center,point)))
                if(battle.ApproachLoot(index,point))return;
            battle.message="附近航路受阻，请先移开其他舰船。";
        }
        void Retreat()
        {
            if(battle==null||!battle.CanRetreat)
            {
                if(battle!=null&&!battle.RetreatUnlocked)battle.message="撤退将在战斗满180秒（3:00）开放，还剩 "+RetreatCountdownText()+"。";
                return;
            }
            overlay="retreatConfirm";
        }
        void DrawFleet()
        {
            DrawFleetGrowth();
        }
        void Arrive()
        {campaign.port=destination;selectedPort=destination;selectedRoute=-1;selectedFleet=0;mode="map";overlay="";Save();notice="已抵达 "+World.Ports[destination].name+"。";}
        void DrawOverlay()
        {
            NavalArt.ScreenMatrix=GUI.matrix;NavalArt.DrawOffset=Vector2.zero;NavalArt.DrawClip=null;
            if(DrawSoundSettings())return;
            if(DrawStoryOverlay())return;
            Box(new Rect(0,0,1600,1000),new Color(0,0,0,.65f));Rect r=new Rect(390,205,820,575);NauticalPanel(r);
            if(DrawGrowthOverlay())return;
            if(overlay=="lab"||overlay=="labEnd"){DrawLabOverlay();return;}
            if(DrawCampaignOverlay())return;
            if(overlay=="encounter")
            {
                Text(new Rect(430,240,740,28),"瞭望报告  /  "+World.Routes[selectedRoute<0?0:selectedRoute].name,16,Gold);
                Text(new Rect(430,292,740,50),encounter.title,34,Paper,true);
                Text(new Rect(430,373,720,68),encounter.Composition,23);
                Text(new Rect(430,454,720,37),"货船载金  "+encounter.gold+" 黄金",27,Gold,true);
                Text(new Rect(430,515,720,87),encounter.boss?"击沉旗舰、取得珍宝并带离战场。\n建议带齐五艘船并完成维修。":"击沉护卫，或打破货船两舱迫使投降。\n沉船每舱20金币；箱子和白旗货船均需靠近搜取。",20,Muted);
                Text(new Rect(430,612,740,48),"货船前3分钟在护卫海域巡航，满180秒（3:00）开始逃离；届时允许付费撤退。",17,Gold);
                if(Button(new Rect(430,678,350,58),"避开交战 · 驶入港口"))Arrive();
                if(Button(new Rect(800,678,370,58),"升起战旗 · 进入海战",true,true))StartBattle();
            }
            else if(overlay=="help")
            {
                Text(new Rect(430,240,740,44),"航海、成长与战斗",30,Paper,true);
                Text(new Rect(430,297,740,377),"航程：每城最多成功通关2次，失败/撤退不耗次数；首胜开放当地购船、维修与招募。\n成长：港口点击星级预览升星，最多三星；首胜船长须在当地花250金招募。拖入舰船任命，船间交换，拖回右栏卸任，战斗中锁定。\n船长：紫名Ⅰ单项10%，金名Ⅱ单项15%；开拓者开局加入，四项各5%（装填耗时减少）。\n\n指挥：1—5选船/A全选/左键框选；右键移动或攻击，拖动指定朝向。滚轮缩放，中键平移，F聚焦，Home全景。\n战斗：Q/E齐射，Z/C转向，X停船，T自动齐射，B切换1×/2×/3×，空格暂停。普通轻/重炮射程8/11格，侧舷90°、独立装填。固定航速，转弯半速禁火；1格=1舱长度。\n开拓号裸船：3舱×130耐久；轻炮12格/28伤害/3秒，重炮14格/45伤害/4秒。\n\n商船：前180秒在护卫海域巡航，满3:00开始逃离并开放撤退；清场返航不受限。\n收益：右键搜取箱子/白旗船，清场可一键搜取。撤退扣20%金库、弃战利品并保留战损。港口顶部保存/读取。",17,Paper);
                if(Button(new Rect(430,685,740,52),"明白了 · 返回游戏",true,true))overlay="";
            }
            else
            {
                string title="",body="",ok="确认";
                if(overlay=="leave"){title="带着战利品返航";body="本次可带走 "+battle.HeldGold+" 金币。\n仍有 "+battle.Unclaimed+" 金币未搜取，离开后将放弃。"+(battle.boss?"\n"+(battle.Victory?"珍宝终战目标已完成。":"珍宝终战目标尚未完成，可保留战利品后再次挑战。") : "");ok="确认返航";}
                
                if(overlay=="restart"){title="开始新的航程";body="正式起航时将替换当前航程和自动进度，三个手动存档保留。\n\n先阅读序章，再从开拓号、开拓者船长与200金币起步。";ok="阅读序章";}
                if(overlay=="sell"){title="回收舰船";body="回收 "+campaign.fleet[selectedFleet].name+"，获得 "+Mathf.FloorToInt(Rules.Price[campaign.fleet[selectedFleet].type]*.6f)+" 金币。\n回收价为裸船价格的60%，升星花费不返还。\n船长保留，可重新任命。";ok="确认回收";}
                if(overlay=="result"){title="航程结算";body=result;ok="返回航海图";}
                Text(new Rect(430,257,740,50),title,33,Paper,true);Text(new Rect(430,365,735,250),body,24,Muted);
                if(overlay!="defeat"&&overlay!="result"&&Button(new Rect(430,682,350,58),"继续查看"))overlay="";
                if(Button(new Rect(800,682,370,58),ok,true,true))
                {
                    string action=overlay;
                    if(action=="leave")CompleteReturn();
                    else if(action=="defeat")CompleteDefeat();
                    else if(action=="restart")ShowVoyagePrologue();
                    else if(action=="sell"){campaign.Sell(selectedFleet);selectedFleet=0;overlay="";Save();}
                    else overlay="";
                }
            }
        }
    }
}

