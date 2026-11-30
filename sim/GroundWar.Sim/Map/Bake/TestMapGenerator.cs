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
    /// Feature counts grow with the area so a 5 km map looks like a corner of a 20 km one.
    /// With <paramref name="withBases"/>, the map is laid out for a battle (docs/systems/rail-hubs-and-towns.md): the
    /// villages are named towns, Blue's main base (a rail hub) is near the west edge and Red's near the east edge, each
    /// with a railway line in from its own edge and roads to its nearest towns. Without it the map is exactly what it
    /// always was (the route tests and benchmarks are measured on those).</summary>
    public static MapDef Generate(float size, ulong seed = 1, bool withBases = false)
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

        if (withBases)
        {
            AddBasesAndTowns(def, centres, size, seed);
            // A hedge across a road has a gate in it: no hedge piece within 8 m of a road, so a road is a way through
            // for vehicles (hedges stop tanks).
            def.Walls.RemoveAll(w => w.Hedge && NearRoad((w.A[0] + w.B[0]) / 2, (w.A[1] + w.B[1]) / 2, 14f));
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

    private static readonly string[] NameStarts = { "Ash", "Bel", "Cor", "Dun", "El", "Fen", "Gar", "Hal", "Kel", "Lan", "Mar", "Nor", "Os", "Pel", "Ros", "Sal", "Tor", "Val", "Wen", "Ys" };
    private static readonly string[] NameEnds = { "brook", "by", "dale", "ford", "ham", "holt", "mere", "mont", "stead", "ton", "vale", "wick", "ville", "berg", "court" };

    /// <summary>Names the villages as towns, and puts each side's main base (a rail hub) near its own edge, half way
    /// up, with a railway in from the edge, a few sheds, and roads to its two nearest towns. Uses its own random
    /// numbers, so everything else on the map comes out as it would without bases.</summary>
    private static void AddBasesAndTowns(MapDef def, List<(float x, float y)> centres, float size, ulong seed)
    {
        var rng = new Rng(seed * 7919UL + 17UL);
        float[] P(float x, float y) => new[] { MathF.Round(x, 1), MathF.Round(y, 1) };
        var used = new HashSet<string>();
        foreach (var (x, y) in centres)
        {
            string name;
            do name = NameStarts[rng.NextInt(NameStarts.Length)] + NameEnds[rng.NextInt(NameEnds.Length)];
            while (!used.Add(name) && used.Count < NameStarts.Length * NameEnds.Length);
            def.Towns.Add(new TownDef { Name = name, Position = P(x, y), Radius = 150f });
        }

        // Join up the road net: the villages' roads only reach their nearest neighbours, which leaves islands. Link the
        // nearest towns of two islands by a road until every town (and so both bases) can be reached by road.
        var parent = Enumerable.Range(0, centres.Count).ToArray();
        int Find(int i) { while (parent[i] != i) i = parent[i] = parent[parent[i]]; return i; }
        int TownAt(float[] p)
        {
            for (int i = 0; i < centres.Count; i++)
                if (MathF.Abs(centres[i].x - p[0]) < 2f && MathF.Abs(centres[i].y - p[1]) < 2f) return i;
            return -1;
        }
        foreach (var r in def.Roads)
        {
            if (r.Kind != "road") continue;
            int a = TownAt(r.Points[0]), b = TownAt(r.Points[^1]);
            if (a >= 0 && b >= 0) parent[Find(a)] = Find(b);
        }
        var pairs = new List<(float d, int a, int b)>();
        for (int a = 0; a < centres.Count; a++)
            for (int b = a + 1; b < centres.Count; b++)
                pairs.Add(((centres[a].x - centres[b].x) * (centres[a].x - centres[b].x) + (centres[a].y - centres[b].y) * (centres[a].y - centres[b].y), a, b));
        pairs.Sort((p, q) => p.d.CompareTo(q.d));
        foreach (var (_, a, b) in pairs)
        {
            if (Find(a) == Find(b)) continue;
            parent[Find(a)] = Find(b);
            def.Roads.Add(WobblyRoad(rng, centres[a], centres[b], size));
        }

        float inset = MathF.Min(600f, size * 0.08f);
        foreach (var (side, name, west) in new[] { ("Blue", "Blue main base", true), ("Red", "Red main base", false) })
        {
            float bx = west ? inset : size - inset;
            // In the middle third of the height, on open ground: sidings and sheds aren't built in a wood (and a
            // tank unloaded there must be able to drive out). Tries a few spots, else keeps the last.
            float by = size * rng.Range(0.35f, 0.65f);
            for (int tries = 0; tries < 40 && InWoods(def, bx, by, 80f); tries++) by = size * rng.Range(0.35f, 0.65f);
            def.Bases.Add(new BaseDef { Side = side, Name = name, Position = P(bx, by), Radius = 120f });

            // The railway: in from the side's own edge to the hub, with a slight curve.
            var rail = new RailwayDef();
            float edge = west ? 0f : size;
            float entryY = Math.Clamp(by + rng.Range(-0.1f, 0.1f) * size, 0f, size);
            for (int k = 0; k <= 4; k++)
            {
                float t = k / 4f;
                float x = edge + (bx - edge) * t, y = entryY + (by - entryY) * MathF.Sqrt(t);
                rail.Points.Add(P(x, y));
            }
            def.Railways.Add(rail);

            // Roads from the hub to its two nearest towns (none nearer the enemy's edge than half way).
            var near = Enumerable.Range(0, centres.Count)
                .OrderBy(i => (centres[i].x - bx) * (centres[i].x - bx) + (centres[i].y - by) * (centres[i].y - by)).Take(2);
            foreach (int i in near)
            {
                def.Roads.Add(WobblyRoad(rng, (bx, by), centres[i], size));
            }

            // Sheds and the station: big walled buildings beside the sidings, back from the hub's middle.
            float back = west ? -1f : 1f;
            House(def, bx + back * 60f - 15f, by - 70f, 30f, 14f, 1);
            House(def, bx + back * 60f - 12f, by + 50f, 24f, 16f, 3);
            House(def, bx + back * 25f - 9f, by - 30f, 18f, 10f, west ? 1 : 3);
        }
    }

    /// <summary>Is there woods within <paramref name="margin"/> of (x, y)? (Checks the point and eight round it.)</summary>
    private static bool InWoods(MapDef def, float x, float y, float margin)
    {
        for (int k = -1; k < 8; k++)
        {
            float px = k < 0 ? x : x + MathF.Cos(k * MathF.Tau / 8) * margin, py = k < 0 ? y : y + MathF.Sin(k * MathF.Tau / 8) * margin;
            foreach (var a in def.Areas)
            {
                if (a.Kind != "woods") continue;
                bool inside = false;
                for (int i = 0, j = a.Points.Count - 1; i < a.Points.Count; j = i++)
                {
                    float xi = a.Points[i][0], yi = a.Points[i][1], xj = a.Points[j][0], yj = a.Points[j][1];
                    if ((yi > py) != (yj > py) && px < (xj - xi) * (py - yi) / (yj - yi) + xi) inside = !inside;
                }
                if (inside) return true;
            }
        }
        return false;
    }

    /// <summary>A metalled road from a to b in 300 m pieces that wander a little either side of the straight line.</summary>
    private static RoadDef WobblyRoad(Rng rng, (float x, float y) a, (float x, float y) b, float size)
    {
        var road = new RoadDef { Kind = "road" };
        float len = MathF.Sqrt((b.x - a.x) * (b.x - a.x) + (b.y - a.y) * (b.y - a.y));
        int n = Math.Max(1, (int)(len / 300f));
        float nx = -(b.y - a.y) / MathF.Max(1f, len), ny = (b.x - a.x) / MathF.Max(1f, len);
        for (int k = 0; k <= n; k++)
        {
            float t = k / (float)n;
            float wob = k == 0 || k == n ? 0f : rng.Range(-50f, 50f);
            road.Points.Add(new[] { MathF.Round(Math.Clamp(a.x + (b.x - a.x) * t + nx * wob, 0, size), 1),
                                    MathF.Round(Math.Clamp(a.y + (b.y - a.y) * t + ny * wob, 0, size), 1) });
        }
        return road;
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
