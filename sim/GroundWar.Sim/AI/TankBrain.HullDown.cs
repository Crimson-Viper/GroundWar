using System.Numerics;
using GroundWar.Sim.Core;
using GroundWar.Sim.Units;

namespace GroundWar.Sim.AI;

/// <summary>
/// Hull-down (Core AI Spec "Vehicles: cover for a vehicle"; docs/systems/hull-down.md). A vehicle's cover is the
/// ground. When a tank halts to fight or hold, its commander looks close by for a spot where a crest hides the hull
/// from the main threat while the turret can still see and shoot over it, the way a soldier looks for cover against
/// the direction of fire. There it is harder to see, harder to hit, and only the turret front can be hit.
/// </summary>
public sealed partial class TankBrain
{
    private static readonly Vector2[] Compass = Enumerable.Range(0, 12)
        .Select(i => new Vector2(MathF.Cos(i * MathF.PI / 6f), MathF.Sin(i * MathF.PI / 6f))).ToArray();

    /// <summary>The worst known threat to the tank: one that can get through its armour, else the nearest enemy
    /// tank or anti-tank weapon it knows of within 800 m.</summary>
    private Vector2? MainThreat(Soldier t)
    {
        if (_threats.Count > 0) return _threats[0].At;
        Vector2? best = null;
        float bd = 800f;
        foreach (var c in t.Group.Knowledge.Contacts)
        {
            if (_b.Time - c.LastSeen > _b.Rules.CrewRisk.ThreatMemory) continue;
            var e = _b.GetSoldier(c.EnemyId);
            if (e == null || !e.IsActive || !(e.IsTank || e.Weapon.CanHurtArmour)) continue;
            float d = Vector2.Distance(c.LastPosition, t.Position);
            if (d < bd) { bd = d; best = c.LastPosition; }
        }
        return best;
    }

    /// <summary>Look within <paramref name="radius"/> of <paramref name="anchor"/> for the nearest spot that is
    /// hull-down to the main threat, and drive there. Every few seconds at most; nothing on flat maps.</summary>
    private void SeekHullDown(Soldier t, Vector2 anchor, float radius)
    {
        var hd = _b.Rules.HullDown;
        if (!hd.Enabled || _b.Map.Terrain.Flat || _b.Time < t.NextHullDownLook) return;
        t.NextHullDownLook = _b.Time + hd.LookInterval;
        if (MainThreat(t) is not { } threat) { t.HullDownSpot = null; return; }
        if (_b.IsHullDown(t, threat)) { t.HullDownSpot = t.Position; return; }

        Vector2? best = null;
        float bd = float.MaxValue;
        for (float r = 6f; r <= radius + 0.1f; r += 6f)
            foreach (var dir in Compass)
            {
                var p = _b.Map.TankNav.NearestWalkable(_b.Map.Clamp(anchor + dir * r, 6f), 6f);
                if (Vector2.Distance(p, anchor) > radius + 3f) continue;
                if (!_b.Map.HullDown(p, threat, hd.HullHeight)) continue;
                float d = Vector2.Distance(p, t.Position);
                if (d < bd) { bd = d; best = p; }
            }
        t.HullDownSpot = best;
        if (best is { } spot && Vector2.Distance(spot, t.Position) > 3f && _b.SetTankMove(t, spot))
            t.Group.Status = "Moving up hull-down behind the crest";
    }
}
