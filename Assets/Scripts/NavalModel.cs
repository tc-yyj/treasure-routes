using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace TreasureRoutes
{
    [Serializable] public class Vessel
    {
        public string id, name;
        public int type;
        public bool pioneer;
        public int stars;
        public string captainId;
        public float[] hp;
        public Vessel(int t, string n = null)
        {
            type = t; id = Guid.NewGuid().ToString("N"); name = n ?? Rules.Names[t];
            hp = Enumerable.Repeat(Rules.Health[t], Rules.Length[t]).ToArray();
        }
        public bool IsPioneer { get { return pioneer && type == 1; } }
        public float BaseCompartmentHealth { get { return IsPioneer ? Rules.PioneerHealth : Rules.Health[type]; } }
        public float MaxCompartmentHealth { get { return BaseCompartmentHealth * (1f + Mathf.Clamp(stars,0,3)*.1f + GrowthRules.Bonus(this,CaptainTrait.Health)); } }
        public float CruiseSpeed { get { return Rules.Speed[type] * (1f + GrowthRules.Bonus(this,CaptainTrait.Speed)); } }
        public float ReloadFactor { get { return 1f - Mathf.Clamp(stars,0,3)*.05f - GrowthRules.Bonus(this,CaptainTrait.Reload); } }
        public float DamageFactor { get { return 1f + GrowthRules.Bonus(this,CaptainTrait.Damage); } }
        public static Vessel CreatePioneer()
        {
            return new Vessel(1, "开拓号") { pioneer = true, hp = Enumerable.Repeat(Rules.PioneerHealth, Rules.Length[1]).ToArray() };
        }
        public Vessel Copy() { return new Vessel(type, name) { id = id, pioneer = pioneer, stars = stars, captainId = captainId, hp = (float[])hp.Clone() }; }
        public int Damaged { get { return hp.Count(x => x < MaxCompartmentHealth); } }
        public float Health { get { return hp.Sum() / (hp.Length * MaxCompartmentHealth); } }
    }
    public static class Rules
    {
        public static readonly string[] Names = { "游骑兵", "近卫", "具装", "帝王", "运金货船" };
        public static readonly int[] Length = { 2, 3, 4, 5, 3 };
        public static readonly float[] Health = { 50, 60, 70, 80, 50 };
        public static readonly float[] Speed = { 1.2f, 1f, .8f, .65f, .75f };
        public static readonly int[] Price = { 300, 700, 1400, 0, 0 };
        // Longest per-cannon reload for each class; live cooldowns are per compartment and side.
        public static readonly float[] Reload = { 3, 5.5f, 5.5f, 5.5f, 3 };
        public static readonly Vector2Int[] Dirs = { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down };
        public const int FleetLimit = 5;
        public const float PioneerHealth = 130f;
        public static int Drop(int type) { return Length[type] * 20; }
    }
    [Serializable] public partial class Campaign
    {
        public int version = 3, gold = 200, port = 0, raids, earned;
        public bool won;
        public List<Vessel> fleet = new List<Vessel>();
        public static Campaign New() { var c = new Campaign(); c.fleet.Add(Vessel.CreatePioneer()); GrowthRules.GrantPioneerCaptain(c,true); return c; }
        public bool Buy(int type)
        {
            if (!ChallengeRules.IsCleared(this,port) || type < 0 || type > 2 || fleet.Count >= Rules.FleetLimit || gold < Rules.Price[type]) return false;
            gold -= Rules.Price[type]; fleet.Add(new Vessel(type)); return true;
        }
        public int RepairCost { get { return fleet.Sum(s => s.Damaged) * 10; } }
        public bool Repair()
        {
            int price = RepairCost; if (!ChallengeRules.IsCleared(this,port) || gold < price || price == 0) return false;
            gold -= price; foreach (var s in fleet) for (int i = 0; i < s.hp.Length; i++) s.hp[i] = s.MaxCompartmentHealth; return true;
        }
        public bool Sell(int index)
        {
            if (fleet.Count <= 1 || index < 0 || index >= fleet.Count) return false;
            gold += Mathf.FloorToInt(Rules.Price[fleet[index].type] * .6f); fleet.RemoveAt(index); return true;
        }
    }
    public class Port
    {
        public string name, nation, note;
        public Vector2 pos;
        public int[] stock;
        public Port(string n, string flag, float x, float y, int[] sale, string desc)
        { name = n; nation = flag; pos = new Vector2(x, y); stock = sale; note = desc; }
    }
    public class Route
    {
        public int a, b, risk;
        public string name;
        public Vector2[] bends;
        public Route(int x, int y, int r, string n, params Vector2[] p) { a = x; b = y; risk = r; name = n; bends = p; }
        public int Other(int p) { return a == p ? b : a; }
        public bool Connects(int p) { return a == p || b == p; }
    }
    public static class World
    {
        public static readonly Port[] Ports = {
            new Port("普利茅斯", "英格兰", .728f,.110f,new[]{0,1},"起航港 · 沿岸贸易与轻型战船"),
            new Port("阿姆斯特丹", "尼德兰", .787f,.084f,new[]{0,1},"商贸港 · 轻快舰船与北海航线"),
            new Port("里斯本", "葡萄牙", .705f,.253f,new[]{0,1,2},"远洋港 · 跨洋航线与重型战船"),
            new Port("塞维利亚港区", "西班牙", .733f,.273f,new[]{1,2},"舰队母港 · 珍宝航线欧洲终点"),
            new Port("哈瓦那", "西班牙", .153f,.428f,new[]{0,1,2},"集结港 · 珍宝船队的出发地"),
            new Port("韦拉克鲁斯", "西班牙", .061f,.475f,new[]{0,1},"财富港 · 新西班牙运金航线"),
            new Port("卡塔赫纳", "西班牙", .202f,.551f,new[]{1,2},"护航港 · 加勒比主力船队"),
            new Port("波托韦洛", "西班牙", .166f,.572f,new[]{0,1},"转运港 · 南方黄金集散地"),
            new Port("伯南布哥", "葡萄牙", .549f,.747f,new[]{0,1,2},"巴西据点 · 南大西洋糖业与远洋护航"),
            new Port("埃尔米纳", "葡萄牙", .774f,.584f,new[]{0,1,2},"西非据点 · 黄金海岸与跨洋航线")
        };
        // Positions follow the 1601 Levasseur chart; routes are a gameplay abstraction.
        public static readonly Route[] Routes = {
            new Route(0,1,0,"北海商路",new Vector2(.751f,.119f),new Vector2(.767f,.103f),new Vector2(.775f,.085f)),
            new Route(0,2,1,"伊比利亚沿岸",new Vector2(.682f,.15f),new Vector2(.681f,.23f)),
            new Route(1,2,1,"西欧贸易线",new Vector2(.775f,.085f),new Vector2(.767f,.103f),new Vector2(.751f,.119f),new Vector2(.728f,.110f),new Vector2(.682f,.150f),new Vector2(.681f,.230f)),
            new Route(2,3,2,"安达卢西亚航线",new Vector2(.696f,.286f),new Vector2(.723f,.291f)),
            new Route(2,4,2,"大西洋横渡",new Vector2(.594f,.319f),new Vector2(.375f,.375f),new Vector2(.280f,.390f),new Vector2(.250f,.443f),new Vector2(.226f,.443f),new Vector2(.178f,.426f)),
            new Route(4,5,1,"新西班牙黄金线",new Vector2(.114f,.414f),new Vector2(.073f,.428f)),
            new Route(4,6,2,"加勒比护航线",new Vector2(.178f,.426f),new Vector2(.226f,.443f),new Vector2(.265f,.455f),new Vector2(.265f,.512f),new Vector2(.217f,.529f)),
            new Route(6,7,1,"大陆黄金线",new Vector2(.181f,.551f),new Vector2(.163f,.555f)),
            new Route(4,3,3,"珍宝返航线",new Vector2(.178f,.426f),new Vector2(.226f,.443f),new Vector2(.250f,.443f),new Vector2(.280f,.390f),new Vector2(.325f,.30f),new Vector2(.461f,.208f),new Vector2(.662f,.247f),new Vector2(.697f,.294f),new Vector2(.722f,.295f)),
            // Offshore waypoints follow this chart's drawn coastline, not a modern
            // projection. Keep clear of the Brazilian bulge and round Cape Verde
            // before approaching the Gulf of Guinea from the south.
            new Route(2,8,2,"巴西远洋航线",new Vector2(.681f,.271f),new Vector2(.620f,.40f),new Vector2(.602f,.558f),new Vector2(.594f,.655f),new Vector2(.580f,.714f),new Vector2(.572f,.749f)),
            new Route(2,9,2,"西非黄金航线",new Vector2(.681f,.271f),new Vector2(.667f,.316f),new Vector2(.645f,.390f),new Vector2(.625f,.453f),new Vector2(.644f,.531f),new Vector2(.690f,.604f),new Vector2(.752f,.617f)),
            new Route(8,9,2,"南大西洋横渡",new Vector2(.578f,.754f),new Vector2(.65f,.72f),new Vector2(.725f,.66f),new Vector2(.752f,.617f)),
            new Route(8,4,2,"美洲返航线",new Vector2(.573f,.749f),new Vector2(.585f,.703f),new Vector2(.557f,.650f),new Vector2(.484f,.593f),new Vector2(.414f,.554f),new Vector2(.342f,.519f),new Vector2(.294f,.455f),new Vector2(.278f,.427f),new Vector2(.250f,.443f),new Vector2(.226f,.443f),new Vector2(.178f,.426f))
        };
    }

    public class Encounter
    {
        public string title;
        public int terrain, challengeVariant;
        public int gold;
        public int[] escorts;
        public bool boss;
        public int CargoCount { get { return Math.Max(1,Mathf.CeilToInt(gold/500f)); } }
        public static Encounter For(Route r, int raids)
        {
            if (r.risk == 3) return new Encounter { title = "皇家珍宝船队", gold = 1000, escorts = new[] { 3, 2, 1, 0 }, boss = true };
            if (r.risk == 0) return new Encounter { title = "近海运金货船", gold = (180 + raids % 3 * 40)*2, escorts = new int[0] };
            if (r.risk == 1) return new Encounter { title = "沿岸护航船队", gold = (250 + raids % 4 * 35)*2, escorts = new[] { 0 } };
            return new Encounter { title = "远洋护航船队", gold = (420 + raids % 3 * 40)*2, escorts = new[] { 1, 0, 0 } };
        }
        public string Composition { get { return "货船 ×"+CargoCount + string.Concat(escorts.GroupBy(t => t).Select(g => "  /  " + Rules.Length[g.Key] + "舱战舰 ×" + g.Count())); } }
    }
    public partial class Ship
    {
        public Vessel data;
        public bool enemy, sunk, surrendered, escaped, searched, moving, stopping, autoFire = true;
        public bool treasure, flagship, hasTreasure;
        public int cargo, loot, heading, turnLeft, targetId = -1, cargoWaypoint;
        public float progress, leftLoad, rightLoad, aiClock, pickupClock;
        public List<Vector2Int> cells = new List<Vector2Int>();
        public List<Vector2Int> nextCells;
        public Queue<Vector2Int> path = new Queue<Vector2Int>();
        public List<int> guards = new List<int>();
        public int pickupId = -1;
        public string status = "待命";
        public Ship(Vessel d, bool e, Vector2Int head, int dir)
        {
            data = d; enemy = e; heading = dir;
            for (int i = 0; i < d.hp.Length; i++) cells.Add(head - Rules.Dirs[dir] * i);
            cannonLoads = new float[d.hp.Length, 2];
        }
        public bool Active { get { return !sunk && !escaped && !searched; } }
        public bool Fighting { get { return Active && !surrendered; } }
        public bool Turning { get { return turnLeft > 0; } }
        public float Speed { get { return data.CruiseSpeed * (Turning ? .5f : 1f); } }
        public Vector2 Position(int i = 0) { return moving ? Vector2.Lerp(cells[i], nextCells[i], progress) : (Vector2)cells[i]; }
        public Vector2 Center { get { return (Position(0) + Position(data.hp.Length - 1)) * .5f; } }
        public Vector2 Velocity { get { return moving ? (Vector2)Rules.Dirs[heading] * Speed : Vector2.zero; } }
        public void Stop()
        {
            ClearNavigationGoal();
            path.Clear(); targetId = -1;
            // A bent hull must finish straightening before a stop can be completed.
            // Otherwise turnLeft would never reach zero and every gun stays disabled.
            stopping = !Turning;
            if (Turning)
            {
                var head = moving ? nextCells[0] : cells[0];
                int steps = turnLeft - (moving ? 1 : 0);
                for (int i = 0; i < steps; i++) { head += Rules.Dirs[heading]; path.Enqueue(head); }
                status = "完成转向后停船";
            }
        }
    }
    public class Chest
    {
        public Vector2 pos;
        public int gold;
        public bool treasure, collected;
    }
    public class Shot
    {
        public Vector2 pos, direction, origin, aim;
        public float damage, speed, remaining, age, duration;
        public int source, sourcePart;
        public bool heavy, canDamageShips;
    }
    public partial class Battle
    {
        public const int Width = 96, Height = 64;
        // Retreat opens after three complete battle minutes. Pause and speed controls
        // already act on this simulation clock, so both sides share one gate.
        public const float RetreatUnlockTime = 180f;
        public bool RetreatUnlocked { get { return time >= RetreatUnlockTime; } }
        public int RetreatSecondsRemaining { get { return Mathf.CeilToInt(Mathf.Max(0, RetreatUnlockTime - time)); } }
        public bool CanRetreat { get { return RetreatUnlocked && !Settled && !Clear && !Defeated; } }
        public List<Ship> ships = new List<Ship>();
        public List<Chest> chests = new List<Chest>();
        public List<Shot> shots = new List<Shot>();
        public List<Vector3> flashes = new List<Vector3>();
        public string message = "选择舰船，右键移动或攻击。船体拉直后，侧舷才可开火。";
        public float time;
        public bool boss, flagshipSunk;
        // Exercise ships retain an attack order after its current target sinks.
        // Explicit movement/stop orders still clear targetId and remain under player control.
        public bool fleetExercise;
        public int sunkEnemies, shotEvents, hitEvents, sinkEvents;
        public bool Settled { get; private set; }
        public int ChallengeVariant { get; private set; }
        public Battle(List<Vessel> fleet, Encounter encounter)
        {
            boss = encounter.boss;
            ChallengeVariant = Mathf.Clamp(encounter.challengeVariant, 0, 1);
            ConfigureTerrain(encounter.terrain);
            for (int i = 0; i < fleet.Count; i++) ships.Add(new Ship(fleet[i].Copy(), false, new Vector2Int(10, 8 + i * 5 + (5 - fleet.Count) * 2), 0));
            var guardIndices = new List<int>();
            Vector2Int[] terrainGuardStations={new Vector2Int(68,32),new Vector2Int(57,32),new Vector2Int(69,20),new Vector2Int(69,44)};
            for (int i = 0; i < encounter.escorts.Length; i++)
            {
                guardIndices.Add(ships.Count);
                Vector2Int guardHead=encounter.terrain>0?terrainGuardStations[i%terrainGuardStations.Length]+new Vector2Int(i/terrainGuardStations.Length*12,0):new Vector2Int(38+(i%2)*4,7+i*6);
                ships.Add(new Ship(new Vessel(encounter.escorts[i]), true, guardHead, encounter.terrain>0?2:1) { flagship = encounter.escorts[i] == 3 });
            }
            int cargoCount=encounter.CargoCount;
            for(int index=0;index<cargoCount;index++)
            {
                string name=encounter.boss&&index==0?"圣金号珍宝船":cargoCount==1?"运金货船":"运金货船 "+(index+1);
                Vector2Int cargoHead=encounter.terrain>0?new Vector2Int(81,cargoCount==1?32:22+index*20):new Vector2Int(43+index*12,17+index*16);
                ships.Add(new Ship(new Vessel(4,name),true,cargoHead,encounter.terrain>0?2:3)
                {cargo=encounter.gold/cargoCount+(index<encounter.gold%cargoCount?1:0),
                    guards=new List<int>(guardIndices),treasure=encounter.boss&&index==0,cargoWaypoint=encounter.terrain>0?1:0});
            }
            AssignEscortWards();
            ChallengeScenario.ApplyRematchDeployment(this);
        }
        public void Tick(float dt)
        {
            if (Settled) return;
            bool retreatWasUnlocked = RetreatUnlocked;
            dt = Mathf.Min(dt, .1f); time += dt;
            if (!retreatWasUnlocked && RetreatUnlocked)
            {
                foreach (var cargo in ships.Where(s => s.Fighting && s.data.type == 4)) cargo.aiClock = 0;
                message = "交战已满180秒：可以撤退，未投降的货船开始驶向出口。";
            }
            for (int i = flashes.Count - 1; i >= 0; i--) { var f = flashes[i]; f.z -= dt; if (f.z <= 0) flashes.RemoveAt(i); else flashes[i] = f; }
            for (int i = 0; i < ships.Count; i++)
            {
                var s = ships[i]; if (!s.Fighting) continue;
                TickCannonReloads(s, dt);
                s.aiClock -= dt;
                if (s.aiClock <= 0) { s.aiClock = .45f; Decide(i); }
                Move(i, dt);
                if (s.autoFire) { Fire(i, 0); Fire(i, 1); }
            }
            TickV2Combat(dt);
            CheckSurrenders(); Collect(dt);
        }
        static float Projection(Vector2 p, Vector2 a, Vector2 b) { return Mathf.Clamp01(Vector2.Dot(p - a, b - a) / Mathf.Max(.001f, (b - a).sqrMagnitude)); }
        public void Damage(Ship s, int part, float damage)
        {
            if (!s.Fighting || s.data.hp[part] <= 0) return;
            s.data.hp[part] = Mathf.Max(0, s.data.hp[part] - damage); hitEvents++;
            var pos = s.Position(part); flashes.Add(new Vector3(pos.x, pos.y, .45f));
            if (s.data.hp[part] <= 0) AddEffect(NavalEffectKind.Debris, pos, .8f, Vector2.zero);
            if (s.data.hp.All(h => h <= 0)) Sink(s);
        }
        public void Sink(Ship s)
        {
            if (s.sunk || s.searched || s.escaped) return;
            Vector2 location = s.Center;
            s.sunk = true; s.sunkAt = time; s.path.Clear(); s.moving = false; sinkEvents++;
            AddEffect(NavalEffectKind.Sinking, location, 3.4f, Rules.Dirs[s.heading]);
            if (s.enemy) { sunkEnemies++; chests.Add(new Chest { pos = location, gold = Rules.Drop(s.data.type), treasure = s.treasure }); }
            else if (s.loot > 0 || s.hasTreasure) chests.Add(new Chest { pos = location, gold = s.loot, treasure = s.hasTreasure });
            if (s.flagship) flagshipSunk = true;
            message = s.data.name + "沉没。" + (s.enemy ? "金币箱留在海面，需靠近停船拾取。" : "携带的战利品重新落海。");
        }
        public void CheckSurrenders()
        {
            foreach (var s in ships)
                if (s.Fighting && s.data.type == 4 && ((s.guards.Count > 0 && s.guards.All(g => ships[g].sunk)) || s.data.hp.Count(h => h <= 0) >= (s.data.hp.Length + 1) / 2)) Surrender(s);
        }
        void Surrender(Ship s)
        {
            s.surrendered = true; s.path.Clear(); s.moving = false; s.progress = 0; s.status = "白旗投降";
            message = s.data.name + "升起白旗！靠近2格，停船2秒搜取 " + s.cargo + " 黄金。";
        }
        void Collect(float dt)
        {
            foreach (var s in ships)
            {
                if (s.enemy || !s.Fighting || s.moving || s.path.Count > 0) { s.pickupClock = 0; s.pickupId = -1; continue; }
                int id = -1;
                for (int j = 0; j < chests.Count; j++) if (!chests[j].collected && Vector2.Distance(s.Center, chests[j].pos) <= 2.1f) { id = j; break; }
                if (id < 0) for (int j = 0; j < ships.Count; j++) if (ships[j].Active && ships[j].surrendered && Vector2.Distance(s.Center, ships[j].Center) <= 2.1f) { id = 1000 + j; break; }
                if (id < 0) { s.pickupId = -1; s.pickupClock = 0; continue; }
                if (s.pickupId != id) { s.pickupId = id; s.pickupClock = 0; }
                s.pickupClock += dt; if (s.pickupClock < 2) continue;
                if (id < 1000)
                {
                    var c = chests[id]; c.collected = true; s.loot += c.gold; s.hasTreasure |= c.treasure;
                    message = s.data.name + "拾取 " + c.gold + " 金币" + (c.treasure ? "和皇家珍宝" : "") + "。安全撤离后入账。";
                }
                else
                {
                    var t = ships[id - 1000]; t.searched = true; s.loot += t.cargo; s.hasTreasure |= t.treasure;
                    message = "搜得 " + t.cargo + " 黄金，货船已放行。";
                }
                s.pickupClock = 0; s.pickupId = -1;
            }
        }
        public int Unclaimed { get { return chests.Where(c => !c.collected).Sum(c => c.gold) + ships.Where(s => s.Active && s.surrendered).Sum(s => s.cargo); } }
        public bool Defeated { get { return ships.Where(s => !s.enemy).All(s => !s.Active); } }
        public bool Clear { get { return ships.Where(s => s.enemy).All(s => !s.Fighting); } }
        public bool HasCollectibleLoot
        {
            get { return chests.Any(c => !c.collected)
                || ships.Any(s => s.Active && s.surrendered && s.data.type == 4); }
        }
        public bool CanCollectAllLoot
        {
            get { return Clear && !Defeated && !Settled && HasCollectibleLoot
                && ships.Any(s => !s.enemy && s.Fighting); }
        }
        public bool CollectAllLoot()
        {
            if (!CanCollectAllLoot) return false;
            // Rewards remain aboard a real survivor until normal settlement.
            // Use list order so an identical battle always chooses the same carrier.
            var carrier = ships.First(s => !s.enemy && s.Fighting);
            int recoveredGold = 0;
            bool recoveredTreasure = false;
            foreach (var chest in chests)
            {
                if (chest.collected) continue;
                recoveredGold += chest.gold;
                recoveredTreasure |= chest.treasure;
                chest.collected = true;
            }
            foreach (var cargoShip in ships)
            {
                if (!cargoShip.Active || !cargoShip.surrendered || cargoShip.data.type != 4) continue;
                recoveredGold += cargoShip.cargo;
                recoveredTreasure |= cargoShip.treasure;
                cargoShip.searched = true;
            }
            carrier.loot += recoveredGold;
            carrier.hasTreasure |= recoveredTreasure;
            foreach (var ship in ships) { ship.pickupClock = 0; ship.pickupId = -1; }
            message = "战后搜刮完成：拾取 " + recoveredGold + " 金币" + (recoveredTreasure ? "和皇家珍宝" : "")
                + "，由" + carrier.data.name + "携带。安全撤离后入账。";
            return true;
        }
        public int HeldGold { get { return ships.Where(s => !s.enemy && !s.sunk).Sum(s => s.loot); } }
        public bool Victory { get { return boss && flagshipSunk && ships.Any(s => !s.enemy && !s.sunk && s.hasTreasure)
            &&ships.Where(s=>s.enemy&&s.data.type==4).All(s=>!s.escaped&&(s.sunk||s.surrendered||s.searched)); } }
        public bool CanLeave { get { return Clear || (RetreatUnlocked && ships.Where(s => !s.enemy && s.Active).All(s => s.Center.x < 6)); } }
        public bool Settle(Campaign c)
        {
            if (Settled || Defeated || !CanLeave) return false;
            c.gold += HeldGold; c.earned += HeldGold; c.raids++; c.won |= Victory;
            c.fleet = ships.Where(s => !s.enemy && !s.sunk).Select(s => s.data.Copy()).ToList(); Settled = true; return true;
        }
        static int CampaignLoss(int gold, int percent)
        {
            // Integer arithmetic keeps the ceiling exact, including very large purses.
            return (int)(((long)Math.Max(0, gold) * percent + 99) / 100);
        }
        public int RetreatCost(Campaign campaign) { return CampaignLoss(campaign == null ? 0 : campaign.gold, 20); }
        public int DefeatCost(Campaign campaign) { return CampaignLoss(campaign == null ? 0 : campaign.gold, 30); }
        void AbandonCarriedLoot()
        {
            foreach (var ship in ships)
            {
                ship.loot = 0; ship.hasTreasure = false;
                ship.pickupClock = 0; ship.pickupId = -1;
            }
        }
        public bool Retreat(Campaign campaign)
        {
            if (campaign == null || !CanRetreat) return false;
            int cost = RetreatCost(campaign);
            campaign.gold = Math.Max(0, campaign.gold - cost);
            campaign.fleet = ships.Where(s => !s.enemy && !s.sunk).Select(s => s.data.Copy()).ToList();
            campaign.retreats++;
            AbandonCarriedLoot(); Settled = true;
            message = "紧急撤退：损失 " + cost + " 金币，放弃全部战利品；存活舰船带着战损返回出发港。";
            return true;
        }
        public bool ResolveDefeat(Campaign campaign)
        {
            if (campaign == null || Settled || !Defeated) return false;
            int cost = DefeatCost(campaign);
            campaign.gold = Math.Max(0, campaign.gold - cost);
            var recovery = new Vessel(0);
            for (int part = 0; part < recovery.hp.Length; part++) recovery.hp[part] = Rules.Health[0] * .5f;
            campaign.fleet = new List<Vessel> { recovery };
            campaign.defeats++;
            AbandonCarriedLoot(); Settled = true;
            message = "舰队覆没：损失 " + cost + " 金币；获赠一艘半损游骑兵，在出发港重新整备。";
            return true;
        }
        public void Attack(int index, int target)
        {
            if (!ships[index].Fighting || !ships[target].Fighting || ships[index].enemy == ships[target].enemy) return;
            ships[index].ClearNavigationGoal(); ships[index].tacticalCommitUntil = 0; ships[index].nextStationReview = 0;
            ships[index].targetId = target; ships[index].aiClock = 0;
        }
        public bool Navigate(int index, Vector2Int dest, int finalHeading = -1)
        {
            var s = ships[index]; if(!s.Fighting)return false; s.targetId = -1; s.stopping = false;
            if (s.moving) { s.status = "驶向航点"; } // Replanning starts at the already reserved next cell.
            var path = FindPath(index, dest, finalHeading);
            if (path == null) { s.ClearNavigationGoal(); s.path.Clear(); s.status = "航路受阻"; return false; }
            s.SetNavigationGoal(dest, finalHeading);
            s.path = new Queue<Vector2Int>(path); s.status = finalHeading<0?"驶向航点":"驶向航点 · 调整侧舷朝向"; return true;
        }
        public bool ApproachLoot(int index, Vector2 point)
        {
            var s = ships[index]; var goals = new List<Tuple<Vector2Int, int>>();
            for (int dir = 0; dir < 4; dir++) for (int dx = -2; dx <= 2; dx++) for (int dy = -2; dy <= 2; dy++)
            {
                Vector2 headOffset = (Vector2)Rules.Dirs[dir] * (s.data.hp.Length - 1) * .5f;
                Vector2Int head = Vector2Int.RoundToInt(point + new Vector2(dx, dy) + headOffset);
                // Even-length ships have half-cell centers; validate the actual center after grid rounding.
                if (Vector2.Distance((Vector2)head - headOffset, point) <= 2.05f) goals.Add(Tuple.Create(head, dir));
            }
            foreach (var g in goals.OrderBy(g => Vector2Int.Distance(s.cells[0], g.Item1)))
            {
                var path = FindPath(index, g.Item1, g.Item2);
                if (path == null) continue;
                s.targetId = -1; s.SetNavigationGoal(g.Item1,g.Item2); s.path = new Queue<Vector2Int>(path); s.stopping = false; s.status = "靠近搜取"; return true;
            }
            return false;
        }
        void Decide(int index)
        {
            var s = ships[index];
            if (s.data.type == 4)
            {
                DecideCargo(index); return;
            }
            if(s.navigationBlockedSince>=0 && time<s.navigationRetryAt+.2f)return;
            if ((s.enemy || (fleetExercise && s.targetId >= 0))
                && (s.targetId < 0 || !ships[s.targetId].Fighting))
            {
                s.targetId = NearestOpponent(s);
            }
            if (s.enemy)
            {
                var ward = EscortWard(index);
                if (ward != null && Vector2.Distance(s.Center, ward.Center) > 15 && !s.Turning)
                {
                    int rememberedTarget = s.targetId;
                    Vector2Int follow = Vector2Int.RoundToInt(ward.Center) + new Vector2Int(-5, (index % 2 == 0 ? -1 : 1) * 4);
                    if (!s.hasNavigationGoal || Vector2Int.Distance(s.navigationGoal,follow)>4 || s.path.Count==0)
                        Navigate(index, follow);
                    s.targetId = rememberedTarget; s.status = "回防 " + ward.data.name; return;
                }
            }
            if (s.targetId < 0) return;
            if (!ships[s.targetId].Fighting) { s.targetId = -1; s.ClearNavigationGoal(); s.path.Clear(); return; }
            var t = ships[s.targetId];
            if (s.Turning) return;
            float currentFire = FiringWeight(s,t), fullFire = TotalCannonWeight(s);
            if (currentFire > 0 && (currentFire >= fullFire*.72f || (s.path.Count==0 && !s.moving && time < s.tacticalCommitUntil)))
            { s.ClearNavigationGoal(); s.path.Clear(); s.status = "侧舷交火"; return; }
            // Commit to a useful manoeuvre instead of changing its endpoint every AI tick.
            if (s.path.Count>0 && time<s.tacticalCommitUntil) return;
            if (currentFire>0 && time<s.nextStationReview)
            { s.ClearNavigationGoal(); s.path.Clear(); s.status="部分火炮交火 · 等待调整窗口"; return; }
            if (currentFire>0) s.nextStationReview=time+3f;
            if (OperationalRange(s) == 0) { s.ClearNavigationGoal(); s.path.Clear(); s.status = "全部火炮已损毁"; return; }
            var candidates = new List<Tuple<Vector2Int, int>>();
            Vector2 predicted = t.cells[0] + t.Velocity * 2;
            int range = OperationalRange(s);
            // Leave sea room for readable broadsides instead of steering every ship
            // into the old four-cell brawl. Damaged heavy ships fall back to light range.
            float preferredSeparation = Mathf.Min(range - 1, range > 8 ? 8 : 6);
            var friendlyDestinations = new List<Vector2>();
            foreach (var friend in ships)
            {
                if (friend == s || !friend.Fighting || friend.enemy != s.enemy) continue;
                Vector2 center = friend.Center;
                if (friend.path.Count > 0)
                {
                    // Planned locations matter as well: otherwise several attackers
                    // choose the same currently empty broadside station.
                    Vector2Int[] route = friend.path.ToArray();
                    int finalDir = friend.heading;
                    if (route.Length > 1)
                    {
                        int candidateDir = Array.IndexOf(Rules.Dirs, route[route.Length - 1] - route[route.Length - 2]);
                        if (candidateDir >= 0) finalDir = candidateDir;
                    }
                    center = (Vector2)route[route.Length - 1] - (Vector2)Rules.Dirs[finalDir] * (friend.cells.Count - 1) * .5f;
                }
                friendlyDestinations.Add(center);
            }
            foreach (int heading in new[] { t.heading, (t.heading + 2) % 4 })
            {
                var perpendicular = Rules.Dirs[(heading + 1) % 4];
                for (int distance = 2; distance < range; distance++)
                    foreach (int side in new[] { -1, 1 })
                        candidates.Add(Tuple.Create(Vector2Int.RoundToInt(predicted) + perpendicular * distance * side, heading));
            }
            var stationFire = new Dictionary<Tuple<Vector2Int,int>,float>();
            foreach(var candidate in candidates)
                stationFire[candidate]=FiringWeightAt(s,t,candidate.Item1,candidate.Item2,t.Velocity*2);
            candidates = candidates.Where(v=>stationFire[v]>0 && (currentFire<=0 || stationFire[v]>=currentFire+fullFire*.18f)).OrderBy(v =>
            {
                Vector2 center = (Vector2)v.Item1 - (Vector2)Rules.Dirs[v.Item2] * (s.cells.Count - 1) * .5f;
                float crowding = 0;
                foreach (var friend in friendlyDestinations)
                    crowding += Mathf.Max(0, 5 - Vector2.Distance(center, friend)) * 1.5f;
                return Vector2Int.Distance(s.cells[0], v.Item1)
                    + Mathf.Abs(Vector2.Distance(v.Item1, predicted) - preferredSeparation) * 3
                    + (s.heading == v.Item2 ? 0 : currentFire>0?7:3) + crowding
                    - stationFire[v]/Mathf.Max(.01f,fullFire)*18;
            }).ToList();
            foreach (var dest in candidates.Take(12))
            {
                if (!Inside(dest.Item1)) continue;
                var path = FindPath(index, dest.Item1, dest.Item2);
                if (path != null) { s.ClearNavigationGoal(); s.path = new Queue<Vector2Int>(path); s.stopping = false;
                    s.tacticalCommitUntil=time+3f; s.status = currentFire>0?"调整整舷火力位置":"争取侧舷位置"; break; }
            }
            if(currentFire>0 && s.path.Count==0)s.status="侧舷交火";
        }
        int NearestOpponent(Ship ship)
        {
            int found = -1; float distance = float.MaxValue;
            for (int i = 0; i < ships.Count; i++)
                if (ships[i].Fighting && ships[i].enemy != ship.enemy)
                { float d = Vector2.Distance(ship.Center, ships[i].Center); if (d < distance) { distance = d; found = i; } }
            return found;
        }
        static bool Inside(Vector2Int p) { return p.x >= 1 && p.y >= 1 && p.x < Width - 1 && p.y < Height - 1; }
        bool Occupied(int index, Vector2Int p)
        {
            if (IsShoal(p)) return true;
            for (int i = 0; i < ships.Count; i++) if (i != index && ships[i].Active)
            {
                if (ships[i].cells.Contains(p) || (ships[i].moving && ships[i].nextCells.Contains(p))) return true;
            }
            return false;
        }
        void Move(int index, float dt)
        {
            var s = ships[index];
            if (!s.moving && s.path.Count > 0)
            {
                var next = s.path.Peek(); var d = next - s.cells[0]; int dir = Array.IndexOf(Rules.Dirs, d);
                if (dir < 0 || !Inside(next) || s.cells.Take(s.cells.Count - 1).Contains(next))
                { s.ClearNavigationGoal(); s.path.Clear(); s.status = "航路无效，请重新下令"; return; }
                if (Occupied(index,next)) { WaitForNavigation(index); return; }
                s.navigationBlockedSince=-1; s.navigationFailedReplans=0;
                if (dir != s.heading && s.turnLeft > 0) { s.path.Clear(); return; }
                if (dir != s.heading) s.turnLeft = s.cells.Count - 1;
                s.heading = dir; s.nextCells = new List<Vector2Int> { next }; s.nextCells.AddRange(s.cells.Take(s.cells.Count - 1));
                s.path.Dequeue(); s.moving = true; s.progress = 0;
            }
            if (!s.moving) return;
            s.progress += dt * s.Speed;
            if (s.progress >= 1)
            {
                s.cells = s.nextCells; s.progress = 0; s.moving = false; if (s.turnLeft > 0) s.turnLeft--;
                if (s.stopping) { s.path.Clear(); s.stopping = false; }
                if(s.path.Count==0&&!s.Turning)s.ClearNavigationGoal();
            }
        }
        class Node
        {
            public Vector2Int[] body;
            public int dir, straight, cost, order;
            public float score;
            public Node parent;
        }
        public void PreviewOrders()
        {
            // Plan the real orders without advancing the simulation or firing.
            for(int i=0;i<ships.Count;i++)if(ships[i].Fighting&&ships[i].targetId>=0)
            {Decide(i);ships[i].aiClock=.45f;}
        }
        // Stable A* priority queue: equal scores keep the original insertion order.
        // This preserves route choice while avoiding a scan of the whole frontier.
        class PathFrontier
        {
            readonly List<Node> heap = new List<Node>();
            int nextOrder;
            public int Count { get { return heap.Count; } }
            static bool Before(Node a, Node b)
            { return a.score < b.score || (a.score == b.score && a.order < b.order); }
            public void Add(Node node)
            {
                node.order = nextOrder++;
                int at = heap.Count; heap.Add(node);
                while (at > 0)
                {
                    int parent = (at - 1) / 2;
                    if (!Before(node, heap[parent])) break;
                    heap[at] = heap[parent]; at = parent;
                }
                heap[at] = node;
            }
            public Node Pop()
            {
                Node result = heap[0], tail = heap[heap.Count - 1];
                heap.RemoveAt(heap.Count - 1);
                if (heap.Count == 0) return result;
                int at = 0;
                while (at * 2 + 1 < heap.Count)
                {
                    int child = at * 2 + 1;
                    if (child + 1 < heap.Count && Before(heap[child + 1], heap[child])) child++;
                    if (!Before(heap[child], tail)) break;
                    heap[at] = heap[child]; at = child;
                }
                heap[at] = tail;
                return result;
            }
        }
        public List<Vector2Int> FindPath(int index, Vector2Int target, int finalHeading = -1)
        {
            var s = ships[index]; if (!Inside(target) || Occupied(index, target)) return null;
            // Ships cannot move during this synchronous search. Reuse one occupancy
            // snapshot instead of rescanning every hull for every expanded node.
            var blocked = (bool[])shoalBlocked.Clone();
            for (int other = 0; other < ships.Count; other++)
            {
                if (other == index || !ships[other].Active) continue;
                var obstacle = ships[other];
                foreach (var cell in obstacle.cells)
                    if (Inside(cell)) blocked[cell.y * Width + cell.x] = true;
                if (obstacle.moving)
                    foreach (var cell in obstacle.nextCells)
                        if (Inside(cell)) blocked[cell.y * Width + cell.x] = true;
            }
            var start = new Node { body = (s.moving ? s.nextCells : s.cells).ToArray(), dir = s.heading, straight = s.turnLeft > 0 ? s.cells.Count - 1 - s.turnLeft : s.cells.Count - 1 };
            var open = new PathFrontier(); open.Add(start);
            var costs = new Dictionary<int, int>();
            int iterations = 0, length = s.cells.Count;
            while (open.Count > 0 && iterations++ < 6500)
            {
                var n = open.Pop();
                if (n.body[0] == target && (finalHeading < 0 || n.dir == finalHeading) && n.straight >= length - 1)
                {
                    var result = new List<Vector2Int>(); while (n.parent != null) { result.Add(n.body[0]); n = n.parent; }
                    result.Reverse(); return result;
                }
                for (int choice = 0; choice < 3; choice++)
                {
                    int dir = (n.dir + (choice == 0 ? 0 : choice == 1 ? 1 : 3)) % 4;
                    if (dir != n.dir && n.straight < length - 1) continue;
                    Vector2Int p = n.body[0] + Rules.Dirs[dir];
                    if (!Inside(p) || blocked[p.y * Width + p.x]) continue;
                    bool ownBody = false;
                    for (int part = 0; part < length - 1; part++)
                        if (n.body[part] == p) { ownBody = true; break; }
                    if (ownBody) continue;
                    int straight = dir == n.dir ? Mathf.Min(length - 1, n.straight + 1) : 1;
                    int cost = n.cost + (dir != n.dir || n.straight < length - 1 ? 2 : 1);
                    int key = ((p.y * Width + p.x) * 4 + dir) * length + straight;
                    int seen; if (costs.TryGetValue(key, out seen) && seen <= cost) continue; costs[key] = cost;
                    var body = new Vector2Int[length]; body[0] = p; Array.Copy(n.body, 0, body, 1, length - 1);
                    open.Add(new Node { body = body, dir = dir, straight = straight, cost = cost, parent = n,
                        score = cost + Mathf.Abs(p.x - target.x) + Mathf.Abs(p.y - target.y) + (finalHeading >= 0 && dir != finalHeading ? 1 : 0) });
                }
            }
            return null;
        }
    }
}
