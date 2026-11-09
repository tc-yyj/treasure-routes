using System;
using System.Collections.Generic;
using UnityEngine;

namespace TreasureRoutes
{
    /// <summary>
    /// Presentation adapter for the original V2 naval artwork and shot timing.
    /// Positions are projected by the game. A short presentation-only echo keeps
    /// volleys legible at accelerated speed; pausing still freezes every effect.
    /// </summary>
    public static class V2NavalVisuals
    {
        static Texture2D cannonBall, muzzle, hullHit, splash, debris, wreck, damageHole;
        static bool initialized;
        static Battle displayedBattle;
        static float previousSimulationTime,previousScreenTime;
        sealed class EffectEcho { public NavalEffect display; }
        static readonly Dictionary<NavalEffect,EffectEcho> echoes=new Dictionary<NavalEffect,EffectEcho>();
        static readonly List<NavalEffect> expired=new List<NavalEffect>();

        public static void Init()
        {
            if (initialized) return;
            initialized = true;
            NavalArt.Init();
            cannonBall = Load("CannonBall");
            muzzle = Load("Cannon_MuzzleFlash");
            hullHit = Load("HullHit");
            splash = Load("WaterSplash");
            debris = Load("WoodDebris");
            wreck = Load("ShipWreck");
            damageHole = Load("DamageHole");
        }

        static Texture2D Load(string name)
        {
            var texture = Resources.Load<Texture2D>("NavalV2Fx/" + name);
            if (texture != null)
            {
                texture.filterMode = FilterMode.Bilinear;
                texture.wrapMode = TextureWrapMode.Clamp;
            }
            return texture;
        }

        public static void Draw(Battle battle, Func<Vector2, Vector2> project, float cell)
        {
            if (battle == null || project == null || Event.current.type != EventType.Repaint) return;
            Init();
            UpdateEchoes(battle);
            // Debris belongs beneath the current volley's flashes and projectiles.
            foreach (var echo in echoes.Values)
            {
                var effect=echo.display;
                if (effect.kind == NavalEffectKind.Sinking)
                    DrawEffect(effect, project(effect.position), cell);
            }
            foreach (var shot in battle.shots)
                DrawShot(shot, project(shot.pos), cell);
            foreach (var echo in echoes.Values)
            {
                var effect=echo.display;
                if (effect.kind != NavalEffectKind.Sinking)
                    DrawEffect(effect, project(effect.position), cell);
            }
        }

        static float MinimumVisibleSeconds(NavalEffectKind kind)
        {
            switch(kind)
            {
                case NavalEffectKind.Muzzle:return .15f;
                case NavalEffectKind.HullHit:return .34f;
                case NavalEffectKind.Splash:return .36f;
                case NavalEffectKind.Debris:return .40f;
                case NavalEffectKind.Sinking:return 1.3f;
                default:return .24f;
            }
        }
        static void UpdateEchoes(Battle battle)
        {
            float now=Time.unscaledTime;
            if(!ReferenceEquals(displayedBattle,battle)||battle.time<previousSimulationTime-.001f)
            {
                echoes.Clear();displayedBattle=battle;
                previousSimulationTime=battle.time;previousScreenTime=now;
            }
            float realDelta=Mathf.Max(0,now-previousScreenTime);
            float simulationDelta=Mathf.Max(0,battle.time-previousSimulationTime);
            bool advancing=simulationDelta>.00001f;
            // If rendering was absent while battle continued, expire old echoes
            // instead of replaying stale hits on return. A long paused interval
            // contributes no age; active visual time cannot exceed model time.
            float presentationDelta=advancing?Mathf.Min(realDelta,simulationDelta):0;
            float speed=advancing&&realDelta>.00001f?Mathf.Clamp(simulationDelta/realDelta,1,3):1;
            expired.Clear();
            foreach(var pair in echoes)
            {
                pair.Value.display.age+=presentationDelta;
                // Keep a completed entry until its source disappears, otherwise
                // a slow frame or pause could restart the same impact twice.
                if(pair.Value.display.age>=pair.Value.display.duration&&!battle.effects.Contains(pair.Key))expired.Add(pair.Key);
            }
            foreach(var source in expired)echoes.Remove(source);
            foreach(var source in battle.effects)
            {
                if(echoes.ContainsKey(source))continue;
                var display=new NavalEffect{kind=source.kind,position=source.position,direction=source.direction,side=source.side,
                    age=0,duration=Mathf.Max(MinimumVisibleSeconds(source.kind),source.duration/speed)};
                echoes.Add(source,new EffectEcho{display=display});
            }
            previousSimulationTime=battle.time;previousScreenTime=now;
        }

        public static void DrawShot(Shot shot, Vector2 screenPosition, float cell)
        {
            if (shot == null) return;
            Init();
            // The ball itself fills only a small part of its source canvas.
            // Crop in UV space, retaining the original PNG and the actual model
            // position; a short trail makes volley direction readable at fleet zoom.
            Vector2 direction = shot.direction.normalized;
            float travelled = Mathf.Min(.58f, Vector2.Distance(shot.origin, shot.pos));
            if (travelled > .01f)
            {
                Color trail = shot.heavy ? new Color(.95f,.74f,.39f,.42f) : new Color(.82f,.89f,.84f,.36f);
                float length=Mathf.Min(Vector2.Distance(shot.origin,shot.pos)*cell,Mathf.Max(NavalArt.Pixels(7),cell*travelled));
                NavalArt.Line(screenPosition-direction*length,screenPosition,trail,Mathf.Max(NavalArt.Pixels(1),cell*.045f));
            }
            float ballSize=Mathf.Max(NavalArt.Pixels(3.2f),cell*(shot.heavy?.18f:.15f));
            DrawSpriteCrop(cannonBall,screenPosition,ballSize,1,0,new Rect(138,226,116,116));
        }

        public static void DrawEffect(NavalEffect effect, Vector2 screenPosition, float cell)
        {
            if (effect == null || effect.age < 0 || effect.age >= effect.duration) return;
            Init();
            float progress = Mathf.Clamp01(effect.age / Mathf.Max(.001f, effect.duration));
            float readableCell=Mathf.Max(cell,NavalArt.Pixels(18));
            switch (effect.kind)
            {
                case NavalEffectKind.Muzzle:
                    // Original art points left; orient it along this cannon's side.
                    float angle = Mathf.Atan2(effect.direction.y, effect.direction.x)
                        * Mathf.Rad2Deg + 180f;
                    float flashSize = Mathf.Lerp(.23f,.64f,Mathf.Sin(Mathf.Clamp01(progress/.42f)*Mathf.PI*.5f));
                    NavalArt.Circle(screenPosition+effect.direction*cell*.09f,readableCell*.13f,
                        new Color(1,.71f,.30f,(1-progress)*.58f));
                    DrawSprite(muzzle, screenPosition+effect.direction*cell*.12f, readableCell * flashSize,
                        1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.25f,1,progress)), angle);
                    break;
                case NavalEffectKind.HullHit:
                    DrawSprite(hullHit, screenPosition, readableCell * Mathf.Lerp(.46f,.91f,Mathf.Sqrt(progress)),
                        1-Mathf.SmoothStep(0,1,progress),effect.direction.x*12);
                    for(int chip=0;chip<4;chip++)
                    {
                        float chipAngle=(chip*1.9f+effect.position.x*.13f+effect.position.y*.07f);
                        Vector2 flight=new Vector2(Mathf.Cos(chipAngle),Mathf.Sin(chipAngle));
                        Vector2 point=screenPosition+flight*readableCell*(.12f+progress*.48f);
                        NavalArt.Line(point,point-flight*readableCell*.13f,new Color(.88f,.66f,.34f,(1-progress)*.73f),
                            Mathf.Max(NavalArt.Pixels(.85f),cell*.035f));
                    }
                    break;
                case NavalEffectKind.Splash:
                    DrawRing(screenPosition,readableCell*Mathf.Lerp(.13f,.55f,progress),new Color(.68f,.92f,.95f,(1-progress)*.55f),Mathf.Max(NavalArt.Pixels(.9f),cell*.025f));
                    float jet = Mathf.Sin(Mathf.Clamp01(progress/.72f)*Mathf.PI*.5f);
                    DrawSprite(splash, screenPosition-Vector2.up*readableCell*.11f*jet, readableCell * Mathf.Lerp(.25f,.83f,jet),
                        1-Mathf.SmoothStep(0,1,progress),0);
                    break;
                case NavalEffectKind.Debris:
                    DrawSprite(debris, screenPosition+new Vector2(.05f,-.08f)*cell*progress,
                        readableCell * Mathf.Lerp(.52f,.99f,progress),
                        1-Mathf.SmoothStep(0,1,progress), progress*13);
                    break;
                case NavalEffectKind.Sinking:
                    // V2 contains this artwork but did not instantiate it on sinking.
                    // The prototype now uses it beneath the retained sinking hull.
                    DrawRing(screenPosition,cell*Mathf.Lerp(.4f,1.2f,progress),new Color(.53f,.76f,.76f,(1-progress)*.19f),Mathf.Max(1,cell*.025f));
                    DrawSprite(wreck, screenPosition+new Vector2(.09f,.04f)*cell*progress,
                        cell * Mathf.Lerp(1.25f,1.62f,progress),
                        Mathf.Sin(progress*Mathf.PI)*.74f, progress*7);
                    break;
                case NavalEffectKind.Smoke:
                    // A small procedural puff fills the missing smoke prefab.
                    // No new bitmap and no independent wall-clock animation.
                    Vector2 drift=effect.direction*cell*(.12f+progress*.62f)+new Vector2(.04f,-.1f)*cell*progress;
                    Color smoke=new Color(.79f,.78f,.69f,Mathf.Sin(progress*Mathf.PI)*.19f);
                    NavalArt.Circle(screenPosition+drift,readableCell*Mathf.Lerp(.10f,.26f,progress),smoke);
                    smoke.a*=.6f;
                    NavalArt.Circle(screenPosition+drift*.8f+Vector2.up*cell*.08f,readableCell*Mathf.Lerp(.06f,.18f,progress),smoke);
                    break;
            }
        }

        public static void DrawDamageHole(Vector2 screenPosition, float cell, float alpha = 1f)
        {
            Init();
            DrawSprite(damageHole, screenPosition, cell * .55f, alpha, 0f);
        }

        static void DrawSprite(Texture2D texture, Vector2 position, float size, float alpha, float angle)
        {
            if (texture == null || size <= 0 || alpha <= 0) return;
            // Preserve the original 3:4 source aspect instead of squeezing every
            // flash and splash into a square.
            float width=size*texture.width/texture.height;
            NavalArt.TextureQuad(
                new Rect(position.x - width * .5f, position.y - size * .5f, width, size),
                texture, new Rect(0, 0, 1, 1), new Color(1, 1, 1, Mathf.Clamp01(alpha)),
                angle, position);
        }

        static void DrawSpriteCrop(Texture2D texture,Vector2 position,float size,float alpha,float angle,Rect crop)
        {
            if(texture==null)return;
            var uv=new Rect(crop.x/texture.width,1-crop.yMax/texture.height,crop.width/texture.width,crop.height/texture.height);
            NavalArt.TextureQuad(new Rect(position.x-size*.5f,position.y-size*.5f,size,size),texture,uv,
                new Color(1,1,1,alpha),angle,position);
        }

        static void DrawRing(Vector2 centre,float radius,Color tint,float width)
        {
            const int steps=18;
            Vector2 previous=centre+Vector2.right*radius;
            for(int i=1;i<=steps;i++)
            {
                float angle=i*Mathf.PI*2/steps;
                Vector2 next=centre+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*radius;
                NavalArt.Line(previous,next,tint,width);previous=next;
            }
        }
    }
}
