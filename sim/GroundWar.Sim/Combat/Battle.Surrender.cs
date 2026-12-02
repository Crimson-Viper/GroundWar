using System.Numerics;
using GroundWar.Sim.Units;

namespace GroundWar.Sim;

/// <summary>Surrender (Core AI Spec, open question 1, agreed 2 December 2026): a man who is cornered, with the enemy
/// close and watching him and no way out, gives himself up. He takes no further part, is never shot at again (he is no
/// longer active) and counts as lost to his side. See docs/systems/surrender.md.</summary>
public sealed partial class Battle
{
    /// <summary>An enemy close enough to take him: active and steady enough to fight, within range, and able to see
    /// him. Null if there is none.</summary>
    internal Soldier? CaptorOf(Soldier s, float range)
    {
        Soldier? best = null;
        float bestD = range * range;
        foreach (var e in s.VisibleEnemies)
        {
            if (!e.IsEffective || e.IsTruck || e.InTank) continue;
            float d = Vector2.DistanceSquared(e.Position, s.Position);
            if (d > bestD) continue;
            if (!e.IsTank && !e.VisibleEnemies.Contains(s)) continue; // he must be able to see me
            best = e; bestD = d;
        }
        return best;
    }

    /// <summary>No effective man of his squad within surrender.matesRadius: the men round him are gone.</summary>
    internal bool SquadGoneAround(Soldier s)
    {
        float r2 = Rules.Surrender.MatesRadius * Rules.Surrender.MatesRadius;
        foreach (var m in s.Group.Members)
            if (m != s && m.IsEffective && Vector2.DistanceSquared(m.Position, s.Position) < r2) return false;
        return true;
    }

    /// <summary>He gives himself up to <paramref name="captor"/>. Men of his side close by who are just as cornered
    /// (pinned or broken, with an enemy close and watching them) give up with him.</summary>
    internal void Surrender(Soldier s, Soldier captor, string why)
    {
        SurrenderOne(s, captor, why);
        var sr = Rules.Surrender;
        var with = new List<(Soldier m, Soldier c)>();
        foreach (var m in Hash.Near(s.Side, s.Position, sr.GroupRadius))
        {
            if (m == s || !m.IsActive || m.InTank || m.IsTank || m.IsTruck) continue;
            if (m.MoraleState is not (MoraleState.Pinned or MoraleState.Broken)) continue;
            if (m.TaskAssault && m.MoraleState == MoraleState.Pinned) continue; // committed to an assault
            if (CaptorOf(m, sr.Range) is { } c) with.Add((m, c));
        }
        foreach (var (m, c) in with) SurrenderOne(m, c, $"gives up with {s.Label}");
    }

    private void SurrenderOne(Soldier s, Soldier captor, string why)
    {
        StopMoving(s);
        ReleaseCover(s);
        s.Status = SoldierStatus.Surrendered;
        s.Stance = Stance.Standing;
        s.Target = null;
        s.AreaTarget = null;
        s.FireAt = null;
        s.BurstRemaining = 0;
        s.Action = SoldierAction.Idle;
        s.Facing = Core.Geo.SafeNormalize(captor.Position - s.Position, s.Facing);
        s.Thought = $"Surrendered to {captor.Label}";
        Surrenders++;
        Note(s, $"surrenders to {captor.Label} at {Vector2.Distance(s.Position, captor.Position):0} m ({why})", LogKind.Key);
    }

    /// <summary>How many men have given themselves up in this battle.</summary>
    public int Surrenders { get; private set; }
}
