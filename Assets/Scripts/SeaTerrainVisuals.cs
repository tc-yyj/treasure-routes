using System.Collections.Generic;
using UnityEngine;
using static TreasureRoutes.NavalArt;

namespace TreasureRoutes
{
    public partial class TreasureGame
    {
        const int ShorePixelsPerCell = 14;
        const float ShallowFringe = 1.6f;
        struct ShoreSegment
        {
            public Vector2 a, b;
            public ShoreSegment(Vector2 start, Vector2 end) { a = start; b = end; }
        }
        sealed class TerrainVisual
        {
            public int hash;
            public Rect worldRect;
            public Texture2D surface;
            public ShoreSegment[] coast;
        }
        readonly TerrainVisual[] terrainVisuals = new TerrainVisual[3];
        Battle terrainVisualBattle;
        TerrainVisual currentTerrainVisual;

        // The art mask comes directly from the navigation mask. Sand never
        // expands into navigable cells. Only transparent blue-green water lies
        // outside it; the fine coast retains the exact blocking edge.
        void EnsureTerrainVisual()
        {
            if (ReferenceEquals(terrainVisualBattle, battle)) return;
            terrainVisualBattle = battle; currentTerrainVisual = null;
            if (battle == null || battle.Shoals.Count == 0) return;
            int hash = 17;
            unchecked { foreach (var tile in battle.Shoals) hash = hash * 31 + tile.x * 97 + tile.y; }
            int kind = Mathf.Clamp(battle.TerrainKind, 0, terrainVisuals.Length - 1);
            TerrainVisual cached = terrainVisuals[kind];
            if (cached != null && cached.hash == hash)
            { currentTerrainVisual = cached; return; }
            if (cached != null && cached.surface != null) Destroy(cached.surface);
            currentTerrainVisual = BuildTerrainVisual(hash);
            terrainVisuals[kind] = currentTerrainVisual;
        }

        TerrainVisual BuildTerrainVisual(int hash)
        {
            var coast = new List<ShoreSegment>();
            int minX = Battle.Width, minY = Battle.Height, maxX = 0, maxY = 0;
            foreach (var tile in battle.Shoals)
            {
                minX = Mathf.Min(minX, tile.x); minY = Mathf.Min(minY, tile.y);
                maxX = Mathf.Max(maxX, tile.x); maxY = Mathf.Max(maxY, tile.y);
                foreach (Vector2Int direction in Rules.Dirs)
                {
                    if (battle.IsShoal(tile + direction)) continue;
                    Vector2 normal = direction, tangent = new Vector2(-normal.y, normal.x);
                    Vector2 edge = (Vector2)tile + normal * .5f;
                    coast.Add(new ShoreSegment(edge - tangent * .5f, edge + tangent * .5f));
                }
            }
            minX -= 2; minY -= 2; maxX += 2; maxY += 2;
            int columns = maxX - minX + 1, rows = maxY - minY + 1;
            int width = columns * ShorePixelsPerCell, height = rows * ShorePixelsPerCell;
            var pixels = new Color32[width * height];
            Color wet = Hex("586f66"), damp = Hex("7d8974"), dry = Hex("a39e7d"), pale = Hex("b1a684");
            Color shallow = Hex("48786f"), waterRim = Hex("668e81");
            // Per-cell nearby edges avoid testing every pixel against the whole
            // coastline. Scratch storage exists only while baking the map.
            var near = new List<int>();
            for (int tileY = minY; tileY <= maxY; tileY++)
                for (int tileX = minX; tileX <= maxX; tileX++)
                {
                    bool blocked = battle.IsShoal(new Vector2Int(tileX, tileY));
                    near.Clear();
                    Vector2 centre = new Vector2(tileX, tileY);
                    for (int edge = 0; edge < coast.Count; edge++)
                        if (ShoreDistanceSquared(centre, coast[edge]) < 16) near.Add(edge);
                    for (int localY = 0; localY < ShorePixelsPerCell; localY++)
                        for (int localX = 0; localX < ShorePixelsPerCell; localX++)
                        {
                            float x = tileX - .5f + (localX + .5f) / ShorePixelsPerCell;
                            float y = tileY - .5f + (localY + .5f) / ShorePixelsPerCell;
                            Vector2 point = new Vector2(x, y);
                            float distanceSquared = 16;
                            for (int edge = 0; edge < near.Count; edge++)
                                distanceSquared = Mathf.Min(distanceSquared, ShoreDistanceSquared(point, coast[near[edge]]));
                            float distance = Mathf.Sqrt(distanceSquared);
                            Color color = Color.clear;
                            if (blocked)
                            {
                                // Smooth the inner dry sand, never the collision
                                // silhouette. The wet apron fills every blocked
                                // corner and remains visibly different from water.
                                float bank = Mathf.PerlinNoise(x * .29f + 5.1f, y * .26f + 11.2f);
                                float dryWeight = Mathf.SmoothStep(0, 1, Mathf.Clamp01((distance - .6f - bank * .75f) / 2f));
                                float broad = Mathf.PerlinNoise(x * .14f + 1.9f, y * .18f + 2.4f);
                                Color inner = Color.Lerp(dry, pale, broad * .72f);
                                color = Color.Lerp(Color.Lerp(wet, damp, Mathf.SmoothStep(0, 1, Mathf.Clamp01(distance / 1.1f))), inner, dryWeight);
                                float grain = Mathf.PerlinNoise(x * 7.7f, y * 8.2f) - .5f;
                                // Sparse dark ripple marks read as sand grain;
                                // avoid pale high-frequency flecks that turn the
                                // whole bank into a glowing cloud when zoomed out.
                                float ripple = Mathf.Max(0, Mathf.Sin(y * 8.1f + Mathf.Sin(x * .64f) * 1.8f + bank * 4));
                                float dune = -Mathf.Pow(ripple, 6) * .018f * dryWeight;
                                float mottling = (Mathf.PerlinNoise(x * 1.8f + 20, y * 2.1f) - .5f) * .035f;
                                color.r += grain * .035f + dune + mottling;
                                color.g += grain * .033f + dune + mottling;
                                color.b += grain * .027f + dune + mottling;
                                color.a = 1;
                            }
                            else if (distance < ShallowFringe)
                            {
                                float fade = 1 - distance / ShallowFringe;
                                color = Color.Lerp(shallow, waterRim, Mathf.Exp(-distance * 3.8f));
                                // This outer band is always translucent water,
                                // with no sand-colored obstacle outside the mask.
                                color.a = fade * fade * .22f;
                            }
                            int pixelX = (tileX - minX) * ShorePixelsPerCell + localX;
                            int pixelY = (tileY - minY) * ShorePixelsPerCell + localY;
                            pixels[(height - 1 - pixelY) * width + pixelX] = color;
                        }
                }
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, true)
            { name = "Cached shoreline " + battle.TerrainKind, wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear, hideFlags = HideFlags.HideAndDontSave };
            texture.SetPixels32(pixels); texture.Apply(true, true);
            return new TerrainVisual { hash = hash, worldRect = new Rect(minX - .5f, minY - .5f, columns, rows),
                surface = texture, coast = coast.ToArray() };
        }

        static float ShoreDistanceSquared(Vector2 point, ShoreSegment segment)
        {
            Vector2 span = segment.b - segment.a;
            float t = Mathf.Clamp01(Vector2.Dot(point - segment.a, span) / span.sqrMagnitude);
            return (point - segment.a - span * t).sqrMagnitude;
        }

        void DrawBattleTerrain()
        {
            if (battle == null || Event.current.type != EventType.Repaint) return;
            EnsureTerrainVisual();
            if (currentTerrainVisual != null)
            {
                var art = currentTerrainVisual;
                Vector2 topLeft = SeaPoint(art.worldRect.position);
                GUI.DrawTexture(new Rect(topLeft.x, topLeft.y, art.worldRect.width * cell, art.worldRect.height * cell), art.surface);
                // Cached axis-aligned edges keep the precise navigational border.
                // No per-frame line mesh/list allocation or rounded collision art.
                Color coastInk = new Color(.64f, .71f, .62f, .42f);
                float lineWidth = Mathf.Clamp(cell * .032f, .7f, 1.1f);
                Rect visible = new Rect(-2, -2, sea.width + 4, sea.height + 4);
                foreach (var edge in art.coast)
                {
                    Vector2 a = SeaPoint(edge.a), b = SeaPoint(edge.b);
                    Rect rect = new Rect(Mathf.Min(a.x, b.x) - lineWidth * .5f, Mathf.Min(a.y, b.y) - lineWidth * .5f,
                        Mathf.Abs(a.x - b.x) + lineWidth, Mathf.Abs(a.y - b.y) + lineWidth);
                    if (visible.Overlaps(rect)) Box(rect, coastInk);
                }
            }
            if (battle.ChallengeVariant > 0)
            {
                int merchants = 0;
                foreach (var ship in battle.ships) if (ship.enemy && ship.data.type == 4) merchants++;
                if (merchants > 1) DrawMerchantExit(new Vector2Int(Battle.Width - 2, 3), "商船东北出口");
                if (merchants > 0) DrawMerchantExit(new Vector2Int(Battle.Width - 2, Battle.Height - 4), "商船东南出口");
            }
        }

        void DrawMerchantExit(Vector2Int exit, string label)
        {
            Vector2 p = SeaPoint(exit);
            Color ink = new Color(Gold.r, Gold.g, Gold.b, .8f);
            Line(p - new Vector2(cell * 3, 0), p, ink, 1.5f);
            Line(p - new Vector2(7, 5), p, ink, 1.5f);
            Line(p - new Vector2(7, -5), p, ink, 1.5f);
            Text(new Rect(p.x - 145, p.y - 26, 145, 21), label, 13, Gold, false, TextAnchor.MiddleRight);
        }
    }
}
