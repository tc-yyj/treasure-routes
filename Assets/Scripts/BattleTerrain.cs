using System;
using System.Collections.Generic;
using UnityEngine;

namespace TreasureRoutes
{
    public static class SeaTerrain
    {
        public static string Name(int terrain)
        { return terrain == 1 ? "地图2 · 少量沙洲" : terrain == 2 ? "地图3 · 密集沙洲" : "地图1 · 开阔海域"; }
        public static string Description(int terrain)
        { return terrain == 1 ? "中央沙洲分隔南北两翼，可集中一翼或分路包抄。" : terrain == 2 ? "浅滩交错形成转折通道，分兵穿行，提前安排侧舷朝向。" : "无障碍海域，适合展开舰队与远程侧舷齐射。"; }
    }

    public partial class Battle
    {
        readonly bool[] shoalBlocked = new bool[Width * Height];
        readonly List<Vector2Int> shoals = new List<Vector2Int>();
        public int TerrainKind { get; private set; }
        public IReadOnlyList<Vector2Int> Shoals { get { return shoals; } }
        public bool IsShoal(Vector2Int cell)
        { return cell.x >= 0 && cell.x < Width && cell.y >= 0 && cell.y < Height && shoalBlocked[cell.y * Width + cell.x]; }

        void ConfigureTerrain(int kind)
        {
            TerrainKind = Mathf.Clamp(kind, 0, 2);
            if (TerrainKind == 0) return;
            // Both layouts preserve deployment x<=38 / x>=57 at y32 and the
            // merchant manoeuvring / departure area x>=75. Shoals only constrain
            // navigation: projectiles retain the existing unobstructed flight.
            if (TerrainKind == 1)
            {
                // Two joined banks close the direct central approach; both
                // northern and southern wings have ample room for a full fleet.
                // Keep the detour compact enough for the existing bounded hull
                // path search; a 21-cell wall exhausted its 6,500-node budget.
                AddShoal(47, 30, 5, 4);
                AddShoal(49, 34, 5, 4);
            }
            else
            {
                // Staggered rather than a single vertical wall. The central
                // passages change side, rewarding separate lanes and early turns.
                AddShoal(45, 15, 5, 8);
                AddShoal(51, 33, 4, 6);
                AddShoal(45, 51, 5, 7);
                AddShoal(56, 7, 3, 3);
                AddShoal(57, 56, 3, 3);
                AddShoal(57, 44, 3, 3);
            }
        }

        void AddShoal(int cx, int cy, int rx, int ry)
        {
            for (int y = cy - ry; y <= cy + ry; y++)
                for (int x = cx - rx; x <= cx + rx; x++)
                {
                    float dx = (x - cx) / (float)rx, dy = (y - cy) / (float)ry;
                    // Deterministic coast variation; cell geometry is the actual
                    // navigation obstacle, rather than a decoration-only island.
                    float shore = .90f + Mathf.Sin(x * 1.7f + y * .9f) * .09f;
                    if (dx * dx + dy * dy > shore || x < 2 || x >= Width - 2 || y < 2 || y >= Height - 2) continue;
                    int index = y * Width + x;
                    if (shoalBlocked[index]) continue;
                    shoalBlocked[index] = true; shoals.Add(new Vector2Int(x, y));
                }
        }
    }
}
