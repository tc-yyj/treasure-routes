using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace TreasureRoutes
{
    public enum NavalEffectKind { Muzzle, Smoke, HullHit, Splash, Debris, Sinking }

    public class NavalEffect
    {
        public NavalEffectKind kind;
        public Vector2 position, direction;
        public float age, duration;
        public int side;
    }

    public partial class Ship
    {
        public float[,] cannonLoads;
        public float sunkAt = -1;
        public int shotsFired, hitsScored;
        public float lastHitTime = -1, lastImpactTime = -1;
        public bool lastImpactHit;
    }

    // Port of Xin Antwerp V2 ShipWeaponSystem / ShipProjectile. See V2_COMBAT_PORT.md.
    // Crew requirements and speed-level accuracy modifiers are intentionally absent.
    public partial class Battle
    {
        public const float CannonDelay = .08f, ProjectileSpeed = 12f;
        public readonly List<NavalEffect> effects = new List<NavalEffect>();
        readonly List<PendingCannon> pendingCannons = new List<PendingCannon>();
        readonly System.Random combatRandom = new System.Random(1601);

        class PendingCannon
        {
            public int source, part, target, side;
            public float delay;
        }

        public bool HasCannon(Ship ship, int part)
        {
            return ship != null && part >= 0 && part < ship.data.hp.Length
                && ship.data.hp[part] > 0 && (ship.data.type != 4 || part == 1);
        }
        public bool IsHeavyCannon(Ship ship, int part)
        { return ship.data.type != 4 && part > 0 && part < ship.data.hp.Length - 1; }
        public int CannonRange(Ship ship, int part) { return ship.data.IsPioneer ? (IsHeavyCannon(ship, part) ? 14 : 12) : (IsHeavyCannon(ship, part) ? 11 : 8); }
        public float CannonDamage(Ship ship, int part) { return (ship.data.IsPioneer ? (IsHeavyCannon(ship, part) ? 45f : 28f) : (IsHeavyCannon(ship, part) ? 30f : 18f)) * ship.data.DamageFactor; }
        public float CannonReloadSeconds(Ship ship, int part) { return (ship.data.IsPioneer && IsHeavyCannon(ship, part) ? 4f : (IsHeavyCannon(ship, part) ? 5.5f : 3f)) * ship.data.ReloadFactor; }
        public float CannonReloadRemaining(Ship ship, int part, int side)
        {
            return HasCannon(ship, part) && side >= 0 && side < 2 ? ship.cannonLoads[part, side] : 0;
        }
        public int OperationalRange(Ship ship)
        {
            int range = 0;
            for (int part = 0; part < ship.data.hp.Length; part++)
                if (HasCannon(ship, part)) range = Mathf.Max(range, CannonRange(ship, part));
            return range;
        }
        public Vector2 BroadsideDirection(Ship ship, int side)
        {
            var forward = Rules.Dirs[ship.heading];
            // The prototype's positive Y points down the screen, unlike V2's world Y.
            return side == 0 ? new Vector2(forward.y, -forward.x) : new Vector2(-forward.y, forward.x);
        }

        // Every cannon owns a 90-degree sector centered on its compartment, with a
        // true radial limit. These geometry rules are also used by the range overlay.
        public static bool SectorContains(Vector2 origin, Vector2 forward, int side, float range, Vector2 target)
        {
            const float epsilon = .0001f;
            if (side < 0 || side > 1 || range <= 0 || forward.sqrMagnitude < epsilon * epsilon) return false;
            forward.Normalize();
            Vector2 delta = target - origin;
            if (delta.sqrMagnitude < epsilon * epsilon || delta.sqrMagnitude > (range + epsilon) * (range + epsilon))
                return false;
            Vector2 broadside = side == 0 ? new Vector2(forward.y, -forward.x) : new Vector2(-forward.y, forward.x);
            float lateral = Vector2.Dot(delta, broadside);
            float longitudinal = Mathf.Abs(Vector2.Dot(delta, forward));
            return lateral >= -epsilon && longitudinal <= lateral + epsilon;
        }

        public Vector2 CannonOrigin(Ship ship, int part) { return ship.Position(part); }

        bool TryGetCannonAimAtRange(Ship ship, int part, Ship target, int side, float range, out int targetPart)
        {
            targetPart = -1;
            if (ship == null || target == null || !ship.Fighting || !target.Fighting
                || ship.enemy == target.enemy || !HasCannon(ship, part)) return false;
            Vector2 origin = CannonOrigin(ship, part);
            float nearest = float.MaxValue;
            for (int candidate = 0; candidate < target.data.hp.Length; candidate++)
            {
                if (target.data.hp[candidate] <= 0) continue;
                Vector2 position = target.Position(candidate);
                if (!SectorContains(origin, Rules.Dirs[ship.heading], side, range, position)) continue;
                float distance = (position - origin).sqrMagnitude;
                if (distance < nearest) { nearest = distance; targetPart = candidate; }
            }
            return targetPart >= 0;
        }

        public bool TryGetCannonAim(Ship ship, int part, Ship target, int side, out int targetPart)
        {
            targetPart = -1;
            if (!HasCannon(ship, part)) return false;
            return TryGetCannonAimAtRange(ship, part, target, side, CannonRange(ship, part), out targetPart);
        }

        public bool CanCannonShoot(Ship ship, int part, Ship target, int side)
        {
            int targetPart;
            return TryGetCannonAim(ship, part, target, side, out targetPart);
        }

        // Compatibility query for callers supplying their own range. Normal combat
        // uses CanCannonShoot so a heavy cannon cannot extend a light cannon's reach.
        public bool CanShoot(Ship ship, Ship target, int side, float range)
        {
            if (ship == null) return false;
            for (int part = 0; part < ship.data.hp.Length; part++)
            {
                int targetPart;
                if (TryGetCannonAimAtRange(ship, part, target, side, range, out targetPart)) return true;
            }
            return false;
        }

        public bool HasFiringSolution(Ship ship, Ship target, int side)
        {
            if (ship == null || target == null || ship.enemy == target.enemy) return false;
            for (int part = 0; part < ship.data.hp.Length; part++)
                if (CanCannonShoot(ship, part, target, side)) return true;
            return false;
        }

        Ship TargetForSide(Ship ship, int side)
        {
            if (ship.targetId >= 0 && ship.targetId < ships.Count)
            {
                var designated = ships[ship.targetId];
                if (HasFiringSolution(ship, designated, side)) return designated;
            }
            return ships.Where(target => target.Fighting && target.enemy != ship.enemy
                    && HasFiringSolution(ship, target, side))
                .OrderBy(target => (target.cells[0] - ship.cells[0]).sqrMagnitude).FirstOrDefault();
        }

        public string ShotStatus(int shipIndex, int side)
        {
            if (shipIndex < 0 || shipIndex >= ships.Count) return "未选择舰船";
            var ship = ships[shipIndex];
            if (!ship.Fighting) return ship.surrendered ? "已投降" : "无法作战";
            if (ship.Turning) return "转向中，船体拉直后可开火";
            if (OperationalRange(ship) == 0) return "全部火炮已损毁";
            var target = TargetForSide(ship, side);
            if (target == null)
            {
                var enemy = ships.FirstOrDefault(t => t.Fighting && t.enemy != ship.enemy);
                if (enemy == null) return "没有可攻击的敌船";
                if (ship.targetId >= 0 && ship.targetId < ships.Count && ships[ship.targetId].Fighting)
                    enemy = ships[ship.targetId];
                else enemy = ships.Where(t => t.Fighting && t.enemy != ship.enemy)
                    .OrderBy(t => Vector2.Distance(ship.Center, t.Center)).First();
                bool withinRange = false;
                for (int part = 0; part < ship.data.hp.Length && !withinRange; part++)
                {
                    if (!HasCannon(ship, part)) continue;
                    for (int aimPart = 0; aimPart < enemy.data.hp.Length; aimPart++)
                        if (enemy.data.hp[aimPart] > 0 && Vector2.Distance(CannonOrigin(ship, part), enemy.Position(aimPart)) <= CannonRange(ship, part) + .0001f)
                        { withinRange = true; break; }
                }
                return withinRange ? "敌船不在此侧扇形射界，调整侧舷" : "超出射程，继续接近敌船";
            }
            int ready = 0; float nextReady = float.MaxValue;
            for (int part = 0; part < ship.data.hp.Length; part++)
            {
                if (!CanCannonShoot(ship, part, target, side)) continue;
                float reload = CannonReloadRemaining(ship, part, side);
                if (reload <= 0) ready++;
                nextReady = Mathf.Min(nextReady, reload);
            }
            return ready > 0 ? ready + " 门炮就绪 · " + target.data.name
                : "装填中 · " + nextReady.ToString("0.0") + " 秒";
        }

        public bool Fire(int index, int side)
        {
            if (index < 0 || index >= ships.Count || side < 0 || side > 1) return false;
            var ship = ships[index];
            if (!ship.Fighting || ship.Turning) return false;
            var target = TargetForSide(ship, side);
            if (target == null) return false;
            var ready = Enumerable.Range(0, ship.data.hp.Length)
                .Where(part => HasCannon(ship, part) && ship.cannonLoads[part, side] <= 0
                    && CanCannonShoot(ship, part, target, side))
                .OrderByDescending(part => CannonDamage(ship, part)).ThenBy(part => part).ToList();
            if (ready.Count == 0) return false;
            for (int order = 0; order < ready.Count; order++)
            {
                int part = ready[order];
                ship.cannonLoads[part, side] = CannonReloadSeconds(ship, part);
                // The cargo ship has one physical light cannon; its two directions share one reload.
                if (ship.data.type == 4) ship.cannonLoads[part, 1 - side] = ship.cannonLoads[part, side];
                var pending = new PendingCannon { source = index, part = part, target = ships.IndexOf(target),
                    side = side, delay = order * CannonDelay };
                if (order == 0) LaunchCannon(pending); else pendingCannons.Add(pending);
            }
            RefreshLegacyLoads(ship);
            return true;
        }

        void TickCannonReloads(Ship ship, float dt)
        {
            for (int part = 0; part < ship.data.hp.Length; part++)
                for (int side = 0; side < 2; side++)
                    ship.cannonLoads[part, side] = HasCannon(ship, part)
                        ? Mathf.Max(0, ship.cannonLoads[part, side] - dt) : 0;
            RefreshLegacyLoads(ship);
        }
        void RefreshLegacyLoads(Ship ship)
        {
            ship.leftLoad = ship.rightLoad = 0;
            for (int part = 0; part < ship.data.hp.Length; part++)
            {
                if (!HasCannon(ship, part)) continue;
                ship.leftLoad = Mathf.Max(ship.leftLoad, ship.cannonLoads[part, 0]);
                ship.rightLoad = Mathf.Max(ship.rightLoad, ship.cannonLoads[part, 1]);
            }
        }

        public float DistanceHitChance(Ship ship, int part, float distance)
        {
            float ratio = distance / CannonRange(ship, part);
            bool heavy = IsHeavyCannon(ship, part);
            if (ratio <= .15f) return heavy ? .72f : .82f;
            if (ratio <= .45f) return heavy ? .68f : .78f;
            if (ratio <= .75f) return heavy ? .55f : .65f;
            return heavy ? .38f : .48f;
        }

        void LaunchCannon(PendingCannon pending)
        {
            var ship = ships[pending.source]; var target = ships[pending.target];
            // A queued V2 salvo may finish during a turn, but each delayed cannon
            // must still have a live target compartment inside its current sector.
            int aimPart;
            if (!TryGetCannonAim(ship, pending.part, target, pending.side, out aimPart)) return;
            Vector2 sideVector = BroadsideDirection(ship, pending.side);
            Vector2 cannonCenter = CannonOrigin(ship, pending.part);
            Vector2 origin = cannonCenter + sideVector * .42f;
            Vector2 impact = target.Position(aimPart);
            float nearest = Vector2.Distance(cannonCenter, impact);
            bool heavy = IsHeavyCannon(ship, pending.part);
            bool hit = combatRandom.NextDouble() <= DistanceHitChance(ship, pending.part, nearest);
            if (!hit)
            {
                float spread = (heavy ? .30f : .18f) + nearest * (heavy ? .09f : .07f);
                float missRadius = Mathf.Max(heavy ? 1f : .75f, spread, target.data.hp.Length * .55f + .8f);
                float angle = (float)combatRandom.NextDouble() * Mathf.PI * 2;
                impact += new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * missRadius;
                // Dispersion remains a miss, but it cannot produce a shot through
                // the bow/stern or beyond the weapon's displayed radial limit.
                Vector2 delta = impact - cannonCenter;
                Vector2 forward = Rules.Dirs[ship.heading];
                float lateral = Mathf.Max(.01f, Vector2.Dot(delta, sideVector));
                float longitudinal = Mathf.Clamp(Vector2.Dot(delta, forward), -lateral, lateral);
                delta = sideVector * lateral + forward * longitudinal;
                impact = cannonCenter + Vector2.ClampMagnitude(delta, CannonRange(ship, pending.part));
            }
            float distanceWorld = Vector2.Distance(origin, impact);
            shots.Add(new Shot { source = pending.source, sourcePart = pending.part, origin = origin,
                pos = origin, aim = impact, direction = (impact - origin).normalized, heavy = heavy,
                speed = ProjectileSpeed, damage = CannonDamage(ship, pending.part), remaining = distanceWorld,
                age = 0, duration = Mathf.Max(.08f, distanceWorld / ProjectileSpeed), canDamageShips = hit });
            AddEffect(NavalEffectKind.Muzzle, origin, .16f, sideVector, pending.side);
            AddEffect(NavalEffectKind.Smoke, origin, .65f, sideVector, pending.side);
            shotEvents++;
            ship.shotsFired++;
        }

        void TickV2Combat(float dt)
        {
            for (int index = effects.Count - 1; index >= 0; index--)
            {
                effects[index].age += dt;
                if (effects[index].age >= effects[index].duration) effects.RemoveAt(index);
            }
            for (int index = pendingCannons.Count - 1; index >= 0; index--)
            {
                pendingCannons[index].delay -= dt;
                if (pendingCannons[index].delay > .00001f) continue;
                var pending = pendingCannons[index]; pendingCannons.RemoveAt(index); LaunchCannon(pending);
            }
            for (int index = shots.Count - 1; index >= 0; index--)
            {
                var shot = shots[index]; shot.age += dt;
                shot.pos = Vector2.Lerp(shot.origin, shot.aim, Mathf.Clamp01(shot.age / Mathf.Max(.001f, shot.duration)));
                shot.remaining = Vector2.Distance(shot.pos, shot.aim);
                if (shot.age < shot.duration) continue;
                ResolveV2Impact(shot); shots.RemoveAt(index);
            }
        }

        void ResolveV2Impact(Shot shot)
        {
            Ship source=shot.source>=0&&shot.source<ships.Count?ships[shot.source]:null;
            if(source!=null){source.lastImpactTime=time;source.lastImpactHit=false;}
            if (shot.canDamageShips)
            {
                Ship struck=null; int struckPart=-1;
                float nearest=.55f*.55f;
                foreach (var ship in ships)
                {
                    if (!ship.Fighting) continue;
                    // Rendering uses Position's interpolated centres. Resolve the
                    // fixed splash point against those same moving compartments,
                    // rather than invisible previous integer grid cells.
                    for(int part=0;part<ship.cells.Count;part++)
                    {
                        if(ship.data.hp[part]<=0)continue;
                        float distance=(ship.Position(part)-shot.aim).sqrMagnitude;
                        if(distance>nearest)continue;
                        nearest=distance;struck=ship;struckPart=part;
                    }
                }
                if(struck!=null)
                {
                    Damage(struck,struckPart,shot.damage);
                    if(source!=null)
                    {
                        source.lastImpactHit=true;
                        if(struck.enemy!=source.enemy){source.hitsScored++;source.lastHitTime=time;}
                    }
                    AddEffect(NavalEffectKind.HullHit, shot.aim, .75f, shot.direction);
                    return;
                }
            }
            AddEffect(NavalEffectKind.Splash, shot.aim, .8f, shot.direction);
        }

        void AddEffect(NavalEffectKind kind, Vector2 position, float duration, Vector2 direction, int side = 0)
        {
            effects.Add(new NavalEffect { kind = kind, position = position, duration = duration,
                direction = direction, side = side });
        }
    }
}
