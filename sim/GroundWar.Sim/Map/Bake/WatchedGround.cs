using System.Numerics;

namespace GroundWar.Sim.Map.Bake;

/// <summary>
/// Turns what a squad leader knows about the enemy into extra route cost per sector, so routes bend away from
/// ground the enemy can see and covered approaches come naturally (Core AI spec, Route planning, level 2).
/// Built from <i>known</i> enemy positions only (the leader's own picture, never the truth), so fog of war holds.
/// </summary>
public static class WatchedGround
{
    /// <summary>
    /// Penalty per sector (1 = unwatched). A sector the enemy at <c>enemies[i]</c> can see the middle of, within
    /// <paramref name="range"/>, costs <c>1 + weight x (1 - cover) x (1 - distance / range)</c> more, summed over
    /// enemies: close, open, watched ground is worst; woods and walls soften it.
    /// <paramref name="sightBlocked"/> is the map's sight test (e.g. <c>BattleMap.SightBlocked</c>).
    /// </summary>
    public static float[] Build(MapBake bake, IEnumerable<Vector2> enemies, Func<Vector2, Vector2, bool> sightBlocked,
        float range = 800f, float weight = 3f)
    {
        var penalty = new float[bake.SectorCount];
        Array.Fill(penalty, 1f);
        int reach = (int)MathF.Ceiling(range / bake.SectorSize);
        foreach (var e in enemies)
        {
            int ex = Math.Clamp((int)(e.X / bake.SectorSize), 0, bake.Width - 1);
            int ey = Math.Clamp((int)(e.Y / bake.SectorSize), 0, bake.Height - 1);
            for (int y = Math.Max(0, ey - reach); y <= Math.Min(bake.Height - 1, ey + reach); y++)
            for (int x = Math.Max(0, ex - reach); x <= Math.Min(bake.Width - 1, ex + reach); x++)
            {
                int s = y * bake.Width + x;
                var c = bake.SectorCenter(s);
                c = new Vector2(MathF.Min(c.X, bake.MapWidth - 1f), MathF.Min(c.Y, bake.MapHeight - 1f));
                float d = Vector2.Distance(c, e);
                if (d > range || sightBlocked(e, c)) continue;
                penalty[s] += weight * (1f - bake.Cover[s]) * (1f - d / range);
            }
        }
        return penalty;
    }
}
