using UnityEngine;
using static TreasureRoutes.NavalArt;

namespace TreasureRoutes
{
    public partial class TreasureGame
    {
        static Texture2D oceanDepthVariation, oceanSurfaceRipples;

        static float SeamlessWaterNoise(float u, float v, float frequency, float seed)
        {
            float a = Mathf.PerlinNoise(seed + u * frequency, seed + v * frequency);
            float b = Mathf.PerlinNoise(seed + (u - 1) * frequency, seed + v * frequency);
            float c = Mathf.PerlinNoise(seed + u * frequency, seed + (v - 1) * frequency);
            float d = Mathf.PerlinNoise(seed + (u - 1) * frequency, seed + (v - 1) * frequency);
            return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
        }

        static void EnsureOceanSurfaceTextures()
        {
            if (oceanDepthVariation != null && oceanSurfaceRipples != null) return;
            const int size = 256;
            var depth = new Color32[size * size]; var ripples = new Color32[size * size];
            Color deep = Hex("123740"), light = Hex("426e72"), reflection = Hex("92b5b1");
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + .5f) / size, v = (y + .5f) / size;
                    float noise = SeamlessWaterNoise(u, v, 3.3f, 7.1f) * .75f + SeamlessWaterNoise(u, v, 7, 21.8f) * .25f;
                    Color color = Color.Lerp(deep, light, Mathf.SmoothStep(0, 1, noise));
                    color.a = .34f; depth[y * size + x] = color;
                    float phase = (v * 10 + u) * Mathf.PI * 2 + Mathf.Sin(u * Mathf.PI * 6) * .65f + Mathf.Sin(v * Mathf.PI * 2) * .28f;
                    float crest = Mathf.Pow(Mathf.Max(0, Mathf.Sin(phase)), 18);
                    float broken = Mathf.Pow(.5f + Mathf.Sin(u * Mathf.PI * 8 + Mathf.Cos(v * Mathf.PI * 4)) * .5f, 2);
                    color = reflection; color.a = crest * (.013f + broken * .052f);
                    ripples[y * size + x] = color;
                }
            oceanDepthVariation = MakeSurfaceTexture("Ocean broad depth variation", size, depth);
            oceanSurfaceRipples = MakeSurfaceTexture("Ocean fine moving ripples", size, ripples);
        }

        static Texture2D MakeSurfaceTexture(string label, int size, Color32[] pixels)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true)
            { name = label, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear,
                hideFlags = HideFlags.HideAndDontSave };
            texture.SetPixels32(pixels); texture.Apply(true, true); return texture;
        }

        Rect OceanWorldUV(float period, float xDrift = 0, float yDrift = 0)
        {
            // Draw inside the battle GUI group; world anchoring prevents camera
            // pan and zoom from dragging the texture around as a screen overlay.
            Vector2 topLeft = SeaWorld(new Vector2(sea.x, sea.y));
            float worldWidth = sea.width / cell, worldHeight = sea.height / cell;
            return new Rect(topLeft.x / period + xDrift, -(topLeft.y + worldHeight) / period + yDrift,
                worldWidth / period, worldHeight / period);
        }

        void DrawOceanSurface()
        {
            if (Event.current.type != EventType.Repaint) return;
            EnsureOceanSurfaceTextures();
            // Keep the old non-periodic base stretched once; only our seamless
            // generated layers repeat in world space, avoiding a square seam.
            GUI.DrawTexture(sea, ocean);
            GUI.DrawTextureWithTexCoords(sea, oceanDepthVariation, OceanWorldUV(62));
            float drift = Time.unscaledTime * .0018f;
            GUI.DrawTextureWithTexCoords(sea, oceanSurfaceRipples, OceanWorldUV(30, drift, -drift * .35f));
            Color before = GUI.color;
            GUI.color = new Color(before.r, before.g, before.b, before.a * .42f);
            GUI.DrawTextureWithTexCoords(sea, oceanSurfaceRipples, OceanWorldUV(44, .37f - drift * .55f, .19f - drift * .16f));
            GUI.color = before;
        }
    }
}
