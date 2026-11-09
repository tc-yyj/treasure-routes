# V2 海战规则移植说明

> 下文记录P0.3的V2移植依据。P0.4已按作者新要求将矩形射界替换为各炮位左右舷90°扇形，距离从插值后的炮位量起；开火、AI和范围显示同步更新。装填、弹道、伤害与距离命中率继续沿用V2。当前规则以代码及README为准。

本轮以用户原作《馨安特卫普》V2 第八阶段 B 的海战代码为依据，替换《珍宝航线》P0.2 的简化炮战。保留本项目的舰队、货船投降、金币箱和返港结算；去除船员条件、船员数量限制、船员忙碌锁、船员技能以及航速档位对命中的影响。

原作工程：`作品集/05_unitydemo 馨安特卫普/开发/殖民地_V2_第八阶段B_收尾性能与建造优化_完整工程_2026-09-08/殖民地_V2_第八阶段B_收尾性能与建造优化_完整工程`。

## 移入的规则及出处

| 内容 | 原作位置 | 本轮落点 |
|---|---|---|
| 轻炮 18 伤害、8 格射程、3 秒装填 | `Assets/StreamingAssets/V2Defs/Weapons.xml:35` | `V2NavalCombat.CannonDamage / CannonRange / CannonReloadSeconds` |
| 重炮 30 伤害、11 格射程、5.5 秒装填 | `Weapons.xml:45` | 同上；不能误用 `ShipWeaponSystem` 内 5/7 格的旧回退值 |
| 船首和船尾轻炮，中舱重炮 | `ShipClassPreset.Configure:128` | `HasCannon / IsHeavyCannon` |
| 每舱左右舷分别装填，损毁炮位失效 | `ShipCombatTypes.ShipCompartment:74` | `Ship.cannonLoads`、`TickCannonReloads` |
| 指定目标优先，否则选择射界内最近敌船 | `ShipWeaponSystem.GetTargetForSide:149` | `TargetForSide` |
| 矩形侧舷射界，以船首为基准 | `ShipWeaponSystem.IsTargetInBroadside:477` | `CanShoot`：横向 1 至武器射程，纵向偏差不超过船长（最少 2 格） |
| 重炮优先、每炮相隔 0.08 秒；全部待发炮立即进入装填 | `ShipWeaponSystem.FireBroadside:236` | `Fire`、`pendingCannons`；暂停时重复按键不会重复排炮 |
| 最近未毁舱瞄准、炮口向舷侧偏移 0.42 格、炮弹速度 12 | `ShipWeaponSystem.FireCannonDelayed:285`、`ChooseAimCell:417` | `LaunchCannon` |
| 固定落点，不追踪目标，不沿途射线碰撞 | `ShipProjectile.Initialize:18`、`Update:71`、`ResolveImpact:88` | `TickV2Combat`、`ResolveV2Impact`；飞行终点按当时舰船占据格判定 |
| 四档距离命中率，未通过命中骰时落水，不造成伤害 | `WeaponDef.GetAccuracyAtDistance:105`、`CombatAccuracyUtility.Calculate:39`、`Weapons.xml` | `DistanceHitChance`；轻 .82/.78/.65/.48，重 .72/.68/.55/.38，距离界限为射程的 .15/.45/.75 |
| 失误弹散布至少为目标船长×.55+.8 格 | `ShipWeaponSystem.FireCannonDelayed:348` | `LaunchCannon` |
| 转向中禁止新发齐射，装填照常推进 | `ShipWeaponSystem.CanFireCommon:546`、`Update:67` | `Fire` 与 `TickCannonReloads` |
| 炮口、炮烟、船体命中和落水分开表现 | `ShipWeaponSystem.CreateMuzzleEffects:644`、`ShipProjectile.ResolveImpact:88` | `NavalEffect`；炮口 .16 秒、烟 .65 秒、命中 .75 秒、落水 .8 秒 |
| AI 争取与目标平行的侧舷位置、偏好 4 格距离 | `EnemyShipAI.TryChooseAttackCell:182` | `Battle.Decide`，用本项目完整船体寻路抵达 |

原作直接使用 Unity 场景组件、格子地图和武器数据库；本项目将相同算法适配到现有模型。屏幕坐标 Y 向下，因此左右舷向量进行了坐标转换。

## 保留本项目已经确认的规则

- 货船全船仅一门轻炮，左右开火共用一次装填；不因此新增第二门炮。
- 每种船只有一种常规航速，转向为其一半，不引入船员、加减速档位或损毁减速。
- 投降货船不再承受伤害；同一轮所有弹着处理完毕后再判断投降。
- 每条敌船沉没只生成一个箱子，每舱 20 金币；不自动拾取。

## 同步修复的旧原型问题

1. 旧 AI 认为距离 13 格已可交火，但轻炮实际要求不超过 12 格，两艘轻船会停住却不开炮。现在停船与武器使用同一套实际炮位射界。
2. 旧 AI 不识别友舰阻挡，而开火又被友舰射线阻挡，可无动作停船。本轮恢复 V2 的固定弹着格判断，不保留这套互相冲突的阻挡逻辑。
3. 旧“停船”清空弯船路径后，剩余转向步数永远无法结束，导致永久禁火。现在完成船体拉直再停下。
4. 原型以前一次画出所有炮弹、用一种圆点表示命中与开火、整舷装填 6 至 9 秒且轻重伤害仅 10/18。本轮恢复 V2 逐炮节奏与轻重炮数值。

## 与美术和验证层的接口

- `Battle.Fire(index, side)`，side 0=左舷，1=右舷。
- `CannonRange`、`CannonDamage`、`CannonReloadSeconds`、`CannonReloadRemaining`、`HasCannon`、`IsHeavyCannon`、`OperationalRange` 供界面直接读取。
- `ShotStatus(index, side)` 返回转向禁火、超射程、射界不符、装填或可发炮数，避免按键无反馈。
- `Shot` 包含 origin、aim、pos、direction、age、duration、heavy、sourcePart。`shotEvents` 按实际发出的每门炮递增。
- `Battle.effects` 包含 `NavalEffect`，kind 为 Muzzle/Smoke/HullHit/Splash/Debris/Sinking，及 position、direction、age、duration、side。
- `Ship.sunkAt` 在沉没时记录战斗时间，供原作 3.4 秒沉船残骸显示使用。

命中随机数使用固定种子以便重现同一组测试。该说明是移植依据，不替代运行验证结果。
