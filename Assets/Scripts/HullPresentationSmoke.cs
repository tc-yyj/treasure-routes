using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace TreasureRoutes
{
    public partial class TreasureGame
    {
        readonly List<string> hullSmokeReport = new List<string>();
        string hullSmokeFolder;

        void HullSmokeCheck(bool condition, string description)
        {
            if (condition) { hullSmokeReport.Add("PASS: " + description); return; }
            string failure = "FAIL: " + description;
            File.WriteAllText(Path.Combine(hullSmokeFolder, "hull-smoke.txt"),
                string.Join("\n", hullSmokeReport) + "\n" + failure);
            throw new Exception("HULL PRESENTATION SMOKE " + failure);
        }

        IEnumerator HullSmokeCapture(string filename)
        {
            yield return null;
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(hullSmokeFolder, filename));
            yield return null;
            yield return new WaitForEndOfFrame();
            hullSmokeReport.Add("CAPTURE: " + filename);
        }

        Ship HullSmokeShip(int type, int x, int y, int heading, string name = null)
        {
            return new Ship(new Vessel(type, name), false, new Vector2Int(x, y), heading)
            { autoFire = false, aiClock = 100000, targetId = -1 };
        }

        void HullSmokeScene(float scale, Vector2 center, string caption, params Ship[] ships)
        {
            // Each sheet is a fresh practice battle, so hull animation state cannot
            // inherit damage or interpolation from the preceding arrangement.
            battle = new Battle(new List<Vessel>(), new Encounter { title = caption, gold = 0, escorts = new int[0] });
            battle.ships.Clear(); battle.ships.AddRange(ships); battle.fleetExercise = false;
            campaign.fleet = ships.Where(ship => !ship.enemy).Select(ship => ship.data.Copy()).ToList();
            encounter = new Encounter { title = caption, gold = 0, escorts = new int[0] };
            navalLab = true; mode = "battle"; overlay = ""; paused = true; sailing = -1;
            selected = new List<int> { 0 }; selectedFleet = 0; inspectedShip = -1;
            zoom = scale; viewCenter = center; showRange = false;
            ordering = dragging = panning = false; oldShots = oldHits = oldSinks = 0;
            battle.message = caption;
        }

        Ship HullSmokeTurnPose(int type, int x, int y, int turnHeading, int step, string name = null, Vessel vessel = null)
        {
            // Sample each real navigation order in its own arena. Combining the
            // frozen ships afterwards changes neither their cells nor interpolation.
            var arena = new Battle(new List<Vessel>(), new Encounter { gold = 0, escorts = new int[0] });
            var ship = new Ship(vessel ?? new Vessel(type, name), false, new Vector2Int(x, y), 0)
                { autoFire = false, aiClock = 100000, targetId = -1 };
            arena.ships.Clear(); arena.ships.Add(ship);
            Vector2Int direction = Rules.Dirs[turnHeading];
            HullSmokeCheck(arena.Navigate(0, new Vector2Int(x, y) + direction * 9, turnHeading),
                "turn sheet accepts real navigation: " + ship.data.name + ", heading " + turnHeading + ", step " + step);
            bool sampled = false;
            for (int tick = 0; tick < 4000; tick++)
            {
                arena.Tick(.01f);
                Vector2Int displacement = ship.cells[0] - new Vector2Int(x, y);
                int travelled = displacement.x * direction.x + displacement.y * direction.y;
                if (ship.moving && ship.heading == turnHeading && travelled == step - 1
                    && ship.progress >= .49f && ship.progress <= .52f)
                { sampled = true; break; }
            }
            bool bent = false;
            for (int part = 0; part < ship.cells.Count - 2; part++)
            {
                Vector2 front = ship.Position(part) - ship.Position(part + 1);
                Vector2 back = ship.Position(part + 1) - ship.Position(part + 2);
                bent |= Mathf.Abs(front.x * back.y - front.y * back.x) > .01f;
            }
            // A two-compartment hull is diagonal in step one and fully aligned
            // during step two; longer hulls must still show an actual bent pose.
            bool expectedPose = ship.cells.Count > 2 ? bent && ship.Turning
                : step == 1 ? ship.Turning && Mathf.Abs(ship.Position(0).x - ship.Position(1).x) > .1f
                    && Mathf.Abs(ship.Position(0).y - ship.Position(1).y) > .1f : !ship.Turning;
            HullSmokeCheck(sampled && expectedPose && !ship.enemy && !ship.autoFire
                && arena.shotEvents == 0 && !ship.surrendered && !ship.sunk,
                "real half-step turn has expected compartment pose without combat: " + ship.data.name
                + ", heading " + turnHeading + ", step " + step + ", progress " + ship.progress.ToString("F3"));
            return ship;
        }

        Ship[] HullSmokeTurnSheet(int heading, int step)
        {
            return new[] {
                HullSmokeTurnPose(0,44,29,heading,step),
                HullSmokeTurnPose(1,51,29,heading,step),
                HullSmokeTurnPose(2,58,29,heading,step),
                HullSmokeTurnPose(3,46,35,heading,step),
                HullSmokeTurnPose(4,56,35,heading,step)
            };
        }

        void HullSmokeDamageJoinScene(int type, bool pioneer, string title)
        {
            Func<string, Vessel> vessel = name => {
                var data = pioneer ? Vessel.CreatePioneer() : new Vessel(type);
                data.name = name;
                return data;
            };
            Func<int, int, string, Ship> straight = (x, y, name) =>
                new Ship(vessel(name), false, new Vector2Int(x, y), 0)
                { autoFire = false, aiClock = 100000, targetId = -1 };
            var samples = new[] {
                straight(46,30,"完好"), straight(54,30,"仅船首受损"),
                straight(46,34,type==0?"仅尾舱受损":"仅中舱受损"),
                HullSmokeTurnPose(type,54,34,3,1,vessel:vessel("单舱失效 · 转弯"))
            };
            HullSmokeScene(4f, new Vector2(48, 32), title
                + " · 左上完好 / 右上船首受损 / 左下单舱受损 / 右下单舱失效转弯；四倍近景", samples);
            int middle = type == 0 ? 1 : samples[0].cells.Count / 2;
            battle.Damage(samples[1], 0, samples[1].data.MaxCompartmentHealth * .45f);
            battle.Damage(samples[2], middle, samples[2].data.MaxCompartmentHealth * .45f);
            battle.Damage(samples[3], middle, 999);
            // These sheets inspect the permanent atlas joins. Remove only the
            // fixture's impact/debris effects so a paused flash cannot hide them.
            battle.flashes.Clear(); battle.effects.Clear();
            selected = new List<int> { 3 }; selectedFleet = 3;
            bool exactDamage = true;
            for (int index = 0; index < samples.Length; index++)
                for (int part = 0; part < samples[index].cells.Count; part++)
                {
                    int expected = index == 1 && part == 0 || index == 2 && part == middle ? 1
                        : index == 3 && part == middle ? 2 : 0;
                    exactDamage &= NavalArt.HullDamageState(samples[index].data, part) == expected;
                }
            HullSmokeCheck(exactDamage && samples.All(ship => !ship.sunk && !ship.enemy && !ship.autoFire)
                && samples[3].moving && samples[3].Turning && paused && battle.time == 0 && battle.shotEvents == 0,
                title + ": four close-up fixtures isolate each damage boundary, retain a real turning pose and expose it in the inspection panel without impact effects");
        }

        IEnumerator HullPresentationSmoke(string folder)
        {
            hullSmokeFolder = Path.GetFullPath(folder);
            Directory.CreateDirectory(hullSmokeFolder);
            hullSmokeReport.Clear();
            smoke = true; campaignSmoke = false;
            StartNavalLab(5); paused = true;

            foreach (string part in new[] { "Bow", "Middle", "Stern" })
                foreach (string state in new[] { "Intact", "Damaged", "Destroyed" })
                {
                    string resource = "Ships/Ship_" + part + "_" + state;
                    Texture2D texture = Resources.Load<Texture2D>(resource);
                    HullSmokeCheck(texture != null && texture.width == 410 && texture.height == 426,
                        resource + " runtime size " + (texture == null ? "missing" : texture.width + " × " + texture.height)
                        + "; matches the 410 × 426 source canvas");
                }
            var merchantAtlas=Resources.Load<Texture2D>("Ships/Merchant_Atlas_P011");
            HullSmokeCheck(merchantAtlas!=null&&merchantAtlas.width==1536&&merchantAtlas.height==1024,
                "independent merchant atlas retains its authored 1536 × 1024 dimensions");

            // All five hull classes share their normal northward orientation and
            // bow line, making compartment joins easy to compare at the same scale.
            var specimens = new[] {
                HullSmokeShip(0,36,29,3), HullSmokeShip(1,42,29,3),
                HullSmokeShip(2,48,29,3), HullSmokeShip(3,54,29,3), HullSmokeShip(4,60,29,3)
            };
            HullSmokeScene(2.1f, new Vector2(48, 31), "五船型外观 · 游骑兵 / 近卫 / 具装 / 帝王 / 运金货船", specimens);
            HullSmokeCheck(specimens.All(ship => ship.data.hp.All(hp => hp == Rules.Health[ship.data.type])),
                "healthy comparison begins with intact compartments on every ship class");
            yield return HullSmokeCapture("01-five-hull-types-intact.png");

            foreach (var specimen in specimens)
            {
                battle.Damage(specimen, 0, Rules.Health[specimen.data.type] * .58f);
                int brokenPart = specimen.cells.Count >= 4 ? 1 : specimen.cells.Count - 1;
                battle.Damage(specimen, brokenPart, 999);
            }
            battle.message = "五船型受损对照 · 受损船首与破裂舱段";
            // Deliberately remain paused: a real health change must show on the
            // next rendered frame, without needing hidden crossfade time to pass.
            HullSmokeCheck(specimens.All(ship => !ship.sunk && ship.data.hp.Any(hp => hp == 0)
                &&NavalArt.HullDamageState(ship.data,0)==1) && battle.shotEvents == 0 && battle.time==0,
                "paused damage immediately changes art on every hull with no simulation-time advance or cannon interference");
            yield return HullSmokeCapture("02-five-hull-types-damaged.png");

            HullSmokeScene(2.4f, new Vector2(48, 31.5f), "近卫四方向对照 · 船首朝东 / 南 / 西 / 北",
                HullSmokeShip(1,42,27,0,"近卫 · 向东"), HullSmokeShip(1,54,29,1,"近卫 · 向南"),
                HullSmokeShip(1,42,36,2,"近卫 · 向西"), HullSmokeShip(1,54,34,3,"近卫 · 向北"));
            yield return HullSmokeCapture("03-guard-four-headings.png");

            var turningShip = HullSmokeShip(3, 48, 32, 0);
            HullSmokeScene(3.2f, new Vector2(47, 31.5f), "帝王转向中 · 90°转弯与船体衔接", turningShip);
            yield return null;
            yield return new WaitForEndOfFrame();
            HullSmokeCheck(battle.Navigate(0, new Vector2Int(48, 24), 3),
                "turning presentation uses the actual navigation order");
            int turnSteps = 0;
            while (turnSteps++ < 400)
            {
                battle.Tick(.05f);
                if (turningShip.Turning && turningShip.moving && turningShip.cells[0].y < 32
                    && turningShip.progress >= .45f && turningShip.progress <= .65f) break;
                if (turnSteps % 5 == 0) yield return null;
            }
            HullSmokeCheck(turningShip.Turning && turningShip.moving && turningShip.heading == 3
                && turningShip.cells[0].y < 32 && battle.shotEvents == 0,
                "turning capture pauses a real bent five-compartment hull midway through its second northbound step");
            hullSmokeReport.Add("TURN STATE: time=" + battle.time.ToString("F2") + " progress="
                + turningShip.progress.ToString("F2") + " remaining turn steps=" + turningShip.turnLeft);
            yield return HullSmokeCapture("04-emperor-mid-turn.png");

            HullSmokeScene(3.6f, new Vector2(48, 32), "竖直近卫 · 3.6 倍近景",
                HullSmokeShip(1,48,31,3));
            yield return HullSmokeCapture("05-vertical-guard-closeup.png");

            StartNavalLab(5); paused = true; showRange = true;
            foreach (var ship in battle.ships) { ship.autoFire = false; ship.aiClock = 100000; }
            battle.message = "普通 5 对 5 十字阵 · 双方相向遭遇，船体外观总览";
            yield return HullSmokeCapture("06-normal-five-versus-five.png");

            var merchants=new[]{HullSmokeShip(4,42,30,3,"商船 · 完好"),HullSmokeShip(4,48,30,3,"商船 · 受损"),HullSmokeShip(4,54,30,3,"商船 · 破裂")};
            HullSmokeScene(3.1f,new Vector2(48,31),"独立商船贴图 · 完好 / 受损 / 破裂；同一船体轮廓与中舱炮位",merchants);
            for(int part=0;part<3;part++)
            {
                battle.Damage(merchants[1],part,merchants[1].data.MaxCompartmentHealth*.55f);
                battle.Damage(merchants[2],part,999);
            }
            // Cargo can surrender after two breaks. The all-destroyed specimen is
            // an explicitly labelled visual fixture, not a completed encounter.
            if(!merchants[2].sunk)for(int part=0;part<3;part++)merchants[2].data.hp[part]=0;
            HullSmokeCheck(battle.time==0&&merchants[1].data.hp.All(hp=>hp>0)
                &&Enumerable.Range(0,3).All(part=>NavalArt.HullDamageState(merchants[2].data,part)==2),
                "merchant state sheet selects all three source frames while paused; destroyed specimen is a visual-only fixture");
            yield return HullSmokeCapture("07-merchant-independent-atlas.png");

            var commanders=new[]{HullSmokeShip(3,42,32,0,"帝王 · 基础航速"),HullSmokeShip(3,48,32,0,"帝王 · 紫色航速"),HullSmokeShip(3,54,32,0,"帝王 · 金色航速")};
            commanders[1].data.captainId="drake";commanders[2].data.captainId="magellan";
            HullSmokeScene(2.5f,new Vector2(47,29.5f),"三倍速转弯 · 基础 / 航速+10% / 航速+15%；真实航线与半速转向",commanders);
            for(int index=0;index<commanders.Length;index++)
                HullSmokeCheck(battle.Navigate(index,new Vector2Int(commanders[index].cells[0].x,23),3),
                    "speed-captain turning sheet accepts actual navigation order "+index);
            for(int frame=0;frame<160;frame++)
            {
                battle.AdvanceRealtime(1f/60,3);
                if(frame%12==0)yield return null;
            }
            HullSmokeCheck(commanders.All(ship=>ship.moving&&ship.Turning)&&battle.shotEvents==0,
                "3x visual sample contains three genuine mid-turn hulls with base, purple and gold captain speeds and no cannon interference");
            battleSpeed=3;
            yield return HullSmokeCapture("08-captain-speeds-mid-turn.png");
            battleSpeed=1;

            HullSmokeScene(3f, new Vector2(50, 32), "五船型左转第一步 · 上排游骑兵 / 近卫 / 具装，下排帝王 / 商船；真实半步姿态",
                HullSmokeTurnSheet(3, 1));
            yield return HullSmokeCapture("09-all-types-left-first-half-step.png");
            HullSmokeScene(3f, new Vector2(50, 32), "五船型左转第二步 · 两舱船已经拉直，其余船体仍在完成转向",
                HullSmokeTurnSheet(3, 2));
            yield return HullSmokeCapture("10-all-types-left-second-half-step.png");
            HullSmokeScene(3f, new Vector2(50, 32), "五船型右转第一步 · 对照左转，检查另一侧船舷与舱段衔接",
                HullSmokeTurnSheet(1, 1));
            yield return HullSmokeCapture("11-all-types-right-first-half-step.png");
            HullSmokeScene(3f, new Vector2(50, 32), "五船型右转第二步 · 实际航线、相同半步进度、暂停检查",
                HullSmokeTurnSheet(1, 2));
            yield return HullSmokeCapture("12-all-types-right-second-half-step.png");

            var mixedMerchants = new[] {
                HullSmokeTurnPose(4,44,32,3,1,"商船 · 左转第一步"),
                HullSmokeTurnPose(4,50,32,3,2,"商船 · 左转第二步"),
                HullSmokeTurnPose(4,56,32,1,2,"商船 · 右转第二步")
            };
            HullSmokeScene(3.5f, new Vector2(49, 32), "商船转弯破损对照 · 完好船首 / 受损中舱 / 破裂船尾；逐舱状态即时匹配", mixedMerchants);
            foreach (var cargo in mixedMerchants)
            {
                battle.Damage(cargo, 1, cargo.data.MaxCompartmentHealth * .55f);
                battle.Damage(cargo, 2, 999);
            }
            HullSmokeCheck(mixedMerchants.All(ship => ship.moving && ship.Turning && !ship.surrendered && !ship.sunk
                && NavalArt.HullDamageState(ship.data, 0) == 0 && NavalArt.HullDamageState(ship.data, 1) == 1
                && NavalArt.HullDamageState(ship.data, 2) == 2) && battle.time == 0 && battle.shotEvents == 0,
                "merchant mixed damage preserves three genuine turn poses with intact/damaged/destroyed compartments and no paused simulation advance");
            yield return HullSmokeCapture("13-merchant-mixed-damage-mid-turn.png");

            var openingStraight = new Ship(Vessel.CreatePioneer(), false, new Vector2Int(44, 32), 0)
                { autoFire = false, aiClock = 100000, targetId = -1 };
            HullSmokeScene(3.5f, new Vector2(49, 32), "开拓号专项对照 · 直航 / 左转第二步 / 右转第二步；使用真实初始船数值",
                openingStraight,
                HullSmokeTurnPose(1,50,32,3,2,vessel:Vessel.CreatePioneer()),
                HullSmokeTurnPose(1,56,32,1,2,vessel:Vessel.CreatePioneer()));
            yield return HullSmokeCapture("14-pioneer-straight-left-right-turn.png");

            HullSmokeDamageJoinScene(0, false, "游骑兵舱段接口");
            yield return HullSmokeCapture("15-ranger-damage-joins-closeup.png");
            HullSmokeDamageJoinScene(1, true, "开拓号舱段接口");
            yield return HullSmokeCapture("16-pioneer-damage-joins-closeup.png");
            HullSmokeDamageJoinScene(3, false, "帝王舱段接口");
            yield return HullSmokeCapture("17-emperor-damage-joins-closeup.png");
            HullSmokeCheck(smoke && navalLab && !campaignSmoke && battle.shotEvents == 0,
                "all visual scenes stay in isolated practice mode with automatic saving and cannon fire disabled");

            File.WriteAllText(Path.Combine(hullSmokeFolder, "hull-smoke.txt"),
                "PASS: seventeen runtime visual comparisons captured. This verifies resource dimensions and capture states; visual quality requires screenshot review.\n"
                + "No gameplay rules, user campaign data or image file contents were edited by this harness.\n\n"
                + string.Join("\n", hullSmokeReport));
            Debug.Log("HULL PRESENTATION RUNTIME SMOKE PASSED");
            yield return new WaitForSecondsRealtime(.75f);
            Application.Quit();
        }
    }
}
