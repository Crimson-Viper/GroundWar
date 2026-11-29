using GroundWar.Sim.Core;
using GroundWar.Sim.Data;

namespace GroundWar.Sim.Map.Bake;

/// <summary>
/// Makes big made-up maps for testing and timing the huge-map code: rolling hills and ridges, woods, fields,
/// hedgerow lines, villages of walled houses joined by roads and tracks, and a few long barriers (a railway embankment or canal) that can only
/// be crossed at gaps, so routes have to find the crossings. The same size and seed always give the same map.
/// It is a test bed, not a real battlefield: the real maps are made by hand or by the map scripts in tools/.
/// </summary>
public static class TestMapGenerator
{
    /// <summary>A square map <paramref name="size"/> metres across (e.g. 20,000 for a R.U.S.E.-sized map).
    /// Feature counts grow with the area so a 5 km map looks like a corner of a 20 km one.</summary>
    public static MapDef Generate(float size, ulong seed = 1)
    {
        var rng = new Rng(seed);
        float km2 = size * size / 1e6f;
        var def = new MapDef { Name = $"generated_{(int)size}m_{seed}", Width = size, Height = size };
        float R(float a, float b) => rng.Range(a, b);
        float[] P(float x, float y) => new[] { MathF.Round(x, 1), MathF.Round(y, 1) };

        int hills = Math.Max(2, (int)(km2 * 1.5f));
        for (int i = 0; i < hills; i++)
            def.Hills.Add(new HillDef { Center = P(R(0, size), R(0, size)), Radius = R(150, 600), Height = R(-6, 18) });
        int ridges = Math.Max(1, (int)(km2 * 0.3f));
        for (int i = 0; i < ridges; i++)
        {
            float x = R(0, size), y = R(0, size), ang = R(0, MathF.Tau), len = R(500, 3000);
            def.Ridges.Add(new RidgeDef { A = P(x, y), B = P(x + MathF.Cos(ang) * len, y + MathF.Sin(ang) * len), Width = R(80, 300), Height = R(4, 25) });
        }

        int woods = Math.Max(1, (int)(km2 * 1.2f));
        for (int i = 0; i < woods; i++) def.Areas.Add(Blob("woods", R(0, size), R(0, size), R(60, 500), R(60, 500)));
        int fields = Math.Max(1, (int)(km2 * 2f));
        for (int i = 0; i < fields; i++)
        {
            float x = R(0, size), y = R(0, size), w = R(80, 300), h = R(80, 300);
            def.Areas.Add(new AreaDef { Kind = "crops", Points = { P(x, y), P(x + w, y), P(x + w, y + h), P(x, y + h) } });
        }

        // Hedgerow lines, wandering a little, in 12 m pieces.
        int hedges = Math.Max(1, (int)(km2 * 3f));
        for (int i = 0; i < hedges; i++)
        {
            float x = R(0, size), y = R(0, size), ang = R(0, MathF.Tau), len = R(100, 500);
            int n = Math.Max(1, (int)(len / 12f));
            for (int k = 0; k < n; k++)
            {
                float t0 = len * k / n, t1 = len * (k + 1) / n;
                def.Walls.Add(new WallDef
                {
                    A = P(x + MathF.Cos(ang) * t0, y + MathF.Sin(ang) * t0),
                    B = P(x + MathF.Cos(ang) * t1 + R(-1, 1), y + MathF.Sin(ang) * t1 + R(-1, 1)),
                    Thickness = 1.6f, Hedge = true,
                });
            }
        }

        // Villages, joined by roads: each village to its two nearest neighbours by a metalled road that wanders a
        // little, and a few dirt tracks out into the country. Roads meet at the village middles (a shared point).
        int villages = Math.Max(1, (int)(km2 * 0.12f));
        var centres = new List<(float x, float y)>();
        for (int v = 0; v < villages; v++) centres.Add((R(200, size - 200), R(200, size - 200)));
        var joined = new HashSet<(int, int)>();
        for (int v = 0; v < centres.Count; v++)
        {
            var near = Enumerable.Range(0, centres.Count).Where(o => o != v)
                .OrderBy(o => Sq(centres[o].x - centres[v].x) + Sq(centres[o].y - centres[v].y)).Take(2);
            foreach (int o in near)
                if (joined.Add((Math.Min(v, o), Math.Max(v, o)))) def.Roads.Add(Road("road", centres[v], centres[o]));
            if (rng.Chance(0.6f))
            {
                float ang = R(0, MathF.Tau), len = R(400, 1500);
                var end = (Math.Clamp(centres[v].x + MathF.Cos(ang) * len, 0, size), Math.Clamp(centres[v].y + MathF.Sin(ang) * len, 0, size));
                def.Roads.Add(Road("track", centres[v], end));
            }
        }

        // Houses: small walled buildings with a doorway, kept off the roads.
        foreach (var (vx, vy) in centres)
        {
            int houses = 8 + rng.NextInt(25);
            for (int h = 0; h < houses; h++)
            {
                float hx = vx + R(-150, 150), hy = vy + R(-150, 150), hw = R(6, 14), hh = R(6, 12);
                int door = rng.NextInt(4);
                if (NearRoad(hx + hw / 2, hy + hh / 2, 14f)) continue;
                House(def, hx, hy, hw, hh, door);
            }
        }

        // Long barriers you can only cross at a few gaps (bridges, underpasses): one where each road crosses, and a
        // few more.
        int barriers = Math.Max(1, (int)(size / 7000f));
        for (int i = 0; i < barriers; i++)
        {
            bool eastWest = i % 2 == 0;
            float at = R(size * 0.2f, size * 0.8f);
            int gaps = 2 + rng.NextInt(3);
            var cuts = new List<float>();
            for (int g = 0; g < gaps; g++) cuts.Add(size * (g + 0.5f + R(-0.2f, 0.2f)) / gaps);
            foreach (var road in def.Roads)
                for (int k = 0; k + 1 < road.Points.Count; k++)
                {
                    float[] p0 = road.Points[k], p1 = road.Points[k + 1];
                    float c0 = eastWest ? p0[1] : p0[0], c1 = eastWest ? p1[1] : p1[0];
                    if ((c0 - at) * (c1 - at) > 0 || c0 == c1) continue;
                    float t = (at - c0) / (c1 - c0);
                    cuts.Add(eastWest ? p0[0] + (p1[0] - p0[0]) * t : p0[1] + (p1[1] - p0[1]) * t);
                }
            cuts.Sort();
            float from = 0f;
            foreach (float c in cuts.Append(size + 1000f))
            {
                float a = from, b = MathF.Min(size, c - 8f);
                if (b > a)
                    def.Walls.Add(eastWest
                        ? new WallDef { A = P(a, at), B = P(b, at), Thickness = 3f, High = true }
                        : new WallDef { A = P(at, a), B = P(at, b), Thickness = 3f, High = true });
                from = MathF.Max(from, c + 8f);
            }
        }
        return def;

        static float Sq(float v) => v * v;

        RoadDef Road(string kind, (float x, float y) a, (float x, float y) b)
        {
            var road = new RoadDef { Kind = kind };
            float len = MathF.Sqrt(Sq(b.x - a.x) + Sq(b.y - a.y));
            int n = Math.Max(1, (int)(len / 300f));
            for (int k = 0; k <= n; k++)
            {
                float t = k / (float)n;
                float wob = k == 0 || k == n ? 0f : R(-60, 60);
                float nx = -(b.y - a.y) / MathF.Max(1f, len), ny = (b.x - a.x) / MathF.Max(1f, len);
                road.Points.Add(P(Math.Clamp(a.x + (b.x - a.x) * t + nx * wob, 0, size), Math.Clamp(a.y + (b.y - a.y) * t + ny * wob, 0, size)));
            }
            return road;
        }

        bool NearRoad(float x, float y, float dist)
        {
            var p = new System.Numerics.Vector2(x, y);
            foreach (var road in def.Roads)
                for (int k = 0; k + 1 < road.Points.Count; k++)
                    if (Geo.PointSegmentDistSq(p, BattleMap.V(road.Points[k]), BattleMap.V(road.Points[k + 1]), out _) < dist * dist)
                        return true;
            return false;
        }

        AreaDef Blob(string kind, float cx, float cy, float rx, float ry)
        {
            var area = new AreaDef { Kind = kind };
            for (int i = 0; i < 14; i++)
            {
                float ang = MathF.Tau * i / 14, k = R(0.8f, 1.2f);
                area.Points.Add(P(cx + MathF.Cos(ang) * rx * k, cy + MathF.Sin(ang) * ry * k));
            }
            return area;
        }
    }

    private static void House(MapDef def, float x, float y, float w, float h, int doorSide)
    {
        var c = new[] { (x, y), (x + w, y), (x + w, y + h), (x, y + h) };
        for (int s = 0; s < 4; s++)
        {
            var (ax, ay) = c[s];
            var (bx, by) = c[(s + 1) % 4];
            if (s == doorSide)
            {
                // A 2.4 m doorway in the middle of the wall (wide enough for a man once the wall is fattened).
                float len = MathF.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay));
                float f0 = 0.5f - 1.2f / len, f1 = 0.5f + 1.2f / len;
                Wall(def, ax, ay, ax + (bx - ax) * f0, ay + (by - ay) * f0);
                Wall(def, ax + (bx - ax) * f1, ay + (by - ay) * f1, bx, by);
            }
            else Wall(def, ax, ay, bx, by);
        }
    }

    private static void Wall(MapDef def, float ax, float ay, float bx, float by) =>
        def.Walls.Add(new WallDef { A = new[] { ax, ay }, B = new[] { bx, by }, Thickness = 0.7f, High = true });
}
